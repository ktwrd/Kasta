using Kasta.Data;
using Kasta.Data.Models;
using Kasta.Web.Models.Api.Request;
using Microsoft.EntityFrameworkCore;
using NLog;

namespace Kasta.Web.Services;

public class UploadService
{
    private readonly Logger _log = LogManager.GetCurrentClassLogger();
    private readonly ShortUrlService _shortUrlService;
    private readonly FileService _fileService;
    private readonly GenericFileService _genericFileService;
    private readonly PreviewService _previewService;
    private readonly IDbContextFactory<KastaDbContext> _dbFactory;

    public UploadService(IServiceProvider services)
    {
        _shortUrlService = services.GetRequiredService<ShortUrlService>();
        _fileService = services.GetRequiredService<FileService>();
        _genericFileService = services.GetRequiredService<GenericFileService>();
        _previewService = services.GetRequiredService<PreviewService>();
        _dbFactory = services.GetRequiredService<IDbContextFactory<KastaDbContext>>();
    }

    public const int ChunkLimit = 1024 * 1024;

    public async Task<FileModel> UploadBasicAsync(UserModel user, Stream stream, string filename, long length)
    {
        var fn = Path.GetFileName(filename);
        if (string.IsNullOrWhiteSpace(fn)) fn = "blob";
        var id = Guid.NewGuid().ToString();
        var mimeType = _fileService.GetMimeType(stream, fn);
        var fileModel = new FileModel()
        {
            Id = id,
            Filename = fn,
            RelativeLocation = $"{id}/{fn}",
            MimeType = mimeType,
            Size = length,
            ShortUrl = _shortUrlService.Generate(),
            CreatedByUserId = user.Id,
        };
        var tmpFilename = Path.GetTempFileName();

        await using var db = await _dbFactory.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        try
        {
            await using (var file = File.Open(tmpFilename, FileMode.OpenOrCreate, FileAccess.Write))
            {
                await stream.CopyToAsync(file);
                await file.FlushAsync();
            }
            await using (var file = File.Open(tmpFilename, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                await _genericFileService.UploadAsync(file, fileModel.RelativeLocation);
                fileModel.Size = (await _genericFileService.GetAsync(fileModel.RelativeLocation))?.Length ?? 0;
            }
            await db.Files.AddAsync(fileModel);
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            _log.Error(ex, $"Failed to upload file {fileModel.Id} for user {user.UserName} ({user.Id})");
            try
            {
                File.Delete(tmpFilename);
            }
            catch (Exception e)
            {
                _log.Warn(e, $"Failed to delete temporary filename for failed file upload {fileModel.Id} (created by user; {user.UserName} with id={user.Id})");
            }
            throw;
        }

        await Task.WhenAll(
            GenerateFileImageInfoForUpload(fileModel, tmpFilename),
            DetermineMimeTypeForUpload(fileModel, tmpFilename)
            );
        await GeneratePreviewForUpload(fileModel, tmpFilename);
        File.Delete(tmpFilename);

        await _fileService.RecalculateSpaceUsed(user);
        return fileModel;
    }

    private async Task DetermineMimeTypeForUpload(FileModel fileModel, string tempFilename)
    {
        try
        {
            await using var other = File.Open(tempFilename, FileMode.Open, FileAccess.Read, FileShare.Read);
            await using var db = await _dbFactory.CreateDbContextAsync();
            var mimeType = _fileService.GetMimeType(other, fileModel.Filename);
            await db.Files.Where(e => e.Id == fileModel.Id)
                .ExecuteUpdateAsync(e => e
                    .SetProperty(p => p.MimeType, mimeType));
            await db.SaveChangesAsync();
            _log.Info($"Successfully saved mime type {mimeType} for file {fileModel.Id}");
        }
        catch (Exception e)
        {
            _log.Error(e, $"Failed to determine mime type for file {fileModel.Id}");
        }
    }
    
    private async Task GeneratePreviewForUpload(FileModel fileModel, string tempFilename)
    {
        try
        {
            if (!_previewService.PreviewSupported(fileModel)) return;
            await using var other = File.Open(tempFilename, FileMode.Open, FileAccess.Read, FileShare.Read);
            await using var db = await _dbFactory.CreateDbContextAsync();
            await _previewService.Create(db, fileModel, other);
            await other.FlushAsync();
            await db.SaveChangesAsync();
            _log.Info($"Successfully saved preview for file {fileModel.Id}");
        }
        catch (Exception e)
        {
            _log.Error(e, $"Failed to generate preview for file {fileModel.Id}");
        }
    }

    private async Task GenerateFileImageInfoForUpload(FileModel fileModel, string tempFilename)
    {
        try
        {
            await using var fileStream = File.Open(tempFilename, FileMode.Open, FileAccess.Read, FileShare.Read);
            fileStream.Seek(0, SeekOrigin.Begin);
            await using var db = await _dbFactory.CreateDbContextAsync();
            var imageInfo = _fileService.GenerateFileImageInfo(fileModel, fileStream);
            if (imageInfo != null)
            {
                await db.FileImageInfos.AddAsync(imageInfo);
                await db.SaveChangesAsync();
                _log.Info($"Successfully saved image info for file {fileModel.Id}");
            }
        }
        catch (Exception e)
        {
            _log.Error(e, $"Failed to generate image information for file {fileModel.Id}");
        }
    }
    
    public async Task<ChunkUploadSessionModel> CreateSession(UserModel user, CreateUploadSessionRequest @params)
    {
        throw new NotImplementedException();
        /*if (string.IsNullOrEmpty(@params.Filename))
        {
            throw new BadHttpRequestException($"Empty filename");
        }

        if (@params.ChunkSize > ChunkLimit)
        {
            throw new BadHttpRequestException($"Maximum chunk size is {ChunkLimit} bytes");
        }
        if (@params.ChunkSize < 1)
        {
            throw new BadHttpRequestException("Chunk size must be greater than zero");
        }
        if (@params.TotalSize < 1)
        {
            throw new BadHttpRequestException("Total size must be greater than zero");
        }

        await using var ctx = _db.CreateSession();
        await using var transaction = await ctx.Database.BeginTransactionAsync();
        try
        {
            var fileModel = new FileModel()
            {
                CreatedByUserId = user.Id
            };
            await ctx.Files.AddAsync(fileModel);

            var fileInfo = new S3FileInformationModel()
            {
                Id = fileModel.Id,
                FileSize = @params.TotalSize!.Value,
                ChunkSize = @params.ChunkSize!.Value
            };
            await ctx.S3FileInformations.AddAsync(fileInfo);

            var sessionModel = new ChunkUploadSessionModel()
            {
                FileId = fileModel.Id,
                UserId = user.Id
            };
            await ctx.ChunkUploadSessions.AddAsync(sessionModel);

            await ctx.SaveChangesAsync();
            await transaction.CommitAsync();

            return sessionModel;
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            _log.Error($"Failed to create upload session for user {user.UserName} ({user.Id})\n{ex}");
            throw;
        }*/
    }
}
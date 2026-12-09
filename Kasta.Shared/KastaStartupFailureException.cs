namespace Kasta.Shared;

/// <summary>
/// Thrown when the web application failed to startup.
/// </summary>
public class KastaStartupFailureException(string message, Exception? innerException = null)
    : Exception(message, innerException);
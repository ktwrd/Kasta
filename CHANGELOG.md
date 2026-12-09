# 0.11.0 (9th Dec, 2026)
- Add SQLite support ([#12](https://github.com/ktwrd/Kasta/pull/12))
- Refactor Link Shortener ([#10](https://github.com/ktwrd/Kasta/pull/10))
- Updated dependencies
- Fix trivy blocking releases ([#46](https://github.com/ktwrd/Kasta/pull/46))
- Fix formatting in `Kasta.Web/Kasta.Web.csproj` ([#46](https://github.com/ktwrd/Kasta/pull/46))
- Cleanup GitHub Actions Workflow files ([#46](https://github.com/ktwrd/Kasta/pull/46))

# 0.10.0.1 (8th Feb, 2026)
- Add missing favicon.

# 0.10.0.0 (8th Feb, 2026)
- Refactored `SystemSettingsProxy` to improve performance ([#7](https://github.com/ktwrd/Kasta/pull/7))
- Migrate to .NET 10 ([#5](https://github.com/ktwrd/Kasta/pull/5))
- Show NuGet package licenses at `/Licenses` path ([#3](https://github.com/ktwrd/Kasta/pull/3))
- Partial redesign of dark mode
  - Because of this, the 2010 theme is a bit buggy, and may be removed in a future release.
- Better legibility for file list/homepage actions
- Consolidated account/profile management (now fully utilizing ASP.NET Identity management pages)
- Added dark mode detection, and default theme is now based on your browser dark/light mode preferences
- Add ability to delete API Keys
- New API endpoint that specifically supports having the filename at the end, for weird clients/browsers/chat services (e.g: `/f/D6gULB1l/3772089.jpg`)
- Updated all dependencies ([#6](https://github.com/ktwrd/Kasta/pull/6) [#4](https://github.com/ktwrd/Kasta/pull/4))
# Developing AnyMargin

The Windows application lives in `src/AnyMargin/` and uses the `AnyMargin` namespace. Its executable is `AnyMargin.exe`. The test runner is `AnyMargin.Tests.exe`.

- Run `scripts/setup.ps1` to check the Visual Studio 2022 Roslyn toolchain and Windows Framework references. The build uses a matching local WebView2 SDK or restores Microsoft.Web.WebView2 1.0.2903.40 from NuGet.
- Run `scripts/build.ps1` for the x64 EXE and configuration file. Run `scripts/build.ps1 -Release -Installer` to produce the source ZIP, Windows x64 portable ZIP, per-user MSI, demo MP4 and `SHA256SUMS.txt`. Run `scripts/verify-release.ps1` to check the release artifacts. The default build and release folders are `work/build/` and `work/dist/`.
- Run `scripts/test.ps1` for compiler diagnostics and automated tests. Run `scripts/test.ps1 -Desktop` from an unlocked desktop to include the cross-process fixture and application startup smoke test. Run with `-Clipboard` only when the clipboard contains a temporary plain-text value or is empty. Avoid interacting with the desktop during the test.
- Run `scripts/test.ps1 -Web` to check theme media queries and draft insertion in the real WebView2 control with an offline fixture. Run `scripts/test.ps1 -LiveSite` on a connected desktop to probe navigation to the public login address with a disposable, signed-out profile.
- Release versions use SemVer. Update `src/AnyMargin/AssemblyInfo.cs`, `src/AnyMargin/app.manifest`, the two About resources, and `CHANGELOG.md`. A matching `vX.Y.Z` tag triggers the GitHub workflow. Verify package contents and run the desktop and live reader matrix before a stable release.

## Adding an adapter

Implement `IReaderAdapter` or add an exact process-name and conservative title rule in `ReaderAdapters.cs`. Enable title matching for tabbed applications whose process alone cannot identify a PDF document. Add recognition tests and run the reader against the compatibility checklist. Changes to selection and window management belong in their own modules.

For localization, add a resource file matching English keys, bundle it in `scripts/build.ps1`, and extend language choice in Settings. Product and window titles from other applications are shown as provided.

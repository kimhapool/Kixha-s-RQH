# Build Copycat on Windows x64

Install the .NET 10 SDK and PowerShell 7. Windows must include .NET Framework 4.8 and WebView2 Runtime. From this source directory, run `pwsh -File ./build.ps1 -Test`. The script restores WebView2, installs WiX 4.0.6 into tools when necessary and produces dist/Copycat.msi for the current Windows user. No portable distribution is built. A clean directory is recommended for each build. Do not commit stage, dist, tools, bin or obj.

## Tests

- `dotnet run --project tests -c Release` checks nested junctions, loop prevention, skipped path history, protected destinations, conflict handling, nested destinations, empty directories, locked files, local moves, pause, resume, cancellation and cleanup. Removal tests create disposable fixtures to cover stale selections, locked files, overlapping paths, cancellation, and junction targets.
- Append `-- bench` for 3,000 × 8 KiB and one 512 MiB file. Windows SHFileOperationW and Copycat run in alternating order on the temporary drive. A separate SHA-256 comparison checks each copy after the timer stops. The result includes OS caching and excludes GUI rendering and durable flush time.
- Append `-- large` for five comparisons and a separate verified, segmented transfer. `-- probe` runs the lower-level tuning experiment.
- Append a writable drive root such as `-- D:\` to exercise a round trip with generated files in a unique test directory. Only specify media intended for testing.

Recycle and undo tests use unique temporary files on a local fixed drive with the Windows Recycle Bin enabled. They restore those files before test cleanup.

The Robocopy integration tests require the Windows system copy of robocopy.exe. They cover literal selections, independent copies, keep and replace conflicts, new trees, mixed file sizes on simulated removable media, partial failures, pause, cancellation and undo. Supply a writable local NTFS temporary directory with a working Recycle Bin. Leave at least 1 GiB free for test data. Build and run the release app on Windows x64.

## Updates

Version numbers are three-part MSI versions. Keep the UpgradeCode and component identifiers stable. The build compiles InstallerAgent.cs with the Windows Framework compiler and embeds it as a resource. The installer helper waits for the app, rechecks SHA-256 and runs Windows Installer. Production uses a signed JSON feed at copycat/update.json and downloads only Copycat.msi from the matching copycat-vVERSION release in this repository.

`./build.ps1 -Version 1.3.1 -Sign` requires the maintainer's Windows CNG key matching src/ui/update.pem. No private key is included. The signed feed covers the product, three-part version and uppercase SHA-256 separated by line feeds. Verify the MSI and GitHub asset digest before publishing the corresponding feed. Forks must supply their own signing key, replace the public key and change the GitHub repository in Updates.cs. This signature is separate from Windows Authenticode.

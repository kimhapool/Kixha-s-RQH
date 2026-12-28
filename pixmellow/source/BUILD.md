# Build Pixmellow

Windows 10 (build 19041 or later) or Windows 11 x64, .NET 10 SDK, PowerShell 7 and WebView2 Runtime. The installer includes .NET and the native image codec. WebView2 Evergreen is a system prerequisite.

Run `./build.ps1 -Version 1.0.2` in this directory. The script installs WiX 4.0.6 locally if necessary. The only distributable package is `dist/Pixmellow.msi`. The stage, tools and dist directories are ignored. The helper is compiled with the Windows .NET Framework compiler and embedded in the application.

## Update publishing

Keep the UpgradeCode, scope and component GUIDs stable. Increment the three-part MSI version. On the original signing workstation run `./build.ps1 -Version X.Y.Z -Sign`. The release private key stays in Windows CNG. The embedded public key in src/ui/update.pem pins the feed to this publisher. Never commit private key material. Independent forks require their own key, identity, feed and installation path.

Verify the signed manifest and package together using `./tests/Verify.ps1`. Publish both files from dist in the parent pixmellow directory in one commit. The application checks main/pixmellow/update.json at startup and every four hours. Version, SHA-256 and RSA signature are checked before launching the installer helper. The helper rechecks the file with write access denied, waits for the MSI result, and relaunches on success. Windows Authenticode is separate and is not applied to this build.

## QA

With Node.js, Edge and playwright-core 1.66.1 available, run `node tests/Quality.cjs` for the isolated renderer regression. It loads the bundled UI locally with a mock native bridge. Check the actual PNG, WebP and JPEG files separately in the Windows app. On a 320 × 180 fixture, add text and a thin stroke, compare 3840 × 2160 with 320 × 180, then repeat with an explicit resize and a rotated crop. Verify transparency and the last modified time guard.

`dotnet build src -c Debug` builds with isolated preferences. Debug builds skip scheduled updates. Set an absolute PIXMELLOW_TEST_ROOT to keep test preferences and WebView data inside its profile subdirectory. The optional tests/Probe.cs harness is only compiled for Debug and must use a private local test directory. It reads a JSON string array in request.json under PIXMELLOW_TEST_ROOT, executes test expressions on the local UI and saves result.json. Use copied fixtures only. The release build excludes the probe and its environment switch.

- Test an empty library, Explorer arguments, malformed image, natural sorting, thumbnails, EXIF and recently viewed files.
- Check logo entrance and exit, Escape to skip, repeated photo changes and maximize/restore over another window.
- Test both themes, 800 × 560 and 1280 × 800, F11, reduced motion, panel interruption and pixel scale.
- Check undo, resize and a crop followed by marks. Verify the exported pixels against the preview, change the source timestamp externally and verify that saving refuses to replace it.
- Install an earlier private build and confirm that a public signed upgrade keeps the shortcut, file registration and user settings.

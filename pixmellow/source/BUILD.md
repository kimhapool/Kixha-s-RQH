# Build Pixmellow

Windows 10 (build 19041 or later) or Windows 11 x64, .NET 10 SDK, PowerShell 7 and WebView2 Runtime. The installer includes .NET and the native image codec. WebView2 Evergreen is a system prerequisite.

Run `./build.ps1 -Version 1.0.5` in this directory. The script installs WiX 4.0.6 locally if necessary. The only distributable package is `dist/Pixmellow.msi`. The stage, tools and dist directories are ignored. The helper is compiled with the Windows .NET Framework compiler and embedded in the application.

## Update publishing

Keep the UpgradeCode, scope and component GUIDs stable. Increment the three-part MSI version. On the original signing workstation run `./build.ps1 -Version X.Y.Z -Sign`. The release private key stays in Windows CNG. The embedded public key in src/ui/update.pem pins the feed to this publisher. Never commit private key material. Independent forks require their own key, identity, feed and installation path.

Verify the signed manifest and package together using `./tests/Verify.ps1`. Publish both files from dist in the parent pixmellow directory in one commit. The application checks main/pixmellow/update.json at startup and every four hours. Version, SHA-256 and RSA signature are checked before launching the installer helper. The helper rechecks the file with write access denied, waits for the MSI result, and relaunches on success. Windows Authenticode is separate and is not applied to this build.

## Local inference

The regular build embeds src/general.onnx and includes the Windows x64 CPU provider from Microsoft.ML.OnnxRuntime 1.26.0. See licenses/Real-ESRGAN.txt, OnnxRuntime.txt and OnnxRuntime-Notices.txt. The model is a format conversion of [realesr-general-x4v3.pth](https://github.com/xinntao/Real-ESRGAN/releases/download/v0.2.5.0/realesr-general-x4v3.pth) from [Real-ESRGAN](https://github.com/xinntao/Real-ESRGAN). To reproduce it, run `python tests/convert_model.py realesr-general-x4v3.pth src/general.onnx` with numpy and onnx 1.24.0. The script checks the original checkpoint hash and reads the raw tensors. No Python runtime is required by the application.

The model predicts 4× RGB residuals. Tiles have 192 px cores and 34 px mirrored context. The 2× option averages 2 × 2 output groups, and alpha is interpolated separately. The in-memory PNG is served once to the local editor. Test with native Windows file input and compare a full inference against tiled output. Verify cancellation, undo and the 40 MP guard. Quality.cjs also checks the surface cover at multiple angles and aspect ratios.

Point-prompt selection uses [EfficientSAM ViT-Ti](https://github.com/yformer/EfficientSAM) under Apache-2.0. The [upstream encoder and decoder](https://huggingface.co/yunyangx/EfficientSAM/tree/1cf49585c39567bfc49e991ab8eb31f491ad4877) are embedded unchanged. See licenses/EfficientSAM.txt. Verify SHA-256 before building.

| File | SHA-256 |
| --- | --- |
| src/ti_encoder.onnx | 84ED466FFCC5C1F8D08409BC34A23BB364AB2C15E402CB12D4335A42BE0E0951 |
| src/ti_decoder.onnx | A62F8FA5EA080447C0689418D69E58F1E83E0B7ADF9C142E2BD9BCC8045C0B11 |

## QA

- Run tests/Quality.cjs with Edge and playwright-core. The color chart checks all 42 looks for distinct output, unchanged alpha and zero strength. Check the four groups in the Windows app, adjust intensity, save a PNG and compare its decoded pixels at the same resolution.

- The Edge test uses a synthetic ring to check keyboard input, holes and history separately from inference. In a Windows Debug build select a texture and click a real object. Check isolated parts, holes, correction points, cancellation, transparent artwork and a saved file. Verify that no test photos are staged.

With Node.js, Edge and playwright-core 1.66.1 available, run `node tests/Quality.cjs` for the isolated renderer regression. It loads the bundled UI locally with a mock native bridge. Check the actual PNG, WebP and JPEG files separately in the Windows app. On a 320 × 180 fixture, add text and a thin stroke, compare 3840 × 2160 with 320 × 180, then repeat with an explicit resize and a rotated crop. Verify transparency and the last modified time guard.

`dotnet build src -c Debug` builds with isolated preferences. Debug builds skip scheduled updates. Set an absolute PIXMELLOW_TEST_ROOT to keep test preferences and WebView data inside its profile subdirectory. The optional tests/Probe.cs harness is only compiled for Debug and must use a private local test directory. It reads a JSON string array in request.json under PIXMELLOW_TEST_ROOT, executes test expressions on the local UI and saves result.json. Use copied fixtures only. The release build excludes the probe and its environment switch.

- Test an empty library, Explorer arguments, malformed image, natural sorting, thumbnails, EXIF and recently viewed files.
- Check logo entrance and exit, Escape to skip, repeated photo changes and maximize/restore over another window.
- Test both themes, 800 × 560 and 1280 × 800, F11, reduced motion, panel interruption and pixel scale.
- Check undo, resize and a crop followed by marks. Verify the exported pixels against the preview, change the source timestamp externally and verify that saving refuses to replace it.
- Install an earlier private build and confirm that a public signed upgrade keeps the shortcut, file registration and user settings.

# Building Sunken ARchive 1.0.0

Use Windows x64, stable Rust MSVC (tested on 1.101.0), Visual Studio C++ Build Tools and a Windows SDK. Run these commands from this directory.

```powershell
cargo test --release --locked
cargo clippy --release --all-targets --locked -- -D warnings
cargo build --release --locked
.\target\release\sar.exe --help
.\target\release\SunkenArchive.exe
```

The two binaries run independently. The GUI uses eframe/Glow, Segoe UI and Malgun Gothic. Korean Windows fonts are recommended. The console program needs no GUI process. No network service or separately installed compressor is used.

With Inno Setup 6 installed, run `ISCC.exe setup.iss` to build the installer one directory up. For a nonstandard Cargo target directory, pass `/DBinDir=...` pointing at the release folder. Keep third-party notices with redistributed packages.

## Verification

The Rust tests cover the codec with repeated and pseudorandom data, multi-block files, empty directories, UTF-8 names, selective extraction, passwords, corrupt data, cancellation, no replacement of existing paths, invalid paths and foreign headers. The installed version's Explorer integration and shortcuts require a separate Windows installation test.


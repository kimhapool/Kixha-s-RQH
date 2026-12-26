# Sunken ARchive

Sunken ARchive (SAR) 1.0.0 is a Windows 10/11 x64 file archiver written in Rust. The graphical file manager and the command-line utility share a dedicated .sar format and a custom block codec.

- [Windows installer](https://raw.githubusercontent.com/kimhapool/Kixha-s-RQH/main/sunken-archive/SunkenArchive-Setup.exe) · optional Explorer commands and file association
- [Portable GUI](https://raw.githubusercontent.com/kimhapool/Kixha-s-RQH/main/sunken-archive/SunkenArchive.exe) · Korean file manager
- [Portable CLI](https://raw.githubusercontent.com/kimhapool/Kixha-s-RQH/main/sunken-archive/sar.exe) · run from CMD
- [Windows ZIP](./SunkenArchive-Windows.zip) · installer, both portable executables, Korean guide and notices
- [Source](./source/) · [build instructions](./source/BUILD.md) · [format specification](./source/FORMAT.md) · [한국어 사용법](./source/사용법.txt)

![Sunken ARchive showing a test archive](./source/preview.png)

## Usage

Select files and folders in the file manager or drop them onto the window. Open an archive to inspect its contents, extract a selection or test all entries. Existing destinations are never overwritten. Password protection includes file names. Keep backups of important data.

```cmd
sar a -2 backup.sar Documents notes.txt
sar l backup.sar
sar t backup.sar
sar x backup.sar restored
```

Only SAR v1 is supported. ZIP, 7z and RAR archives cannot be opened or created. The distribution ZIP is a transport package. Both portable programs were run on Windows. Installer integration has not been tested on a live installation. These builds are unsigned.


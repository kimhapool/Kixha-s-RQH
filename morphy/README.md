# Morphy

Morphy 0.3.0.1 is a Windows x64 file converter. It converts HWP and HWPX documents to PDF or page images without a separate Hancom installation. It also handles images, spreadsheets, media files and selected text.

- [Morphy-Windows.zip](./Morphy-Windows.zip) includes the unsigned x64 MSI installer and third-party notices. [Download the ZIP directly](https://media.githubusercontent.com/media/kimhapool/Kixha-s-RQH/main/morphy/Morphy-Windows.zip).
- [source/](./source/) contains the [C# project](./source/src/Morphy/), [WiX installer](./source/installer/), smoke tests and [Korean usage and build instructions](./source/README.md).
- [Morphy repository](https://github.com/kimhapool/Morphy/tree/c6985e7445aa50727c953f44b3a0d1ecd45192a1) contains the corresponding source revision.

## Install and convert

1. Extract the ZIP, run Morphy-0.3.0.1-x64.msi and open Morphy from the Start menu. The installer upgrades the current user's existing installation.
2. Hold Ctrl and drag a file from Explorer onto a format in the polygon menu. You can also right-click a file and choose **Morphy로 변환**. On Windows 11, open **더 많은 옵션 표시** first.
3. To convert a batch, add files in the main window and choose a shared output format. The ring shows overall progress. Each active row shows its own percentage and cancel control. Results are saved next to the originals by default.

Drag selected text to the top of the screen while holding Ctrl to save it. Open the shelf with Ctrl+W, then drag text back into the destination. Change or disable the shortcut in settings if another app needs it.

Media conversion requires FFmpeg. Some editable Office exports require LibreOffice. For supported Word, Excel and PowerPoint files, Morphy can export PDF with a local Office installation or its built-in renderer. Layout can vary with fonts and document complexity.

## Verification

The packaged MSI was extracted and its executable matched the published build byte for byte. The Windows taskbar, notification area, executable and shortcut use the same M icon. All four main window corners were checked at three window sizes and 150% scaling. Tests covered HWP and HWPX rendering, Office PDF export, output name collisions, progress, cancellation and temporary folders. On the build PC with version 0.3.0, three runs of eight two-page Hangul test files took a median of 1.36 seconds for PDF and 7.58 seconds for JPEG. Performance depends on the document and machine.

# Pixmellow

Pixmellow 1.0.0 is a Korean-language photo viewer and editor for Windows 10 (2004 or later) and Windows 11 x64.

- [Download Pixmellow.msi](https://raw.githubusercontent.com/kimhapool/Kixha-s-RQH/main/pixmellow/Pixmellow.msi) · current user installation
- [한국어 사용법](./source/사용법.md) · 사진 열기, 단축키, 편집, 저장과 자동 업데이트
- [Source](./source/) · [Build and testing](./source/BUILD.md)

## Windows app

Open an image from Explorer or drop it into Pixmellow. Use the filmstrip and arrow keys to browse the folder. Favorites and recent files stay on the PC. Ctrl+I toggles the file and EXIF panel. F11 enters full screen and F5 starts a slideshow. Ctrl+, opens preferences for appearance, motion and playback.

Ctrl+E opens the editor with light, color and detail adjustments, filters, crop, drawing, text, mosaic or blur, and resizing. Compare with the original, undo and redo, then save or export a copy. Editing flattens the displayed image into an 8-bit still. Keep a copy for animated, layered or high bit-depth sources.

## Installation and updates

Install **Pixmellow.msi** with the Microsoft Edge WebView2 Runtime available. The .NET 10 runtime is included. The installer adds the app to Start and Open With, keeping existing default programs. Automatic updates check the signed feed at startup and every four hours. When the editor is closed, the verified MSI can install and restart the app. Windows publisher signing is not included.

SHA-256 for 1.0.0 is `66189A0E401B1FEDB5681B94764D8D647E2D085BC3EC325939DFBC4D3B0E211A`.

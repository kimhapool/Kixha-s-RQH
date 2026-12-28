# Pixmellow

Pixmellow 1.0.3 is a Korean-language photo viewer and editor for Windows 10 (2004 or later) and Windows 11 x64.

- [Download Pixmellow.msi](https://raw.githubusercontent.com/kimhapool/Kixha-s-RQH/main/pixmellow/Pixmellow.msi) · current user installation
- [한국어 사용법](./source/사용법.md) · 사진 열기, 단축키, 편집, 저장과 자동 업데이트
- [Source](./source/) · [Build and testing](./source/BUILD.md)

## What's new in 1.0.3

**AI upscale** runs [Real-ESRGAN](https://github.com/xinntao/Real-ESRGAN/releases/tag/v0.2.5.0) locally at 2× or 4× with the bundled [ONNX Runtime](https://github.com/microsoft/onnxruntime). Compare the result with the original before exporting. Generated detail can be inaccurate.

**Surface** maps a second photo onto a manually selected region. Choose a plane, cylinder or rounded surface. Fit one image, tile it, or cover the entire region with one photo. Adjust lighting, opacity, rotation and scale. Neither feature uploads the photo.

Text and strokes are drawn at export resolution even on small photos. Annotated images default to a 3840 px long edge unless the image is already larger or you choose an exact size. Choose the editing dimensions instead in the save dialog. Upscaling does not restore detail missing from the underlying photo.

The logo and name appear together at launch and fade into the viewer. Click or press Esc to skip. Photo browsing, the filmstrip, panels, editing tools and dialogs now animate with support for reduced motion. The green maximize button no longer shows content from behind the window.

## Windows app

Open an image from Explorer or drop it into Pixmellow. Use the filmstrip and arrow keys to browse the folder. Favorites and recent files stay on the PC. Ctrl+I toggles the file and EXIF panel. F11 enters full screen and F5 starts a slideshow. Ctrl+, opens preferences for appearance, motion and playback.

Ctrl+E opens the editor with light, color and detail adjustments, filters, crop, drawing, text, mosaic or blur, and resizing. Compare with the original, undo and redo, then save or export a copy. Editing flattens the displayed image into an 8-bit still. Keep a copy for animated, layered or high bit-depth sources.

## Installation and updates

Install **Pixmellow.msi** with the Microsoft Edge WebView2 Runtime available. The .NET 10 runtime is included. The installer adds the app to Start and Open With, keeping existing default programs. Automatic updates check the signed feed at startup and every four hours. When the editor is closed, the verified MSI can install and restart the app. Windows publisher signing is not included.

SHA-256 for 1.0.3 is `71C014268F33E23035C92EB0F044636348ECEE92807DB29F7A081DF473D08393`.

# Copycat

Copycat 1.0.3 is a single-pane file manager for Windows 10 and 11 x64. Select files and folders, choose Copy or Move, then pick a destination. Windows shows file associations and Copycat generates local image previews. Light, dark and system appearance are available.

- [Download Copycat.msi](https://github.com/kimhapool/Kixha-s-RQH/releases/download/copycat-v1.0.3/Copycat.msi) · current user installation
- [한국어 사용법](./source/사용법.md) · 설치, 폴더 탐색, 단축키, 전송과 업데이트
- [Source](./source/) · [Build and testing](./source/BUILD.md)

## Windows app

Open Copycat from Start. The logo and name appear while the first folder loads. Press a key or click to skip. On close the window fades out after any required transfer confirmation. Both transitions respect Windows animation preferences. Use Ctrl+C or Ctrl+X to pick a destination. Drag files from Explorer, switch between icons and details, pin folders and search the current folder. Transfer history shows the queue, speed, progress, estimated remaining time and error details. Pause and resume are available while the application is running.

The automatic mode adjusts concurrency using CPU availability, memory, drive type, workload and observed throughput. Cross-volume moves verify SHA-256 before removing each source. Same-volume local moves use the file system's rename path. Completed operations are retained when a job is cancelled. The conflict policy defaults to keeping both items. Copycat skips nested junctions and other reparse points without following them. Expand the skipped items in transfer history to see each path and reason. Linked destination paths, directly selected links and cross-volume moves with alternate data streams remain blocked. FAT32 destinations cannot hold individual files of 4 GiB or larger.

## Installation and updates

Install **Copycat.msi** with Microsoft Edge WebView2 Runtime available. The .NET 10 runtime is included. Automatic updates check the signed feed at startup and every four hours, wait for transfers to finish and install the verified MSI. Turn off automatic updates or check manually in Settings. The MSI does not have a Windows publisher certificate.

SHA-256 for 1.0.3 is `96A4887BAD1ACABF4BC65C0AF30EC1C30516515D023495E47259743D03F0B126`.

# Copycat

Copycat 1.2.0 is a tabbed file manager for Windows 10 and 11 x64. Select files and folders, choose Copy or Move, then pick a destination. Windows shows file associations and Copycat generates local image previews. Light, dark and system appearance are available.

- [Download Copycat.msi](https://github.com/kimhapool/Kixha-s-RQH/releases/download/copycat-v1.2.0/Copycat.msi) · current user installation
- [한국어 사용법](./source/사용법.md) · 설치, 폴더 탐색, 단축키, 전송과 업데이트
- [Source](./source/) · [Build and testing](./source/BUILD.md)

## Windows app

Open Copycat from Start. The logo and name appear while the first folder loads. Press a key or click to skip. On close the window fades out after any required transfer confirmation. Both transitions respect Windows animation preferences. Use Ctrl+C to copy or Ctrl+X to cut, then Ctrl+V to paste in the current folder. The Windows file clipboard works with Explorer. Drag to a folder, tab or favorite to move, or hold Ctrl to copy. The Copy and Move buttons still open the destination picker. Select multiple folders and press Ctrl+Enter to open tabs or Ctrl+Shift+Enter to open separate windows (up to 24). Ctrl+T and Ctrl+N duplicate the current location in a tab or window. Switch with Ctrl+Tab, close with Ctrl+W and reopen a tab with Ctrl+Shift+T. Windows share one transfer queue. Transfer history shows the queue, speed, progress, estimated remaining time and error details. Pause and resume are available while the application is running.

The automatic mode adjusts concurrency using CPU availability, memory, drive type, workload and observed throughput. Cross-volume moves verify SHA-256 before removing each source. Same-volume local moves use the file system's rename path. Completed operations are retained when a job is cancelled. The conflict policy defaults to keeping both items. Copycat skips nested junctions and other reparse points without following them. Expand the skipped items in transfer history to see each path and reason. Linked destination paths, directly selected links and cross-volume moves with alternate data streams remain blocked. FAT32 destinations cannot hold individual files of 4 GiB or larger.

## Undo

Press Ctrl+Z in the file view, use the background context menu or open transfer history. All windows share up to 20 recent operations in memory. Large transfers can evict older entries. Closing the app or clearing history resets the list. In text fields Ctrl+Z edits text.

Copycat reverses committed copies, moves and Recycle Bin deletions. It checks file identity, compares copies with their originals and refuses to overwrite new work. Replacements require preserving the old item in the Recycle Bin. Emptying the bin can prevent restoration. Resolve conflicts and retry, or skip the remaining undo entry. Shift+Delete is permanent.

## File removal

Select files or folders and press Delete, click the trash icon or choose Delete from the context menu. Review the selection and confirm to send items to the Windows Recycle Bin. Unsupported locations do not fall back to permanent deletion. Shift+Delete opens a separate permanent-deletion prompt. Both default to Cancel. Permanent removal includes folder contents, and cannot be undone. If a folder cannot be fully removed, some of its contents may already be gone. Linked items selected directly, protected directories and active transfer paths are blocked.

## Installation and updates

Install **Copycat.msi** with Microsoft Edge WebView2 Runtime available. The .NET 10 runtime is included. Automatic updates check the signed feed at startup and every four hours, wait for transfers to finish and install the verified MSI. Turn off automatic updates or check manually in Settings. The MSI does not have a Windows publisher certificate.

SHA-256 for 1.2.0 is `2993458AA6F8C33F99D06831DB83532440B4F974D0A641ED9EC2698B2030B248`.

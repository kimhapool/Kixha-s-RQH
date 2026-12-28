# Sunken NAS

Sunken NAS 1.7.0 is a two-way file transfer app for Windows 10 and 11 x64. It runs exclusively over Radmin VPN. Join the same Radmin network on both PCs. No router port forwarding or paid Sidewire service is required.

- [Download Sunken NAS for Windows](https://raw.githubusercontent.com/kimhapool/Kixha-s-RQH/17e466792500ebc1ccb3af68a8ec58bbf348c603/sidewire/Sidewire.msi) · MSI installer for the current user
- [Portable EXE](https://raw.githubusercontent.com/kimhapool/Kixha-s-RQH/17e466792500ebc1ccb3af68a8ec58bbf348c603/sidewire/Sidewire.exe) · run from a writable folder
- [Windows ZIP](./Sidewire-Windows.zip) · installer, portable EXE, Korean guide and licenses
- [Source](./source/) · [build and test instructions](./source/BUILD.md)
- [한국어 사용법](./source/사용법.txt) · 설치, 전송, 이어받기와 문제 해결

## Windows app

Sunken NAS opens directly to the online member list. Rust handles the Radmin transport, both file selection and drag-and-drop, SHA-256 verification, disk writes and updates. WebView2 displays the interface. The live chart shows measured send and receive rates over 15, 60 or 120 seconds.

![Radmin with example members](./source/docs/radmin.png)

**Moving from 1.4.x** · Quit Sunken NAS from its tray menu and run the MSI once, or replace your portable EXE once. Earlier versions may detect a release without installing it. Start Sunken NAS from the Start menu. Closing or minimizing its window leaves it running in the tray. Click a notification or the tray icon to reopen it. Windows startup is enabled on the first run and can be turned off in Settings. Existing settings are retained.

Both editions check GitHub at startup and every four hours. **자동 업데이트** controls scheduled checks. **업데이트 확인** checks and installs manually. Installation waits for active connections and unfinished transfers. Settings can remain open. Sunken NAS verifies the signed version and SHA-256 digest for the selected edition, waits for the app to exit and runs Windows Installer or replaces the portable EXE in place. It restarts in the previous window or tray mode. The files have no Windows publisher certificate. For diagnostics see `%LOCALAPPDATA%\Sidewire\Updates`.

![Startup, receiving, updates and credits](./source/docs/settings.png)

## Send and receive

1. Open Radmin VPN and Sunken NAS on both devices. Select an available member and accept the connection on the other PC.
2. Compare the eight verification characters on a trusted voice call. Disconnect if they differ. Select or drop a file. The Windows file picker and drag-and-drop both pass the file directly to Rust.
3. On Windows, **바로 저장** writes directly to Downloads → Sidewire without opening a browser. **저장 위치 선택** lets you pick another destination. Files are verified before the final name appears. Duplicate names receive a number. Use an NTFS location that supports Windows zone information.
4. To resume a transfer, leave both processes running. Reconnect to the same person and choose **다시 전송 요청** followed by **이어서 받기**. Exiting or reloading loses the transfer state.

**수락 없이 받기** is off by default. Enabling it also accepts Radmin connections without confirmation, including requests from other reachable members regardless of the network filter. Use it only on trusted networks. An existing connection remains open until disconnected.

## Parallel transfer and completion

Sunken NAS is the new name for Sidewire. This release optimizes one-to-one transfers. Shared storage and concurrent NAS sessions are future work. The installer, data folders, executable path and signed update URLs retain their original internal identifiers for in-place upgrades.

Update both PCs to **1.7.0** for adaptive transfers. The sender starts with a 512 KiB window and adapts it between 128 KiB and 32 MiB based on peer acknowledgments. Parallel block sizes range from 16 to 256 KiB. Independent LZ4 blocks are used only when the encoded block saves at least 3.125%. Incompressible runs trigger periodic sampling. The transfer chart measures file bytes per second. The diagnostic log lists savings before TLS and VPN overhead. Sidewire 1.6.0 peers can still use parallel raw transfers.

The connection strip displays **TLS × 6** when all six data streams are ready. Sunken NAS negotiates them on the same Radmin adapter and port. If the peer runs 1.5.0 or no extra connection opens, the original TLS stream carries the file. A shared bandwidth limit still applies to all streams. Sustaining 20 MB/s for incompressible data requires at least 160 Mbps of usable throughput in that direction.

The app distinguishes the last byte, verification, saving and the peer's receipt. It retries missing confirmations. After disconnection, keep both apps running and reconnect to resume. A leftover `.part` alone cannot restore a session. Never rename one to bypass verification.

## Radmin availability

The Windows app reads names, groups and addresses exposed by the local Radmin client's accessibility tree. Only recent responses appear. Use **IP 확인** if a peer does not appear. The network selector filters the display only.

| Status | Meaning |
| --- | --- |
| 전송 가능 | Sunken NAS responded and is available. |
| 사용 중 | Sunken NAS is handling another connection. |
| 전송 불가 | A member responded on the VPN without an app response. |

## Verification

The native test exchanges 256 MiB and 64 MiB files over the Radmin TLS transport on loopback and verifies both saved files by SHA-256. It also exercises duplex traffic, pause, disconnect and resume. Other tests omit completion messages during a 96.10 MiB transfer and simulate temporarily locked files. The optional rate limit and delayed acknowledgments apply only to QA builds. Actual throughput depends on both connections, disks and the VPN path. A separate installer fixture tests signed MSI and portable updates, replacement and tray restart.

## Credits

Powered By Kixha's R.Q.H
기여 : kophelthyst, jini0407

# Sidewire

Sidewire 1.3.0 transfers files between two people over WebRTC or Radmin VPN without router port forwarding. Both people can send and receive at the same time.

- [Download Sidewire for Windows](https://raw.githubusercontent.com/kimhapool/Kixha-s-RQH/be575492b6c2ed2cc4acb90c68cec3c1fb670c09/sidewire/Sidewire.msi) · MSI installer for the current user.
- [Sidewire-Windows.zip](./Sidewire-Windows.zip) contains the MSI, standalone HTML, Korean guide and WebView2 notices.
- [source/](./source/) contains the matching C# and JavaScript sources, [build instructions](./source/BUILD.md) and tests.
- [한국어 사용법](./source/사용법.txt) covers setup, transfer limits and troubleshooting.

## Background receiving on Windows

Quit older portable copies using **종료** in the tray before installing the MSI. Open Sidewire from the Start menu. Closing or minimizing the window leaves it running in the tray. Click a notification to view a request.

The installed app checks GitHub at startup and every four hours. Choose **업데이트 확인** in the tray for a manual check. Updates wait until connections and transfers finish, downloads are saved and dialogs are closed. Windows Installer shows progress and restarts the app after a successful upgrade. The updater verifies a signed version and SHA-256 digest using the embedded public key. The MSI itself does not carry a Windows publisher certificate.

On first launch the EXE adds a shortcut to the current user's Startup folder. At sign-in it starts in the tray and remembers your last connection mode. Turn off **Windows 시작 시 자동 실행** in Settings before removing the app.

**수락 없이 받기** is off by default. In 1.2.1 it automatically accepts incoming Radmin connections and saves incoming files in **Downloads → Sidewire**, even while the app is in the tray. A Windows notification identifies the automatically connected peer. Sidewire verifies each file before saving and adds a number to duplicate names.

**Upgrading from 1.2.0 keeps your existing setting.** If you previously enabled automatic file receiving, it now accepts Radmin connections too. Any reachable peer on your Radmin networks can send files regardless of the list filter. Use this only on trusted networks. Turning it off restores manual approval for new requests. To end an existing connection, select **연결 끊기**.

![Windows settings for startup and automatic receiving](./source/docs/settings.png)

## Send a file

1. Install the MSI on both Windows 10 or 11 PCs with .NET Framework 4.8 and WebView2. For WebRTC only, you can also open `Sidewire.html` from the ZIP in Chrome or Edge.
2. Choose a connection method.
   - **일반 P2P** — Select **초대 만들기** and send the invitation privately. The other person selects **초대받기**, pastes it and selects **응답 만들기**. Paste their reply and select **연결하기**. Codes can contain IP addresses. WebRTC uses Cloudflare STUN and has no TURN fallback.
   - **Radmin VPN** — Join the same Radmin VPN network, open the member list and select the **Radmin VPN** tab in both Windows apps. Select **연결** beside an available peer. The other person selects **연결 수락** unless automatic receiving is on. Discovery uses UDP 43867 and the TLS connection uses TCP 43867.
3. Compare the eight characters shown under **확인 번호** over a trusted voice call. Disconnect if they differ. Pick a file or drop it into the transfer window. The recipient approves each file unless automatic receiving is enabled.
4. Use **저장 위치 선택** for large files. **다운로드로 받기** keeps files up to 128 MiB in memory until you click **다운로드**. Wait for the SHA-256 check to finish.

![Radmin VPN tab with sample members and availability](./source/docs/radmin.png)

## Radmin availability

While this tab is open, Sidewire reads names, groups and addresses from the local Radmin window through Windows accessibility APIs. It advertises availability on the VPN. The network selector filters the display only. If names are unavailable, use **IP 확인** with the other person's Radmin IPv4 address.

| Status | Meaning |
| --- | --- |
| 전송 가능 | Sidewire responded and can accept a connection. |
| 사용 중 | Sidewire is handling another connection. |
| 전송 불가 | The VPN address answered a ping but Sidewire did not respond. |

Only recent responses appear. A firewall that blocks both checks can hide an online member. A disconnected member may remain visible for up to about 20 seconds.

## Checks and limits

Keep both windows open to resume a transfer. Reconnect to the same person, then select **다시 전송 요청** on the sender and **이어서 받기** on the receiver. Closing or reloading either window loses the session.

Local checks covered two-way transfers, request rejection, file verification and resuming a 144 MiB WebRTC transfer and a 12 MiB TLS transfer. The VPN test used two loopback addresses on one Windows PC. Transfers between separate PCs over Radmin VPN remain unverified.

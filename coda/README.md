# CODA

CODA 0.6.1 is a native Windows x64 YouTube Music desktop client written in Rust. The Night and Day player places album previews to either side of the current song, with a waveform, queue and synchronized lyrics. The artwork and recommendations come from the current session.

- [Download the Windows installer](https://media.githubusercontent.com/media/kimhapool/Kixha-s-RQH/main/coda/CODA-Setup-x64.exe) for a per-user installation.
- [Download CODA-Windows.zip](https://media.githubusercontent.com/media/kimhapool/Kixha-s-RQH/main/coda/CODA-Windows.zip) for a portable copy. Extract it to a writable folder and launch CODA.exe. Keep portable.txt with the executable.
- [source/](./source/) contains complete corresponding source, the [Korean guide and build instructions](./source/CODA.md), [license](./source/LICENSE), [service information](./source/PRIVACY.md), Windows installer script and Rust tests. Package sizes and SHA-256 digests are in [releases.json](./releases.json).

## Windows icon

The default CODA mark uses three vector masters for 20 Windows icon sizes, including a 36 px entry for 150% taskbar scaling. The installer, shortcuts, tray and app window use the same artwork. Custom icon choices are preserved.

## Device playlists

Open Library to create a playlist without signing in. Use the list button in the player to add songs, save the queue or copy a loaded playlist to this device. Likes made while signed out stay on this PC. Device playlists remain separate from the YouTube Music account. Keep the portable data folder during upgrades. Playlists store track details and order in playlists.sqlite3. Streaming still requires a connection.

## Playback

Select a song to open the listening view. Click the central cover to pause or resume. Select either side cover to play that song. Drag on the waveform to seek. The sun or moon switches the appearance. Narrow windows use tabs for the queue and player. The overflow menu opens the extended player, queue editor and additional song tools. Ctrl+K opens the command palette. Ctrl+M toggles the mini player.

## Service requirements

Both Windows packages are unsigned. Account features require sign-in and some playback options depend on subscription, region, available devices or online services. Last.fm requires application credentials as described in the guide. Discord presence starts disabled. The embedded browser, media engine, lyrics providers, device integrations and external services may change independently of a client release.

CODA is an independent modification of [grapedjuice/ytm-rs at 6e67f0a](https://github.com/grapedjuice/ytm-rs/tree/6e67f0aea9128295ff818fbf3ec492e43b587427), distributed under GNU GPL version 3 only. Original credits and component notices remain in the source. YouTube Music belongs to Google. This project is unaffiliated with Google and the upstream developers.

Powered By Kixha's R.Q.H

# PvZ Studio

Windows editor for Plants vs. Zombies FREE 3.19.0 ARM64. The editor changes plant and zombie fields and exports a signed, single APK. Plant health, damage scaling and bulk changes are available in the current build.

- `PvZStudio-Windows.zip`: extract and run `PvZStudio.exe`.
- `source/`: matching Python source and documentation.
- `originals/`: source APKS from Downloads, needed as editor input.

The output APK uses a local signing key and cannot replace the official Play Store install directly. Back up game data before changing installations. Native stat patches and the GUI were checked structurally; in-game stat behavior has not yet been verified on a connected phone.

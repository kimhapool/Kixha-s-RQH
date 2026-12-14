# Battle Cats Studio

Windows editor for the Korean version of The Battle Cats 16.0.0. It can edit existing units, copy a unit into another slot, and build a modified APK. See `source/README.md` for the precise supported features and known limits.

- `BattleCatsUnitStudio-Windows.zip`: extract and run `BattleCatsUnitStudio.exe`.
- `source/`: matching source, dependencies, and license information.
- `originals/`: source APKS from Downloads.

The output uses a local signing key. Back up game data before replacing an installation.

This public build removes AWS credentials that were embedded in the vendored TBCML source. Local APKS editing remains available. TBCML's separate server download feature requires `TBCML_AWS_ACCESS_KEY_ID` and `TBCML_AWS_SECRET_ACCESS_KEY` environment variables supplied by its authorized operator.

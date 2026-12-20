# Sunken Calamity

Windows x64 patcher for **Calamity Mod 2.2.2** on Terraria 1.4.4.9 with tModLoader. It builds a standalone Sunken Sea mod from two local files. The generated mod includes the biome's terrain, geodes, corals, vegetation, water, nine aquatic species, and the track *sanctuary*. It leaves out other Calamity biomes, bosses, the Giant Clam miniboss, laboratories, equipment progression, and difficulty systems.

- [SunkenCalamity-Windows.zip](./SunkenCalamity-Windows.zip) contains the offline patcher and usage notes.
- [source/](./source/) contains the C# patcher, its build command, and the version-specific patch data.
- The two input mods and the generated mod stay on your PC. No game installation is needed to apply the patch.

## Build the mod

1. Extract the Windows ZIP to a writable folder. The patcher uses .NET Framework 4.8 on Windows x64.
2. Place your own `CalamityMod.tmod` **2.2.2** and `CalamityModMusic.tmod` **2.1** beside `SunkenCalamity-Patch.exe`. Run the EXE. Alternatively, drag a ZIP containing both files onto it.
3. Copy the resulting `SunkenCalamity.tmod` into the Mods folder opened from tModLoader's Manage Mods screen.
4. Disable full Calamity, its add-ons and separate music mods. Enable Sunken Calamity, reload mods, and create a **new world**. Explore below the Underground Desert.

Keep existing Calamity characters and worlds with their original mod set. The patch uses a distinct internal mod ID and does not convert old saves. World generation protects existing structures and adjusts the water level. Mining, drops, and prism lighting are simplified. The layout may differ from full Calamity for the same seed.

## Supported files

The patcher checks SHA-256 before writing. Other builds, including 2.2.3, are unsupported. It leaves inputs untouched and refuses to overwrite a different output file.

| File | Version | SHA-256 |
| --- | --- | --- |
| CalamityMod.tmod | 2.2.2 | `1ec82bf05229f20dbc26b598c40c2b429d329533a8cba5e0c6b554e458ecd79f` |
| CalamityModMusic.tmod | 2.1 | `ca202bc18ae690d5ea7267b42c9ec8162241a19aafc9efdf40eff0a59eada9e5` |
| SunkenCalamity.tmod | 2.2.2 | `d1330d8d9d0131150b8ed09a2b2ba8f0f91d0136c153828592d210115280b8e0` |

## Checks and limits

Dedicated server checks covered small, medium and large worlds using tModLoader 2026.06.3.4, 2026.06.3.6 and 2026.10.3.1 respectively. The checks compared terrain and liquid counts before and after a save and reload. Client rendering, sound playback, multiplayer sessions with connected players, special seeds, and other world-generation mods remain unverified.

Unofficial patch. Original Calamity material belongs to its respective owners. Music by DM DOKURO. Use your own supported files for personal play.

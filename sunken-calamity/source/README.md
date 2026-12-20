# Windows patcher source

Run `build.cmd` on 64-bit Windows with .NET Framework 4.8 installed. The script uses the Framework C# compiler to embed `SunkenCalamity.scpatch` in `SunkenCalamity-Patch.exe`. No package manager or network connection is required.

```text
SunkenCalamity-Patch.exe "path-to-input-folder-or-zip" "path-to-output-folder"
```

The output folder defaults to the directory containing the executable. Exit code 0 indicates a verified file. A different existing file is preserved. ZIP input is read directly, without extracting arbitrary entries.

The SC22 patch data contains three SHA-256 digests (main input, music input and output), a count, and ordered records. A record consists of a source byte and a little-endian length. Source 0 carries literal patch bytes, including the modified assembly and mod metadata. Sources 1 and 2 carry a little-endian offset in the corresponding verified input. The patch uses local input ranges for 58 game textures and one music track. All integer fields are four bytes.

This directory builds the patch utility. The mod's full source and original asset files are not part of the public package.

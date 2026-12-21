# Cadence 1.0.0

Build on Windows x64 with the .NET 10 SDK, the .NET Framework 4.8 targeting pack, your Steam copy of A Dance of Fire and Ice and an extracted [BepInEx 5.4.23.6 Windows x64 release](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6). Set the two directories below to your local copies. The Link build uses local reference assemblies. The desktop build embeds only the new plugin.

~~~powershell
$game = "D:\SteamLibrary\steamapps\common\A Dance of Fire and Ice"
$loader = "C:\Build\BepInEx-5"
dotnet build Link -c Release "-p:GameDir=$game" "-p:LoaderDir=$loader"
dotnet publish Cadence -c Release -o dist
dotnet run --project Test -c Release -- "D:\SteamLibrary\steamapps\workshop\content\977950"
~~~

Ship Cadence.exe with 사용법.txt, Pulse and third-party notices. Do not redistribute game assemblies. Test accepts one or more chart directories and checks both profiles for monotonic timing and overlapping key presses. It never sends keystrokes.

The clock plugin reports floor timing, geometry, state and playback rate using a local, process-specific memory mapping. The player checks the focused Unity window and consumes that clock. Preview uses the chart only. Manual mode starts at the first physical Space press in the game window. No charts or recordings are uploaded.

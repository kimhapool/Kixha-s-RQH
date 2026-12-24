# Cadence 1.2.9

Build on Windows x64 with the .NET 10 SDK, the .NET Framework 4.8 targeting pack, your Steam copy of A Dance of Fire and Ice with Unity Mod Manager installed. Set the game directory below to your local copy. The Link build uses local reference assemblies. The desktop build embeds only the new plugin.

~~~powershell
$game = "D:\SteamLibrary\steamapps\common\A Dance of Fire and Ice"
dotnet build Link -c Release "-p:GameDir=$game"
dotnet publish Cadence -c Release -o dist
dotnet run --project Test -c Release -- "D:\SteamLibrary\steamapps\workshop\content\977950"
~~~

Place Link/Info.json and the built CadenceLink.dll in a CadenceLink folder inside CadenceLink-UMM.zip. Ship Cadence.exe with 사용법.txt, Pulse, Inside Eight and third-party notices. Do not redistribute game assemblies. Test accepts one or more chart directories and checks both profiles in all three modes for monotonic timing and overlapping key presses. It never sends keystrokes.

The clock plugin reports floor timing, geometry, state and playback rate using a local, process-specific memory mapping. The player checks the focused Unity window and consumes that clock. Preview uses the chart only. Manual mode starts at the first physical Space press in the game window. No charts or recordings are uploaded.

Hello2021.cs stores a position per playable note for a single chart. This is an estimate based on video counter changes, with no audio, chart geometry or recorded input times. Hands.Plan applies it only to the matching path, length and note count in Jipper paired mode with all 16 keys enabled. It uses the chart clock with a bounded timing adjustment. Other cases use the general planner.

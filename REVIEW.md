# What the mods do on your PC

These BepInEx plugins run inside Aviassembly. You can read the linked code and check the downloaded files before launching the game. BepInEx can save settings in `BepInEx/config` and write messages to `BepInEx/LogOutput.log`.

## What each mod accesses

| Mod | Behavior to look for | Where to check |
| --- | --- | --- |
| Mouse Aim | Reads mouse and keyboard input during flight and changes camera and steering controls. Saves control preferences through BepInEx. | [Input and settings](MouseAim/Source/MouseAimPlugin.cs) · [Steering](MouseAim/Source/Instructor.cs) |
| Flap Mod | Reads and appends wing purchase records to aircraft and campaign saves. A developer export function can write wing geometry to a specified JSON file. | [Save handling](Flaps/src/WingUpgradePersistence.cs) · [Export](Flaps/src/WingCatalogExporter.cs) |
| Editor Tools | Changes the editor camera, selection and part placement. Copied parts are held in the mod's own clipboard. | [Controls](EditorTools/src/Plugin.cs) · [Part clipboard](EditorTools/src/PartClipboard.cs) |
| Atmosphere | Reads aircraft and terrain data for weather, gauges and approach guidance. The **Copy report** button writes a flight diagnostics report to the Windows clipboard. | [Flight physics](Atmosphere/Code/FlightPhysics.cs) · [Approach guidance](Atmosphere/Code/ArrivalGuidance.cs) · [Copy report](Atmosphere/Code/FlightDiagnostics.cs) |
| Atmosphere Weather Edition | Reads flight conditions, affects wind and wet runway handling, and changes weather and airport lighting. Saves preferences through BepInEx. | [Settings](AtmosphereWeather/Code/Plugin.cs) · [Flight physics](AtmosphereWeather/Code/FlightPhysics.cs) · [Airport lights](AtmosphereWeather/Code/AirportLighting.cs) |
| BackCountry Operations | Stores campaign progress in `.plane.backcountry` files alongside saves. Scenery capture and runway tools can write JSON under `BepInEx/BackCountryOperations`. The mod also uses Flap Mod's save handling. | [Progress](BackCountryOperations/Code/CampaignProgress.cs) · [Scenery capture](BackCountryOperations/Code/SceneryProbe.cs) · [Runway tools](BackCountryOperations/Code/RunwayPreview.cs) · [Flap loading](BackCountryOperations/Code/IntegratedFlapMod.cs) |
| Performance 240 | Changes the frame cap, VSync, shadows and cloud detail. F6 starts a 30-second benchmark that reports to the BepInEx log. | [Graphics settings](Performance240/Code/Plugin.cs) · [Benchmark](Performance240/Code/FlightBenchmark.cs) |
| Yaw Fix | Checks the game's rudder input after the flight controller updates. When the input reaches zero, the plugin clears the two smoothing values. | [Complete plugin](YawFix/YawFixPlugin.cs) |

**BackCountry and Flap Mod.** BackCountry uses an installed Flap Mod if available. Otherwise it loads a DLL embedded in BackCountry itself. The embedded copy in BackCountry 0.30.0 has the same SHA-256 hash as [Flap Mod 1.0.0](Flaps/AviassemblyFlaps.dll).

**Optional installers.** The [Performance 240 installer](Performance240/Install-Performance240.ps1) downloads its ZIP from this GitHub repository if the package is missing locally. It checks the ZIP and DLL before installing. The [Editor Tools installer](EditorTools/Install.ps1) copies a local DLL and verifies the copy. Both support manual installation by copying the DLL with the game closed.

## Check a download

1. Open the folder containing the download in File Explorer. Type `powershell` in the address bar and press Enter.
2. Run the command below, replacing `YawFix.dll` with the filename you downloaded. For a ZIP, check the ZIP before extracting it.
3. Compare all 64 characters in the result with the entry for that file in [SHA256SUMS.txt](SHA256SUMS.txt). Letter case does not matter. If they differ, check the version and download again before installing.

```powershell
(Get-FileHash -LiteralPath '.\YawFix.dll' -Algorithm SHA256).Hash
```

A match confirms you have the same bytes as the listed file. It cannot establish whether the code is safe. For an independent look, open the DLL in ILSpy without running the game, find the class marked `BepInPlugin`, and start with its `Awake` method.

## What was checked

The review covered the eight current plugin DLLs in [this repository snapshot](https://github.com/HotBowl1080/Aviassembly-Mods/tree/c1a7f0556511c55d984ef8708b3fac3090dd39e7). A static inspection of their assembly references and methods found no direct calls to .NET or Unity networking APIs, external process launches or native imports. This check covers the listed plugins. It cannot rule out indirect behavior through dependencies or certify runtime safety.

- The DLLs inside the current Mouse Aim, Flap Mod and Performance 240 ZIPs matched their standalone DLLs by SHA-256.
- Mouse Aim, Flap Mod, Editor Tools and Yaw Fix include project source. This review did not establish reproducible builds for those projects.
- For both Atmosphere editions, BackCountry Operations and Performance 240, the `Code` folders contain C# recovered from the published DLLs using ILSpy 11.3.0.10298. The same method was used for the older BackCountry and Flap Mod downloads linked on the front page. Decompilation can change local names and control flow. These folders are for inspection and omit artwork, binary resources and generated project files.
- [Wing Inspector](WingInspector/WingInspector.cs) is a separate source-only tool. Its F6 action writes wing metadata and available Big Wing mesh data to the game log. The [wing viewer](Flaps/aviassembly-wing-preview.html) runs in a browser.

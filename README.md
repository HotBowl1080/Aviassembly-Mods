# Aviassembly Mods

Choose a mod below to see its controls, read the code or download it. **Use one Atmosphere edition at a time.**

[What each mod reads and writes](REVIEW.md) · [How to check your download](REVIEW.md#check-a-download) · [SHA-256 checksums](SHA256SUMS.txt)

## Mods and downloads

| Mod and setup | What changes in the game | Inspect code | Download |
| --- | --- | --- | --- |
| [Mouse Aim](MouseAim/README.md) 1.2.0 | Steer planes and helicopters with the cursor. Keyboard input overrides individual axes. | [Source](MouseAim/Source/) | [DLL](https://github.com/HotBowl1080/Aviassembly-Mods/raw/refs/heads/main/MouseAim/MouseAim.dll) · [ZIP with source](https://github.com/HotBowl1080/Aviassembly-Mods/raw/refs/heads/main/MouseAim/releases/1.2.0/MouseAim-1.2.0.zip) |
| [Flap Mod](Flaps/README.md) 1.0.0 | Buy flaps on 13 wing types and spoilers on Big Wing. Upgrades are saved with your aircraft. | [Source](Flaps/src/) | [ZIP](https://github.com/HotBowl1080/Aviassembly-Mods/raw/refs/heads/main/Flaps/releases/1.0.0/Flap-Mod-1.0.0.zip) |
| [Editor Tools](EditorTools/README.md) 0.7.15 | Focus the camera, move groups of parts, hide obstructions and check propeller clearance. | [Source](EditorTools/src/) | [DLL](https://github.com/HotBowl1080/Aviassembly-Mods/raw/refs/heads/main/EditorTools/Aviassembly.EditorTools.dll) |
| [Atmosphere](Atmosphere/README.md) 0.26.1 | Fly in changing weather with instruments, GPS, runway guidance and optional landing scores. | [DLL code](Atmosphere/Code/) | [DLL](https://github.com/HotBowl1080/Aviassembly-Mods/raw/refs/heads/main/Atmosphere/Aviassembly.Atmosphere.dll) |
| [Atmosphere Weather Edition](AtmosphereWeather/README.md) 1.0.16 | Add weather, day and night, airport lighting, approach slope lights and an altitude readout. | [DLL code](AtmosphereWeather/Code/) | [DLL](https://github.com/HotBowl1080/Aviassembly-Mods/raw/refs/heads/main/AtmosphereWeather/Aviassembly.AtmosphereWeather.dll) |
| [BackCountry Operations](BackCountryOperations/README.md) 0.30.0 | Repair earthquake damage on Forest Island, deliver supplies and upgrade airfields. Includes Flap Mod. | [DLL code](BackCountryOperations/Code/) | [DLL](https://github.com/HotBowl1080/Aviassembly-Mods/raw/refs/heads/main/BackCountryOperations/BackCountryOperations.dll) |
| [Performance 240](Performance240/README.md) 1.0.1 | Adjust shadow distance and cloud detail to target 240 FPS. Actual frame rate depends on your hardware and aircraft. | [DLL code](Performance240/Code/) | [DLL](https://github.com/HotBowl1080/Aviassembly-Mods/raw/refs/heads/main/Performance240/Aviassembly.Performance240.dll) |
| [Yaw Fix](YawFix/README.md) 1.0.1 | Clear leftover rudder input when you release Q or E. The plane can still turn from momentum. | [Source](YawFix/YawFixPlugin.cs) | [DLL](https://github.com/HotBowl1080/Aviassembly-Mods/raw/refs/heads/main/YawFix/YawFix.dll) |

**Source** links open the project's C# files. **DLL code** links open readable C# recovered from the published plugin with ILSpy. [How the code was checked](REVIEW.md#what-was-checked)

## Install

1. Close Aviassembly. The mods require BepInEx 5 installed and initialized in the game folder.
2. Back up the existing copy of the plugin you are replacing.
3. Copy the downloaded DLL into `Aviassembly/BepInEx/plugins/`. Keep only one installed copy of each plugin.
4. Restart the game. Flap Mod options are purchased and removed in each wing's settings menu. See [Flap Mod](Flaps/README.md) or [Editor Tools](EditorTools/README.md) for controls and setup.

## Wing tools and older builds

- [Download the offline wing viewer](https://github.com/HotBowl1080/Aviassembly-Mods/raw/refs/heads/main/Flaps/aviassembly-wing-preview.zip) to inspect all 16 native wing parts. Extract the ZIP and open `aviassembly-wing-preview.html` in a browser. [Read the HTML](Flaps/aviassembly-wing-preview.html) · [Older viewers](Flaps/archive/)
- [Wing Inspector](WingInspector/) is a developer tool. Press F6 to log wing properties and mesh details. [Read the code](WingInspector/WingInspector.cs)
- [Flap Mod 0.23.1 ZIP](https://github.com/HotBowl1080/Aviassembly-Mods/raw/refs/heads/main/Flaps/releases/0.23.1/Flap_Mod_0.23.1.zip) · [Inspect 0.23.1](Flaps/releases/0.23.1/Code/)
- [BackCountry Operations legacy build](BackCountryOperations/Archive/0.27.0/Code/) is labeled v0.75-MaybeAndrewWillAndrew and reports version 0.27.0 in BepInEx.
- [Editor Tools changelog](EditorTools/CHANGELOG.md)

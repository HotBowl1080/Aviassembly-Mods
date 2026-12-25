# Mouse Aim 1.2.0 for Aviassembly

[Read the source](Source/) · [Plugin entry point](Source/MouseAimPlugin.cs) · [What this mod accesses](../REVIEW.md) · [Check your download](../SHA256SUMS.txt)

[Download MouseAim.dll](https://github.com/HotBowl1080/Aviassembly-Mods/raw/refs/heads/main/MouseAim/MouseAim.dll) | [Download v1.2.0 ZIP with source](https://github.com/HotBowl1080/Aviassembly-Mods/raw/refs/heads/main/MouseAim/releases/1.2.0/MouseAim-1.2.0.zip) | [SHA256](SHA256.txt)

Mouse Aim steers planes and helicopters toward your cursor using pitch, roll and yaw. You control the throttle and can override each axis with your usual keys.

**Getting started**  
Mouse Aim is enabled by default. The sights appear as you accelerate or lift off. To aim while parked, open **Settings**, select the **controller tab** and turn off **Pause at taxi speed** under **Mouse Aim**.

Fly in the normal chase camera with a keyboard and mouse. The thin ring marks where you want to go. The small cross marks where your nose points. Move the ring to raise, lower or turn the nose. Your aircraft keeps steering toward the ring when you stop moving the mouse.

## Install or update

1. Close Aviassembly. Use a game installation with BepInEx 5 for Unity Mono.
2. Copy `MouseAim.dll` into `Aviassembly\BepInEx\plugins`, replacing the previous copy. The ZIP contains the same DLL under `BepInEx\plugins`. Only the DLL goes in the plugins folder.
3. Start the game. If you use Mod Selector, check that Mouse Aim is enabled.

To uninstall, close the game and remove the plugin DLL. The mod stores its settings in `BepInEx\config\com.machworks.mouseaim.cfg` and keeps existing preferences during an update.

## Sensitivity and keybinds

In **Settings**, open the **controller tab** and find **Mouse Aim**. Drag **Sensitivity** to adjust aiming and free look. At 100% you get the original movement speed. Try 70% for finer aiming. This leaves the game's own UI cursor speed alone.

Click any of the five bindings and press a key, right or middle mouse, or a side button. Press Escape or left-click to cancel. The game's **Reset to defaults** also resets these five bindings, the sensitivity slider and the taxi pause option.

| Default | Action |
| --- | --- |
| F8 | Toggle mouse aim. This setting persists across launches. |
| Hold either Alt | Release the cursor to use the flight UI while holding the aim direction. |
| Hold C | Look around without changing the aim direction. Release to return to the chase view. |
| Hold Alt and C | Free look with a visible, unlocked pointer. Press or release the keys in either order. |
| Hold right mouse | Zoom in and reduce aiming sensitivity. |
| Middle click | Move the aim ring to the nose. |
| Mouse wheel | Adjust chase distance. |
| Normal pitch, roll and yaw keys | Take over each axis independently while held. The default pairs are W/S, A/D and Q/E. |

## Taxiing and refueling

**Pause at taxi speed** is on by default. On the ground, steering assistance eases off as you slow down. When airport services become available, the game gets the controls and pointer immediately. The sights fade out while the camera and zoom ease back to the normal view. At takeoff the ring returns at the nose. Moving the pointer while refueling won't change your aim.

Outside service areas the mod pauses below 25 game speed units on the ground. It resumes at 27 or when the game detects liftoff. The difference prevents repeated switching while taxiing near the cutoff.

Turn **Pause at taxi speed** off to keep aiming while parked or taxiing. Hold Alt to use the fuel menu. You can still switch mouse aim off separately with F8.

## Helicopters

Mouse Aim switches to helicopter handling automatically. The ring controls nose direction. Move it left or right to yaw in a hover, lower it to pitch forward and accelerate, or raise it to slow down or back up. Keep using the normal throttle controls for lift. Centering the ring on the horizon levels the nose but does not hold position or altitude.

The helicopter controller keeps the aircraft level in a hover and banks gently as forward speed increases. It limits requested pitch to 35 degrees up or down and bank to 20 degrees or your lower MaxBank setting. The mod supplements yaw when the game's rudder loses authority in a hover or reverses in backward flight. The normal keyboard controls can still take over individual axes.

The taxi pause applies when the game considers the aircraft grounded. If you fly just above a pad and the game still offers fuel, turn off **Pause at taxi speed** to keep control through touchdown.

## Flight controls

Throttle, gear, brakes, flaps and other game actions keep their existing bindings. Pausing, opening maps or modal windows, changing cameras or losing focus suspends aim and releases the mouse. Aim resumes on the current nose direction. Gamepad, joystick and cameras other than Normal use the game's controls.

For fixed-wing aircraft, small corrections use rudder and elevator. Larger turns bank and pull, then start leveling before the nose reaches the ring. The mod accounts for angular velocity, forward speed and estimated control effectiveness. It reduces bank near the runway and limits aggressive pitch at large angles of attack. You still manage speed, altitude, terrain clearance and stalls.

## Advanced settings

Edit the configuration file with the game closed.

| Setting | Default | Effect |
| --- | --- | --- |
| PauseAtTaxiSpeed | true | Pause aim while slow on the ground. |
| Sensitivity | 0.095 | Degrees per mouse count at 100% on the slider. |
| InvertY | false | Reverse vertical mouse input. |
| Response | 1.0 | Lower for softer steering or raise for faster corrections. |
| MaxBank | 68 | Maximum requested bank in degrees. Momentum and manual input can take the plane past it. |
| SightScale | 1.0 | Resize the ring and cross together. |

## Build from source

Use a .NET SDK with the .NET Standard 2.1 targeting pack. Run this in the folder containing the project file, adjusting the game path if necessary.

```powershell
dotnet build .\MouseAim.csproj -c Release "-p:AviassemblyDir=C:\Program Files (x86)\Steam\steamapps\common\Aviassembly"
```

The project references your local game and BepInEx assemblies. The output is `bin\Release\netstandard2.1\MouseAim.dll`.

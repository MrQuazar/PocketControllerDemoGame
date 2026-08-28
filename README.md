# Pocket Controller — Demo Game

A Unity demo built to show off **[Pocket Controller](https://github.com/MrQuazar/PocketControllerPlugin)** —
a system that turns an Android phone into a game controller: joystick and
buttons, plus live gyro, tilt, light, magnetometer, touch, camera, and NFC
data, streamed straight into Unity. This repo is seven small minigames, each
one built around a different sensor, so you can see the plugin actually doing
something instead of reading it as an API list.

It's public for two audiences:

- **Players** — try it out, no dev environment needed, just the two apps below.
- **Developers** — every minigame is a real, working example of reading a
  specific sensor from Pocket Controller. See [Minigames](#minigames) below
  for which script to open for which sensor.

## How it works

```
Phone (PocketController app)  →  PocketControllerHost (.exe, runs on your PC)  →  this game
```

The host pairs with your phone over WiFi (or USB) and relays its
buttons/sticks as a virtual Xbox controller, plus a live sensor stream. Both
the phone app and the host are closed-source and distributed as prebuilt
binaries; the Unity-side receiver they talk to is the
[Pocket Controller plugin](https://github.com/MrQuazar/PocketControllerPlugin),
open source and embedded in this project under `Packages/com.unison.pocketcontroller`.

**You don't strictly need a phone to play.** Every minigame also accepts
gamepad and keyboard input as a fallback, so it's fully playable at a desk
with no hardware pairing at all — useful for a quick look, or for testing
before you bother pairing a phone.

## Playing it

1. Download and run **PocketControllerHost.exe**: [Google Drive](https://drive.google.com/PASTE-YOUR-LINK-HERE)
2. Install the **Pocket Controller** Android app on your phone: [Google Drive](https://drive.google.com/PASTE-YOUR-LINK-HERE)
3. Open the app, pair with the host (same WiFi network, or a USB cable)
4. Launch the game build, or open this project in Unity and press Play from
   the **MainMenu** scene
5. Pick any of the 7 minigames from the menu

No phone yet? Skip straight to step 4/5 — keyboard and gamepad both work.

### Connecting over USB instead of WiFi

USB is handled entirely by the host — nothing to install on your PC, adb
ships bundled with it. Your phone just needs USB debugging turned on once:

1. Settings → About Phone → tap **Build Number** 7 times (enables Developer Options)
2. Settings → System → Developer Options → enable **USB debugging**
3. Plug the phone in and accept the "Allow USB debugging?" prompt on the phone

That's it — the host will pick it up automatically once it's plugged in.

## Minigames

Each one leans on a different part of the sensor API — useful as a
reference if you're building your own game against the plugin.

| Game | Scene | What it demonstrates |
|---|---|---|
| **Marble Maze** | `MarbleMaze.unity` | Phone tilt (`Gravity`) as steering input, blended with a joystick fallback — see [`MarbleTiltInputProvider.cs`](Assets/Scripts/MarbleMaze/MarbleTiltInputProvider.cs) |
| **Jumpscare Juke** | `JumpscareJuke.unity` | `Proximity` sensor — cover the phone like closing your eyes — plus a first-person controller with sensor/gamepad/keyboard look-and-move — see [`EyeShutter.cs`](Assets/Scripts/JumpscareJuke/EyeShutter.cs) |
| **Flash Dash** | `FlashDash.unity` | Multi-touch (`Touchscreen`) — hold down the number of fingers shown before time runs out — see [`FlashCardsGameManager.cs`](Assets/Scripts/FlashCards/FlashCardsGameManager.cs) |
| **Colour Teller** | `ColourTeller.unity` | Camera capture (`RequestPhoto`) — point your phone's camera at the target colour and snap it — see [`ColourTellerGameManager.cs`](Assets/Scripts/ColourTeller/ColourTellerGameManager.cs) |
| **Compass to Pass** | `CompassToPass.unity` | `Magnetometer` heading — drive by matching real-world compass directions to on-screen turn cues — see [`MiniMapNavigator.cs`](Assets/Scripts/CompassToPass/MiniMapNavigator.cs) |
| **Day/Night Light** | `DayNightLight/DayNightLight.unity` | `Light` sensor — real ambient light drives an in-game day/night cycle — see [`DayNightLight.cs`](Assets/Scripts/DayNightLight/DayNightLight.cs) |
| **Car War** | `CarWar/CarWar.unity` | NFC (`OnNfcTagDetected`) — tap two phones together to fuse vehicles, local splitscreen for up to 4 players — see [`VehicleController.cs`](Assets/Scripts/CarCombat/VehicleController.cs) |

Every game shares the same pause menu, win/lose screens, and retry/quit flow
(`Assets/Scripts/UI`), all fully navigable with a gamepad or a paired phone —
no mouse required.

## For developers

- The plugin itself lives at [MrQuazar/PocketControllerPlugin](https://github.com/MrQuazar/PocketControllerPlugin)
  — its README has the full sensor API reference (every `PocketSensorId`,
  capability flags, basic and advanced usage patterns).
- In this project it's embedded directly under `Packages/com.unison.pocketcontroller`
  rather than pulled in via git URL, so you can browse plugin and game code
  side by side.
- A recurring pattern across every minigame: try the phone sensor first, then
  fall back to gamepad, then keyboard — each checked independently rather
  than as an if/else chain, so a merely-connected gamepad never blocks
  keyboard input. Worth copying if you're integrating the plugin into your
  own project.

## Requirements

- Unity **6000.0.59f2** (Unity 6) or compatible
- Windows, for running PocketControllerHost
- Android phone, (see [How it works](#how-it-works))

## A note on the analytics in this build

This build writes a small local CSV (`PlaySessionAnalytics.cs`) summarizing
each play session — which input mode was used, whether sensors/camera/NFC
were touched, connection quality, and so on. It's part of alpha testing for
my university coursework: **the file stays on your machine, nothing is sent
anywhere**, and if you're one of my testers, that's the file I'll ask you to
send back.

## License

MIT — see [LICENSE](LICENSE).

## Contact

Questions or bugs: [aartemsingh.uk@gmail.com](mailto:aartemsingh.uk@gmail.com),
or open an issue on this repo.

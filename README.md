# DeskPet · Yuzu

Yuzu is a little anime stargazer who lives above your Windows apps. Stroke her hair with the cursor, pick her up by her beret, or let her settle in with a book while you work.

![Yuzu waves, shares tea, reads, catches stars, and celebrates](docs/yuzu.png)

**[Download Yuzu for Windows](https://github.com/JustPixelll/DeskPet/raw/refs/heads/main/downloads/Yuzu-DeskPet-Windows.zip)**. Extract the ZIP and open **Yuzu.exe**. The first time she appears near the lower-right corner of the monitor with your pointer. The portable app runs offline on Windows 10 and 11 with .NET Framework 4.8.

## At your desk

| Gesture | What happens |
| --- | --- |
| Click Yuzu | Give her a head pat or wake her from a nap. |
| Brush the cursor back and forth over her head | She recognises the gesture and reacts. |
| Drag and release | Pick her up and put her down. She remembers the new spot. |
| Double-click | Open her journal. |
| Right-click Yuzu | Choose activities, change her size, let her roam, or ask her to follow the cursor. |
| Double-click her notification-area icon | Call her back to the current monitor. Right-click the icon to hide her or quit. |

## In her journal

**Together.** Share a snack, make tea, read a chapter, or let her nap. Each activity has its own illustration. Your friendship grows as you spend time together and unlocks keepsake notes.

**Talk.** Yuzu uses a local English phrasebook. Try *“Call me Niki”*, *“Remember that Friday is manga night”*, *“What do you remember?”*, or *“Tell me a story”* followed by *“Go on”*. She can remember a name and one note between visits. *“Forget my name”* and *“Forget my note”* clear them.

**Focus.** Pick a duration from 1 to 120 minutes. Yuzu sits and reads while you work, then lets you know when time is up. Closing and reopening the app preserves the session deadline.

**Starcatch.** Move her basket with the mouse, arrow keys, or A/D in a 40-second rooftop round. Catch four stars in a row to double the points, then eight to triple them. Golden sunstars are worth more. Rain clouds break your streak. Switch away and the round pauses.

**Star atlas.** Watch a constellation light up, then retrace it by clicking stars or pressing their number keys. Press **R** to see it again. Each of the six charts earns a stamp the first time you finish it.

![Yuzu catching a star above the rooftops in Starcatch](docs/starcatch.png)

## Local saves

Yuzu keeps her journal in `%LOCALAPPDATA%\DeskPet`. It includes friendship, named memories, story progress, atlas stamps, the best Starcatch score, focus records, and desktop preferences. To move it to another PC, close Yuzu and copy that folder. All twelve character poses are embedded in the executable.

## Build and test

From a Windows PowerShell prompt in the repository folder, run:

```powershell
.\build.ps1 -Test -Package
```

The build produces `artifacts\Yuzu.exe` and `artifacts\Yuzu-DeskPet-Windows.zip`. Add `-Smoke` to launch a separate copy of the app, exercise the Windows interface, and shut it down using a temporary profile. Close an already-running instance before the smoke test. The GitHub Actions workflow runs the build, behavior tests, artwork checks, and desktop smoke test on Windows.

# DeskPet · The Night Observatory

Yuzu and Pip keep the night shift at a small woodland observatory that also takes the post. Yuzu is a fox with a citrus clasp and a nose for lost things. Pip is a moon hare who can tell which postbox is open by the sound of the wind. Choose either animal to live on your Windows desktop.

![Yuzu and Pip outside the observatory’s warmly lit post window](docs/observatory.jpg)

**[Download the portable Windows app](https://github.com/JustPixelll/DeskPet/raw/refs/heads/main/downloads/Yuzu-DeskPet-Windows.zip)**. Quit an older running copy, extract the ZIP, and open **Yuzu.exe**. DeskPet runs offline on Windows 10 and 11 with .NET Framework 4.8. Your existing journal carries over.

## First night

Double-click the animal to open the journal. **Yuzu · Fox** and **Pip · Hare** let you switch residents at any time. Each keeps their own friendship, mood, sleep, and story progress. Both know the name and note you share with them.

Someone has left **a postcard addressed to the moon** on the windowsill. Open **Night rounds**, visit the **Post window**, and investigate with one animal. Return with the other to discover what the first visitor missed. Your choices determine where a reply should go and how to signal the departure. Once both have helped, **Save moon postcard…** produces a printable 6 × 4 inch PNG at 300 dpi.

The lantern in the alder and the reeds by the pond each have a different story for each animal. Field notes keep all six discoveries. Pip’s listening clues can be played aloud or read on screen.

## On the desktop

| Gesture | Result |
| --- | --- |
| Click, or brush the cursor back and forth across the head | Give the animal a pat. |
| Drag and release | Pick them up and put them down. The new spot is remembered. |
| Double-click | Open the journal. |
| Right-click → Play firefly tag | Lead the light with your pointer, then pause for a nose tap. Three taps win. Pip hops and Yuzu dashes. A click or Esc ends the game. |
| Right-click → Visiting pet | Switch residents directly on the desktop. |
| Right-click | Adjust size, roaming, cursor following, or sleep. |
| Double-click the notification-area icon | Call the animal to your current monitor. Right-click the icon to hide them or quit. |

## Other ways to spend time together

- **Care and conversation.** Make tea, share a snack, read, and unlock friendship keepsakes. Try *“Call me Niki”*, *“Tell me a story”*, *“Go on”* or *“What happened to the moon postcard?”*. Each animal has a locally written English phrasebook. You can save one note using *“Remember …”* and erase it with *“Forget my note”*.
- **Focus.** Pick 1–120 minutes. Your companion settles down with a book. The timer survives a restart and switching residents.
- **Starcatch.** Catch falling stars with the active animal’s basket in a 40-second rooftop round. Steer with the mouse, arrow keys, or A/D. Rain breaks a streak, and switching away pauses the game.
- **Star atlas.** Watch a constellation light up, then retrace it by clicking stars or pressing their number keys. Press **R** to see it again. There are six charts to collect.

![Pip on a rooftop with the star basket](docs/starcatch.png)

<details>
<summary>A sample keepsake from the post window</summary>

![A completed moon postcard showing one return address and delivery signal](docs/moon-postcard.jpg)

</details>

## The look of the place

The alder lantern and small lights leading along the path grew out of looking at Hiroshige’s *New Year’s Eve Foxfires at the Changing Tree, Ōji*. The blue pond and thin band of reflected light take their cue from Whistler’s *Nocturne: Blue and Silver — Chelsea*. The game uses original scenery and twenty-four illustrated animal poses. [Hiroshige, The Met](https://www.metmuseum.org/art/collection/search/55553) · [Whistler, Tate](https://www.tate.org.uk/art/artworks/whistler-nocturne-blue-and-silver-chelsea-t01571)

## Saves and builds

The journal lives in `%LOCALAPPDATA%\DeskPet`. Close the app before copying that folder to another PC. Older Yuzu friendship and story data stay with the fox. Score, chart, and focus records stay in the shared journal.

To build and test from Windows PowerShell, run:

```powershell
.\build.ps1 -Test -Package
```

The executable and ZIP appear under `artifacts\`. Close any running DeskPet and add `-Smoke` for the live Windows interface test with an isolated profile. GitHub Actions also exercises the exact public executable when the ZIP is updated.

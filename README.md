# HUNT NIGHT

A first-person thriller-horror game prototype made in Unity 6. Four armed **Hunters** track one unarmed **Survivor** through a dark three-floor mansion (basement, ground floor, second floor). The Survivor must find 3 keys and escape through the main door before sunrise, using hiding spots and traps. Every 2 minutes the lights go out for 15 seconds and only the Hunters can see.

This is a **placeholder build**: all geometry is made of primitives, textures and most sounds are generated in code, and the characters are capsules.

## Run it

1. Install **Unity 6000.5.0f1** (the version in `ProjectSettings/ProjectVersion.txt`).
2. Open this folder as a project in Unity Hub.
3. Open any scene (or the empty `SampleScene`) and press **Play**. The whole game is built from code at startup, so there is nothing to wire up in the scene.

## Modes

- **Play as Survivor / Play as Hunter** against AI bots.
- **Test Area**: a separate arena with shooting dummies, cover, ramps and steps, a hide-and-door room and keys and traps for trying out the AI and mechanics (hotkeys are shown on screen).

## Controls

| Key | Action |
| --- | --- |
| WASD / mouse | Move / look |
| Shift | Run (Hunters are faster) |
| Ctrl or C | Crouch (quieter, harder to see) |
| Space | Jump; vault low obstacles, climb ledges |
| E | Interact: hold to grab keys, hide in a wardrobe, open the main door |
| Q | Place a trap (Survivor) |
| Left click / F | Shoot / flashlight (Hunter) |
| M | Show or hide the minimap |
| Esc | Pause |

## Project layout

- `Assets/Scripts/` all game code (`GameManager`, `Level`, `PlayerController`, `HunterBot`, `Bots`, `Ambience`, `AudioLibrary`, `ProcAudio`, ...).
- `Assets/Resources/Audio/` music and recorded sound effects (see `README.txt` there).
- `IDEAS.md` suggestions that are not implemented yet.

## Credits

Developed by Team Kulang: Ethyl Grace Castillo, Josh Roy Aljentera, Rhea Mae Jane Almelda, Ma. Arabella Montes. A game development project presented to the Faculty of the Information and Communications Technology Program, STI College Koronadal.

### Third-party audio

- Music: "Evening of Chaos" and "Volatile Reaction" by Kevin MacLeod ([incompetech.com](https://incompetech.com)). Licensed under [Creative Commons: By Attribution 4.0](https://creativecommons.org/licenses/by/4.0/).
- Footstep, door, creak and metal sounds: "RPG sounds" by Kenney ([kenney.nl](https://kenney.nl)), [CC0](https://creativecommons.org/publicdomain/zero/1.0/) (public domain). Source: [OpenGameArt](https://opengameart.org/content/50-rpg-sound-effects).

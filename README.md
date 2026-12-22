# Sandlot Baseball

A Unity 6 (6000.7.0f1) baseball game written in C#.

**Download for Windows:** https://wilbrown.net/sandlotbaseball/

## Run it
- **Editor:** add this folder in Unity Hub, open `Assets/Scenes/Main.unity`, press Play.
- **Built game:** run `Build/BaseballGame.exe`. Rebuild with the menu **Baseball > Build Windows Player**.
- **Code:** open `BaseballGame.sln` in Visual Studio. Unity regenerates it, so it is not meant for version control.

## Controls
| Action | Input |
| --- | --- |
| Aim the bat or the pitch | Mouse, arrows or WASD |
| Swing / throw | Space or left click |
| Power swing (harder to hit, goes farther) | E or right click |
| Bunt or pull the bat back | B |
| Skip the rest of a base run | Space or left click |
| Pick a pitch | 1 fastball, 2 curveball, 3 changeup |
| Back to menu | Esc |
| Steal a base (before the pitch leaves the hand) | R |
| Mute or unmute sound | M |

## Layout
- `Assets/Scripts/Core/Rules.cs`: teams, ratings and rules (plain C#, no Unity code)
- `Assets/Scripts/Game/`: game flow, ballpark and on-screen display
- `Assets/Resources/Portraits/`: player portraits, matched to players by file name

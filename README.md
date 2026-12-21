# Echo Maze

A first-person psychological horror game in **Unity `6000.7.1f1` (URP `17.7.0`, Forward+)**.

> **Core principle:** *sound gives the player vision, but sound also attracts danger.*

- **Primary target:** WebGL via GitHub Pages — `https://kushi2-droid.github.io/echo-maze/`
- **Secondary target:** PC (Windows 64-bit)

## Current Status — Milestone 1 (Playable Test Maze)

- Darkness, shadow-occluded URP echo pulse (**10 s visible**, **15 m range**, **40 s cooldown**), **1.5 m** faint touch glow
- First-person movement (`WASD`, mouse look, `Shift` sprint, `Left Ctrl` crouch with headroom check)
- Single noise event bus (`NoiseSystem.Emit(position, loudness)`)
- Circular cooldown ring HUD & pause overlay (`Esc` / `P`, click canvas to re-lock pointer on WebGL)
- PlayMode tests: **5/5 passing** (`EchoTimingTests`)

See [DEVELOPMENT_ROADMAP.md](DEVELOPMENT_ROADMAP.md) for Milestones 2–6, [REFERENCES.md](REFERENCES.md) for analyzed reference repos, and [ASSET_CREDITS.md](ASSET_CREDITS.md) for third-party attribution.

## Controls

| Action | Key |
|---|---|
| Move | `WASD` |
| Look | Mouse (click canvas on WebGL to re-lock) |
| Clap (Echo) | `Space` |
| Sprint | `Shift` |
| Crouch | `Left Ctrl` |
| Pause | `Esc` or `P` |

## Build Commands

Inside Unity Editor:
- **Echo Maze → Build WebGL (GitHub Pages)** → `Builds/WebGL/` (`Gzip` + Decompression Fallback)
- **Echo Maze → Build Windows (PC)** → `Builds/Windows/EchoMaze.exe`

Batch mode:
- WebGL: `Unity.exe -batchmode -projectPath . -buildTarget WebGL -executeMethod EchoMaze.Editor.BuildScript.BuildWebGL -logFile build_webgl.log`
- Windows: `Unity.exe -batchmode -projectPath . -executeMethod EchoMaze.Editor.BuildScript.BuildWindows -logFile build.log`
- Tests: `Unity.exe -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults results.xml -logFile test.log`

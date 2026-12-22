# Echo Maze

A first-person psychological horror game in **Unity `6000.7.1f1` (URP `17.7.0`, Forward+)**.

> **You need sound to see. It needs sound to find you.**

- **Play live (WebGL):** https://kushi2-droid.github.io/echo-maze/
- **Secondary target:** PC (Windows 64-bit)

## Features

- **Darkness & occluded echo:** Pitch-black industrial steel-teal corridors with ribbed horizontal paneling, bolted floor plates, and chamfered bulkhead doorways. Hardware shadow-occluded echo (**10 s visible**, **15 m range**, **10 / 30 / 40 s cooldown by difficulty**) + **1.5 m** touch glow + persisted **Screen Light** (`LIGHT -/+`, `0%–100%`) adjuster on Main Menu and Pause Menu to fight dim phone screens without breaking horror contrast or revealing the void-black creature.
- **Responsive dark WebGL build:** Full-viewport canvas (`100svh`/`100dvh` + `viewport-fit=cover` safe-area layout, `DiskSizeLTO`, `Gzip` + Decompression Fallback for GitHub Pages), safe pointer-lock handling with **mouse drag-to-look fallback**.
- **Final gaunt entity (Blender `5.3.1` FBX):** `Assets/EchoMaze/Models/EchoCreature.fbx` (`1,548` tris, 16-bone Armature, void-black silhouette) with Mode A (**Invisible Presence**: 3D footsteps, breathing, scratching, delayed echo mimicry) and Mode B (**Rare Visual Appearance**: Corridor Watcher & close echo glimpses).
- **Difficulty modes (Main Menu):** **EASY** (`10 s` cooldown) · **MEDIUM** (`30 s` cooldown) · **HARD** (`40 s` cooldown) — `10 s` echo visibility on all modes.
- **Mobile & Desktop comfortable controls:** Auto-detected **multi-touch D-Pad** (arrow sprites + press highlight, pointer lock suppressed on touch UI so first taps always register), safe-area-aware responsive scaling for portrait & landscape phones, tappable **FLASH / Echo countdown ring button**, **RUN / CROUCH** toggles, contextual **OPEN AIRLOCK** button, **II** Pause button, and simultaneous swipe-to-look (plus `TOUCH UI: ON/OFF` in Pause Menu).
- **Delayed echo mimicry (`EchoMimicSystem`):** Records previous player sounds and replays distorted spatial versions after a delay from the creature's location.
- **Adaptive AI (`AdaptiveBehaviourTracker`):** Deterministic (no ML) habit tracking strictly from `NoiseSystem.Emit` (never reads live player transform outside 1 m LOS).
- **Hybrid seeded procedural maze (`MazeGeneratorRuntime`):** Start room, Sector B Puzzle checkpoint, loops, chamfered bulkheads, runtime `NavMeshSurface.BuildNavMesh()` (**100/100 seeds verified connected**).
- **Survival & ending:** 3 lives, checkpoint respawns with capped escalation, spatial exit hum, sealed **industrial airlock** (`[E] OPEN AIRLOCK` emits a loud `46 m` metallic clang), cold-white **Victory** escape sequence, and **Game Over** / **Main Menu** / **New Seed**.

## Controls

| Action | Control |
|---|---|
| Move | `WASD` or Arrow keys |
| Look | Mouse (or hold mouse button + drag if pointer lock is blocked) |
| Clap (Echo) | `Space` |
| Sprint | `Shift` |
| Crouch | `Left Ctrl` |
| Open Airlock | `E` |
| Pause | `Esc` or `P` |

## Testing & Builds

- **PlayMode tests:** **26/26 passing** (`EchoTimingTests`, `EntityAITests`, `AdaptiveBehaviourTests`, `FullGameSystemsTests` incl. 100-seed connectivity).
- **Unity menu:** `Echo Maze → Build Final Game Scene`, `Echo Maze → Build WebGL (GitHub Pages)`, `Echo Maze → Build Windows (PC)`.

See [DEVELOPMENT_ROADMAP.md](DEVELOPMENT_ROADMAP.md), [REFERENCES.md](REFERENCES.md), and [ASSET_CREDITS.md](ASSET_CREDITS.md).

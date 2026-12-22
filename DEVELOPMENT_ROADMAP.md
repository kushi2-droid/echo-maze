# Echo Maze — Development Roadmap

Unity `6000.7.1f1` | URP `17.7.0` (Forward+) | Input System `6.7.0` | uGUI `2.7.0` | AI Navigation `2.0.17` | Test Framework `1.9.0`

**Target order:** **WebGL (GitHub Pages: `https://kushi2-droid.github.io/echo-maze/`) first**, then **PC (Windows)**.

## Completed (10-Milestone WebGL Release Pass)

- [x] **M1 — WebGL Fixes & Compatibility:** Custom responsive dark template (`Assets/WebGLTemplates/EchoMaze/`), pointer-lock safety patch + `.jslib` + drag-to-look fallback, boosted `1.5 m` touch glow, replaced obsolete `FindFirstObjectByType` with `FindAnyObjectByType` (0 warnings).
- [x] **M2 — Final Creature Model & Animations (Blender `5.3.1` FBX):** Sculpted low-poly void-black gaunt humanoid (`Tools/build_creature_blender.py` → `Tools/EchoCreature.blend` → `Assets/EchoMaze/Models/EchoCreature.fbx`, `858` verts / `1,548` tris, 16-bone Armature, `Idle`/`Watch`/`Walk`/`Hunt` actions, `1 unit = 1 m`), wired into `CreatureAnimator.cs` (Mode A Invisible Presence / Mode B Rare Visual Reveal).
- [x] **Mobile Controls Upgrade:** Multi-touch D-Pad (`DPadArrow.png` + `TouchHoldButton.cs`), tappable **FLASH** echo/countdown ring button, `RUN` / `CROUCH` toggles, contextual `OPEN AIRLOCK` button, top-right `II` Pause button, simultaneous off-UI touch drag-to-look, `100svh`/`100dvh` + `viewport-fit=cover` + `Screen.safeArea` responsive layout (`MobileControlsUI.ApplyResponsiveLayout`), `touch-action: none` in WebGL template, auto-detect touch/narrow screen + `TOUCH UI: ON/OFF` toggle in Pause Menu.
- [x] **Screen Light Adjuster:** Player-controlled `LIGHT - / +` stepper (`0%–100%`, persisted via `PlayerPrefs`, default `45%`) on both **Main Menu** and **Pause Menu** driving `_ScreenLightParams` in `EchoSurface.shader` to lift crushed near-blacks on phone screens while keeping far corridors pitch black and the void-black monster hidden.
- [x] **M3 — Corridor Watcher & Stalker Behaviour:** `CorridorWatcherController.cs` (distant valid NavMesh sightline, no point-blank spawns, vanishes when echo fades) + `EntityAI.cs` stalking last-known noise position after echo fades (never reads live player transform).
- [x] **M4 — Delayed Echo Mimicry:** `EchoMimicSystem.cs` (records real previous player claps/sprints/walks, replays distorted spatial echoes after configurable delay, ignores self-mimicry).
- [x] **M5 — Adaptive AI Integration:** `AdaptiveBehaviourTracker.cs` wired to `EntityAI` + `EchoMimicSystem` + life-loss escalation hooks (strict caps, noise-only).
- [x] **M6 — Lives, Checkpoints & Respawn:** `GameSessionConfig`, `GameSessionManager`, `CheckpointTrigger` (3 lives, Start + Sector B Puzzle checkpoints, fade-to-dark respawn, capped difficulty bump).
- [x] **M7 — Hybrid Seeded Maze, Airlock & Victory:** `MazeGeneratorRuntime.cs` (seeded `System.Random`, 100/100 seeds verified connected, loops, chamfered bulkheads, runtime `NavMeshSurface.BuildNavMesh()`), `AirlockController.cs` (`[E] OPEN AIRLOCK`, loud `46 m` metallic `NoiseSystem` event, cold-white escape fade + open-air wind).
- [x] **M8 — Complete UI:** `EchoMazeUIController.cs` (Main Menu, HUD with 3 lives pips + circular echo/cooldown ring + airlock prompt + toast, Pause menu with Quit hidden on WebGL, Game Over, Victory with Play Again / New Seed / Main Menu).
- [x] **M9 — WebGL Optimization:** `DiskSizeLTO`, `OptimizeSize`, `stripEngineCode`, `stripUnusedMeshComponents`, `Gzip` + Decompression Fallback (GitHub Pages), `PC` quality tier shadows kept ON. Reduced build from `11.52 MB` → **`10.46 MB`** (`0` errors, `0` warnings).
- [x] **M10 — Tests & Deployment:** **26/26 PlayMode tests passing**, deployed to GitHub Pages.

## Next / Future

- [ ] **Windows PC Build:** Run `BuildScript.BuildWindows` (`Builds/Windows/EchoMaze.exe`) once ready for desktop release.
- [ ] **Optional Audio Polish:** Swap procedural synthesized clips for final studio/licensed horror foley.

# Echo Maze — Development Roadmap

Unity `6000.7.1f1` | URP `17.7.0` (Forward+) | Input System `6.7.0` | uGUI `2.7.0` | AI Navigation `2.0.17` | Test Framework `1.9.0`

**Target order:** **WebGL (GitHub Pages: `https://kushi2-droid.github.io/echo-maze/`) first**, then **PC (Windows)**.

## Completed (10-Milestone WebGL Release Pass)

- [x] **M1 — WebGL Fixes & Compatibility:** Custom responsive dark template (`Assets/WebGLTemplates/EchoMaze/`), pointer-lock safety patch + `.jslib` + drag-to-look fallback, boosted `1.5 m` touch glow, replaced obsolete `FindFirstObjectByType` with `FindAnyObjectByType` (0 warnings).
- [x] **M2 — Final Creature Model & Animations:** Low-poly articulated void-black gaunt humanoid (`CreatureModelBuilder.cs`, `CreatureAnimator.cs` — `Idle`, `Walk`, `Hunt`, `Watch`, Mode A Invisible Presence / Mode B Rare Visual Reveal). *(Built procedurally in Unity C# because Blender is not installed on this machine.)*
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
- [ ] **Optional Blender Pass:** Replace procedural creature rig and modular walls with authored Blender FBX models (1 unit = 1 m) if Blender is installed.
- [ ] **Optional Audio Polish:** Swap procedural synthesized clips for final studio/licensed horror foley.

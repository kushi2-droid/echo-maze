# Echo Maze — Development Roadmap

Unity `6000.7.1f1` | URP `17.7.0` (Forward+) | Input System `6.7.0` | uGUI `2.7.0` | Test Framework `1.9.0`

**Target order:** **WebGL (GitHub Pages: `https://github.com/kushi2-droid/echo-maze`) first**, then **PC (Windows)**.

## Milestones

- [x] **Reference setup** — 5 repos cloned into `References/` (gitignored), [REFERENCES.md](REFERENCES.md) and [ASSET_CREDITS.md](ASSET_CREDITS.md) written.
- [x] **Milestone 1: Movement, hand-built test maze, darkness, echo, cooldown UI**
  - `Milestone1_TestMaze.unity`, `EchoSurface.shader` (shadow-occluded URP echo + 1.5 m touch glow), `PlayerController`, `EchoController` (10 s visible / 40 s cooldown), `NoiseSystem.Emit`, `GamePauseController` (Esc/P + WebGL click-to-relock), `EchoCooldownHUD`, `PauseMenuUI`, `BuildScript` (`BuildWebGL` + `BuildWindows`), ScriptableObject configs.
  - WebGL deployed to GitHub Pages (`https://kushi2-droid.github.io/echo-maze/`).
- [x] **Milestone 2: Entity AI**
  - `com.unity.ai.navigation@2.0.17`, `Milestone2_EntityTest.unity` (`NavMeshSurface` baked excluding Ceiling, `PathComplete`).
  - `EntityConfig`, `EntityAI` (`Dormant` / `Investigating` / `Searching` / `Hunting` / `Returning`, listens only to `NoiseSystem.Emit` and ≤ 1 m LOS contact).
  - `EntityProceduralAudio` (3D spatial breathing, footsteps, scratching), `ExitHumAudio` (directional spatial exit hum), `CaughtBannerUI` (temporary reset banner until Milestone 5).
- [ ] **Milestone 3: Adaptive behaviour** *(Implemented & PlayMode tests running — deterministic, no ML)*
  - `AdaptiveConfig`, `AdaptiveBehaviourTracker` (claps, sprint/walk bursts, revisited areas, reused routes, stillness; strictly capped hearing/search/coarse hot-zone patrol bias; life-loss hook ready for Milestone 5).
  - `Milestone3_Adaptive.unity`.
- [ ] **Milestone 4: Blender modules, procedural corridors, connectivity checks, runtime NavMesh** (`com.unity.ai.navigation`, seeded `UnityMazes` adaptation, 100-seed test).
- [ ] **Milestone 5: Lives, checkpoints, win and lose screens**.
- [ ] **Milestone 6: Art, audio, settings, performance, WebGL release + Windows build**.

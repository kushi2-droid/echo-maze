# Echo Maze — Development Roadmap

Unity `6000.7.1f1` | URP `17.7.0` (Forward+) | Input System `6.7.0` | uGUI `2.7.0` | Test Framework `1.9.0`

**Target order:** **WebGL (GitHub Pages: `https://github.com/kushi2-droid/echo-maze`) first**, then **PC (Windows)**.

## Milestones

- [x] **Reference setup** — 5 repos cloned into `References/` (gitignored), [REFERENCES.md](REFERENCES.md) and [ASSET_CREDITS.md](ASSET_CREDITS.md) written.
- [ ] **Milestone 1: Movement, hand-built test maze, darkness, echo, cooldown UI** *(Implemented, tests passing 5/5 — adding WebGL build & GitHub Pages setup)*
  - `Milestone1_TestMaze.unity`, `EchoSurface.shader` (shadow-occluded URP echo + 1.5 m touch glow), `PlayerController`, `EchoController` (10 s visible / 40 s cooldown), `NoiseSystem.Emit`, `GamePauseController` (Esc/P + WebGL click-to-relock), `EchoCooldownHUD`, `PauseMenuUI`, `BuildScript` (`BuildWebGL` + `BuildWindows`), ScriptableObject configs.
  - PlayMode tests: **5/5 passing** (`results.xml`).
- [ ] **Milestone 2: Entity AI** — sound events, investigate, search, hunt, return, spatial audio, 1 m LOS catch.
- [ ] **Milestone 3: Adaptive behaviour** — deterministic habit tracking with capped hearing/patrol weighting.
- [ ] **Milestone 4: Blender modules, procedural corridors, connectivity checks, runtime NavMesh** (`com.unity.ai.navigation`, seeded `UnityMazes` adaptation, 100-seed test).
- [ ] **Milestone 5: Lives, checkpoints, win and lose screens**.
- [ ] **Milestone 6: Art, audio, settings, performance, WebGL release + Windows build**.

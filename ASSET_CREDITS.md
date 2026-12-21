# Asset & Code Credits (`Echo Maze`)

Record every third-party script, shader, model, texture, font, or audio asset imported or adapted into `Assets/`. Keep original copyright notices and license headers in any reused source files.

## Reused / Adapted Code & Assets (inside `Assets/`)

| Asset / File in `Assets/` | Source Repository / Author | Original File | License | Modifications |
|---|---|---|---|---|
| `Assets/EchoMaze/Scripts/Config/PlayerConfig.cs` | `Welding---GameDevTv-2023-Jam` — Copyright (c) 2023 Hamza Ezzaoui Rahali | `Assets/Scripts/Controller/PlayerSettings.cs` | MIT | Design pattern adapted (new minimal Unity 6 ScriptableObject with Echo Maze speeds & noise cadences). |
| `Assets/EchoMaze/Scripts/Player/PlayerController.cs` | `Welding---GameDevTv-2023-Jam` — Copyright (c) 2023 Hamza Ezzaoui Rahali | `Assets/Scripts/Controller/FPController.cs` | MIT | Crouch headroom cast & pitch-clamp pattern adapted for Unity 6 `CharacterController`, Input System, and `NoiseSystem.Emit`. |
| `Assets/EchoMaze/Scripts/UI/EchoCooldownHUD.cs` | `Welding---GameDevTv-2023-Jam` — Copyright (c) 2023 Hamza Ezzaoui Rahali | `Assets/Scripts/UI/RadialProgressBar.cs` | MIT | `Image.Type.Filled` / `Radial360` idea adapted to reflect normalized echo/cooldown state. |
| `Assets/EchoMaze/Scripts/Entity/EntityAI.cs` | `UnitySensorySystem` — ntk4 | `Assets/SensorySystem/Scripts/Sensor.cs`, `SensoryObjects.cs` | Apache-2.0 | Awareness/cooldown decay concept adapted (modified: noise-only hearing via `NoiseSystem.Emit`, NavMesh FSM, no player Transform tracking). |
| `Assets/EchoMaze/Scripts/Maze/MazeGeneratorRuntime.cs` | `UnityMazes` — bzgeb | `Assets/Scripts/Mazes/Maze.cs`, `Grid.cs`, `Cell.cs` | Unlicense (Public Domain) | Recursive Backtracker + BFS distance/connectivity logic adapted with explicit `System.Random(seed)`, extra loops, Start/Puzzle/Exit rooms, chamfered industrial bulkheads, and runtime `NavMeshSurface.BuildNavMesh()`. |

*(No third-party audio, textures, models, or shaders were copied. `EchoSurface.shader` and the procedural clap sound are original for Echo Maze.)*

---

## Reference Repositories (cloned in `References/`, gitignored, not imported into `Assets/`)

These repositories are kept outside `Assets/` strictly for study and selective adaptation. When code from any repository is adapted into `Assets/`, add a row under **Reused / Adapted Code & Assets** above and preserve its required notices:

| Repository | URL | Commit | Copyright / Author | License | Attribution Requirements on Reuse |
|---|---|---|---|---|---|
| `Welding---GameDevTv-2023-Jam` | https://github.com/HamzaEzzRa/Welding---GameDevTv-2023-Jam | `20c2c2e` | Copyright (c) 2023 Hamza Ezzaoui Rahali | MIT | Keep copyright notice and MIT permission notice. *(Verify provenance of any non-code media like `Audio/`, `Fonts/`, `Day-Night Skyboxes/` before shipping.)* |
| `Post-Processing-Scan` | https://github.com/WwwStackOverflow/Post-Processing-Scan | `f01f2f3` | Mirza Beig / WwwStackOverflow | Unlicense (Public Domain) | No legal requirement; credit recommended in this file. |
| `UnitySensorySystem` | https://github.com/ntk4/UnitySensorySystem | `54edfb3` | ntk4 | Apache-2.0 | Include Apache-2.0 license copy, retain copyright/attribution notices, and add prominent notices in any modified files stating changes made. |
| `Unity-Maze-Generator` | https://github.com/Az-Rof/Unity-Maze-Generator | `5ad890b` | Copyright (c) 2025 Rofi Azhar | MIT | Keep copyright notice and MIT permission notice for repo code. *(Excludes bundled Asset Store packs `StylizedHandPaintedDungeon(Free)` and `RGP icons free start pack` — do not copy those.)* |
| `UnityMazes` | https://github.com/bzgeb/UnityMazes | `28f29e6` | bzgeb | Unlicense (Public Domain) | No legal requirement; credit recommended in this file. |

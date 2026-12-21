# Reference Repositories Analysis (`Echo Maze`)

> **Verified project versions:** Unity **`6000.7.1f1`** (`d6f3d73be958`), `com.unity.render-pipelines.universal` **`17.7.0`** (Forward+ / `_CLUSTER_LIGHT_LOOP`, Additional Light Shadows enabled), `com.unity.inputsystem` **`6.7.0`**, `com.unity.ugui` **`2.7.0`**, `com.unity.test-framework` **`1.9.0`** (transitive in `packages-lock.json`). Blender is not yet installed on `PATH`.

All five repositories are cloned shallowly (`--depth 1`) into `References/` (outside `Assets/`, excluded via `.gitignore`) for **read-only reference**. No code or assets have been imported into `Assets/` yet.

---

## 1. Repository Summary

| # | Repository | Commit | Original Unity / Pipeline | License & Copyright | Primary Value for Echo Maze |
|---|---|---|---|---|---|
| 1 | `Welding---GameDevTv-2023-Jam` | `20c2c2e` | `2021.3.26f1` / Built-in + PPSv2 `3.2.2` + Shader Graph `12.1.11` | **MIT** — `Copyright (c) 2023 Hamza Ezzaoui Rahali` | Echo edge-highlight + ripple lifecycle pattern, `PlayerSettings` ScriptableObject pattern, `AudioManager` mixer fading, `Sound` refractory period |
| 2 | `Post-Processing-Scan` | `f01f2f3` | `2019.4.34f1` / Built-in + PPSv2 `3.1.1` (Amplify Shader Editor) | **Unlicense** (Public Domain) | Minimal spherical SDF pulse formula (`frac`/`pow`/range mask) & world-pos-from-depth math |
| 3 | `UnitySensorySystem` | `54edfb3` | `5.5.2f1` / Built-in (no UPM manifest) | **Apache-2.0** (retain notices + mark modified files if reused) | Awareness/Alertness tiers, cooldown decay timing, multi-view-cone angle/range check |
| 4 | `Unity-Maze-Generator` | `5ad890b` | `2022.3.50f1` / Built-in | **MIT** — `Copyright (c) 2025 Rofi Azhar` *(code only — excludes Asset Store packs)* | High-level sanity check for wall/floor instantiation layout only (superseded by `UnityMazes`) |
| 5 | `UnityMazes` | `28f29e6` | `2020.2.6f1` / Built-in + PPSv2 `2.3.0` | **Unlicense** (Public Domain) | Best maze core: clean `Cell`/`Grid`/`Mask` graph, 6 algorithms, BFS distance/path/dead-end helpers, `MazeTiles` ScriptableObject bitmask mapping |

---

## 2. Critical Spec Conflicts to Watch Out For

Before adapting anything, keep Echo Maze's non-negotiable rules from `.agents/skills/echo-maze/SKILL.md` and `references/design-spec.md` in mind:

1. **No light behind walls (echo occlusion):** Both `Welding` (`EcholocationPostProcess.shader`) and `Post-Processing-Scan` (`Post-Processing Scan.shader`) compute pure spherical Euclidean distance from the origin (`length(worldPos - origin)`). **Neither performs wall occlusion** — they light up geometry *through* walls. We must add an occlusion mechanism in our URP echo system (e.g., capture a one-shot point-light/cubemap depth map from the clap origin on clap, or use a maze-cell visibility/shadow mask) and drive it via global shader values (`_EchoOrigin`, `_EchoRadius`, `_EchoTime`).
2. **Noise-only AI perception:** `UnitySensorySystem`'s `SignalObject` continuously pushes `transform.position` every frame to `SensorManager`. Echo Maze forbids the entity from reading the player's transform while undetected — all hearing must go through `NoiseSystem.Emit(position, loudness)` (only close-range catch at ≤ 1 m uses line-of-sight).
3. **Scaled game time:** Every cooldown, echo expansion, and fade (10 s echo visible, 40 s cooldown) must use `Time.deltaTime` / scaled game time so pausing freezes both.
4. **Deterministic seeding & ScriptableObjects:** Keep all gameplay numbers in `ScriptableObject` assets, and replace global `UnityEngine.Random` calls in `UnityMazes` with a seeded `System.Random`.

---

## 3. Milestone-by-Milestone Mapping

### Milestone 1 — Movement, test maze, darkness, echo, cooldown UI

| Useful File | What to Reuse / Learn | What Must Change for Unity 6 + URP & Spec |
|---|---|---|
| `Welding/Assets/Resources/Shaders/EcholocationPostProcess.shader` | Roberts-cross depth + normal edge detection (`edgeDepth`, `edgeNormal`) and ripple distance ring formula (lines 97–164). | **Full rewrite to URP HLSL (`HLSLPROGRAM`, `Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl` + `DeclareDepthTexture.hlsl` + `DeclareNormalsTexture.hlsl`)** with `"RenderPipeline"="UniversalPipeline"` tag. Remove `UnityCG.cginc`, `tex2D(_MainTex)`, manual `_ClipToView`/`_ClipToWorld` matrices (use `ComputeWorldSpacePosition` / `SampleSceneDepth` / `SampleSceneNormals`). Fix loop variable `i` shadowing `Varyings i` (line 148). **Add wall occlusion** so surfaces behind walls stay dark. Strip multi-ripple loop down to what we need (or small fixed array, e.g. clap + faint 1.5 m touch glow). |
| `Welding/Assets/Resources/Shaders/HiddenNormalsTexture.shader` & `Assets/Scripts/Effects/Echolocation/PostProcessing/ReplacementShaderToTexture.cs` | **Do not port.** Reference only for understanding how `Welding` obtained normals. | URP does not support `Camera.SetReplacementShader`. Use `ScriptableRenderPassInput.Normal` in a URP `ScriptableRendererFeature` (`ConfigureInput(ScriptableRenderPassInput.Depth \| ScriptableRenderPassInput.Normal)`) and `SampleSceneNormals(...)`. |
| `Welding/Assets/Scripts/Effects/Echolocation/PostProcessing/PostProcessEcholocation.cs` | Parameter tuning defaults (`_Scale`, `_DepthThreshold`, `_DepthNormalThreshold`, `_NormalThreshold`). | **Drop PPSv2 (`UnityEngine.Rendering.PostProcessing`) completely.** Replace with either (a) a URP **world-space shader / Shader Graph** on maze materials driven by `Shader.SetGlobal*`, or (b) a **Unity 6 Render Graph `ScriptableRendererFeature`** (`RecordRenderGraph`, `AddBlitPass` or custom static raster pass with `PassData`, graph-derived `TextureDesc`, explicit `UseTexture` / `SetRenderAttachment` — no `OnRenderImage`, no `Graphics.Blit`). Eliminate per-frame `.Select(...).ToArray()` / `Array.Resize` GC allocations. *(On Unity 2022.3 LTS URP `14.x`, `Execute(ScriptableRenderContext, ref RenderingData)` is used instead of `RecordRenderGraph`.)* |
| `Welding/Assets/Scripts/Effects/Echolocation/Ripples/RippleData.cs`, `RippleManager.cs`, `RippleSpawner.cs` | Separating ripple data (origin, radius/duration, elapsed time, intensity) from spawning. | Rewrite without `UnityEngine.Rendering.PostProcessing.ParameterOverride` wrappers. Replace singleton volume override with direct `Shader.SetGlobalVector`/`SetGlobalFloat` driven by a ScriptableObject config (10 s echo visible, 15 m range, 40 s cooldown, 1.5 m faint touch glow) using scaled `Time.deltaTime`. |
| `Post-Processing-Scan/Assets/Mirza Beig/Post-Processing Scan/Shaders/Post-Processing Scan.shader` & `Post-Processing Scan (PPSv2).shader` | Clean SDF pulse math idea (`pow(frac(dist * tiling - time), power) * mask`, lines 152–156). | **Reference math only.** Both are Amplify-generated BiRP `CGPROGRAM` shaders using `UnityCG.cginc`, `UNITY_DECLARE_DEPTH_TEXTURE`, and no wall occlusion. Note redundant `length(distance(...))` on line 152 and `[Range(0, 1)]` clamping default `10.0f` on `_MaskHardness` in `PostProcessingScan.cs` line 39–40. |
| `Post-Processing-Scan/Assets/Mirza Beig/Post-Processing Scan/Scripts/CustomPostProcessing.cs` | **Do not port.** | Uses `OnRenderImage` + `Graphics.Blit`, which **never executes in URP**. |
| `Welding/Assets/Scripts/Controller/PlayerSettings.cs` | Clean `ScriptableObject` structure for movement speeds, crouch height/speed, pitch clamp, sensitivity, ground mask. | Rename `PhysicMaterial` → `PhysicsMaterial` (Unity 6 rename). Replace speeds/defaults with Echo Maze spec (`crouch 1.5`, `walk 3.0`, `sprint 5.5` m/s). Remove stair/jump/air/auto-parent fields if not needed. |
| `Welding/Assets/Scripts/Controller/FPController.cs` | Smooth crouch height coroutine + ceiling raycast before uncrouching (lines 396–468), clamped mouse pitch, head-bob curve pattern. | Replace `Rigidbody.velocity` → `Rigidbody.linearVelocity` (Unity 6). Replace Cinemachine 2 `CinemachineVirtualCamera` with plain child `Camera` (or Cinemachine 3 `CinemachineCamera` if installed). Adapt to **Echo Maze Input System** controls (WASD, mouse look, Space clap, Left Shift sprint, Left Ctrl crouch, Esc pause) and emit `NoiseSystem.Emit(...)` instead of calling `UIFaderManager`. |
| `Welding/Assets/Scripts/UI/RadialProgressBar.cs` | Idea of `Image.Type.Filled` + `Image.FillMethod.Radial360`. | **Do not copy script as-is** — it loops a spinning loader in `Update()`. Write a minimal ring driven by normalized echo/cooldown progress (`0..1`). |

### Milestone 2 — Entity AI (sound events, states, spatial audio)

| Useful File | What to Reuse / Learn | What Must Change for Unity 6 + URP & Spec |
|---|---|---|
| `UnitySensorySystem/Assets/SensorySystem/Scripts/SensoryObjects.cs` | `Alertness`/`Awareness` enums (`None`/`Low`/`Medium`/`High`), `ViewCone` angle + range check (`EvaluateSignal`, lines 105–118), `SenseLink` memory/decay structure. | **Do not copy verbatim.** Only adapt the small view-cone math for close-range line-of-sight catch (`1 m` with raycast) and awareness decay concept. Fix `horizontalOffset` check (`!= 0` instead of `> 0`), avoid integer truncation in `fovAngle / 2`. Note `SignalObject` pushes `transform.position` every frame — violates Echo Maze's noise-only rule. |
| `UnitySensorySystem/Assets/SensorySystem/Scripts/Sensor.cs` | Pattern of delegating line-of-sight and cooldown-per-phase calculation. | **Hearing is unimplemented!** `EvaluateHearing()` (lines 116–120) is `//TODO` returning a hardcoded `Awareness.Low` link with zero range/loudness/occlusion logic. Replace entirely with `NoiseSystem.Emit(position, loudness)` listeners that store last heard position, loudness, and timestamp. |
| `UnitySensorySystem/Assets/SensorySystem/Scripts/SensorManager.cs` | Frame-throttled sensor evaluation concept (`FramesDelay`), cooldown tick loop. | Contains bugs: removes from `sensors` *inside* `foreach` (line 85, `InvalidOperationException`), catches all exceptions broadly (line 94), and couples to `Time.time` frame count instead of scaled `deltaTime`. |
| `UnitySensorySystem/Assets/SensorySystem/Scripts/SignalObject.cs` | **Do not use.** | Has an **infinite recursion StackOverflow bug** in `SignalType` getter/setter (lines 10, 15: references `SignalType` instead of `signalType`), and uses obsolete `FindObjectOfType` (line 32; Unity 6 uses `FindFirstObjectByType`). |
| `UnitySensorySystem/Assets/SensorySystem/Scripts/SensoryDefaultAlgorithms.cs` | Raycast line-of-sight idea. | Replace exact float equality `hit.transform.position.Equals(signal.Position)` (line 24) with collider/transform ancestry check and layer mask (`Physics.Linecast` / `Raycast` with `QueryTriggerInteraction.Ignore`). Avoid `RaycastAll` + LINQ allocation. |
| `UnitySensorySystem/Assets/SensorySystem/Editor/SensorySystem/SensorEditor.cs` | Optional reference if we ever want Scene view gizmo cone previews. | Legacy Unity 5.5 IMGUI editor; prefer simple `OnDrawGizmosSelected` instead. |

### Milestone 3 — Adaptive behaviour (deterministic, no ML)

None of the five reference repos implement adaptive player-habit tracking. Build cleanly from `references/design-spec.md` using a deterministic `ScriptableObject`-configured tracker (counts claps, sprint time, walk time, reused routes, revisited cells, idle time → capped multipliers on hearing radius / patrol weights).

### Milestone 4 — Blender modules, procedural corridors, connectivity, runtime NavMesh

| Useful File | What to Reuse / Learn | What Must Change for Unity 6 + URP & Spec |
|---|---|---|
| `UnityMazes/Assets/Scripts/Mazes/Cell.cs` | Clean cell graph (`Links` `HashSet<Cell>`, `Walls` `[Flags]` bitmask `0b0001..0b1111`, `GetWalls()`). | Pass cell dimensions from ScriptableObject; ready to reuse with minimal edits (keep Unlicense notice). |
| `UnityMazes/Assets/Scripts/Mazes/Grid.cs` | 2D masked cell grid (`Columns`, `Rows`, `Mask`). | Replace `UnityEngine.Random.Range` in `GetRandomCell()` (line 60) with injected `System.Random` for deterministic seeds. |
| `UnityMazes/Assets/Scripts/Mazes/Mask.cs` | ASCII & Texture2D room-carving mask support (useful for reserving handcrafted start/puzzle/exit footprints). | **Fix off-by-one bug** on line 98: `Cells[maskedCell.x, Rows - maskedCell.y]` throws `IndexOutOfRangeException` when `y == 0` — change to `Rows - 1 - maskedCell.y`. Replace `UnityEngine.Random` in `GetRandomLocation` with `System.Random`. Ensure `Texture2D` masks have `isReadable` enabled if used. |
| `UnityMazes/Assets/Scripts/Mazes/Maze.cs` | Six algorithms (`RecursiveBacktracker`, `HuntAndKill`, `AldousBroder`, `Wilson`, `Sidewinder`, `BinaryTree`), plus **BFS `CalculateDistancesFromRoot` (lines 233–257), `CalculatePath`, `CalculateLongestPath`, `CalculateDeadEnds`**. | **Add null checks for masked cells** in every algorithm (`BinaryTree`, `Sidewinder`, `AldousBroder`, `Wilson`, `HuntAndKill`, `CalculateDeadEnds`, `CalculateLongestPath`) — they currently throw `NullReferenceException` when a `Mask` omits cells, and `AldousBroder`/`Wilson` use `grid.Cells.Length` instead of active cell count. Replace global `UnityEngine.Random` with seeded `System.Random`. Note `CalculateDistancesFromRoot` is directly reusable for the **100-seed connectivity / exit-reachability test**. |
| `UnityMazes/Assets/Scripts/MazeTiles.cs` | `ScriptableObject` mapping cell wall bitmasks to modular prefabs (aligns with Echo Maze's ScriptableObject rule). | Reduce 16 explicit prefab references to unique modular Blender pieces rotated by 90° steps (open, dead-end, straight, corner, T, 4-way) + handcrafted room prefabs. |
| `UnityMazes/Assets/Scripts/MazeGenerator.cs` | Tile-spawning loop and bitmask-to-prefab switch. | Remove `CalculateAverageDeadEnds(1)` call in `Start()` (line 24). **URP fix:** `MaterialPropertyBlock.SetColor("_Color", ...)` (line 103) must change to `"_BaseColor"` for URP Lit/Simple Lit — or remove debug coloring altogether (since `MaterialPropertyBlock` breaks SRP Batcher). **Add:** ceiling tiles, non-overlapping wall/door placement, handcrafted room splicing, connectivity check, and `NavMeshSurface.BuildNavMesh()` after spawning (`com.unity.ai.navigation`). |
| `UnityMazes/Assets/Scripts/ListExtensions.cs` & `SampleUtil.cs` | Tiny list-sampling helpers. | Update to accept `System.Random` instead of `UnityEngine.Random`. |
| `Unity-Maze-Generator/Assets/Scripts/MazeGenerator.cs` | Quick reference only (recursive backtracker in Unity). | **Prefer `UnityMazes` instead.** This version lacks seed control, leaves ceilings commented out (lines 195–199), returns uninitialized `null` from `GetGrid()` (line 345), uses `GameObject.Find("EdgeWalls")` (line 291), has no connectivity check, and spawns player/enemy at raw random coordinates. **Do not import** `StylizedHandPaintedDungeon(Free)` or `RGP icons free start pack` (separate Asset Store assets, not covered by repo MIT license). |

### Milestone 5 — Lives, checkpoints, win & lose screens

| Useful File | What to Reuse / Learn | What Must Change for Unity 6 + URP & Spec |
|---|---|---|
| `Welding/Assets/Scripts/Events/GameEvents.cs`, `UI/MainMenu.cs`, `UI/PauseScreen.cs`, `UI/EndScreen.cs`, `UI/UIManager.cs` | Structural reference for separating menu/pause/end screens and cursor locking. | **Do not copy verbatim** (`Welding` uses custom game-jam singletons and `InputManager.cs` line 52 even has a copy-paste bug where `DisableEndScreenInput()` calls `.Enable()`). Build clean Echo Maze state flow around `Time.timeScale = 0` on pause, 3 configurable lives, checkpoints (start room, puzzle room), and capped difficulty bumps per life loss. |

### Milestone 6 — Art, audio, settings, performance, Windows build

| Useful File | What to Reuse / Learn | What Must Change for Unity 6 + URP & Spec |
|---|---|---|
| `Welding/Assets/Scripts/Audio/Sound.cs` & `AudioManager.cs` | `AudioMixerGroup` routing, `refractoryPeriod` spam guard, logarithmic dB conversion (`20f * Mathf.Log10(...)`). | Fix `PlayAfterDelay` bug (line 117 passes `MonoBehaviour.name` instead of `sound.name`). Remove per-frame `Update()` overwrite of `volume`/`pitch`/`loop` (lines 68–83). Add **3D spatialized `AudioSource` support** (`spatialBlend = 1f`, rolloff curves) for entity footsteps, breathing, scratching, and exit hum — `Welding` creates only 2D sources on one manager GameObject. |
| `Welding/Assets/Audio/*` | Temp placeholder SFX candidates only *if* license provenance is verified. | Verify copyright/origin of every jam `.ogg`/`.wav` file before shipping — Echo Maze spec requires original or explicitly licensed audio only. |
| `Welding/Assets/Resources/Shaders/FloorTiling.shadergraph` | Reference for world-space tiling idea. | Built on Shader Graph `12.1.11` with `BuiltInTarget`. Recreate in URP Shader Graph (`UniversalLitSubTarget`) if needed for concrete/rust floor modules. |
| `Unity-Maze-Generator/Assets/Scripts/AudioManager.cs` | Simple BGM/SFX split pattern. | Too basic (no mixer groups, no 3D spatialization, no refractory period); prefer `Welding`'s pattern above. |

---

## 4. Built-in → Unity 6 URP Conversion Checklist (When Adapting Code)

When we actually port snippets in Milestones 1–6:

- **Shaders:** `CGPROGRAM` / `UnityCG.cginc` → `HLSLPROGRAM` / `Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl` + `Tags { "RenderPipeline" = "UniversalPipeline" }`.
- **Depth & Normals:** `UNITY_DECLARE_DEPTH_TEXTURE` / `ReplacementShaderToTexture` → `DeclareDepthTexture.hlsl` (`SampleSceneDepth`) & `DeclareNormalsTexture.hlsl` (`SampleSceneNormals`), requested via `ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal)`.
- **Material properties:** `_Color` → `_BaseColor` on URP Lit/Simple Lit materials; avoid `MaterialPropertyBlock` where SRP Batcher matters.
- **Post-processing / Fullscreen effects:** Never use `OnRenderImage`, `Graphics.Blit`, or `UnityEngine.Rendering.PostProcessing` (PPSv2). Use a Unity 6 Render Graph `ScriptableRendererFeature` (`RecordRenderGraph`, static render function with `PassData`, graph-derived `TextureDesc`, explicit `UseTexture` / `SetRenderAttachment`, or `AddBlitPass`) — or drive the echo directly inside the URP surface shader via `Shader.SetGlobal*`.
- **Unity 6 C# API renames:**
  - `Rigidbody.velocity` → `Rigidbody.linearVelocity`
  - `PhysicMaterial` → `PhysicsMaterial`
  - `Object.FindObjectOfType<T>()` → `Object.FindFirstObjectByType<T>()`
  - Cinemachine 2 `CinemachineVirtualCamera` → Cinemachine 3 `CinemachineCamera` (only if Cinemachine is installed)
- **URP `17.7.0` Light Loop API note (verified in `Library/PackageCache`):** `PC_Renderer.asset` runs **Forward+** (`_CLUSTER_LIGHT_LOOP`), so custom shaders must use `#pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP`, `LIGHT_LOOP_BEGIN`/`LIGHT_LOOP_END`, and `GetAdditionalLight(uint i, float3 positionWS, half4 shadowMask, bool receiveShadows)` (4 parameters in URP `17.7.0`).
  - `com.unity.render-pipelines.universal`
  - `com.unity.ai.navigation` (for runtime `NavMeshSurface.BuildNavMesh()`)
  - `com.unity.inputsystem` (for WASD/Space/Shift/Ctrl/Esc actions)
  - `com.unity.test-framework` (for PlayMode/EditMode verification tests)

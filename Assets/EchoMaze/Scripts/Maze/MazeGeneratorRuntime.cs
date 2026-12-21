using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace EchoMaze
{
    /// <summary>
    /// Seeded hybrid procedural industrial maze generator with runtime NavMesh rebuilding.
    /// Graph &amp; Recursive Backtracker + BFS distance logic adapted from UnityMazes (Unlicense, bzgeb),
    /// modified to use deterministic System.Random, handcrafted Start / Puzzle / Exit Airlock rooms,
    /// loop carving, chamfered bulkheads, and zero overlapping walls.
    /// </summary>
    public class MazeGeneratorRuntime : MonoBehaviour
    {
        public struct MazeGraphData
        {
            public int Columns;
            public int Rows;
            public bool[,] OpenNorth;
            public bool[,] OpenEast;
            public Vector2Int StartCell;
            public Vector2Int PuzzleCell;
            public Vector2Int ExitCell;
            public Dictionary<Vector2Int, int> DistancesFromStart;
        }

        [Header("Layout")]
        [SerializeField] private int columns = 5;
        [SerializeField] private int rows = 5;
        [SerializeField] private float cellSize = 6.0f;
        [SerializeField] private float wallHeight = 3.6f;
        [SerializeField] private float wallThickness = 0.42f;

        [Header("Materials")]
        [SerializeField] private Material wallMaterial;
        [SerializeField] private Material floorMaterial;
        [SerializeField] private Material ceilingMaterial;
        [SerializeField] private Material trimMaterial;
        [SerializeField] private Material airlockGlowMaterial;

        [Header("Scene Wiring")]
        [SerializeField] private NavMeshSurface navMeshSurface;
        [SerializeField] private GameSessionConfig sessionConfig;
        [SerializeField] private GameSessionManager sessionManager;
        [SerializeField] private Transform playerTransform;
        [SerializeField] private EntityAI entityAI;
        [SerializeField] private CorridorWatcherController watcherController;

        public bool HasBuilt { get; private set; }
        public int CurrentSeed { get; private set; }
        public Vector3 StartSpawnPosition { get; private set; }
        public float StartSpawnYaw { get; private set; }
        public Vector3 PuzzleRoomPosition { get; private set; }
        public Vector3 ExitAirlockPosition { get; private set; }
        public AirlockController ActiveAirlock { get; private set; }
        public List<Transform> PatrolWaypoints { get; } = new List<Transform>();
        public List<Vector3> WatcherSpots { get; } = new List<Vector3>();

        private GameObject _generatedRoot;

        public void Configure(
            Material wallMat,
            Material floorMat,
            Material ceilingMat,
            Material trimMat,
            Material exitGlowMat,
            NavMeshSurface surface,
            GameSessionConfig cfg,
            GameSessionManager session,
            Transform player,
            EntityAI entity,
            CorridorWatcherController watcher)
        {
            wallMaterial = wallMat;
            floorMaterial = floorMat;
            ceilingMaterial = ceilingMat;
            trimMaterial = trimMat;
            airlockGlowMaterial = exitGlowMat;
            navMeshSurface = surface;
            sessionConfig = cfg;
            sessionManager = session;
            playerTransform = player;
            entityAI = entity;
            watcherController = watcher;
        }

        /// <summary>
        /// Pure data-only maze generation + BFS connectivity check (zero GameObjects).
        /// Fast enough to validate 100+ seeds inside PlayMode tests.
        /// </summary>
        public static MazeGraphData BuildGraph(int cols, int rws, int seed)
        {
            cols = Mathf.Max(3, cols);
            rws = Mathf.Max(3, rws);

            var rng = new System.Random(seed);
            var visited = new bool[cols, rws];
            var openNorth = new bool[cols, rws];
            var openEast = new bool[cols, rws];

            Vector2Int start = new Vector2Int(0, 0);
            var stack = new Stack<Vector2Int>();
            visited[start.x, start.y] = true;
            stack.Push(start);

            while (stack.Count > 0)
            {
                Vector2Int cur = stack.Peek();
                var neighbors = new List<Vector2Int>(4);
                if (cur.y + 1 < rws && !visited[cur.x, cur.y + 1]) neighbors.Add(new Vector2Int(cur.x, cur.y + 1));
                if (cur.x + 1 < cols && !visited[cur.x + 1, cur.y]) neighbors.Add(new Vector2Int(cur.x + 1, cur.y));
                if (cur.y - 1 >= 0 && !visited[cur.x, cur.y - 1]) neighbors.Add(new Vector2Int(cur.x, cur.y - 1));
                if (cur.x - 1 >= 0 && !visited[cur.x - 1, cur.y]) neighbors.Add(new Vector2Int(cur.x - 1, cur.y));

                if (neighbors.Count == 0)
                {
                    stack.Pop();
                    continue;
                }

                Vector2Int next = neighbors[rng.Next(neighbors.Count)];
                Carve(openNorth, openEast, cur, next);
                visited[next.x, next.y] = true;
                stack.Push(next);
            }

            // Carve a couple of extra loops so the player can break line-of-sight and evade the stalker
            int extraLoops = Mathf.Clamp((cols * rws) / 10, 1, 4);
            for (int l = 0; l < extraLoops; l++)
            {
                int cx = rng.Next(0, cols - 1);
                int cy = rng.Next(0, rws - 1);
                if (rng.NextDouble() < 0.5)
                {
                    openEast[cx, cy] = true;
                }
                else
                {
                    openNorth[cx, cy] = true;
                }
            }

            Dictionary<Vector2Int, int> dists = ComputeDistances(cols, rws, openNorth, openEast, start);

            Vector2Int exit = start;
            int maxDist = -1;
            foreach (var kvp in dists)
            {
                if (kvp.Value > maxDist)
                {
                    maxDist = kvp.Value;
                    exit = kvp.Key;
                }
            }

            // Choose puzzle room roughly halfway along the BFS distance from start
            int targetHalf = Mathf.Max(2, maxDist / 2);
            Vector2Int puzzle = start;
            int bestDiff = int.MaxValue;
            foreach (var kvp in dists)
            {
                if (kvp.Key == start || kvp.Key == exit) continue;
                int diff = Mathf.Abs(kvp.Value - targetHalf);
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    puzzle = kvp.Key;
                }
            }

            return new MazeGraphData
            {
                Columns = cols,
                Rows = rws,
                OpenNorth = openNorth,
                OpenEast = openEast,
                StartCell = start,
                PuzzleCell = puzzle,
                ExitCell = exit,
                DistancesFromStart = dists
            };
        }

        public static bool ValidateConnectivity(MazeGraphData g)
        {
            int totalCells = g.Columns * g.Rows;
            if (g.DistancesFromStart == null || g.DistancesFromStart.Count != totalCells)
            {
                return false;
            }
            return g.DistancesFromStart.ContainsKey(g.StartCell) &&
                   g.DistancesFromStart.ContainsKey(g.PuzzleCell) &&
                   g.DistancesFromStart.ContainsKey(g.ExitCell) &&
                   g.ExitCell != g.StartCell &&
                   g.PuzzleCell != g.StartCell;
        }

        public void GenerateMaze(int seed)
        {
            CurrentSeed = seed;

            if (_generatedRoot != null)
            {
                if (Application.isPlaying) Destroy(_generatedRoot);
                else DestroyImmediate(_generatedRoot);
            }
            PatrolWaypoints.Clear();
            WatcherSpots.Clear();

            _generatedRoot = new GameObject("GeneratedMaze");
            _generatedRoot.transform.SetParent(transform, false);

            MazeGraphData g = BuildGraph(columns, rows, seed);

            float totalW = g.Columns * cellSize;
            float totalD = g.Rows * cellSize;
            Vector3 center = new Vector3(totalW * 0.5f - cellSize * 0.5f, 0f, totalD * 0.5f - cellSize * 0.5f);

            // Floor & Ceiling slabs
            CreateBox("Floor", _generatedRoot.transform, new Vector3(center.x, -0.25f, center.z), new Vector3(totalW + wallThickness, 0.5f, totalD + wallThickness), floorMaterial);
            GameObject ceiling = CreateBox("Ceiling", _generatedRoot.transform, new Vector3(center.x, wallHeight + 0.25f, center.z), new Vector3(totalW + wallThickness, 0.5f, totalD + wallThickness), ceilingMaterial);
            var ceilMod = ceiling.AddComponent<NavMeshModifier>();
            ceilMod.ignoreFromBuild = true;

            // Outer boundary walls
            for (int x = 0; x < g.Columns; x++)
            {
                Vector3 southPos = CellCenter(x, 0) + new Vector3(0f, 0f, -cellSize * 0.5f);
                CreateWall($"Outer_S_{x}", southPos, cellSize + wallThickness, wallThickness, wallMaterial);

                Vector3 northPos = CellCenter(x, g.Rows - 1) + new Vector3(0f, 0f, cellSize * 0.5f);
                CreateWall($"Outer_N_{x}", northPos, cellSize + wallThickness, wallThickness, wallMaterial);
            }
            for (int y = 0; y < g.Rows; y++)
            {
                Vector3 westPos = CellCenter(0, y) + new Vector3(-cellSize * 0.5f, 0f, 0f);
                CreateWall($"Outer_W_{y}", westPos, wallThickness, cellSize + wallThickness, wallMaterial);

                Vector3 eastPos = CellCenter(g.Columns - 1, y) + new Vector3(cellSize * 0.5f, 0f, 0f);
                CreateWall($"Outer_E_{y}", eastPos, wallThickness, cellSize + wallThickness, wallMaterial);
            }

            // Internal walls & chamfered industrial bulkheads at open passages
            for (int x = 0; x < g.Columns; x++)
            {
                for (int y = 0; y < g.Rows; y++)
                {
                    Vector3 cPos = CellCenter(x, y);

                    if (x < g.Columns - 1)
                    {
                        Vector3 edgePos = cPos + new Vector3(cellSize * 0.5f, 0f, 0f);
                        if (!g.OpenEast[x, y])
                        {
                            CreateWall($"Wall_E_{x}_{y}", edgePos, wallThickness, cellSize + wallThickness, wallMaterial);
                        }
                        else
                        {
                            CreateBulkhead("Bulkhead_E_" + x + "_" + y, edgePos, 90f);
                        }
                    }

                    if (y < g.Rows - 1)
                    {
                        Vector3 edgePos = cPos + new Vector3(0f, 0f, cellSize * 0.5f);
                        if (!g.OpenNorth[x, y])
                        {
                            CreateWall($"Wall_N_{x}_{y}", edgePos, cellSize + wallThickness, wallThickness, wallMaterial);
                        }
                        else
                        {
                            CreateBulkhead("Bulkhead_N_" + x + "_" + y, edgePos, 0f);
                        }
                    }

                    // Structural corner pilasters inside rooms for depth
                    if ((x == g.PuzzleCell.x && y == g.PuzzleCell.y) || (x == g.StartCell.x && y == g.StartCell.y))
                    {
                        float off = cellSize * 0.36f;
                        CreateWall($"Corner_Pil_{x}_{y}_A", cPos + new Vector3(-off, 0f, -off), 0.45f, 0.45f, trimMaterial);
                        CreateWall($"Corner_Pil_{x}_{y}_B", cPos + new Vector3(off, 0f, off), 0.45f, 0.45f, trimMaterial);
                    }

                    // Populate waypoints & valid Corridor Watcher spots (excluding start cell)
                    if (new Vector2Int(x, y) != g.StartCell)
                    {
                        GameObject wp = new GameObject($"WP_{x}_{y}");
                        wp.transform.SetParent(_generatedRoot.transform, false);
                        wp.transform.position = cPos;
                        PatrolWaypoints.Add(wp.transform);
                        WatcherSpots.Add(cPos);
                    }
                }
            }

            // Start Spawn (orient toward first open neighbor)
            StartSpawnPosition = CellCenter(g.StartCell.x, g.StartCell.y) + new Vector3(0f, 0.05f, 0f);
            StartSpawnYaw = g.OpenNorth[g.StartCell.x, g.StartCell.y] ? 0f : 90f;

            // Puzzle Room Mid Checkpoint
            PuzzleRoomPosition = CellCenter(g.PuzzleCell.x, g.PuzzleCell.y);
            GameObject puzzleCp = new GameObject("PuzzleCheckpoint");
            puzzleCp.transform.SetParent(_generatedRoot.transform, false);
            puzzleCp.transform.position = PuzzleRoomPosition + new Vector3(0f, 1.0f, 0f);
            BoxCollider cpCol = puzzleCp.AddComponent<BoxCollider>();
            cpCol.size = new Vector3(cellSize * 0.6f, 2.2f, cellSize * 0.6f);
            cpCol.isTrigger = true;
            var cpTrigger = puzzleCp.AddComponent<CheckpointTrigger>();
            cpTrigger.Configure(sessionManager, "SECTOR B CHECKPOINT", 0f, true);

            // Final Exit Airlock placed at Exit cell center facing inward
            ExitAirlockPosition = CellCenter(g.ExitCell.x, g.ExitCell.y);
            BuildExitAirlock(g);

            // Rebuild NavMesh at runtime!
            if (navMeshSurface != null)
            {
                navMeshSurface.BuildNavMesh();
            }

            // Wire Watcher spots and entity home position far from start
            if (watcherController != null)
            {
                watcherController.SetWatcherSpots(WatcherSpots);
            }

            if (entityAI != null)
            {
                // Spawn entity near exit/far corridor away from start room
                Vector3 entityHome = ExitAirlockPosition;
                if (NavMesh.SamplePosition(entityHome, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
                {
                    entityHome = hit.position;
                }
                entityAI.ConfigureWaypointsAndHome(PatrolWaypoints.ToArray(), entityHome);
            }

            HasBuilt = true;
        }

        private void BuildExitAirlock(MazeGraphData g)
        {
            Vector3 exitPos = ExitAirlockPosition;
            // Place the sealed metallic airlock near the northern wall of the exit cell
            Vector3 doorPos = exitPos + new Vector3(0f, 0f, cellSize * 0.36f);

            GameObject root = new GameObject("FinalAirlock");
            root.transform.SetParent(_generatedRoot.transform, false);
            root.transform.position = doorPos;

            // Heavy steel door frame
            CreateBox("Airlock_Jamb_L", root.transform, doorPos + new Vector3(-1.35f, 1.45f, 0f), new Vector3(0.45f, 2.9f, 0.72f), trimMaterial);
            CreateBox("Airlock_Jamb_R", root.transform, doorPos + new Vector3(1.35f, 1.45f, 0f), new Vector3(0.45f, 2.9f, 0.72f), trimMaterial);
            CreateBox("Airlock_Header", root.transform, doorPos + new Vector3(0f, 3.18f, 0f), new Vector3(3.15f, 0.76f, 0.76f), trimMaterial);

            // Sliding heavy steel door leaf
            GameObject leaf = CreateBox("Airlock_DoorLeaf", root.transform, doorPos + new Vector3(0f, 1.4f, 0f), new Vector3(2.25f, 2.8f, 0.30f), trimMaterial);
            var leafMod = leaf.AddComponent<NavMeshModifier>();
            leafMod.ignoreFromBuild = true;

            // Soft pale cold-white escape plane behind the airlock door (unlit contrast payoff when door lifts!)
            GameObject glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            glow.name = "Airlock_EscapeLight";
            Destroy(glow.GetComponent<Collider>());
            glow.transform.SetParent(root.transform, false);
            glow.transform.position = doorPos + new Vector3(0f, 1.45f, 0.24f);
            glow.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            glow.transform.localScale = new Vector3(2.25f, 2.85f, 1f);
            if (airlockGlowMaterial != null)
            {
                glow.GetComponent<MeshRenderer>().sharedMaterial = airlockGlowMaterial;
            }

            // Threshold zone right inside/under doorway
            GameObject threshold = new GameObject("Airlock_Threshold");
            threshold.transform.SetParent(root.transform, false);
            threshold.transform.position = doorPos + new Vector3(0f, 0.1f, -0.45f);

            // Quiet directional exit hum guides the player across the maze
            GameObject humGo = new GameObject("ExitHum");
            humGo.transform.SetParent(root.transform, false);
            humGo.transform.position = doorPos + new Vector3(0f, 1.4f, 0f);
            humGo.AddComponent<AudioSource>();
            humGo.AddComponent<ExitHumAudio>();

            AirlockController airlock = root.AddComponent<AirlockController>();
            airlock.Configure(leaf.transform, threshold.transform, sessionConfig, sessionManager, playerTransform);
            ActiveAirlock = airlock;
        }

        private Vector3 CellCenter(int x, int y)
        {
            return new Vector3(x * cellSize, 0f, y * cellSize);
        }

        private void CreateWall(string name, Vector3 baseCenter, float sx, float sz, Material mat)
        {
            CreateBox(name, _generatedRoot.transform, new Vector3(baseCenter.x, wallHeight * 0.5f, baseCenter.z), new Vector3(sx, wallHeight, sz), mat);
        }

        private void CreateBulkhead(string name, Vector3 edgeCenter, float yRot)
        {
            GameObject group = new GameObject(name);
            group.transform.SetParent(_generatedRoot.transform, false);
            group.transform.position = edgeCenter;
            group.transform.rotation = Quaternion.Euler(0f, yRot, 0f);

            float openingW = 2.9f;
            float sideLen = (cellSize - openingW) * 0.5f;
            float halfSideCenter = openingW * 0.5f + sideLen * 0.5f;

            // Flanking solid wall stubs keeping doorway centered
            CreateLocalBox("Stub_L", group.transform, new Vector3(-halfSideCenter, wallHeight * 0.5f, 0f), new Vector3(sideLen, wallHeight, wallThickness), wallMaterial);
            CreateLocalBox("Stub_R", group.transform, new Vector3(halfSideCenter, wallHeight * 0.5f, 0f), new Vector3(sideLen, wallHeight, wallThickness), wallMaterial);

            // Chamfered steel jambs + lintel + 45-degree gussets
            float lintelY = 2.82f;
            CreateLocalBox("Jamb_L", group.transform, new Vector3(-openingW * 0.5f, lintelY * 0.5f, 0f), new Vector3(0.28f, lintelY, 0.62f), trimMaterial);
            CreateLocalBox("Jamb_R", group.transform, new Vector3(openingW * 0.5f, lintelY * 0.5f, 0f), new Vector3(0.28f, lintelY, 0.62f), trimMaterial);
            CreateLocalBox("Lintel", group.transform, new Vector3(0f, lintelY + (wallHeight - lintelY) * 0.5f, 0f), new Vector3(openingW + 0.28f, wallHeight - lintelY, 0.72f), wallMaterial);

            CreateChamfer("Chamfer_L", group.transform, new Vector3(-openingW * 0.5f + 0.30f, lintelY - 0.16f, 0f), 45f);
            CreateChamfer("Chamfer_R", group.transform, new Vector3(openingW * 0.5f - 0.30f, lintelY - 0.16f, 0f), -45f);
        }

        private void CreateChamfer(string name, Transform parent, Vector3 localPos, float zRot)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, 0f, zRot);
            go.transform.localScale = new Vector3(0.58f, 0.24f, 0.64f);
            go.isStatic = true;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = trimMaterial;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
        }

        private GameObject CreateBox(string name, Transform parent, Vector3 worldCenter, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = worldCenter;
            go.transform.localScale = size;
            go.isStatic = true;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
            return go;
        }

        private GameObject CreateLocalBox(string name, Transform parent, Vector3 localCenter, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;
            go.transform.localScale = size;
            go.isStatic = true;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
            return go;
        }

        private static void Carve(bool[,] openNorth, bool[,] openEast, Vector2Int a, Vector2Int b)
        {
            int dx = b.x - a.x;
            int dy = b.y - a.y;
            if (dx == 1) openEast[a.x, a.y] = true;
            else if (dx == -1) openEast[b.x, b.y] = true;
            else if (dy == 1) openNorth[a.x, a.y] = true;
            else if (dy == -1) openNorth[b.x, b.y] = true;
        }

        private static Dictionary<Vector2Int, int> ComputeDistances(int cols, int rws, bool[,] openNorth, bool[,] openEast, Vector2Int root)
        {
            var dist = new Dictionary<Vector2Int, int> { [root] = 0 };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(root);

            while (queue.Count > 0)
            {
                Vector2Int c = queue.Dequeue();
                int d = dist[c];

                TryVisit(c.x, c.y + 1, c.y + 1 < rws && openNorth[c.x, c.y], d + 1, dist, queue);
                TryVisit(c.x, c.y - 1, c.y - 1 >= 0 && openNorth[c.x, c.y - 1], d + 1, dist, queue);
                TryVisit(c.x + 1, c.y, c.x + 1 < cols && openEast[c.x, c.y], d + 1, dist, queue);
                TryVisit(c.x - 1, c.y, c.x - 1 >= 0 && openEast[c.x - 1, c.y], d + 1, dist, queue);
            }

            return dist;
        }

        private static void TryVisit(int nx, int ny, bool passable, int nextDist, Dictionary<Vector2Int, int> dist, Queue<Vector2Int> q)
        {
            if (!passable) return;
            var key = new Vector2Int(nx, ny);
            if (!dist.ContainsKey(key))
            {
                dist[key] = nextDist;
                q.Enqueue(key);
            }
        }
    }
}

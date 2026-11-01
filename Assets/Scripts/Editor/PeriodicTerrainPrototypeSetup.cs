using System;
using System.Collections.Generic;
using System.Reflection;
using TerraIncognita.Core;
using TerraIncognita.Data;
using TerraIncognita.World;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace TerraIncognita.EditorTools
{
    public static class PeriodicTerrainPrototypeSetup
    {
        private const string ScenePath = "Assets/Scenes/PeriodicTerrainPrototype.unity";
        private const string OceanMaterialPath = "Assets/Materials/M_PeriodicTerrain_Ocean.mat";
        private const string TestUnitDataPath = "Assets/Scripts/Data/UnitData_TestInfantry.asset";

        [MenuItem("Tools/Terra Incognita/Open Periodic Terrain Prototype")]
        public static void OpenPrototypeScene()
        {
            if (!System.IO.File.Exists(ScenePath))
            {
                throw new InvalidOperationException(
                    $"The prototype scene does not exist: {ScenePath}");
            }

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        [MenuItem("Tools/Terra Incognita/Create Periodic Terrain Prototype")]
        public static void CreateScene()
        {
            if (System.IO.File.Exists(ScenePath))
            {
                Debug.LogError(
                    $"[PeriodicTerrainPrototypeSetup] Scene already exists and was not overwritten: {ScenePath}");
                return;
            }

            ValidateNoiseSamples();

            Material terrainMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/Materials/M_Ground.mat");
            if (terrainMaterial == null)
                throw new InvalidOperationException("Could not load Assets/Materials/M_Ground.mat.");

            Material oceanMaterial = LoadOrCreateOceanMaterial();
            Scene scene = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene,
                NewSceneMode.Single);

            CreateLighting();
            Camera camera = CreateCamera();
            PeriodicTerrainWorld world = CreateTerrainWorld(camera, terrainMaterial, oceanMaterial);
            ConfigureMovementPrototype(world, terrainMaterial);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log(
                $"[PeriodicTerrainPrototypeSetup] Created prototype scene: {ScenePath}");
        }

        [MenuItem("Tools/Terra Incognita/Validate Periodic Terrain Noise")]
        public static void ValidatePeriodicTerrainNoise()
        {
            ValidateNoiseSamples();
            Debug.Log("[PeriodicTerrainPrototypeSetup] Periodic noise validation passed.");
        }

        [MenuItem("Tools/Terra Incognita/Setup Periodic Terrain Movement Prototype")]
        public static void SetupMovementPrototypeScene()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            PeriodicTerrainWorld world =
                UnityEngine.Object.FindFirstObjectByType<PeriodicTerrainWorld>();
            if (world == null)
                throw new InvalidOperationException("The prototype scene has no terrain world.");

            Material terrainMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/Materials/M_Ground.mat");
            if (terrainMaterial == null)
                throw new InvalidOperationException("Could not load Assets/Materials/M_Ground.mat.");

            ConfigureMovementPrototype(world, terrainMaterial);
            EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
            EditorSceneManager.SaveScene(world.gameObject.scene);
            Debug.Log(
                "[PeriodicTerrainPrototypeSetup] Added the NavMesh and unit-movement prototype.");
        }

        [MenuItem("Tools/Terra Incognita/Validate Periodic Terrain Scene")]
        public static void ValidatePrototypeScene()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            PeriodicTerrainWorld world = UnityEngine.Object.FindFirstObjectByType<PeriodicTerrainWorld>();
            Camera camera = Camera.main;
            if (world == null || camera == null)
                throw new InvalidOperationException("The prototype scene is missing its world or main camera.");

            PeriodicTerrainCameraController cameraController =
                camera.GetComponent<PeriodicTerrainCameraController>();
            if (cameraController == null)
                throw new InvalidOperationException("The prototype camera controller is missing.");

            Vector3 originalCameraPosition = camera.transform.position;
            InvokePrivate(world, "Awake");
            SetPrivateField(world, "maxChunksPerFrame", int.MaxValue);
            InvokePrivate(world, "LateUpdate");

            if (world.ActiveChunkCount == 0)
                throw new InvalidOperationException("The terrain world did not generate visible chunks.");

            Transform chunkRoot = world.transform.Find("Generated Terrain Chunks");
            if (chunkRoot == null)
                throw new InvalidOperationException("The generated terrain chunk root was not created.");

            int landColliderCount = 0;
            for (int i = 0; i < chunkRoot.childCount; i++)
            {
                PeriodicTerrainChunk chunk =
                    chunkRoot.GetChild(i).GetComponent<PeriodicTerrainChunk>();
                if (chunk == null)
                    continue;

                MeshFilter meshFilter = chunk.GetComponent<MeshFilter>();
                MeshCollider meshCollider = chunk.GetComponent<MeshCollider>();
                if (meshFilter == null || meshFilter.sharedMesh == null ||
                    meshCollider == null)
                {
                    throw new InvalidOperationException(
                        $"Terrain mesh or collider is missing on {chunk.name}.");
                }

                if (meshCollider.sharedMesh == null)
                {
                    if (meshCollider.enabled)
                    {
                        throw new InvalidOperationException(
                            $"An empty land mesh collider is enabled on {chunk.name}.");
                    }

                    continue;
                }

                if (meshCollider.sharedMesh.vertexCount == 0)
                {
                    throw new InvalidOperationException(
                        $"An empty land mesh is assigned to the collider on {chunk.name}.");
                }

                if (meshCollider.sharedMesh == meshFilter.sharedMesh)
                    throw new InvalidOperationException(
                        $"The full terrain mesh is still walkable under the ocean on {chunk.name}.");

                foreach (Vector3 vertex in meshCollider.sharedMesh.vertices)
                {
                    if (vertex.y < world.SeaLevel - 0.001f)
                        throw new InvalidOperationException(
                            $"The land collider extends below sea level on {chunk.name}.");
                }

                landColliderCount++;
            }

            if (landColliderCount == 0)
                throw new InvalidOperationException("No active chunk contains a land-only collider.");

            ValidateWrappedNavigationCoordinates(world);
            ValidateElevationData(world);
            ValidateNavMeshExcludesOcean(world);
            ValidateNavMeshElevationTransitions(world, chunkRoot);
            ValidatePeriodicTerrainSeam(world);
            var originalChunkIds = new HashSet<int>();
            for (int i = 0; i < chunkRoot.childCount; i++)
            {
                PeriodicTerrainChunk chunk =
                    chunkRoot.GetChild(i).GetComponent<PeriodicTerrainChunk>();
                if (chunk != null && chunk.gameObject.activeSelf)
                    originalChunkIds.Add(chunk.gameObject.GetInstanceID());
            }

            camera.transform.position = new Vector3(
                world.WorldWidth * 0.5f + 10f,
                originalCameraPosition.y,
                originalCameraPosition.z);
            InvokePrivate(cameraController, "WrapCameraX");
            float expectedWrappedX = -world.WorldWidth * 0.5f + 10f;
            if (Mathf.Abs(camera.transform.position.x - expectedWrappedX) > 0.001f)
                throw new InvalidOperationException("The camera did not wrap across the world boundary.");

            InvokePrivate(world, "LateUpdate");
            int reusedChunkCount = 0;
            for (int i = 0; i < chunkRoot.childCount; i++)
            {
                PeriodicTerrainChunk chunk =
                    chunkRoot.GetChild(i).GetComponent<PeriodicTerrainChunk>();
                if (chunk != null && chunk.gameObject.activeSelf &&
                    originalChunkIds.Contains(chunk.gameObject.GetInstanceID()))
                {
                    reusedChunkCount++;
                }
            }

            if (world.ActiveChunkCount == 0 || reusedChunkCount == 0)
                throw new InvalidOperationException("Terrain chunks were not retained and reused after camera wrapping.");

            UnityEngine.Object.DestroyImmediate(world.gameObject);
            camera.transform.position = originalCameraPosition;
            Debug.Log(
                $"[PeriodicTerrainPrototypeSetup] Scene validation passed: " +
                $"{landColliderCount} land colliders, {reusedChunkCount} chunks reused across the seam.");
        }

        [MenuItem("Tools/Terra Incognita/Validate Elevation and Ramps")]
        public static void ValidateElevationAndRamps()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Run elevation validation outside Play Mode.");

            PeriodicTerrainWorld source =
                UnityEngine.Object.FindFirstObjectByType<PeriodicTerrainWorld>();
            if (source == null)
                throw new InvalidOperationException("The active scene has no PeriodicTerrainWorld.");

            Scene activeScene = SceneManager.GetActiveScene();
            Scene validationScene = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene,
                NewSceneMode.Additive);
            GameObject temporaryWorldObject = UnityEngine.Object.Instantiate(source.gameObject);
            temporaryWorldObject.name = "Temporary Elevation Validation";
            SceneManager.MoveGameObjectToScene(temporaryWorldObject, validationScene);
            SceneManager.SetActiveScene(activeScene);
            PeriodicTerrainWorld world =
                temporaryWorldObject.GetComponent<PeriodicTerrainWorld>();
            NavMeshSurface surface = null;

            try
            {
                SetPrivateField(world, "maxChunksPerFrame", int.MaxValue);
                InvokePrivate(world, "Awake");
                world.RefreshChunks();

                if (!world.AreRequiredChunksLoaded)
                    throw new InvalidOperationException("Validation terrain chunks did not finish loading.");

                ValidateElevationData(world);
                ValidatePeriodicTerrainSeam(world);

                surface = temporaryWorldObject.GetComponent<NavMeshSurface>();
                if (surface == null)
                    surface = temporaryWorldObject.AddComponent<NavMeshSurface>();
                surface.agentTypeID = 0;
                surface.collectObjects = CollectObjects.All;
                surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
                surface.layerMask = ~(1 << 2);
                surface.ignoreNavMeshAgent = true;

                ValidateNavMeshExcludesOcean(world);
                ValidateNavMeshElevationTransitions(
                    world,
                    temporaryWorldObject.transform.Find("Generated Terrain Chunks"));

                Debug.Log(
                    "[PeriodicTerrainPrototypeSetup] Elevation and ramp validation passed.");
            }
            finally
            {
                if (surface != null)
                    surface.RemoveData();
                UnityEngine.Object.DestroyImmediate(temporaryWorldObject);
                EditorSceneManager.CloseScene(validationScene, true);
                SceneManager.SetActiveScene(activeScene);
            }
        }

        private static void ValidatePeriodicTerrainSeam(PeriodicTerrainWorld world)
        {
            float maximumHeightError = 0f;
            float maximumNormalError = 0f;
            float halfWidth = world.WorldWidth * 0.5f;
            const float sampleStep = 0.25f;

            for (int zIndex = -8; zIndex <= 8; zIndex++)
            {
                float z = zIndex * world.ElevationCellSize;
                for (int xIndex = 0; xIndex <= 16; xIndex++)
                {
                    float x = -halfWidth + xIndex * (world.WorldWidth / 16f);
                    maximumHeightError = Mathf.Max(
                        maximumHeightError,
                        Mathf.Abs(world.GetHeight(x, z) -
                                  world.GetHeight(x + world.WorldWidth, z)));
                    Vector3 leftNormal = GetTerrainNormal(world, x, z, sampleStep);
                    Vector3 rightNormal = GetTerrainNormal(
                        world,
                        x + world.WorldWidth,
                        z,
                        sampleStep);
                    maximumNormalError = Mathf.Max(
                        maximumNormalError,
                        Vector3.Distance(leftNormal, rightNormal));
                }
            }

            if (maximumHeightError > 0.0001f || maximumNormalError > 0.001f)
            {
                throw new InvalidOperationException(
                    $"Periodic terrain seam validation failed: height={maximumHeightError}, " +
                    $"normal={maximumNormalError}.");
            }
        }

        private static Vector3 GetTerrainNormal(
            PeriodicTerrainWorld world,
            float x,
            float z,
            float sampleStep)
        {
            float left = world.GetHeight(x - sampleStep, z);
            float right = world.GetHeight(x + sampleStep, z);
            float down = world.GetHeight(x, z - sampleStep);
            float up = world.GetHeight(x, z + sampleStep);
            return new Vector3(
                left - right,
                sampleStep * 2f,
                down - up).normalized;
        }

        private static void ValidateElevationData(PeriodicTerrainWorld world)
        {
            var observedLevels = new HashSet<int>();
            var rampOrigins = new Dictionary<Vector2Int, ElevationCellData>();
            var sampledCells = new Dictionary<Vector2Int, ElevationCellData>();
            var rampWidths = new HashSet<int>();
            int cellCount = Mathf.RoundToInt(world.WorldWidth / world.ElevationCellSize);
            int zStart = -cellCount;
            int zEnd = cellCount;
            int elevatedCellCount = 0;
            if (world.MinimumElevationRegionWidthCells < 1 ||
                world.MinimumElevationRegionDepthCells < 1)
            {
                throw new InvalidOperationException(
                    "Minimum elevation region width and depth must both be at least one cell.");
            }

            for (int z = zStart; z < zEnd; z++)
            {
                for (int x = 0; x < cellCount; x++)
                {
                    float worldX = (x + 0.5f) * world.ElevationCellSize;
                    float worldZ = (z + 0.5f) * world.ElevationCellSize;
                    ElevationCellData cell =
                        world.GetElevationCellData(worldX, worldZ);
                    if (cell.ElevationLevel == 0)
                        continue;

                    observedLevels.Add(cell.ElevationLevel);
                    sampledCells[new Vector2Int(x, z)] = cell;
                    if (cell.ElevationLevel > 1)
                        elevatedCellCount++;

                    if (cell.IsRamp)
                    {
                        float rampBaseHeight =
                            (cell.RampFromLevel - 1) * world.ElevationHeightStep;
                        float expectedRampStart = rampBaseHeight +
                            world.ElevationHeightStep *
                            (cell.RampRunCells - cell.RampRunIndex - 1) /
                            cell.RampRunCells;
                        float expectedRampEnd = rampBaseHeight +
                            world.ElevationHeightStep *
                            (cell.RampRunCells - cell.RampRunIndex) /
                            cell.RampRunCells;
                        if (cell.RampFromLevel != cell.ElevationLevel ||
                            cell.RampToLevel != cell.RampFromLevel + 1 ||
                            cell.RampEndHeightOffset <= cell.RampStartHeightOffset ||
                            Mathf.Abs(cell.RampStartHeightOffset - expectedRampStart) > 0.001f ||
                            Mathf.Abs(cell.RampEndHeightOffset - expectedRampEnd) > 0.001f ||
                            cell.RampRunCells != world.RampRunCells ||
                            cell.RampWidthCells < world.MinimumRampWidthCells ||
                            cell.RampWidthCells > world.MaximumRampWidthCells ||
                            cell.RampRunIndex < 0 ||
                            cell.RampRunIndex >= cell.RampRunCells ||
                            cell.RampWidthIndex < 0 ||
                            cell.RampWidthIndex >= cell.RampWidthCells)
                        {
                            throw new InvalidOperationException(
                                "A generated ramp has invalid levels, dimensions, or height endpoints.");
                        }

                        Vector2Int perpendicular = new Vector2Int(
                            -cell.RampDirection.y,
                            cell.RampDirection.x);
                        int widthStart = -(cell.RampWidthCells - 1) / 2;
                        int lateralOffset = widthStart + cell.RampWidthIndex;
                        int expectedX = Modulo(
                            cell.RampOriginCell.x -
                            cell.RampDirection.x * cell.RampRunIndex +
                            perpendicular.x * lateralOffset,
                            cellCount);
                        int expectedZ = cell.RampOriginCell.y -
                                        cell.RampDirection.y * cell.RampRunIndex +
                                        perpendicular.y * lateralOffset;
                        if (expectedX != x || expectedZ != z)
                            throw new InvalidOperationException("A ramp segment is detached from its origin.");

                        rampOrigins[cell.RampOriginCell] = cell;
                        rampWidths.Add(cell.RampWidthCells);
                    }

                    for (int direction = 0; direction < 2; direction++)
                    {
                        int neighborX = x + (direction == 0 ? 1 : 0);
                        int neighborZ = z + (direction == 1 ? 1 : 0);
                        ElevationCellData neighbor = world.GetElevationCellData(
                            (neighborX + 0.5f) * world.ElevationCellSize,
                            (neighborZ + 0.5f) * world.ElevationCellSize);
                        if (neighbor.ElevationLevel > 0 &&
                            Mathf.Abs(cell.ElevationLevel - neighbor.ElevationLevel) > 1)
                        {
                            throw new InvalidOperationException(
                                $"Adjacent generated elevation regions skip an intermediate level: " +
                                $"cell=({x},{z}) level={cell.ElevationLevel}, " +
                                $"neighbor=({neighborX},{neighborZ}) level={neighbor.ElevationLevel}.");
                        }
                    }
                }
            }

            var levels = new List<int>(observedLevels);
            levels.Sort();
            int unreachableElevatedCells = CountUnreachableElevatedCells(
                sampledCells,
                cellCount,
                zStart,
                zEnd,
                out int[] unreachableByLevel);
            int rampCount = rampOrigins.Count;
            Debug.Log(
                $"[PeriodicTerrainPrototypeSetup] Elevation distribution: " +
                $"levels={string.Join(",", levels)}, ramps={rampCount}, " +
                $"rampWidths={string.Join(",", new List<int>(rampWidths))} cells, " +
                $"rampRun={world.RampRunCells} cells, " +
                $"minimumRegion={world.MinimumElevationRegionWidthCells}x" +
                $"{world.MinimumElevationRegionDepthCells} cells, " +
                $"unreachableElevatedCells={unreachableElevatedCells}/{elevatedCellCount}, " +
                $"unreachableByLevel={string.Join(",", unreachableByLevel)}.");

            var rampData = new List<ElevationCellData>(rampOrigins.Values);
            for (int firstIndex = 0; firstIndex < rampData.Count; firstIndex++)
            {
                for (int secondIndex = firstIndex + 1; secondIndex < rampData.Count; secondIndex++)
                {
                    if (!RampsAreSeparated(
                            rampData[firstIndex],
                            rampData[secondIndex],
                            world.MinimumRampSpacingCells,
                            cellCount))
                    {
                        throw new InvalidOperationException(
                            "Generated ramp footprints violate the configured minimum spacing.");
                    }
                }
            }

            bool allLevelsGenerated = true;
            for (int level = 1; level <= world.MaximumElevationLevel; level++)
            {
                if (!observedLevels.Contains(level))
                    allLevelsGenerated = false;
            }

            float unreachableRatio = elevatedCellCount == 0
                ? 1f
                : unreachableElevatedCells / (float)elevatedCellCount;
            bool rampWidthsAreVariable = world.MaximumRampWidthCells >
                                         world.MinimumRampWidthCells;
            if (!allLevelsGenerated || rampCount == 0 ||
                (rampWidthsAreVariable && rampWidths.Count < 2) ||
                unreachableRatio > 0.2f)
            {
                throw new InvalidOperationException(
                    $"Elevation generation failed distribution or reachability checks: " +
                    $"levels={string.Join(",", levels)}, expected=1-{world.MaximumElevationLevel}, " +
                    $"ramps={rampCount}, rampWidths={rampWidths.Count}, " +
                    $"unreachableElevatedCells={unreachableElevatedCells}/{elevatedCellCount}.");
            }
        }

        private static int CountUnreachableElevatedCells(
            Dictionary<Vector2Int, ElevationCellData> cells,
            int cellCount,
            int zStart,
            int zEnd,
            out int[] unreachableByLevel)
        {
            Vector2Int[] directions =
            {
                Vector2Int.right,
                Vector2Int.left,
                Vector2Int.up,
                Vector2Int.down
            };
            var landComponents = new HashSet<Vector2Int>();
            var componentFrontier = new Queue<Vector2Int>();
            var elevationFrontier = new Queue<Vector2Int>();
            var reachable = new HashSet<Vector2Int>();
            foreach (KeyValuePair<Vector2Int, ElevationCellData> entry in cells)
            {
                if (!landComponents.Add(entry.Key))
                    continue;

                var component = new List<Vector2Int>();
                int minimumLevel = entry.Value.ElevationLevel;
                componentFrontier.Enqueue(entry.Key);
                while (componentFrontier.Count > 0)
                {
                    Vector2Int current = componentFrontier.Dequeue();
                    ElevationCellData currentCell = cells[current];
                    component.Add(current);
                    minimumLevel = Mathf.Min(minimumLevel, currentCell.ElevationLevel);
                    foreach (Vector2Int direction in directions)
                    {
                        int nextX = Modulo(current.x + direction.x, cellCount);
                        int nextZ = current.y + direction.y;
                        if (nextZ < zStart || nextZ >= zEnd)
                            continue;

                        var next = new Vector2Int(nextX, nextZ);
                        if (cells.ContainsKey(next) && landComponents.Add(next))
                            componentFrontier.Enqueue(next);
                    }
                }

                foreach (Vector2Int position in component)
                {
                    if (cells[position].ElevationLevel != minimumLevel)
                        continue;

                    reachable.Add(position);
                    elevationFrontier.Enqueue(position);
                }

                while (elevationFrontier.Count > 0)
                {
                    Vector2Int current = elevationFrontier.Dequeue();
                    ElevationCellData currentCell = cells[current];
                    foreach (Vector2Int direction in directions)
                    {
                        int nextX = Modulo(current.x + direction.x, cellCount);
                        int nextZ = current.y + direction.y;
                        if (nextZ < zStart || nextZ >= zEnd)
                            continue;

                        var next = new Vector2Int(nextX, nextZ);
                        if (reachable.Contains(next) ||
                            !cells.TryGetValue(next, out ElevationCellData nextCell) ||
                            !CanTraverseElevationEdge(currentCell, nextCell, direction))
                        {
                            continue;
                        }

                        reachable.Add(next);
                        elevationFrontier.Enqueue(next);
                    }
                }
            }

            unreachableByLevel = new int[cells.Count == 0
                ? 1
                : Mathf.Max(2, 1 + GetMaximumElevationLevel(cells))];
            int unreachable = 0;
            foreach (KeyValuePair<Vector2Int, ElevationCellData> entry in cells)
            {
                if (entry.Value.ElevationLevel > 1 && !reachable.Contains(entry.Key))
                {
                    unreachable++;
                    unreachableByLevel[entry.Value.ElevationLevel]++;
                }
            }

            return unreachable;
        }

        private static int GetMaximumElevationLevel(
            Dictionary<Vector2Int, ElevationCellData> cells)
        {
            int maximum = 0;
            foreach (ElevationCellData cell in cells.Values)
                maximum = Mathf.Max(maximum, cell.ElevationLevel);
            return maximum;
        }

        private static bool RampsAreSeparated(
            ElevationCellData first,
            ElevationCellData second,
            float minimumSpacing,
            int cellCount)
        {
            float minimumDistanceSquared = minimumSpacing * minimumSpacing;
            for (int firstRun = 0; firstRun < first.RampRunCells; firstRun++)
            {
                for (int firstWidth = 0;
                     firstWidth < first.RampWidthCells;
                     firstWidth++)
                {
                    Vector2Int firstCell = GetRampFootprintCell(
                        first,
                        firstRun,
                        firstWidth);
                    for (int secondRun = 0; secondRun < second.RampRunCells; secondRun++)
                    {
                        for (int secondWidth = 0;
                             secondWidth < second.RampWidthCells;
                             secondWidth++)
                        {
                            Vector2Int secondCell = GetRampFootprintCell(
                                second,
                                secondRun,
                                secondWidth);
                            int deltaX = Mathf.Abs(
                                Modulo(firstCell.x - secondCell.x, cellCount));
                            deltaX = Mathf.Min(deltaX, cellCount - deltaX);
                            int deltaZ = firstCell.y - secondCell.y;
                            if (deltaX * deltaX + deltaZ * deltaZ <
                                minimumDistanceSquared)
                            {
                                return false;
                            }
                        }
                    }
                }
            }

            return true;
        }

        private static Vector2Int GetRampFootprintCell(
            ElevationCellData ramp,
            int runIndex,
            int widthIndex)
        {
            Vector2Int perpendicular = new Vector2Int(
                -ramp.RampDirection.y,
                ramp.RampDirection.x);
            int widthStart = -(ramp.RampWidthCells - 1) / 2;
            int lateralOffset = widthStart + widthIndex;
            return new Vector2Int(
                ramp.RampOriginCell.x -
                ramp.RampDirection.x * runIndex +
                perpendicular.x * lateralOffset,
                ramp.RampOriginCell.y -
                ramp.RampDirection.y * runIndex +
                perpendicular.y * lateralOffset);
        }

        private static int Modulo(int value, int divisor)
        {
            int result = value % divisor;
            return result < 0 ? result + divisor : result;
        }

        private static void ValidateNavMeshElevationTransitions(
            PeriodicTerrainWorld world,
            Transform chunkRoot)
        {
            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            if (world.ElevationHeightStep <= settings.agentClimb)
            {
                throw new InvalidOperationException(
                    $"Elevation height step {world.ElevationHeightStep:F2} m does not exceed " +
                    $"the NavMesh climb {settings.agentClimb:F2} m.");
            }

            bool foundConnectedRamp = false;
            bool foundBlockedCliff = false;
            int cellsPerChunk = Mathf.RoundToInt(world.ChunkSize / world.ElevationCellSize);

            for (int chunkIndex = 0; chunkIndex < chunkRoot.childCount; chunkIndex++)
            {
                Transform chunk = chunkRoot.GetChild(chunkIndex);
                if (!chunk.gameObject.activeSelf ||
                    chunk.GetComponent<PeriodicTerrainChunk>() == null)
                {
                    continue;
                }

                int startCellX = Mathf.RoundToInt(chunk.position.x / world.ElevationCellSize);
                int startCellZ = Mathf.RoundToInt(chunk.position.z / world.ElevationCellSize);
                for (int z = 0; z < cellsPerChunk; z++)
                {
                    for (int x = 0; x < cellsPerChunk; x++)
                    {
                        int cellX = startCellX + x;
                        int cellZ = startCellZ + z;
                        float cellOriginX = cellX * world.ElevationCellSize;
                        float cellOriginZ = cellZ * world.ElevationCellSize;
                        float centerX = cellOriginX + world.ElevationCellSize * 0.5f;
                        float centerZ = cellOriginZ + world.ElevationCellSize * 0.5f;
                        ElevationCellData cell = world.GetElevationCellData(centerX, centerZ);

                        if (!foundConnectedRamp && cell.IsRamp &&
                            TryValidateRampPath(
                                world,
                                cell,
                                cellX,
                                cellZ))
                        {
                            foundConnectedRamp = true;
                        }

                        if (foundBlockedCliff || cell.ElevationLevel == 0 || cell.IsRamp)
                            continue;

                        if (TryValidateBlockedCliff(
                                world,
                                cell,
                                cellX,
                                cellZ,
                                Vector2Int.right) ||
                            TryValidateBlockedCliff(
                                world,
                                cell,
                                cellX,
                                cellZ,
                                Vector2Int.up))
                        {
                            foundBlockedCliff = true;
                        }
                    }
                }

                if (foundConnectedRamp && foundBlockedCliff)
                    break;
            }

            if (!foundConnectedRamp || !foundBlockedCliff)
            {
                throw new InvalidOperationException(
                    $"Elevation NavMesh validation failed: rampConnected={foundConnectedRamp}, " +
                    $"cliffBlocked={foundBlockedCliff}.");
            }

            if (!TryValidateMultiLevelRampPath(world, chunkRoot))
            {
                throw new InvalidOperationException(
                    "The NavMesh did not provide a complete path across at least two " +
                    "ramp-connected elevation transitions.");
            }
        }

        private static bool TryValidateMultiLevelRampPath(
            PeriodicTerrainWorld world,
            Transform chunkRoot)
        {
            if (world.MaximumElevationLevel < 3)
                return false;

            int cellsPerChunk = Mathf.RoundToInt(world.ChunkSize / world.ElevationCellSize);
            var cells = new Dictionary<Vector2Int, ElevationCellData>();
            for (int chunkIndex = 0; chunkIndex < chunkRoot.childCount; chunkIndex++)
            {
                Transform chunk = chunkRoot.GetChild(chunkIndex);
                if (!chunk.gameObject.activeSelf ||
                    chunk.GetComponent<PeriodicTerrainChunk>() == null)
                {
                    continue;
                }

                int startCellX = Mathf.RoundToInt(chunk.position.x / world.ElevationCellSize);
                int startCellZ = Mathf.RoundToInt(chunk.position.z / world.ElevationCellSize);
                for (int z = 0; z < cellsPerChunk; z++)
                {
                    for (int x = 0; x < cellsPerChunk; x++)
                    {
                        int cellX = startCellX + x;
                        int cellZ = startCellZ + z;
                        float centerX = (cellX + 0.5f) * world.ElevationCellSize;
                        float centerZ = (cellZ + 0.5f) * world.ElevationCellSize;
                        ElevationCellData cell =
                            world.GetElevationCellData(centerX, centerZ);
                        if (cell.ElevationLevel > 0)
                            cells[new Vector2Int(cellX, cellZ)] = cell;
                    }
                }
            }

            var starts = new List<Vector2Int>();
            foreach (KeyValuePair<Vector2Int, ElevationCellData> entry in cells)
            {
                if (entry.Value.ElevationLevel == 1)
                    starts.Add(entry.Key);
            }

            Vector2Int[] directions =
            {
                Vector2Int.right,
                Vector2Int.left,
                Vector2Int.up,
                Vector2Int.down
            };
            var path = new NavMeshPath();
            var visited = new HashSet<Vector2Int>();
            var frontier = new Queue<Vector2Int>();

            foreach (Vector2Int start in starts)
            {
                visited.Clear();
                frontier.Clear();
                visited.Add(start);
                frontier.Enqueue(start);
                float startX = (start.x + 0.5f) * world.ElevationCellSize;
                float startZ = (start.y + 0.5f) * world.ElevationCellSize;
                if (!TrySampleLandNavMesh(
                        world,
                        new Vector3(startX, 0f, startZ),
                        out Vector3 navStart))
                {
                    continue;
                }

                while (frontier.Count > 0)
                {
                    Vector2Int current = frontier.Dequeue();
                    ElevationCellData currentCell = cells[current];
                    foreach (Vector2Int direction in directions)
                    {
                        Vector2Int next = current + direction;
                        if (!cells.TryGetValue(next, out ElevationCellData nextCell) ||
                            !CanTraverseElevationEdge(
                                currentCell,
                                nextCell,
                                direction))
                        {
                            continue;
                        }

                        if (visited.Contains(next))
                            continue;
                        visited.Add(next);

                        if (nextCell.ElevationLevel >= 3)
                        {
                            float endX = (next.x + 0.5f) * world.ElevationCellSize;
                            float endZ = (next.y + 0.5f) * world.ElevationCellSize;
                            if (TrySampleLandNavMesh(
                                    world,
                                    new Vector3(endX, 0f, endZ),
                                    out Vector3 navEnd) &&
                                NavMesh.CalculatePath(
                                    navStart,
                                    navEnd,
                                    NavMesh.AllAreas,
                                    path) &&
                                path.status == NavMeshPathStatus.PathComplete)
                            {
                                return true;
                            }
                        }

                        frontier.Enqueue(next);
                    }
                }
            }

            return false;
        }

        private static bool CanTraverseElevationEdge(
            ElevationCellData source,
            ElevationCellData destination,
            Vector2Int direction)
        {
            if (source.ElevationLevel == destination.ElevationLevel)
                return true;

            bool sourceRampConnects = source.IsRamp &&
                                      source.RampFromLevel == source.ElevationLevel &&
                                      source.RampToLevel == destination.ElevationLevel &&
                                      source.RampDirection == direction;
            bool destinationRampConnects = destination.IsRamp &&
                                          destination.RampFromLevel ==
                                          destination.ElevationLevel &&
                                          destination.RampToLevel ==
                                          source.ElevationLevel &&
                                          destination.RampDirection == -direction;
            return sourceRampConnects || destinationRampConnects;
        }

        private static bool TryValidateRampPath(
            PeriodicTerrainWorld world,
            ElevationCellData cell,
            int cellX,
            int cellZ)
        {
            Vector3 direction = new Vector3(
                cell.RampDirection.x,
                0f,
                cell.RampDirection.y);
            Vector3 center = new Vector3(
                (cellX + 0.5f) * world.ElevationCellSize,
                0f,
                (cellZ + 0.5f) * world.ElevationCellSize);
            float distance = world.ElevationCellSize * 0.35f;
            Vector3 start = center - direction * distance;
            Vector3 end = center + direction * distance;
            if (world.IsOcean(start.x, start.z) || world.IsOcean(end.x, end.z) ||
                !TrySampleLandNavMesh(world, start, out Vector3 navStart) ||
                !TrySampleLandNavMesh(world, end, out Vector3 navEnd))
            {
                return false;
            }

            var path = new NavMeshPath();
            return !NavMesh.Raycast(navStart, navEnd, out _, NavMesh.AllAreas) &&
                   NavMesh.CalculatePath(navStart, navEnd, NavMesh.AllAreas, path) &&
                   path.status == NavMeshPathStatus.PathComplete;
        }

        private static bool TryValidateBlockedCliff(
            PeriodicTerrainWorld world,
            ElevationCellData cell,
            int cellX,
            int cellZ,
            Vector2Int direction)
        {
            ElevationCellData neighbor = world.GetElevationCellData(
                (cellX + direction.x + 0.5f) * world.ElevationCellSize,
                (cellZ + direction.y + 0.5f) * world.ElevationCellSize);
            if (neighbor.ElevationLevel == 0 ||
                neighbor.ElevationLevel == cell.ElevationLevel ||
                neighbor.IsRamp)
            {
                return false;
            }

            float halfCell = world.ElevationCellSize * 0.5f;
            Vector3 center = new Vector3(
                (cellX + 0.5f) * world.ElevationCellSize,
                0f,
                (cellZ + 0.5f) * world.ElevationCellSize);
            Vector3 offset = new Vector3(direction.x, 0f, direction.y) *
                             (halfCell - 0.5f);
            Vector3 start = center + offset;
            Vector3 end = center + offset * -1f +
                          new Vector3(direction.x, 0f, direction.y) *
                          (world.ElevationCellSize + 0.0f);
            if (world.IsOcean(start.x, start.z) || world.IsOcean(end.x, end.z) ||
                !TrySampleLandNavMesh(world, start, out Vector3 navStart) ||
                !TrySampleLandNavMesh(world, end, out Vector3 navEnd))
            {
                return false;
            }

            return NavMesh.Raycast(navStart, navEnd, out _, NavMesh.AllAreas);
        }

        private static bool TrySampleLandNavMesh(
            PeriodicTerrainWorld world,
            Vector3 position,
            out Vector3 navPosition)
        {
            float height = world.GetHeight(position.x, position.z);
            if (NavMesh.SamplePosition(
                new Vector3(position.x, height + 1f, position.z),
                out NavMeshHit hit,
                2f,
                NavMesh.AllAreas))
            {
                navPosition = hit.position;
                return true;
            }

            navPosition = default;
            return false;
        }

        private static void ValidateNavMeshExcludesOcean(PeriodicTerrainWorld world)
        {
            NavMeshSurface surface = world.GetComponent<NavMeshSurface>();
            if (surface == null)
                surface = world.gameObject.AddComponent<NavMeshSurface>();
            surface.agentTypeID = 0;
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = ~(1 << 2);
            surface.BuildNavMesh();

            bool foundWalkableLand = false;
            bool foundUnwalkableOcean = false;
            Vector3 cameraPosition = Camera.main.transform.position;
            for (int zIndex = -40; zIndex <= 40; zIndex++)
            {
                for (int xIndex = -40; xIndex <= 40; xIndex++)
                {
                    float x = cameraPosition.x + xIndex * 2f;
                    float z = cameraPosition.z + zIndex * 2f;
                    float height = world.GetHeight(x, z);

                    if (!foundWalkableLand &&
                        height > world.SeaLevel + 2f &&
                        NavMesh.SamplePosition(
                            new Vector3(x, height + 1f, z),
                            out _,
                            2f,
                            NavMesh.AllAreas))
                    {
                        foundWalkableLand = true;
                    }

                    if (!foundUnwalkableOcean &&
                        height < world.SeaLevel - 3f &&
                        !NavMesh.SamplePosition(
                            new Vector3(x, world.SeaLevel, z),
                            out _,
                            0.25f,
                            NavMesh.AllAreas))
                    {
                        foundUnwalkableOcean = true;
                    }

                    if (foundWalkableLand && foundUnwalkableOcean)
                        return;
                }
            }

            throw new InvalidOperationException(
                $"Land/ocean NavMesh validation failed: land={foundWalkableLand}, " +
                $"oceanExcluded={foundUnwalkableOcean}.");
        }

        private static void ValidateWrappedNavigationCoordinates(PeriodicTerrainWorld world)
        {
            float halfWidth = world.WorldWidth * 0.5f;
            ValidateNearestWrappedImage(
                world,
                new Vector3(halfWidth - 2f, 0f, 0f),
                new Vector3(-halfWidth + 3f, 0f, 0f),
                halfWidth + 3f);
            ValidateNearestWrappedImage(
                world,
                new Vector3(-halfWidth + 2f, 0f, 0f),
                new Vector3(halfWidth - 3f, 0f, 0f),
                -halfWidth - 3f);

            Vector3 wrapped = new Vector3(halfWidth + 2f, 0f, 0f);
            if (!world.TryWrapPosition(ref wrapped) ||
                Mathf.Abs(wrapped.x - (-halfWidth + 2f)) > 0.001f)
            {
                throw new InvalidOperationException(
                    "The unit position did not wrap to the matching point across the world seam.");
            }
        }

        private static void ValidateNearestWrappedImage(
            PeriodicTerrainWorld world,
            Vector3 cameraPosition,
            Vector3 unitPosition,
            float expectedX)
        {
            Vector3 nearest = world.GetNearestWrappedPosition(cameraPosition, unitPosition);
            if (Mathf.Abs(nearest.x - expectedX) > 0.001f ||
                Mathf.Abs(nearest.x - cameraPosition.x) > world.WorldWidth * 0.5f)
            {
                throw new InvalidOperationException(
                    "The unit visual did not choose its nearest image across the world seam.");
            }
        }

        private static void InvokePrivate(object target, string methodName)
        {
            MethodInfo method = target.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (method == null)
                throw new InvalidOperationException($"Could not find {methodName} on {target.GetType().Name}.");

            method.Invoke(target, null);
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null)
                throw new InvalidOperationException(
                    $"Could not find {fieldName} on {target.GetType().Name}.");

            field.SetValue(target, value);
        }

        private static void ValidateNoiseSamples()
        {
            const float worldWidth = 256f;
            const float derivativeStep = 0.1f;
            const float heightTolerance = 0.0001f;
            const float derivativeTolerance = 0.001f;
            var noise = new PeriodicTerrainNoise(
                13579,
                worldWidth,
                3,
                4,
                0.5f,
                4f,
                18f,
                0f);
            var repeatedNoise = new PeriodicTerrainNoise(
                13579,
                worldWidth,
                3,
                4,
                0.5f,
                4f,
                18f,
                0f);
            float maximumHeightError = 0f;
            float maximumDerivativeError = 0f;
            bool foundLand = false;
            bool foundOcean = false;

            for (int row = -16; row <= 16; row++)
            {
                float z = row * 7.25f;
                float westHeight = noise.GetHeight(-worldWidth * 0.5f, z);
                float eastHeight = noise.GetHeight(worldWidth * 0.5f, z);
                float westSlope = (
                    noise.GetHeight(-worldWidth * 0.5f + derivativeStep, z) -
                    noise.GetHeight(-worldWidth * 0.5f - derivativeStep, z)) /
                    (derivativeStep * 2f);
                float eastSlope = (
                    noise.GetHeight(worldWidth * 0.5f + derivativeStep, z) -
                    noise.GetHeight(worldWidth * 0.5f - derivativeStep, z)) /
                    (derivativeStep * 2f);

                maximumHeightError = Mathf.Max(
                    maximumHeightError,
                    Mathf.Abs(westHeight - eastHeight));
                maximumDerivativeError = Mathf.Max(
                    maximumDerivativeError,
                    Mathf.Abs(westSlope - eastSlope));

                float sampleX = row * 11.5f;
                float sampleZ = row * 9.75f;
                float sampleHeight = noise.GetHeight(sampleX, sampleZ);
                if (Mathf.Abs(sampleHeight - repeatedNoise.GetHeight(sampleX, sampleZ)) >
                    heightTolerance)
                {
                    throw new InvalidOperationException(
                        "Terrain noise did not reproduce for an identical seed and coordinate.");
                }
            }

            for (int zIndex = 0; zIndex < 32; zIndex++)
            {
                for (int xIndex = 0; xIndex < 64; xIndex++)
                {
                    float x = -worldWidth * 0.5f + xIndex * (worldWidth / 64f);
                    float z = (zIndex - 16) * 8f;
                    float height = noise.GetHeight(x, z);
                    foundOcean |= height <= 0f;
                    foundLand |= height > 0f;
                }
            }

            if (maximumHeightError > heightTolerance)
            {
                throw new InvalidOperationException(
                    $"Terrain height seam exceeded tolerance: {maximumHeightError}.");
            }

            if (maximumDerivativeError > derivativeTolerance)
            {
                throw new InvalidOperationException(
                    $"Terrain slope seam exceeded tolerance: {maximumDerivativeError}.");
            }

            if (!foundLand || !foundOcean)
            {
                throw new InvalidOperationException(
                    "Terrain sample did not contain both land and ocean at the configured sea level.");
            }
        }

        private static Material LoadOrCreateOceanMaterial()
        {
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(OceanMaterialPath);
            if (existing != null)
                return existing;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");
            if (shader == null)
                throw new InvalidOperationException("Could not find a supported lit shader.");

            Material material = new Material(shader)
            {
                name = "M_PeriodicTerrain_Ocean"
            };
            Color oceanColor = new Color(0.055f, 0.28f, 0.42f, 1f);
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", oceanColor);
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", oceanColor);
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", 0.72f);
            if (material.HasProperty("_Metallic"))
                material.SetFloat("_Metallic", 0.05f);

            AssetDatabase.CreateAsset(material, OceanMaterialPath);
            return material;
        }

        private static void CreateLighting()
        {
            GameObject lightObject = new GameObject("Directional Light");
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            light.color = Color.white;
            lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        private static Camera CreateCamera()
        {
            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = new Vector3(0f, 60f, -28f);
            cameraObject.transform.rotation = Quaternion.Euler(65f, 0f, 0f);

            Camera camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 38f;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 500f;
            camera.backgroundColor = new Color(0.08f, 0.13f, 0.18f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            cameraObject.AddComponent<AudioListener>();
            cameraObject.AddComponent<PeriodicTerrainCameraController>();
            return camera;
        }

        private static PeriodicTerrainWorld CreateTerrainWorld(
            Camera camera,
            Material terrainMaterial,
            Material oceanMaterial)
        {
            GameObject worldObject = new GameObject("Periodic Terrain World");
            PeriodicTerrainWorld world = worldObject.AddComponent<PeriodicTerrainWorld>();
            SerializedObject serializedWorld = new SerializedObject(world);
            serializedWorld.FindProperty("targetCamera").objectReferenceValue = camera;
            serializedWorld.FindProperty("terrainMaterial").objectReferenceValue = terrainMaterial;
            serializedWorld.FindProperty("oceanMaterial").objectReferenceValue = oceanMaterial;
            serializedWorld.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject serializedCamera = new SerializedObject(
                camera.GetComponent<PeriodicTerrainCameraController>());
            serializedCamera.FindProperty("terrainWorld").objectReferenceValue = world;
            serializedCamera.ApplyModifiedPropertiesWithoutUndo();
            return world;
        }

        private static void ConfigureMovementPrototype(
            PeriodicTerrainWorld world,
            Material unitMaterial)
        {
            UnitData testUnitData = AssetDatabase.LoadAssetAtPath<UnitData>(TestUnitDataPath);
            if (testUnitData == null)
            {
                throw new InvalidOperationException(
                    $"Could not load the existing test unit data: {TestUnitDataPath}.");
            }

            PeriodicTerrainMovementPrototype prototype =
                world.GetComponent<PeriodicTerrainMovementPrototype>();
            if (prototype == null)
                prototype = world.gameObject.AddComponent<PeriodicTerrainMovementPrototype>();

            SerializedObject serializedPrototype = new SerializedObject(prototype);
            serializedPrototype.FindProperty("terrainWorld").objectReferenceValue = world;
            serializedPrototype.FindProperty("prototypeCamera").objectReferenceValue = Camera.main;
            serializedPrototype.FindProperty("testUnitData").objectReferenceValue = testUnitData;
            serializedPrototype.FindProperty("testUnitMaterial").objectReferenceValue = unitMaterial;
            serializedPrototype.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}

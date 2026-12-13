using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace TerraIncognita.World
{
    public sealed partial class ProceduralHexWorld
    {
        private const int WalkableNavArea = 0;
        private const int NotWalkableNavArea = 1;

        private NavMeshSurface navMeshSurface;
        private AsyncOperation pendingNavMeshUpdate;
        private int navMeshChunkVersion;
        private int bakedNavMeshChunkVersion = -1;
        private float lastNavMeshChunkChangeTime;
        private readonly List<CurvedRiverSegment> cachedRiverNavSegments = new List<CurvedRiverSegment>();

        public int RiverNavAreaIndex => Mathf.Clamp(riverNavAreaIndex, 0, 31);
        public int WetlandNavAreaIndex => Mathf.Clamp(wetlandNavAreaIndex, 0, 31);
        public int FordNavAreaIndex => Mathf.Clamp(fordNavAreaIndex, 0, 31);
        public int MountainPassNavAreaIndex => Mathf.Clamp(mountainPassNavAreaIndex, 0, 31);
        public int PolarIceNavAreaIndex => Mathf.Clamp(polarIceNavAreaIndex, 0, 31);
        public int WaterNavAreaIndex => Mathf.Clamp(waterNavAreaIndex, 0, 31);

        private sealed class NavMeshAreaMeshBuilder
        {
            public readonly int AreaIndex;
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<int> Triangles = new List<int>();

            public NavMeshAreaMeshBuilder(int areaIndex)
            {
                AreaIndex = areaIndex;
            }

            public void AddTriangle(Vector3 a, Vector3 b, Vector3 c)
            {
                int startIndex = Vertices.Count;
                Vertices.Add(a);
                Vertices.Add(b);
                Vertices.Add(c);
                Triangles.Add(startIndex);
                Triangles.Add(startIndex + 1);
                Triangles.Add(startIndex + 2);
            }

            public Mesh BuildMesh()
            {
                if (Vertices.Count == 0 || Triangles.Count == 0)
                    return null;

                var mesh = new Mesh
                {
                    name = $"NavMesh Area {AreaIndex}",
                    indexFormat = Vertices.Count > 65535
                        ? IndexFormat.UInt32
                        : IndexFormat.UInt16
                };
                mesh.SetVertices(Vertices);
                mesh.SetTriangles(Triangles, 0, false);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        private void OnDisable()
        {
            UnregisterEditorSceneViewForestRender();
            if (navMeshSurface != null)
            {
                navMeshSurface.RemoveData();
            }
        }

        private void OnDestroy()
        {
            ClearForestVegetation();
            ClearNavMeshState();
        }

        [ContextMenu("Rebuild NavMesh")]
        public void RebuildNavMesh()
        {
            if (generatedRoot == null)
                return;

            ApplyConfiguredNavMeshAreaCosts();
            BuildOrUpdateRuntimeNavMesh(synchronous: true);
        }

        private int ClassifyNavMeshArea(
            float height,
            float slopeDegrees,
            float ridge,
            TerrainFeatureWeights weights,
            bool isRiverChannel,
            bool isForestFootprint = false)
        {
            // 1. Canyons / mountain passes remain navigable corridors through mountains
            if (enableCanyonPasses &&
                weights.CanyonPass >= canyonPassNavThreshold &&
                height >= walkableSeaLevel &&
                slopeDegrees <= navMeshMaxWalkableSlope + 6f)
            {
                return Mathf.Clamp(mountainPassNavAreaIndex, 0, 31);
            }

            // 2. Fords & coastal shallows provide traversable wading crossings
            if (bakeFordNavArea && enableFordsAndShallows && weights.Ford >= fordNavThreshold)
            {
                return Mathf.Clamp(fordNavAreaIndex, 0, 31);
            }

            // 3. Ocean, coast water, and inland lakes below sea level belong to Naval/Water area
            //    (except where floating polar icebergs block naval traffic).
            if (height < walkableSeaLevel)
            {
                if (enablePolarGlaciers && weights.PolarGlacier >= polarGlacierNavThreshold)
                {
                    return polarGlaciersWalkable
                        ? Mathf.Clamp(polarIceNavAreaIndex, 0, 31)
                        : NotWalkableNavArea;
                }
                return Mathf.Clamp(waterNavAreaIndex, 0, 31);
            }

            // 4. Rivers get their own dedicated NavMeshArea so units can selectively
            //    cross or be blocked by rivers via NavMeshAgent.areaMask (Fords override above).
            if (isRiverChannel)
            {
                return riversRequireFords
                    ? NotWalkableNavArea
                    : Mathf.Clamp(riverNavAreaIndex, 0, 31);
            }

            // 5. Mountain ranges and steep rocky mountain peaks act as movement obstacles,
            //    while flat inland plains and plateau tops remain fully walkable.
            bool isMountainRangeObstacle = enableMountainRanges &&
                                           weights.MountainRange >= mountainNavObstacleThreshold;
            bool isHighRidgePeak = height >= mountainObstacleMinHeight && ridge >= mountainRidgeStart;
            if (isMountainRangeObstacle || isHighRidgePeak || slopeDegrees >= mountainObstacleSlope)
            {
                return NotWalkableNavArea;
            }

            // 6. Steep coastal cliff drops block shoreline traversal while keeping flat headland tops walkable
            CoastalGenerationSettings coastalCfg = GetCoastalSettings();
            if (coastalCfg.enableCoastalCliffs &&
                weights.CoastalCliff >= coastalCfg.cliffNavBlockThreshold &&
                slopeDegrees >= coastalCfg.cliffNavBlockMinSlope &&
                height <= walkableSeaLevel + coastalCfg.cliffNavFaceBandMaxHeight)
            {
                return NotWalkableNavArea;
            }

            // 7. Static forest vegetation obstacles / slow-movement woodland areas
            //    (When ForestNavMeshMode.NavMeshObstacles is selected, terrain stays walkable
            //     underneath so dynamic carving NavMeshObstacles can be removed at runtime.)
            if (isForestFootprint)
            {
                ForestVegetationSettings forestCfg = GetForestSettings();
                if (forestCfg.forestNavMeshMode == ForestNavMeshMode.StaticBakeBlock)
                    return NotWalkableNavArea;
                if (forestCfg.forestNavMeshMode == ForestNavMeshMode.SlowMovementArea)
                    return Mathf.Clamp(forestCfg.forestNavAreaIndex, 0, 31);
            }

            // 8. Wetlands / marshes are walkable with higher pathing cost and slower movement
            if (enableWetlands && weights.Wetland >= wetlandNavThreshold)
            {
                return Mathf.Clamp(wetlandNavAreaIndex, 0, 31);
            }

            return WalkableNavArea;
        }

        private bool IsPointInRiverNavChannel(
            float worldX,
            float worldZ,
            IList<CurvedRiverSegment> riverSegments)
        {
            if (riverSegments == null || riverSegments.Count == 0)
                return false;

            float wrappedWorldX =
                Mathf.Repeat(worldX + worldWidth * 0.5f, worldWidth) -
                worldWidth * 0.5f;
            float widthMult = Mathf.Max(0.5f, riverNavWidthMultiplier);
            float minHalfWidth = Mathf.Max(0.03f, riverNavMinHalfWidth) * tileRadius;
            float maxSearchPad = Mathf.Max(minHalfWidth, tileRadius * 0.35f) * 1.5f;

            for (int i = 0; i < riverSegments.Count; i++)
            {
                CurvedRiverSegment seg = riverSegments[i];
                if (worldZ < seg.MinZ - maxSearchPad || worldZ > seg.MaxZ + maxSearchPad)
                    continue;

                float segMidX = (seg.Start.x + seg.End.x) * 0.5f;
                float shiftX = Mathf.Round((wrappedWorldX - segMidX) / worldWidth) * worldWidth;
                float localX = wrappedWorldX - shiftX;
                if (localX < seg.MinX - maxSearchPad || localX > seg.MaxX + maxSearchPad)
                    continue;

                float riverHalfWidth = Mathf.Max(seg.HalfWidth * widthMult, minHalfWidth);
                float dist = DistanceToRiverSegment(new Vector2(localX, worldZ), seg.Start, seg.End);
                if (dist <= riverHalfWidth)
                    return true;
            }

            return false;
        }

        private readonly Vector3[] clipInput = new Vector3[8];
        private readonly Vector3[] clipOutput = new Vector3[8];

        private static int ClipAboveSeaLevel(
            Vector3[] input,
            int inputCount,
            Vector3[] output,
            float seaLevel)
        {
            int outputCount = 0;
            Vector3 previous = input[inputCount - 1];
            bool previousIsLand = previous.y > seaLevel;

            for (int index = 0; index < inputCount; index++)
            {
                Vector3 current = input[index];
                bool currentIsLand = current.y > seaLevel;

                if (currentIsLand != previousIsLand)
                {
                    float interpolation = Mathf.Clamp01(
                        (seaLevel - previous.y) /
                        (current.y - previous.y));
                    output[outputCount++] = Vector3.Lerp(previous, current, interpolation);
                }

                if (currentIsLand)
                    output[outputCount++] = current;

                previous = current;
                previousIsLand = currentIsLand;
            }

            return outputCount;
        }

        private static int ClipBelowSeaLevel(
            Vector3[] input,
            int inputCount,
            Vector3[] output,
            float seaLevel)
        {
            int outputCount = 0;
            Vector3 previous = input[inputCount - 1];
            bool previousIsWater = previous.y <= seaLevel;

            for (int index = 0; index < inputCount; index++)
            {
                Vector3 current = input[index];
                bool currentIsWater = current.y <= seaLevel;

                if (currentIsWater != previousIsWater)
                {
                    float interpolation = Mathf.Clamp01(
                        (seaLevel - previous.y) /
                        (current.y - previous.y));
                    output[outputCount++] = Vector3.Lerp(previous, current, interpolation);
                }

                if (currentIsWater)
                    output[outputCount++] = current;

                previous = current;
                previousIsWater = currentIsWater;
            }

            return outputCount;
        }

        private void AddNavMeshAreaLayers(
            List<MeshLayer> layers,
            Mesh terrainMesh,
            List<CurvedRiverSegment> curvedRiverSegments)
        {
            cachedRiverNavSegments.Clear();
            if (curvedRiverSegments != null && curvedRiverSegments.Count > 0)
                cachedRiverNavSegments.AddRange(curvedRiverSegments);

            if ((!generateTerrainColliders && !autoBuildNavMesh) || terrainMesh == null)
                return;

            Vector3[] vertices = terrainMesh.vertices;
            int[] triangles = terrainMesh.GetTriangles(0);
            var surfaceData = new List<Vector4>();
            terrainMesh.GetUVs(3, surfaceData);
            bool hasSurfaceData = surfaceData.Count == vertices.Length;
            var builders = new Dictionary<int, NavMeshAreaMeshBuilder>();

            for (int i = 0; i < triangles.Length; i += 3)
            {
                int i0 = triangles[i];
                int i1 = triangles[i + 1];
                int i2 = triangles[i + 2];
                Vector3 v0 = vertices[i0];
                Vector3 v1 = vertices[i1];
                Vector3 v2 = vertices[i2];
                Vector3 centroid = (v0 + v1 + v2) / 3f;

                Vector3 faceNormal = Vector3.Cross(v1 - v0, v2 - v0);
                float slopeDegrees = faceNormal.sqrMagnitude > 0.0000001f
                    ? Vector3.Angle(faceNormal.normalized, Vector3.up)
                    : 0f;

                float ridge = hasSurfaceData
                    ? (surfaceData[i0].x + surfaceData[i1].x + surfaceData[i2].x) / 3f
                    : 0f;

                TerrainFeatureWeights weights = SampleTerrainFeatureWeights(centroid.x, centroid.z);

                clipInput[0] = v0;
                clipInput[1] = v1;
                clipInput[2] = v2;

                // 1. Land portion (exact sea-level clipped above seaLevel)
                int landCount = ClipAboveSeaLevel(clipInput, 3, clipOutput, walkableSeaLevel);
                if (landCount >= 3)
                {
                    bool isForestFootprint = IsPointInForestNavFootprint(centroid.x, centroid.z);
                    int landArea = ClassifyNavMeshArea(
                        Mathf.Max(centroid.y, walkableSeaLevel),
                        slopeDegrees,
                        ridge,
                        weights,
                        false,
                        isForestFootprint);

                    if (!builders.TryGetValue(landArea, out NavMeshAreaMeshBuilder landBuilder))
                    {
                        landBuilder = new NavMeshAreaMeshBuilder(landArea);
                        builders.Add(landArea, landBuilder);
                    }

                    for (int tri = 1; tri < landCount - 1; tri++)
                    {
                        landBuilder.AddTriangle(clipOutput[0], clipOutput[tri], clipOutput[tri + 1]);
                    }
                }

                // 2. Water / Naval portion (exact sea-level clipped below seaLevel, flattened onto
                //    y = walkableSeaLevel so Land and Water share exact shoreline vertices seamlessly)
                int waterCount = ClipBelowSeaLevel(clipInput, 3, clipOutput, walkableSeaLevel);
                if (waterCount >= 3)
                {
                    int waterArea;
                    if (bakeFordNavArea && enableFordsAndShallows && weights.Ford >= fordNavThreshold)
                    {
                        waterArea = Mathf.Clamp(fordNavAreaIndex, 0, 31);
                    }
                    else if (enablePolarGlaciers && weights.PolarGlacier >= polarGlacierNavThreshold)
                    {
                        waterArea = polarGlaciersWalkable
                            ? Mathf.Clamp(polarIceNavAreaIndex, 0, 31)
                            : NotWalkableNavArea;
                    }
                    else
                    {
                        waterArea = Mathf.Clamp(waterNavAreaIndex, 0, 31);
                    }

                    if (!builders.TryGetValue(waterArea, out NavMeshAreaMeshBuilder waterBuilder))
                    {
                        waterBuilder = new NavMeshAreaMeshBuilder(waterArea);
                        builders.Add(waterArea, waterBuilder);
                    }

                    for (int p = 0; p < waterCount; p++)
                    {
                        Vector3 pt = clipOutput[p];
                        pt.y = walkableSeaLevel;
                        clipOutput[p] = pt;
                    }

                    for (int tri = 1; tri < waterCount - 1; tri++)
                    {
                        waterBuilder.AddTriangle(clipOutput[0], clipOutput[tri], clipOutput[tri + 1]);
                    }
                }
            }

            // Build an exact-width NavMesh ribbon along rivers (skipping Fords so all units can cross at Fords)
            if (cachedRiverNavSegments.Count > 0)
            {
                int riverArea = riversRequireFords
                    ? NotWalkableNavArea
                    : Mathf.Clamp(riverNavAreaIndex, 0, 31);
                BuildRiverNavMeshRibbon(builders, riverArea);
            }

            foreach (KeyValuePair<int, NavMeshAreaMeshBuilder> entry in builders)
            {
                Mesh areaMesh = entry.Value.BuildMesh();
                if (areaMesh == null)
                    continue;

                generatedMeshes.Add(areaMesh);
                layers.Add(new MeshLayer(
                    $"NavMesh Area {entry.Key}",
                    areaMesh,
                    null,
                    false,
                    false,
                    isNavMeshColliderOnly: true,
                    navMeshAreaIndex: entry.Key));
            }
        }

        private void BuildRiverNavMeshRibbon(
            Dictionary<int, NavMeshAreaMeshBuilder> builders,
            int riverAreaIndex)
        {
            if (!builders.TryGetValue(riverAreaIndex, out NavMeshAreaMeshBuilder riverBuilder))
            {
                riverBuilder = new NavMeshAreaMeshBuilder(riverAreaIndex);
                builders.Add(riverAreaIndex, riverBuilder);
            }

            float widthMult = Mathf.Max(0.5f, riverNavWidthMultiplier);
            float minHalfWidth = Mathf.Max(0.03f, riverNavMinHalfWidth) * tileRadius;
            float surfaceLift = Mathf.Max(0.025f, riverLandSurfaceOffset + 0.015f);

            for (int i = 0; i < cachedRiverNavSegments.Count; i++)
            {
                CurvedRiverSegment seg = cachedRiverNavSegments[i];
                Vector2 mid = (seg.Start + seg.End) * 0.5f;

                // Skip river segments on Fords so all units can cross at Fords
                TerrainFeatureWeights midWeights = SampleTerrainFeatureWeights(mid.x, mid.y);
                if (bakeFordNavArea && enableFordsAndShallows && midWeights.Ford >= fordNavThreshold)
                    continue;

                float midHeight = GetSurfaceHeight(mid.x, mid.y);
                if (midHeight < walkableSeaLevel)
                    continue;

                Vector2 dir = seg.End - seg.Start;
                float length = dir.magnitude;
                if (length < 0.001f)
                    continue;

                dir /= length;
                Vector2 perp = new Vector2(-dir.y, dir.x);
                float halfWidth = Mathf.Max(seg.HalfWidth * widthMult, minHalfWidth);

                // Slightly extend ends to seal micro-seams between consecutive curved segments
                Vector2 start2D = seg.Start - dir * (halfWidth * 0.35f);
                Vector2 end2D = seg.End + dir * (halfWidth * 0.35f);

                Vector2 sL = start2D - perp * halfWidth;
                Vector2 sR = start2D + perp * halfWidth;
                Vector2 eL = end2D - perp * halfWidth;
                Vector2 eR = end2D + perp * halfWidth;

                Vector3 v0 = new Vector3(sL.x, Mathf.Max(walkableSeaLevel, GetSurfaceHeight(sL.x, sL.y)) + surfaceLift, sL.y);
                Vector3 v1 = new Vector3(sR.x, Mathf.Max(walkableSeaLevel, GetSurfaceHeight(sR.x, sR.y)) + surfaceLift, sR.y);
                Vector3 v2 = new Vector3(eL.x, Mathf.Max(walkableSeaLevel, GetSurfaceHeight(eL.x, eL.y)) + surfaceLift, eL.y);
                Vector3 v3 = new Vector3(eR.x, Mathf.Max(walkableSeaLevel, GetSurfaceHeight(eR.x, eR.y)) + surfaceLift, eR.y);

                // Upward-facing quad (+Y normal in Unity left-handed coordinates)
                riverBuilder.AddTriangle(v0, v1, v2);
                riverBuilder.AddTriangle(v1, v3, v2);
            }
        }

        private void AttachNavMeshColliderLayer(GameObject layerObject, Mesh mesh, int areaIndex)
        {
            MeshCollider collider = layerObject.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;

            NavMeshModifier modifier = layerObject.AddComponent<NavMeshModifier>();
            modifier.overrideArea = true;
            modifier.area = Mathf.Clamp(areaIndex, 0, 31);
            modifier.ignoreFromBuild = false;
        }

        private void NotifyChunksChangedForNavMesh()
        {
            if (!autoBuildNavMesh)
                return;

            navMeshChunkVersion++;
            lastNavMeshChunkChangeTime = Time.time;
        }

        private void ScheduleNavMeshRebuild(bool immediate)
        {
            if (!autoBuildNavMesh || generatedRoot == null)
                return;

            ApplyConfiguredNavMeshAreaCosts();
            navMeshChunkVersion++;
            lastNavMeshChunkChangeTime = Time.time;
            if (immediate || !Application.isPlaying)
            {
                BuildOrUpdateRuntimeNavMesh(synchronous: true);
            }
        }

        private void UpdateNavMeshIfNeeded()
        {
            if (!autoBuildNavMesh || generatedRoot == null)
                return;

            if (pendingNavMeshUpdate != null)
            {
                if (pendingNavMeshUpdate.isDone)
                    pendingNavMeshUpdate = null;
                else
                    return;
            }

            if (navMeshChunkVersion == bakedNavMeshChunkVersion)
                return;

            if (Time.time < lastNavMeshChunkChangeTime + Mathf.Max(0f, navMeshRebuildDelay))
                return;

            BuildOrUpdateRuntimeNavMesh(synchronous: false);
        }

        private void ApplyConfiguredNavMeshAreaCosts()
        {
            if (!applyNavMeshAreaCosts)
                return;

            SetAreaCostSafe(wetlandNavAreaIndex, wetlandNavAreaCost);
            SetAreaCostSafe(fordNavAreaIndex, fordNavAreaCost);
            SetAreaCostSafe(mountainPassNavAreaIndex, mountainPassNavAreaCost);
            SetAreaCostSafe(polarIceNavAreaIndex, polarIceNavAreaCost);
            SetAreaCostSafe(riverNavAreaIndex, riverNavAreaCost);
            SetAreaCostSafe(waterNavAreaIndex, waterNavAreaCost);
            ForestVegetationSettings forestCfg = GetForestSettings();
            if (forestCfg.forestNavMeshMode == ForestNavMeshMode.SlowMovementArea)
                SetAreaCostSafe(forestCfg.forestNavAreaIndex, forestCfg.forestNavAreaCost);
        }

        private static void SetAreaCostSafe(int areaIndex, float cost)
        {
            if (areaIndex < 0 || areaIndex > 31)
                return;

            NavMesh.SetAreaCost(areaIndex, Mathf.Max(1f, cost));
        }

        private NavMeshSurface EnsureNavMeshSurface()
        {
            if (navMeshSurface == null)
                navMeshSurface = GetComponent<NavMeshSurface>();
            if (navMeshSurface == null)
                navMeshSurface = gameObject.AddComponent<NavMeshSurface>();

            navMeshSurface.agentTypeID = 0;
            navMeshSurface.collectObjects = CollectObjects.Children;
            navMeshSurface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            navMeshSurface.layerMask = ~(1 << 2);
            navMeshSurface.ignoreNavMeshAgent = true;
            navMeshSurface.defaultArea = WalkableNavArea;
            return navMeshSurface;
        }

        private NavMeshBuildSettings GetConfiguredNavMeshBuildSettings(NavMeshSurface surface)
        {
            NavMeshBuildSettings settings = surface.GetBuildSettings();
            if (overrideNavMeshBuildSettings)
            {
                settings.agentRadius = Mathf.Max(0.05f, navMeshAgentRadius);
                settings.agentHeight = Mathf.Max(0.5f, navMeshAgentHeight);
                settings.agentSlope = Mathf.Clamp(navMeshMaxWalkableSlope, 1f, 60f);
                settings.agentClimb = Mathf.Max(0.05f, navMeshMaxStepHeight);
                settings.overrideVoxelSize = true;
                settings.voxelSize = Mathf.Clamp(navMeshVoxelSize, 0.04f, 0.25f);
            }
            return settings;
        }

        private void BuildOrUpdateRuntimeNavMesh(bool synchronous)
        {
            if (generatedRoot == null)
                return;

            // Ensure newly instantiated chunk MeshColliders have up-to-date world transforms
            Physics.SyncTransforms();

            NavMeshSurface surface = EnsureNavMeshSurface();
            NavMeshBuildSettings buildSettings = GetConfiguredNavMeshBuildSettings(surface);

            var markups = new List<NavMeshBuildMarkup>();
            NavMeshModifier[] modifiers = generatedRoot.GetComponentsInChildren<NavMeshModifier>(false);
            for (int i = 0; i < modifiers.Length; i++)
            {
                NavMeshModifier modifier = modifiers[i];
                if (!modifier.enabled)
                    continue;

                markups.Add(new NavMeshBuildMarkup
                {
                    root = modifier.transform,
                    overrideArea = modifier.overrideArea,
                    area = modifier.area,
                    ignoreFromBuild = modifier.ignoreFromBuild
                });
            }

            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(
                generatedRoot,
                surface.layerMask,
                NavMeshCollectGeometry.PhysicsColliders,
                WalkableNavArea,
                markups,
                sources);

            if (sources.Count == 0)
                return;

            Bounds bounds = CalculateLoadedChunksBounds();
            if (surface.navMeshData == null)
            {
                surface.navMeshData = new NavMeshData(buildSettings.agentTypeID);
                surface.AddData();
            }

            int versionToBake = navMeshChunkVersion;
            if (synchronous || !Application.isPlaying)
            {
                NavMeshBuilder.UpdateNavMeshData(
                    surface.navMeshData,
                    buildSettings,
                    sources,
                    bounds);
                pendingNavMeshUpdate = null;
                bakedNavMeshChunkVersion = versionToBake;
            }
            else
            {
                pendingNavMeshUpdate = NavMeshBuilder.UpdateNavMeshDataAsync(
                    surface.navMeshData,
                    buildSettings,
                    sources,
                    bounds);
                if (pendingNavMeshUpdate != null)
                {
                    bakedNavMeshChunkVersion = versionToBake;
                }
            }
        }

        private Bounds CalculateLoadedChunksBounds()
        {
            bool hasBounds = false;
            Bounds bounds = new Bounds(transform.position, new Vector3(worldWidth, 24f, mapDepth));
            foreach (GameObject chunk in loadedChunks.Values)
            {
                if (chunk == null)
                    continue;

                MeshCollider[] colliders = chunk.GetComponentsInChildren<MeshCollider>(false);
                for (int i = 0; i < colliders.Length; i++)
                {
                    if (colliders[i].sharedMesh == null)
                        continue;

                    if (!hasBounds)
                    {
                        bounds = colliders[i].bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        bounds.Encapsulate(colliders[i].bounds);
                    }
                }
            }

            bounds.Expand(new Vector3(4f, 8f, 4f));
            return bounds;
        }

        private void ClearNavMeshState()
        {
            cachedRiverNavSegments.Clear();
            pendingNavMeshUpdate = null;
            navMeshChunkVersion = 0;
            bakedNavMeshChunkVersion = -1;
            if (navMeshSurface != null)
            {
                navMeshSurface.RemoveData();
                if (navMeshSurface.navMeshData != null)
                {
                    DestroyOwnedObject(navMeshSurface.navMeshData);
                    navMeshSurface.navMeshData = null;
                }
            }
        }
    }
}

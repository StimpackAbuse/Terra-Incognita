using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace TerraIncognita.World
{
    public sealed partial class ProceduralHexWorld
    {
        private const int MaxInstancesPerBatch = 1023;

        private sealed class TreeSubMeshPart
        {
            public readonly Mesh Mesh;
            public readonly int SubMeshIndex;
            public readonly Material Material;
            public readonly Matrix4x4 LocalToRoot;
            public readonly bool IsIdentityLocal;

            public TreeSubMeshPart(
                Mesh mesh,
                int subMeshIndex,
                Material material,
                Matrix4x4 localToRoot)
            {
                Mesh = mesh;
                SubMeshIndex = subMeshIndex;
                Material = material;
                LocalToRoot = localToRoot;
                IsIdentityLocal = IsMatrixIdentity(localToRoot);
            }
        }

        private sealed class TreeLodLevel
        {
            public readonly TreeSubMeshPart[] Parts;

            public TreeLodLevel(TreeSubMeshPart[] parts)
            {
                Parts = parts;
            }
        }

        private sealed class TreePrefabRenderData
        {
            public readonly GameObject SourcePrefab;
            public readonly TreeLodLevel[] LodLevels;
            public readonly float NativeMinY;
            public readonly float NativeHeight;

            public TreePrefabRenderData(
                GameObject sourcePrefab,
                TreeLodLevel[] lodLevels,
                float nativeMinY,
                float nativeHeight)
            {
                SourcePrefab = sourcePrefab;
                LodLevels = lodLevels;
                NativeMinY = nativeMinY;
                NativeHeight = nativeHeight;
            }
        }

        private readonly struct PlacedTreeInstance
        {
            public readonly int PrefabIndex;
            public readonly Matrix4x4 RootMatrix;
            public readonly Vector3 SurfacePosition;
            public readonly float EstimatedHeight;
            public readonly float EstimatedRadius;

            public PlacedTreeInstance(
                int prefabIndex,
                Matrix4x4 rootMatrix,
                Vector3 surfacePosition,
                float estimatedHeight,
                float estimatedRadius)
            {
                PrefabIndex = prefabIndex;
                RootMatrix = rootMatrix;
                SurfacePosition = surfacePosition;
                EstimatedHeight = estimatedHeight;
                EstimatedRadius = estimatedRadius;
            }
        }

        private readonly struct ForestNavObstacleDesc
        {
            public readonly Vector3 Center;
            public readonly Vector3 BoxSize;
            public readonly float CapsuleRadius;
            public readonly float CapsuleHeight;
            public readonly bool IsCapsule;

            public ForestNavObstacleDesc(
                Vector3 center,
                Vector3 boxSize,
                float capsuleRadius,
                float capsuleHeight,
                bool isCapsule)
            {
                Center = center;
                BoxSize = boxSize;
                CapsuleRadius = capsuleRadius;
                CapsuleHeight = capsuleHeight;
                IsCapsule = isCapsule;
            }
        }

        private sealed class TreePartBatch
        {
            public readonly int PrefabIndex;
            public readonly int LodIndex;
            public readonly int PartIndex;
            public readonly List<Matrix4x4[]> Batches;

            public TreePartBatch(int prefabIndex, int lodIndex, int partIndex, List<Matrix4x4[]> batches)
            {
                PrefabIndex = prefabIndex;
                LodIndex = lodIndex;
                PartIndex = partIndex;
                Batches = batches;
            }
        }

        private sealed class ChunkForestData
        {
            public readonly Bounds LocalBounds;
            public readonly Dictionary<int, List<Matrix4x4[]>> PrefabRootBatches;
            public readonly List<TreePartBatch> NonIdentityPartBatches;
            public readonly ForestNavObstacleDesc[] NavObstacles;

            public ChunkForestData(
                Bounds localBounds,
                Dictionary<int, List<Matrix4x4[]>> prefabRootBatches,
                List<TreePartBatch> nonIdentityPartBatches,
                ForestNavObstacleDesc[] navObstacles)
            {
                LocalBounds = localBounds;
                PrefabRootBatches = prefabRootBatches;
                NonIdentityPartBatches = nonIdentityPartBatches;
                NavObstacles = navObstacles;
            }
        }

        private sealed class WrappedChunkForestCache
        {
            public readonly Bounds WorldBounds;
            public readonly Dictionary<int, List<Matrix4x4[]>> PrefabRootBatches;
            public readonly List<TreePartBatch> NonIdentityPartBatches;

            public WrappedChunkForestCache(
                Bounds worldBounds,
                Dictionary<int, List<Matrix4x4[]>> prefabRootBatches,
                List<TreePartBatch> nonIdentityPartBatches)
            {
                WorldBounds = worldBounds;
                PrefabRootBatches = prefabRootBatches;
                NonIdentityPartBatches = nonIdentityPartBatches;
            }
        }

        private readonly struct SpatialTreePoint
        {
            public readonly float X;
            public readonly float Z;
            public readonly float Spacing;
            public readonly float CanopyRadius;

            public SpatialTreePoint(float x, float z, float spacing, float canopyRadius)
            {
                X = x;
                Z = z;
                Spacing = spacing;
                CanopyRadius = canopyRadius;
            }
        }

        private readonly List<TreePrefabRenderData> compiledTreePrefabs = new List<TreePrefabRenderData>();
        private readonly Dictionary<ForestBiomeCategory, int[]> biomePrefabIndices =
            new Dictionary<ForestBiomeCategory, int[]>();
        private readonly Dictionary<int, int> snowVariantPrefabIndices = new Dictionary<int, int>();
        private readonly Dictionary<Vector2Int, ChunkForestData> chunkForestData =
            new Dictionary<Vector2Int, ChunkForestData>();
        private readonly Dictionary<Vector2Int, List<PlacedTreeInstance>> chunkPlacedTrees =
            new Dictionary<Vector2Int, List<PlacedTreeInstance>>();
        private readonly Dictionary<Vector3Int, WrappedChunkForestCache> loadedWrappedForestCaches =
            new Dictionary<Vector3Int, WrappedChunkForestCache>();
        private readonly Dictionary<Vector3Int, GameObject> loadedChunkObstacleRoots =
            new Dictionary<Vector3Int, GameObject>();
        private readonly Plane[] forestFrustumPlanes = new Plane[6];
        private Dictionary<Vector2Int, List<SpatialTreePoint>> forestNavSpatialGrid;
        private int forestNavGridCols;
        private float forestNavCellSize;
        private int totalForestTreeCount;
        private bool hasActiveForestVegetation;

        public int TotalForestTreeCount => totalForestTreeCount;
        public bool HasActiveForestVegetation => hasActiveForestVegetation;

#if UNITY_EDITOR
        private bool isRegisteredForSceneViewForestRender;
#endif

        private ForestVegetationSettings GetForestSettings()
        {
            if (forestSettings == null)
                forestSettings = new ForestVegetationSettings();
            return forestSettings;
        }

        private bool ShouldRenderPlaceholderForestMarkers()
        {
            ForestVegetationSettings cfg = GetForestSettings();
            if (cfg.showPlaceholderForestMarkers)
                return true;

            if (!cfg.enableForestVegetation)
                return true;

            return !cfg.HasAnyPrefabsAssigned();
        }

        private void ClearForestVegetation()
        {
            compiledTreePrefabs.Clear();
            biomePrefabIndices.Clear();
            snowVariantPrefabIndices.Clear();
            chunkForestData.Clear();
            chunkPlacedTrees.Clear();
            loadedWrappedForestCaches.Clear();
            foreach (GameObject obstacleRoot in loadedChunkObstacleRoots.Values)
            {
                if (obstacleRoot != null)
                    DestroyOwnedObject(obstacleRoot);
            }
            loadedChunkObstacleRoots.Clear();
            forestNavSpatialGrid = null;
            forestNavGridCols = 0;
            forestNavCellSize = 0f;
            totalForestTreeCount = 0;
            hasActiveForestVegetation = false;
            UnregisterEditorSceneViewForestRender();
        }

        private bool IsPointInForestNavFootprint(float worldX, float worldZ)
        {
            ForestVegetationSettings cfg = GetForestSettings();
            if (!hasActiveForestVegetation ||
                (cfg.forestNavMeshMode != ForestNavMeshMode.StaticBakeBlock &&
                 cfg.forestNavMeshMode != ForestNavMeshMode.SlowMovementArea) ||
                forestNavSpatialGrid == null ||
                forestNavSpatialGrid.Count == 0 ||
                forestNavGridCols <= 0 ||
                forestNavCellSize <= 0.0001f)
            {
                return false;
            }

            float footprintRadius = Mathf.Max(0.05f, cfg.forestNavFootprintRadiusInTileRadii * tileRadius);
            float footprintRadiusSq = footprintRadius * footprintRadius;
            float wrappedX = WrapCanonicalX(worldX);

            int cellX = Mathf.FloorToInt((wrappedX + worldWidth * 0.5f) / forestNavCellSize) % forestNavGridCols;
            if (cellX < 0)
                cellX += forestNavGridCols;
            int cellZ = Mathf.FloorToInt((worldZ + mapDepth * 0.5f) / forestNavCellSize);

            int searchRange = Mathf.Max(1, Mathf.CeilToInt(footprintRadius / forestNavCellSize));
            for (int dz = -searchRange; dz <= searchRange; dz++)
            {
                int nz = cellZ + dz;
                for (int dx = -searchRange; dx <= searchRange; dx++)
                {
                    int nx = (cellX + dx) % forestNavGridCols;
                    if (nx < 0)
                        nx += forestNavGridCols;

                    if (!forestNavSpatialGrid.TryGetValue(new Vector2Int(nx, nz), out List<SpatialTreePoint> bucket))
                        continue;

                    for (int i = 0; i < bucket.Count; i++)
                    {
                        SpatialTreePoint pt = bucket[i];
                        float deltaX = WrappedDeltaX(wrappedX, pt.X, worldWidth);
                        float deltaZ = worldZ - pt.Z;
                        if (deltaX * deltaX + deltaZ * deltaZ <= footprintRadiusSq)
                            return true;
                    }
                }
            }

            return false;
        }

        private void OnForestChunkLoaded(Vector3Int key)
        {
            if (!hasActiveForestVegetation)
                return;

            var canonicalKey = new Vector2Int(key.y, key.z);
            if (!chunkForestData.TryGetValue(canonicalKey, out ChunkForestData canonicalData))
                return;

            if (key.x != 0)
            {
                float offsetX = key.x * worldWidth;
                Bounds wrappedBounds = canonicalData.LocalBounds;
                wrappedBounds.center += Vector3.right * offsetX;

                var wrappedRootBatches = new Dictionary<int, List<Matrix4x4[]>>(canonicalData.PrefabRootBatches.Count);
                foreach (KeyValuePair<int, List<Matrix4x4[]>> entry in canonicalData.PrefabRootBatches)
                {
                    wrappedRootBatches.Add(entry.Key, ShiftBatchesX(entry.Value, offsetX));
                }

                var wrappedNonIdentityBatches = new List<TreePartBatch>(canonicalData.NonIdentityPartBatches.Count);
                for (int i = 0; i < canonicalData.NonIdentityPartBatches.Count; i++)
                {
                    TreePartBatch src = canonicalData.NonIdentityPartBatches[i];
                    wrappedNonIdentityBatches.Add(new TreePartBatch(
                        src.PrefabIndex,
                        src.LodIndex,
                        src.PartIndex,
                        ShiftBatchesX(src.Batches, offsetX)));
                }

                loadedWrappedForestCaches[key] = new WrappedChunkForestCache(
                    wrappedBounds,
                    wrappedRootBatches,
                    wrappedNonIdentityBatches);
            }

            RebuildLoadedChunkForestObstacles(key, canonicalData);
        }

        private void OnForestChunkUnloaded(Vector3Int key)
        {
            loadedWrappedForestCaches.Remove(key);
            loadedChunkObstacleRoots.Remove(key);
        }

        /// <summary>
        /// Dynamically removes all forest trees within <paramref name="radius"/> of <paramref name="worldPosition"/>,
        /// updating GPU-instanced rendering and un-carving the affected NavMeshObstacles so the cleared ground
        /// immediately becomes walkable.
        /// </summary>
        public int RemoveForestInRadius(Vector3 worldPosition, float radius)
        {
            if (!hasActiveForestVegetation || radius <= 0.001f || chunkPlacedTrees.Count == 0)
                return 0;

            float wrappedCenterX = WrapCanonicalX(worldPosition.x);
            float centerZ = worldPosition.z;
            float radiusSq = radius * radius;
            var affectedChunks = new List<Vector2Int>();
            int removedTotal = 0;

            foreach (KeyValuePair<Vector2Int, List<PlacedTreeInstance>> entry in chunkPlacedTrees)
            {
                Vector2Int chunkKey = entry.Key;
                List<PlacedTreeInstance> list = entry.Value;
                if (list.Count == 0)
                    continue;

                // Quick chunk AABB reject (periodic in X)
                float chunkMinX = -worldWidth * 0.5f + chunkKey.x * actualChunkWidth;
                float chunkCenterX = chunkMinX + actualChunkWidth * 0.5f;
                float chunkMinZ = -mapDepth * 0.5f + chunkKey.y * actualChunkDepth;
                float chunkCenterZ = chunkMinZ + actualChunkDepth * 0.5f;
                if (Mathf.Abs(WrappedDeltaX(wrappedCenterX, chunkCenterX, worldWidth)) > actualChunkWidth * 0.5f + radius + 1f ||
                    Mathf.Abs(centerZ - chunkCenterZ) > actualChunkDepth * 0.5f + radius + 1f)
                {
                    continue;
                }

                int removedInChunk = 0;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    Vector3 pos = list[i].SurfacePosition;
                    float dx = WrappedDeltaX(pos.x, wrappedCenterX, worldWidth);
                    float dz = pos.z - centerZ;
                    if (dx * dx + dz * dz <= radiusSq)
                    {
                        list.RemoveAt(i);
                        removedInChunk++;
                    }
                }

                if (removedInChunk > 0)
                {
                    removedTotal += removedInChunk;
                    affectedChunks.Add(chunkKey);
                }
            }

            if (removedTotal == 0)
                return 0;

            totalForestTreeCount = Mathf.Max(0, totalForestTreeCount - removedTotal);
            ForestVegetationSettings cfg = GetForestSettings();

            for (int i = 0; i < affectedChunks.Count; i++)
            {
                Vector2Int chunkKey = affectedChunks[i];
                List<PlacedTreeInstance> remaining = chunkPlacedTrees[chunkKey];

                if (remaining.Count == 0)
                {
                    chunkForestData.Remove(chunkKey);
                }
                else
                {
                    chunkForestData[chunkKey] = BuildSingleChunkForestData(remaining, cfg);
                }

                // Refresh all currently loaded chunk copies (canonical + wrapped) for this chunkKey
                foreach (Vector3Int loadedKey in loadedChunks.Keys)
                {
                    if (loadedKey.y != chunkKey.x || loadedKey.z != chunkKey.y)
                        continue;

                    if (remaining.Count == 0)
                    {
                        loadedWrappedForestCaches.Remove(loadedKey);
                        DestroyLoadedChunkForestObstacles(loadedKey);
                    }
                    else
                    {
                        OnForestChunkLoaded(loadedKey);
                    }
                }
            }

            return removedTotal;
        }

        /// <summary>
        /// Clears forest vegetation on the specified hex tile (and optionally its immediate border bleed)
        /// and un-carves the corresponding NavMeshObstacles so the tile becomes walkable.
        /// </summary>
        public int RemoveForestOnTile(int column, int row, float extraRadiusInTileRadii = 0.25f)
        {
            if (tiles == null || !IsInsideMap(column, row))
                return 0;

            HexTile tile = tiles[column, row];
            if (tile.Feature == ProceduralHexFeature.Forest || tile.Feature == ProceduralHexFeature.Jungle)
            {
                tile.Feature = ProceduralHexFeature.None;
            }

            Vector3 center = GetTileCenter(column, row, 0f);
            float clearRadius = tileRadius * Mathf.Max(0.5f, 1f + extraRadiusInTileRadii);
            return RemoveForestInRadius(center, clearRadius);
        }

        private void RebuildLoadedChunkForestObstacles(Vector3Int key, ChunkForestData data)
        {
            DestroyLoadedChunkForestObstacles(key);

            ForestVegetationSettings cfg = GetForestSettings();
            if (cfg.forestNavMeshMode != ForestNavMeshMode.NavMeshObstacles ||
                data == null ||
                data.NavObstacles == null ||
                data.NavObstacles.Length == 0)
            {
                return;
            }

            if (!loadedChunks.TryGetValue(key, out GameObject chunkObject) || chunkObject == null)
                return;

            var root = new GameObject("Forest NavMesh Obstacles");
            root.transform.SetParent(chunkObject.transform, false);
            bool carveOnlyStationary = cfg.navObstacleCarveOnlyStationary;
            float timeToStationary = Mathf.Max(0f, cfg.navObstacleTimeToStationary);

            for (int i = 0; i < data.NavObstacles.Length; i++)
            {
                ForestNavObstacleDesc desc = data.NavObstacles[i];
                var obsObj = new GameObject($"ForestObstacle_{i}");
                obsObj.transform.SetParent(root.transform, false);
                obsObj.transform.localPosition = desc.Center;

                NavMeshObstacle obs = obsObj.AddComponent<NavMeshObstacle>();
                obs.carving = true;
                obs.carveOnlyStationary = carveOnlyStationary;
                obs.carvingTimeToStationary = timeToStationary;
                if (desc.IsCapsule)
                {
                    obs.shape = NavMeshObstacleShape.Capsule;
                    obs.radius = desc.CapsuleRadius;
                    obs.height = desc.CapsuleHeight;
                }
                else
                {
                    obs.shape = NavMeshObstacleShape.Box;
                    obs.size = desc.BoxSize;
                }
            }

            loadedChunkObstacleRoots[key] = root;
        }

        private void DestroyLoadedChunkForestObstacles(Vector3Int key)
        {
            if (loadedChunkObstacleRoots.TryGetValue(key, out GameObject existing))
            {
                if (existing != null)
                    DestroyOwnedObject(existing);
                loadedChunkObstacleRoots.Remove(key);
            }
        }

        private void BuildForestVegetation(
            TerrainHeightGrid heightGrid,
            List<CurvedRiverSegment> curvedRiverSegments)
        {
            ClearForestVegetation();

            ForestVegetationSettings cfg = GetForestSettings();
            if (!cfg.enableForestVegetation || tiles == null || mapWidth <= 0 || mapHeight <= 0)
                return;

            if (!CompileForestPrefabs(cfg, out Material instancedSnowMaterial))
                return;

            // Build lookup of forest/jungle tiles
            var isForestTile = new bool[mapWidth, mapHeight];
            var tileBiomes = new ForestBiomeCategory[mapWidth, mapHeight];
            int forestTileCount = 0;

            for (int row = 0; row < mapHeight; row++)
            {
                for (int col = 0; col < mapWidth; col++)
                {
                    HexTile tile = tiles[col, row];
                    if (tile.Feature == ProceduralHexFeature.Forest ||
                        tile.Feature == ProceduralHexFeature.Jungle)
                    {
                        isForestTile[col, row] = true;
                        tileBiomes[col, row] = ClassifyForestBiome(tile, cfg);
                        forestTileCount++;
                    }
                }
            }

            if (forestTileCount == 0)
                return;

            // Smooth tile biomes across contiguous woodland patches so neighboring forest tiles
            // form cohesive woodlands instead of abrupt species clashes
            SmoothTileBiomesForCoherence(isForestTile, tileBiomes, cfg);

            // Spatial hash grid for Poisson-disc minimum spacing (periodic along X)
            float baseMinSpacing = Mathf.Max(0.05f, cfg.minTreeSpacingInTileRadii * tileRadius);
            float cellSize = Mathf.Max(0.08f, baseMinSpacing);
            int hashGridCols = Mathf.Max(1, Mathf.CeilToInt(worldWidth / cellSize));
            var spatialGrid = new Dictionary<Vector2Int, List<SpatialTreePoint>>(forestTileCount * 8);

            // Per-chunk tree list before batching
            var chunkTrees = new Dictionary<Vector2Int, List<PlacedTreeInstance>>();
            var chunkBounds = new Dictionary<Vector2Int, Bounds>();

            int scatterSeed;
            unchecked
            {
                scatterSeed = seed * 73856093 ^ cfg.scatterSeedOffset * 19349663;
            }
            var rng = new System.Random(scatterSeed);

            float minScaleVar = Mathf.Min(cfg.scaleVarianceRange.x, cfg.scaleVarianceRange.y);
            float maxScaleVar = Mathf.Max(cfg.scaleVarianceRange.x, cfg.scaleVarianceRange.y);
            minScaleVar = Mathf.Max(0.1f, minScaleVar);
            maxScaleVar = Mathf.Max(minScaleVar, maxScaleVar);

            float minCanopyVar = Mathf.Min(cfg.canopyWidthVarianceRange.x, cfg.canopyWidthVarianceRange.y);
            float maxCanopyVar = Mathf.Max(cfg.canopyWidthVarianceRange.x, cfg.canopyWidthVarianceRange.y);
            minCanopyVar = Mathf.Max(0.2f, minCanopyVar);
            maxCanopyVar = Mathf.Max(minCanopyVar, maxCanopyVar);

            float minRotY = cfg.rotationYRangeDegrees.x;
            float maxRotY = cfg.rotationYRangeDegrees.y;
            float bleedRadius = Mathf.Max(0.5f, cfg.borderBleedRadiusInTileRadii) * tileRadius;
            float seamFillFactor = 1f + Mathf.Clamp01(cfg.adjacentForestSeamFillStrength) * 0.45f;
            float groundSink = Mathf.Max(0f, cfg.groundSinkOffsetInTileRadii) * tileRadius;
            float startClearanceSq = (cfg.startingLocationClearanceInTileRadii * tileRadius) *
                                     (cfg.startingLocationClearanceInTileRadii * tileRadius);
            float resourceClearanceSq = (cfg.resourceClearanceInTileRadii * tileRadius) *
                                        (cfg.resourceClearanceInTileRadii * tileRadius);
            int candidatesPerTree = Mathf.Clamp(cfg.candidatesPerTree, 1, 8);
            int minPerTile = Mathf.Max(1, Mathf.Min(cfg.minTreesPerTile, cfg.maxTreesPerTile));
            int maxPerTile = Mathf.Max(minPerTile, cfg.maxTreesPerTile);

            // Precompute neighbor forest directions per tile for seamless woodland border bleed
            var neighborDirs = new List<Vector2>(6);

            for (int row = 0; row < mapHeight; row++)
            {
                for (int col = 0; col < mapWidth; col++)
                {
                    if (!isForestTile[col, row])
                        continue;

                    HexTile tile = tiles[col, row];
                    ForestBiomeCategory tileBiome = tileBiomes[col, row];
                    Vector3 tileCenter = GetTileCenter(col, row, 0f);

                    neighborDirs.Clear();
                    List<Vector2Int> neighbors = GetNeighbors(col, row);
                    for (int n = 0; n < neighbors.Count; n++)
                    {
                        Vector2Int nb = neighbors[n];
                        if (!isForestTile[nb.x, nb.y])
                            continue;

                        Vector3 nbCenter = GetTileCenter(nb.x, nb.y, 0f);
                        float dx = WrappedDeltaX(nbCenter.x, tileCenter.x, worldWidth);
                        float dz = nbCenter.z - tileCenter.z;
                        var dir = new Vector2(dx, dz);
                        if (dir.sqrMagnitude > 0.0001f)
                            neighborDirs.Add(dir.normalized);
                    }

                    float densityMult = GetBiomeDensityMultiplier(tileBiome, cfg);
                    int targetTrees = Mathf.RoundToInt(
                        Mathf.Lerp(minPerTile, maxPerTile, (float)rng.NextDouble()) * densityMult);
                    targetTrees = Mathf.Max(1, targetTrees);

                    int maxAttempts = targetTrees * candidatesPerTree;
                    int placedOnTile = 0;

                    for (int attempt = 0; attempt < maxAttempts && placedOnTile < targetTrees; attempt++)
                    {
                        float angle = (float)(rng.NextDouble() * Math.PI * 2.0);
                        float dirX = Mathf.Cos(angle);
                        float dirZ = Mathf.Sin(angle);

                        // Check if this direction faces an adjacent forest tile
                        float forestNeighborAlignment = 0f;
                        for (int n = 0; n < neighborDirs.Count; n++)
                        {
                            float dot = dirX * neighborDirs[n].x + dirZ * neighborDirs[n].y;
                            if (dot > forestNeighborAlignment)
                                forestNeighborAlignment = dot;
                        }

                        // Smoothly expand radius toward neighboring forest tiles so borders fuse,
                        // and organically feather outer boundaries so edges aren't geometric hexes.
                        float maxRadius;
                        float edgeProgress = 0f;
                        if (forestNeighborAlignment > 0.45f)
                        {
                            float blend = Mathf.InverseLerp(0.45f, 0.92f, forestNeighborAlignment);
                            maxRadius = bleedRadius * Mathf.Lerp(1f, seamFillFactor, blend);
                        }
                        else
                        {
                            float edgeSampleX = tileCenter.x + dirX * tileRadius * 0.85f;
                            float edgeSampleZ = tileCenter.z + dirZ * tileRadius * 0.85f;
                            float edgeNoise = EvaluatePeriodicForestNoise(
                                edgeSampleX,
                                edgeSampleZ,
                                cfg.clusterNoiseFrequency);
                            float edgeFactor = 1f + (edgeNoise - 0.5f) * 2f * cfg.edgeOrganicNoiseStrength;
                            maxRadius = bleedRadius * Mathf.Clamp(edgeFactor, 0.55f, 1.25f);
                        }

                        float radialU = (float)rng.NextDouble();
                        float r = Mathf.Sqrt(radialU) * maxRadius;

                        // Organic density falloff toward outer non-forest boundaries
                        if (forestNeighborAlignment <= 0.45f && maxRadius > 0.001f)
                        {
                            float normalizedR = r / maxRadius;
                            float outerExposure = 1f - Mathf.Clamp01(forestNeighborAlignment / 0.45f);
                            float falloffStart = Mathf.Clamp(cfg.edgeFalloffStartRatio, 0.1f, 0.9f);
                            edgeProgress = Mathf.InverseLerp(falloffStart, 1f, normalizedR) * outerExposure;
                            if (cfg.edgeDensityFalloffStrength > 0.001f && edgeProgress > 0f)
                            {
                                float rejectChance = edgeProgress * edgeProgress * Mathf.Clamp01(cfg.edgeDensityFalloffStrength);
                                if ((float)rng.NextDouble() < rejectChance)
                                    continue;
                            }
                        }

                        float worldX = WrapCanonicalX(tileCenter.x + dirX * r);
                        float worldZ = tileCenter.z + dirZ * r;

                        if (worldZ < -mapDepth * 0.5f + 0.05f || worldZ > mapDepth * 0.5f - 0.05f)
                            continue;

                        // Subtle internal grove/glade modulation
                        if (cfg.groveClusterNoiseStrength > 0.001f)
                        {
                            float groveNoise = EvaluatePeriodicForestNoise(
                                worldX + 31.7f,
                                worldZ - 19.3f,
                                cfg.clusterNoiseFrequency * 1.45f);
                            float acceptChance = Mathf.Clamp01(
                                1f - cfg.groveClusterNoiseStrength * 0.55f +
                                (groveNoise - 0.35f) * cfg.groveClusterNoiseStrength);
                            if ((float)rng.NextDouble() > acceptChance)
                                continue;
                        }

                        float coreWeight = Mathf.Clamp01(1f - edgeProgress);
                        if (TryPlaceSingleTree(
                                worldX,
                                worldZ,
                                tileBiome,
                                coreWeight,
                                heightGrid,
                                curvedRiverSegments,
                                cfg,
                                instancedSnowMaterial,
                                spatialGrid,
                                hashGridCols,
                                cellSize,
                                baseMinSpacing,
                                minScaleVar,
                                maxScaleVar,
                                minCanopyVar,
                                maxCanopyVar,
                                minRotY,
                                maxRotY,
                                groundSink,
                                startClearanceSq,
                                resourceClearanceSq,
                                rng,
                                chunkTrees,
                                chunkBounds))
                        {
                            placedOnTile++;
                            totalForestTreeCount++;
                        }
                    }
                }
            }

            if (cfg.enableClusterBridging)
            {
                PopulateForestClusterBridges(
                    isForestTile,
                    tileBiomes,
                    heightGrid,
                    curvedRiverSegments,
                    cfg,
                    instancedSnowMaterial,
                    spatialGrid,
                    hashGridCols,
                    cellSize,
                    baseMinSpacing,
                    minPerTile,
                    maxPerTile,
                    candidatesPerTree,
                    minScaleVar,
                    maxScaleVar,
                    minCanopyVar,
                    maxCanopyVar,
                    minRotY,
                    maxRotY,
                    groundSink,
                    startClearanceSq,
                    resourceClearanceSq,
                    rng,
                    chunkTrees,
                    chunkBounds);
            }

            if (totalForestTreeCount == 0)
                return;

            // Prune isolated stray single trees / tiny specks left out in open terrain
            if (cfg.enableStrayTreePruning && cfg.minNeighborsToKeepTree > 0)
            {
                PruneStrayTrees(chunkTrees, ref spatialGrid, hashGridCols, cellSize, baseMinSpacing, cfg);
                if (totalForestTreeCount == 0)
                    return;
            }

            forestNavSpatialGrid = spatialGrid;
            forestNavGridCols = hashGridCols;
            forestNavCellSize = cellSize;

            // Persist per-chunk placed tree lists for dynamic runtime removal
            foreach (KeyValuePair<Vector2Int, List<PlacedTreeInstance>> entry in chunkTrees)
            {
                chunkPlacedTrees[entry.Key] = entry.Value;
            }

            // Bake per-chunk Matrix4x4[] batches & NavMeshObstacle descriptors
            BuildChunkForestBatches(chunkTrees, cfg);
            hasActiveForestVegetation = chunkForestData.Count > 0;

            if (hasActiveForestVegetation)
            {
                // Populate wrapped caches & NavMeshObstacles for any already-loaded chunks
                foreach (Vector3Int loadedKey in loadedChunks.Keys)
                {
                    OnForestChunkLoaded(loadedKey);
                }

                RegisterEditorSceneViewForestRender();
            }
        }

        private void BuildChunkForestBatches(
            Dictionary<Vector2Int, List<PlacedTreeInstance>> chunkTrees,
            ForestVegetationSettings cfg)
        {
            foreach (KeyValuePair<Vector2Int, List<PlacedTreeInstance>> entry in chunkTrees)
            {
                Vector2Int chunkKey = entry.Key;
                List<PlacedTreeInstance> instances = entry.Value;
                if (instances.Count == 0)
                    continue;

                chunkForestData.Add(chunkKey, BuildSingleChunkForestData(instances, cfg));
            }
        }

        private ChunkForestData BuildSingleChunkForestData(
            List<PlacedTreeInstance> instances,
            ForestVegetationSettings cfg)
        {
            var groupedByPrefab = new Dictionary<int, List<Matrix4x4>>();
            bool hasBounds = false;
            Bounds localBounds = default;

            for (int i = 0; i < instances.Count; i++)
            {
                PlacedTreeInstance inst = instances[i];
                if (!groupedByPrefab.TryGetValue(inst.PrefabIndex, out List<Matrix4x4> matrices))
                {
                    matrices = new List<Matrix4x4>(64);
                    groupedByPrefab.Add(inst.PrefabIndex, matrices);
                }
                matrices.Add(inst.RootMatrix);

                var treeBounds = new Bounds(
                    new Vector3(
                        inst.SurfacePosition.x,
                        inst.SurfacePosition.y + inst.EstimatedHeight * 0.5f,
                        inst.SurfacePosition.z),
                    new Vector3(
                        inst.EstimatedRadius * 2f,
                        Mathf.Max(0.1f, inst.EstimatedHeight),
                        inst.EstimatedRadius * 2f));
                if (!hasBounds)
                {
                    localBounds = treeBounds;
                    hasBounds = true;
                }
                else
                {
                    localBounds.Encapsulate(treeBounds);
                }
            }

            var prefabRootBatches = new Dictionary<int, List<Matrix4x4[]>>(groupedByPrefab.Count);
            var nonIdentityPartBatches = new List<TreePartBatch>();

            foreach (KeyValuePair<int, List<Matrix4x4>> prefabEntry in groupedByPrefab)
            {
                int prefabIndex = prefabEntry.Key;
                List<Matrix4x4> rootMatrices = prefabEntry.Value;
                TreePrefabRenderData prefabData = compiledTreePrefabs[prefabIndex];

                bool anyIdentityPart = false;
                for (int lodIndex = 0; lodIndex < prefabData.LodLevels.Length; lodIndex++)
                {
                    TreeSubMeshPart[] parts = prefabData.LodLevels[lodIndex].Parts;
                    for (int partIndex = 0; partIndex < parts.Length; partIndex++)
                    {
                        TreeSubMeshPart part = parts[partIndex];
                        if (part.IsIdentityLocal)
                        {
                            anyIdentityPart = true;
                        }
                        else
                        {
                            nonIdentityPartBatches.Add(new TreePartBatch(
                                prefabIndex,
                                lodIndex,
                                partIndex,
                                SliceMatricesWithLocalTransform(rootMatrices, part.LocalToRoot)));
                        }
                    }
                }

                if (anyIdentityPart)
                {
                    prefabRootBatches.Add(prefabIndex, SliceMatrices(rootMatrices));
                }
            }

            ForestNavObstacleDesc[] navObstacles = cfg.forestNavMeshMode == ForestNavMeshMode.NavMeshObstacles
                ? BuildChunkNavObstacles(instances, cfg)
                : Array.Empty<ForestNavObstacleDesc>();

            return new ChunkForestData(
                localBounds,
                prefabRootBatches,
                nonIdentityPartBatches,
                navObstacles);
        }

        private ForestNavObstacleDesc[] BuildChunkNavObstacles(
            List<PlacedTreeInstance> instances,
            ForestVegetationSettings cfg)
        {
            if (instances == null || instances.Count == 0)
                return Array.Empty<ForestNavObstacleDesc>();

            float radius = Mathf.Max(0.06f, cfg.forestNavFootprintRadiusInTileRadii * tileRadius);
            float height = Mathf.Max(0.5f, cfg.navObstacleHeight);
            float mergeCellSize = cfg.navObstacleMergeCellSizeInTileRadii * tileRadius;

            // Mode A: 1 Capsule NavMeshObstacle per individual tree
            if (mergeCellSize <= 0.01f)
            {
                var perTree = new ForestNavObstacleDesc[instances.Count];
                for (int i = 0; i < instances.Count; i++)
                {
                    Vector3 p = instances[i].SurfacePosition;
                    perTree[i] = new ForestNavObstacleDesc(
                        new Vector3(p.x, p.y + height * 0.5f, p.z),
                        Vector3.zero,
                        radius,
                        height,
                        true);
                }
                return perTree;
            }

            // Mode B: Micro-cell merged carving NavMeshObstacles for smooth performance
            var cells = new Dictionary<Vector2Int, List<Vector3>>();
            for (int i = 0; i < instances.Count; i++)
            {
                Vector3 p = instances[i].SurfacePosition;
                int cx = Mathf.FloorToInt(p.x / mergeCellSize);
                int cz = Mathf.FloorToInt(p.z / mergeCellSize);
                var cellKey = new Vector2Int(cx, cz);
                if (!cells.TryGetValue(cellKey, out List<Vector3> pts))
                {
                    pts = new List<Vector3>(4);
                    cells.Add(cellKey, pts);
                }
                pts.Add(p);
            }

            var result = new List<ForestNavObstacleDesc>(cells.Count);
            foreach (List<Vector3> pts in cells.Values)
            {
                if (pts.Count == 1)
                {
                    Vector3 p = pts[0];
                    result.Add(new ForestNavObstacleDesc(
                        new Vector3(p.x, p.y + height * 0.5f, p.z),
                        Vector3.zero,
                        radius,
                        height,
                        true));
                }
                else
                {
                    Vector3 min = pts[0];
                    Vector3 max = pts[0];
                    for (int i = 1; i < pts.Count; i++)
                    {
                        min = Vector3.Min(min, pts[i]);
                        max = Vector3.Max(max, pts[i]);
                    }

                    Vector3 center = new Vector3(
                        (min.x + max.x) * 0.5f,
                        min.y + ((max.y - min.y) + height) * 0.5f,
                        (min.z + max.z) * 0.5f);
                    Vector3 size = new Vector3(
                        (max.x - min.x) + radius * 2f,
                        (max.y - min.y) + height,
                        (max.z - min.z) + radius * 2f);

                    result.Add(new ForestNavObstacleDesc(
                        center,
                        size,
                        radius,
                        height,
                        false));
                }
            }

            return result.ToArray();
        }

        private void RenderLoadedForestChunks(Camera renderCamera)
        {
            if (!hasActiveForestVegetation || chunkForestData.Count == 0 || loadedChunks.Count == 0)
                return;

            ForestVegetationSettings cfg = GetForestSettings();
            if (!cfg.enableForestVegetation)
                return;

            // In Play Mode when rendering in Scene View too, pass camera = null to DrawMeshInstanced
            // so Unity submits the instanced trees BEFORE both Game View and Scene View shadow passes.
            bool renderToAllCameras = Application.isPlaying && cfg.renderInSceneViewDuringPlayMode;
            Camera cullCamera = renderCamera != null
                ? renderCamera
                : (targetCamera != null ? targetCamera : Camera.main);
            if (cullCamera == null)
                return;

            Camera drawCamera = renderToAllCameras ? null : cullCamera;
            bool useFrustumCulling = !renderToAllCameras;
            if (useFrustumCulling)
                GeometryUtility.CalculateFrustumPlanes(cullCamera, forestFrustumPlanes);

            Vector3 cameraPos = cullCamera.transform.position;
            float maxRenderDistSq = cfg.maxRenderDistance > 0.01f
                ? cfg.maxRenderDistance * cfg.maxRenderDistance
                : float.PositiveInfinity;
            ShadowCastingMode shadowMode = cfg.shadowCastingMode;
            bool receiveShadows = cfg.receiveShadows;
            int layer = gameObject.layer;

            foreach (Vector3Int chunkKey in loadedChunks.Keys)
            {
                Bounds worldBounds;
                Dictionary<int, List<Matrix4x4[]>> rootBatches;
                List<TreePartBatch> nonIdentityBatches;

                if (chunkKey.x == 0)
                {
                    if (!chunkForestData.TryGetValue(new Vector2Int(chunkKey.y, chunkKey.z), out ChunkForestData data))
                        continue;

                    worldBounds = data.LocalBounds;
                    rootBatches = data.PrefabRootBatches;
                    nonIdentityBatches = data.NonIdentityPartBatches;
                }
                else
                {
                    if (!loadedWrappedForestCaches.TryGetValue(chunkKey, out WrappedChunkForestCache cache))
                    {
                        OnForestChunkLoaded(chunkKey);
                        if (!loadedWrappedForestCaches.TryGetValue(chunkKey, out cache))
                            continue;
                    }

                    worldBounds = cache.WorldBounds;
                    rootBatches = cache.PrefabRootBatches;
                    nonIdentityBatches = cache.NonIdentityPartBatches;
                }

                float distSq = (worldBounds.center - cameraPos).sqrMagnitude;
                if (distSq > maxRenderDistSq)
                    continue;

                if (useFrustumCulling && !GeometryUtility.TestPlanesAABB(forestFrustumPlanes, worldBounds))
                    continue;

                float dist = Mathf.Sqrt(distSq);
                int desiredLod = SelectForestLodIndex(dist, cfg);

                // Draw identity-transform parts directly from shared root batches
                foreach (KeyValuePair<int, List<Matrix4x4[]>> entry in rootBatches)
                {
                    TreePrefabRenderData prefabData = compiledTreePrefabs[entry.Key];
                    int lodIndex = Mathf.Clamp(desiredLod, 0, prefabData.LodLevels.Length - 1);
                    TreeSubMeshPart[] parts = prefabData.LodLevels[lodIndex].Parts;
                    List<Matrix4x4[]> batches = entry.Value;

                    for (int p = 0; p < parts.Length; p++)
                    {
                        TreeSubMeshPart part = parts[p];
                        if (!part.IsIdentityLocal)
                            continue;

                        for (int b = 0; b < batches.Count; b++)
                        {
                            Matrix4x4[] batch = batches[b];
                            Graphics.DrawMeshInstanced(
                                part.Mesh,
                                part.SubMeshIndex,
                                part.Material,
                                batch,
                                batch.Length,
                                null,
                                shadowMode,
                                receiveShadows,
                                layer,
                                drawCamera);
                        }
                    }
                }

                // Draw non-identity local-transform parts for the selected LOD
                for (int i = 0; i < nonIdentityBatches.Count; i++)
                {
                    TreePartBatch partBatch = nonIdentityBatches[i];
                    TreePrefabRenderData prefabData = compiledTreePrefabs[partBatch.PrefabIndex];
                    int lodIndex = Mathf.Clamp(desiredLod, 0, prefabData.LodLevels.Length - 1);
                    if (partBatch.LodIndex != lodIndex)
                        continue;

                    TreeSubMeshPart part = prefabData.LodLevels[lodIndex].Parts[partBatch.PartIndex];
                    List<Matrix4x4[]> batches = partBatch.Batches;
                    for (int b = 0; b < batches.Count; b++)
                    {
                        Matrix4x4[] batch = batches[b];
                        Graphics.DrawMeshInstanced(
                            part.Mesh,
                            part.SubMeshIndex,
                            part.Material,
                            batch,
                            batch.Length,
                            null,
                            shadowMode,
                            receiveShadows,
                            layer,
                            drawCamera);
                    }
                }
            }
        }

        private static int SelectForestLodIndex(float distance, ForestVegetationSettings cfg)
        {
            if (cfg.forcedLodLevel >= 0)
                return cfg.forcedLodLevel;

            if (distance <= cfg.lod0MaxDistance)
                return 0;
            if (distance <= cfg.lod1MaxDistance)
                return 1;
            if (distance <= cfg.lod2MaxDistance)
                return 2;
            return 3;
        }

        private bool CompileForestPrefabs(
            ForestVegetationSettings cfg,
            out Material instancedSnowMaterial)
        {
            compiledTreePrefabs.Clear();
            biomePrefabIndices.Clear();
            snowVariantPrefabIndices.Clear();
            instancedSnowMaterial = null;

            var prefabToIndex = new Dictionary<(GameObject, ForestBiomeCategory), int>();
            var instancedMaterialCache = new Dictionary<(Material, ForestBiomeCategory), Material>();

            RegisterBiomePrefabs(ForestBiomeCategory.Rainforest, cfg.rainforestTreePrefabs, cfg, prefabToIndex, instancedMaterialCache);
            RegisterBiomePrefabs(ForestBiomeCategory.Dry, cfg.dryBiomeTreePrefabs, cfg, prefabToIndex, instancedMaterialCache);
            RegisterBiomePrefabs(ForestBiomeCategory.Cold, cfg.coldBiomeTreePrefabs, cfg, prefabToIndex, instancedMaterialCache);
            RegisterBiomePrefabs(ForestBiomeCategory.Temperate, cfg.temperateTreePrefabs, cfg, prefabToIndex, instancedMaterialCache);

            if (cfg.applySnowMaterialOnSnowBiome && cfg.snowTreeMaterial != null)
            {
                instancedSnowMaterial = GetOrCreateInstancedMaterial(
                    cfg.snowTreeMaterial,
                    ForestBiomeCategory.Cold,
                    Color.white,
                    false,
                    instancedMaterialCache);
            }

            return compiledTreePrefabs.Count > 0;
        }

        private bool TryPlaceSingleTree(
            float worldX,
            float worldZ,
            ForestBiomeCategory fallbackBiome,
            float coreWeight,
            TerrainHeightGrid heightGrid,
            List<CurvedRiverSegment> curvedRiverSegments,
            ForestVegetationSettings cfg,
            Material instancedSnowMaterial,
            Dictionary<Vector2Int, List<SpatialTreePoint>> spatialGrid,
            int hashGridCols,
            float cellSize,
            float baseMinSpacing,
            float minScaleVar,
            float maxScaleVar,
            float minCanopyVar,
            float maxCanopyVar,
            float minRotY,
            float maxRotY,
            float groundSink,
            float startClearanceSq,
            float resourceClearanceSq,
            System.Random rng,
            Dictionary<Vector2Int, List<PlacedTreeInstance>> chunkTrees,
            Dictionary<Vector2Int, Bounds> chunkBounds)
        {
            if (worldZ < -mapDepth * 0.5f + 0.05f || worldZ > mapDepth * 0.5f - 0.05f)
                return false;

            if (!TryGetNearestTileCoords(worldX, worldZ, out int localCol, out int localRow))
                return false;

            HexTile localTile = tiles[localCol, localRow];
            if (!IsTileAllowedForTreePlacement(localTile))
                return false;

            float surfaceHeight = heightGrid.SampleBilinear(worldX, worldZ, worldWidth);
            if (surfaceHeight < cfg.minElevationAboveSeaLevel)
                return false;
            if (cfg.maxTreeElevation > 0.01f && surfaceHeight > cfg.maxTreeElevation)
                return false;

            if (cfg.shorelineClearanceInTileRadii > 0.001f)
            {
                float shorePad = cfg.shorelineClearanceInTileRadii * tileRadius;
                if (heightGrid.SampleBilinear(worldX + shorePad, worldZ, worldWidth) <= 0.01f ||
                    heightGrid.SampleBilinear(worldX - shorePad, worldZ, worldWidth) <= 0.01f ||
                    heightGrid.SampleBilinear(worldX, worldZ + shorePad, worldWidth) <= 0.01f ||
                    heightGrid.SampleBilinear(worldX, worldZ - shorePad, worldWidth) <= 0.01f)
                {
                    return false;
                }
            }

            float slopeDegrees = SampleTerrainSlopeDegrees(heightGrid, worldX, worldZ);
            if (slopeDegrees > cfg.maxTerrainSlopeDegrees)
                return false;

            TerrainFeatureWeights weights = SampleTerrainFeatureWeights(worldX, worldZ);
            if (enableMountainRanges && weights.MountainRange >= cfg.maxMountainMaskWeight)
                return false;
            if (GetCoastalSettings().enableCoastalCliffs &&
                weights.CoastalCliff >= cfg.maxCoastalCliffMaskWeight &&
                slopeDegrees > 16f)
            {
                return false;
            }
            if (enableCanyonPasses && weights.CanyonPass >= 0.40f)
                return false;
            if (enableFordsAndShallows && weights.Ford >= 0.40f)
                return false;
            if (enableWetlands && weights.Wetland >= 0.65f)
                return false;

            if (IsPointInsideRiverClearance(worldX, worldZ, curvedRiverSegments, cfg))
                return false;

            if (startClearanceSq > 0.0001f && IsNearStartingLocation(worldX, worldZ, startClearanceSq))
                return false;

            if (resourceClearanceSq > 0.0001f && localTile.Resource != ProceduralHexResource.None)
            {
                Vector3 localCenter = GetTileCenter(localCol, localRow, 0f);
                float rdx = WrappedDeltaX(worldX, localCenter.x, worldWidth);
                float rdz = worldZ - localCenter.z;
                if (rdx * rdx + rdz * rdz < resourceClearanceSq)
                    return false;
            }

            // Sample exact continuous ground climate & snow weight per tree (tree-by-tree, matching terrain shader)
            float exactSnowWeight = SampleExactGroundClimateAndSnow(
                worldX,
                worldZ,
                surfaceHeight,
                cfg,
                out float blendedTemp,
                out float blendedHumidity);

            ForestBiomeCategory treeBiome = ClassifyForestBiomeAtPoint(
                localTile,
                worldX,
                worldZ,
                blendedTemp,
                blendedHumidity,
                fallbackBiome,
                cfg);

            float treeSpacing = baseMinSpacing * GetBiomeSpacingMultiplier(treeBiome, cfg);
            if (HasNearbyTree(spatialGrid, hashGridCols, cellSize, worldX, worldZ, treeSpacing))
                return false;

            int prefabIndex = PickTreePrefabIndex(treeBiome, worldX, worldZ, cfg, rng);
            if (prefabIndex < 0)
                return false;

            if (instancedSnowMaterial != null &&
                exactSnowWeight >= cfg.snowMaterialGroundThreshold)
            {
                prefabIndex = GetOrCreateSnowVariantPrefabIndex(prefabIndex, instancedSnowMaterial);
            }

            TreePrefabRenderData prefabData = compiledTreePrefabs[prefabIndex];

            float baseScale = cfg.normalizePrefabHeights
                ? (cfg.targetTreeHeightInTileRadii * tileRadius) / Mathf.Max(0.01f, prefabData.NativeHeight)
                : 1f;
            baseScale *= cfg.globalScaleMultiplier * GetBiomeScaleMultiplier(treeBiome, cfg);

            // Domed woodland profile: outer perimeter trees are slightly smaller than mature interior trees
            float edgeScale = Mathf.Lerp(Mathf.Clamp(cfg.edgeTreeScaleMultiplier, 0.4f, 1f), 1f, Mathf.Clamp01(coreWeight));
            // Subtle macro grove height variation to break up flat canopies
            float clusterScaleMod = 1f;
            if (cfg.clusterScaleNoiseStrength > 0.001f)
            {
                float scaleNoise = EvaluatePeriodicForestNoise(
                    worldX - 41.3f,
                    worldZ + 17.9f,
                    Mathf.Max(0.06f, cfg.clusterNoiseFrequency * 0.65f));
                clusterScaleMod = 1f + (scaleNoise - 0.5f) * 2f * cfg.clusterScaleNoiseStrength;
            }

            float uniformVar = Mathf.Lerp(minScaleVar, maxScaleVar, (float)rng.NextDouble());
            float widthVar = Mathf.Lerp(minCanopyVar, maxCanopyVar, (float)rng.NextDouble());
            float scaleY = baseScale * uniformVar * edgeScale * clusterScaleMod;
            float scaleXZ = scaleY * widthVar;
            var scale = new Vector3(scaleXZ, scaleY, scaleXZ);

            float rotY = Mathf.Lerp(minRotY, maxRotY, (float)rng.NextDouble());
            float tiltX = cfg.maxTiltAngleDegrees > 0.01f
                ? Mathf.Lerp(-cfg.maxTiltAngleDegrees, cfg.maxTiltAngleDegrees, (float)rng.NextDouble())
                : 0f;
            float tiltZ = cfg.maxTiltAngleDegrees > 0.01f
                ? Mathf.Lerp(-cfg.maxTiltAngleDegrees, cfg.maxTiltAngleDegrees, (float)rng.NextDouble())
                : 0f;
            Quaternion rotation = Quaternion.Euler(tiltX, rotY, tiltZ);

            float snappedY = surfaceHeight - groundSink - prefabData.NativeMinY * scaleY;
            var position = new Vector3(worldX, snappedY, worldZ);

            float estimatedHeight = Mathf.Max(0.1f, prefabData.NativeHeight * scaleY);
            float estimatedRadius = prefabData.NativeHeight * scaleXZ * 0.5f;
            InsertSpatialTreePoint(spatialGrid, hashGridCols, cellSize, worldX, worldZ, treeSpacing, estimatedRadius);

            int chunkX = Mathf.Clamp(
                Mathf.FloorToInt((worldX + worldWidth * 0.5f) / actualChunkWidth),
                0,
                chunkCountX - 1);
            int chunkZ = Mathf.Clamp(
                Mathf.FloorToInt((worldZ + mapDepth * 0.5f) / actualChunkDepth),
                0,
                chunkCountZ - 1);
            var chunkKey = new Vector2Int(chunkX, chunkZ);

            if (!chunkTrees.TryGetValue(chunkKey, out List<PlacedTreeInstance> list))
            {
                list = new List<PlacedTreeInstance>(128);
                chunkTrees.Add(chunkKey, list);
            }

            Matrix4x4 rootMatrix = Matrix4x4.TRS(position, rotation, scale);
            list.Add(new PlacedTreeInstance(
                prefabIndex,
                rootMatrix,
                new Vector3(worldX, surfaceHeight, worldZ),
                estimatedHeight,
                estimatedRadius));

            var treeBounds = new Bounds(
                new Vector3(worldX, surfaceHeight + estimatedHeight * 0.5f, worldZ),
                new Vector3(estimatedRadius * 2f, estimatedHeight, estimatedRadius * 2f));

            if (!chunkBounds.TryGetValue(chunkKey, out Bounds existingBounds))
            {
                chunkBounds.Add(chunkKey, treeBounds);
            }
            else
            {
                existingBounds.Encapsulate(treeBounds);
                chunkBounds[chunkKey] = existingBounds;
            }

            return true;
        }

        private void PopulateForestClusterBridges(
            bool[,] isForestTile,
            ForestBiomeCategory[,] tileBiomes,
            TerrainHeightGrid heightGrid,
            List<CurvedRiverSegment> curvedRiverSegments,
            ForestVegetationSettings cfg,
            Material instancedSnowMaterial,
            Dictionary<Vector2Int, List<SpatialTreePoint>> spatialGrid,
            int hashGridCols,
            float cellSize,
            float baseMinSpacing,
            int minPerTile,
            int maxPerTile,
            int candidatesPerTree,
            float minScaleVar,
            float maxScaleVar,
            float minCanopyVar,
            float maxCanopyVar,
            float minRotY,
            float maxRotY,
            float groundSink,
            float startClearanceSq,
            float resourceClearanceSq,
            System.Random rng,
            Dictionary<Vector2Int, List<PlacedTreeInstance>> chunkTrees,
            Dictionary<Vector2Int, Bounds> chunkBounds)
        {
            // Pass 1: Fill non-forest gap tiles nestled between multiple nearby forest tiles
            int minNeighbors = Mathf.Clamp(cfg.bridgeGapTileMinForestNeighbors, 2, 6);
            if (cfg.bridgeGapTileDensityMultiplier > 0.01f)
            {
                for (int row = 0; row < mapHeight; row++)
                {
                    for (int col = 0; col < mapWidth; col++)
                    {
                        if (isForestTile[col, row])
                            continue;

                        HexTile tile = tiles[col, row];
                        if (!IsTileAllowedForTreePlacement(tile))
                            continue;

                        List<Vector2Int> neighbors = GetNeighbors(col, row);
                        int forestNeighborCount = 0;
                        int countTemp = 0, countRain = 0, countDry = 0, countCold = 0;
                        for (int n = 0; n < neighbors.Count; n++)
                        {
                            Vector2Int nb = neighbors[n];
                            if (isForestTile[nb.x, nb.y])
                            {
                                forestNeighborCount++;
                                switch (tileBiomes[nb.x, nb.y])
                                {
                                    case ForestBiomeCategory.Rainforest: countRain++; break;
                                    case ForestBiomeCategory.Dry: countDry++; break;
                                    case ForestBiomeCategory.Cold: countCold++; break;
                                    default: countTemp++; break;
                                }
                            }
                        }

                        if (forestNeighborCount < minNeighbors)
                            continue;

                        ForestBiomeCategory dominantBiome = ForestBiomeCategory.Temperate;
                        int bestCount = countTemp;
                        if (countRain > bestCount) { bestCount = countRain; dominantBiome = ForestBiomeCategory.Rainforest; }
                        if (countDry > bestCount) { bestCount = countDry; dominantBiome = ForestBiomeCategory.Dry; }
                        if (countCold > bestCount) { dominantBiome = ForestBiomeCategory.Cold; }

                        Vector3 center = GetTileCenter(col, row, 0f);
                        float neighborFill = Mathf.Clamp01(forestNeighborCount / 3f);
                        float densityMult = GetBiomeDensityMultiplier(dominantBiome, cfg) *
                                            cfg.bridgeGapTileDensityMultiplier *
                                            Mathf.Lerp(0.65f, 1.05f, neighborFill);
                        int targetTrees = Mathf.Max(1, Mathf.RoundToInt(
                            Mathf.Lerp(minPerTile, maxPerTile, (float)rng.NextDouble()) * densityMult));
                        int maxAttempts = targetTrees * candidatesPerTree;
                        int placed = 0;
                        float gapRadius = tileRadius * 1.05f;

                        for (int attempt = 0; attempt < maxAttempts && placed < targetTrees; attempt++)
                        {
                            float angle = (float)(rng.NextDouble() * Math.PI * 2.0);
                            float r = Mathf.Sqrt((float)rng.NextDouble()) * gapRadius;
                            float worldX = WrapCanonicalX(center.x + Mathf.Cos(angle) * r);
                            float worldZ = center.z + Mathf.Sin(angle) * r;
                            float gapCoreWeight = Mathf.Lerp(0.95f, 0.65f, r / Mathf.Max(0.01f, gapRadius));

                            if (TryPlaceSingleTree(
                                    worldX,
                                    worldZ,
                                    dominantBiome,
                                    gapCoreWeight,
                                    heightGrid,
                                    curvedRiverSegments,
                                    cfg,
                                    instancedSnowMaterial,
                                    spatialGrid,
                                    hashGridCols,
                                    cellSize,
                                    baseMinSpacing,
                                    minScaleVar,
                                    maxScaleVar,
                                    minCanopyVar,
                                    maxCanopyVar,
                                    minRotY,
                                    maxRotY,
                                    groundSink,
                                    startClearanceSq,
                                    resourceClearanceSq,
                                    rng,
                                    chunkTrees,
                                    chunkBounds))
                            {
                                placed++;
                                totalForestTreeCount++;
                            }
                        }
                    }
                }
            }

            // Pass 2: Vegetate organic woodland corridors directly between pairs of close forest tiles
            float maxBridgeDist = Mathf.Max(1.5f, cfg.clusterBridgeMaxDistanceInTileRadii) * tileRadius;
            float maxBridgeDistSq = maxBridgeDist * maxBridgeDist;
            float corridorHalfWidth = Mathf.Max(0.2f, cfg.bridgeCorridorHalfWidthInTileRadii) * tileRadius;
            int treesPerLink = Mathf.Max(0, cfg.bridgeTreesPerLink);
            if (treesPerLink <= 0)
                return;

            int tileSearchRadius = Mathf.Clamp(Mathf.CeilToInt(cfg.clusterBridgeMaxDistanceInTileRadii / 1.4f), 1, 4);

            for (int rowA = 0; rowA < mapHeight; rowA++)
            {
                for (int colA = 0; colA < mapWidth; colA++)
                {
                    if (!isForestTile[colA, rowA])
                        continue;

                    int idA = rowA * mapWidth + colA;
                    Vector3 centerA = GetTileCenter(colA, rowA, 0f);
                    ForestBiomeCategory biomeA = tileBiomes[colA, rowA];

                    for (int dr = -tileSearchRadius; dr <= tileSearchRadius; dr++)
                    {
                        int rowB = rowA + dr;
                        if (rowB < 0 || rowB >= mapHeight)
                            continue;

                        for (int dc = -tileSearchRadius; dc <= tileSearchRadius; dc++)
                        {
                            int colB = (colA + dc) % mapWidth;
                            if (colB < 0)
                                colB += mapWidth;

                            int idB = rowB * mapWidth + colB;
                            if (idB <= idA || !isForestTile[colB, rowB])
                                continue;

                            Vector3 centerB = GetTileCenter(colB, rowB, 0f);
                            float dx = WrappedDeltaX(centerB.x, centerA.x, worldWidth);
                            float dz = centerB.z - centerA.z;
                            float distSq = dx * dx + dz * dz;
                            if (distSq < 0.01f || distSq > maxBridgeDistSq)
                                continue;

                            // Skip bridging across ocean/lake channels
                            float midX = WrapCanonicalX(centerA.x + dx * 0.5f);
                            float midZ = centerA.z + dz * 0.5f;
                            if (heightGrid.SampleBilinear(midX, midZ, worldWidth) < cfg.minElevationAboveSeaLevel)
                                continue;

                            float dist = Mathf.Sqrt(distSq);
                            float perpX = -dz / dist;
                            float perpZ = dx / dist;
                            ForestBiomeCategory biomeB = tileBiomes[colB, rowB];

                            if (cfg.bridgeOnlyCompatibleBiomes && biomeA != biomeB)
                                continue;

                            int maxAttempts = treesPerLink * candidatesPerTree;
                            int placed = 0;

                            for (int attempt = 0; attempt < maxAttempts && placed < treesPerLink; attempt++)
                            {
                                float t = Mathf.Lerp(0.10f, 0.90f, (float)rng.NextDouble());
                                // Triangular distribution: denser along centerline, organically feathered at edges
                                float lateralNorm = (float)rng.NextDouble() + (float)rng.NextDouble() - 1f;
                                float absLateral = Mathf.Abs(lateralNorm);
                                if (cfg.edgeDensityFalloffStrength > 0.001f &&
                                    (float)rng.NextDouble() < absLateral * absLateral * cfg.edgeDensityFalloffStrength * 0.65f)
                                {
                                    continue;
                                }

                                float lateral = lateralNorm * corridorHalfWidth;
                                float worldX = WrapCanonicalX(centerA.x + dx * t + perpX * lateral);
                                float worldZ = centerA.z + dz * t + perpZ * lateral;
                                float bridgeCoreWeight = Mathf.Lerp(0.88f, 0.52f, absLateral);

                                ForestBiomeCategory fallbackBiome = t < 0.5f ? biomeA : biomeB;
                                if (TryPlaceSingleTree(
                                        worldX,
                                        worldZ,
                                        fallbackBiome,
                                        bridgeCoreWeight,
                                        heightGrid,
                                        curvedRiverSegments,
                                        cfg,
                                        instancedSnowMaterial,
                                        spatialGrid,
                                        hashGridCols,
                                        cellSize,
                                        baseMinSpacing,
                                        minScaleVar,
                                        maxScaleVar,
                                        minCanopyVar,
                                        maxCanopyVar,
                                        minRotY,
                                        maxRotY,
                                        groundSink,
                                        startClearanceSq,
                                        resourceClearanceSq,
                                        rng,
                                        chunkTrees,
                                        chunkBounds))
                                {
                                    placed++;
                                    totalForestTreeCount++;
                                }
                            }
                        }
                    }
                }
            }
        }

        private float SampleExactGroundClimateAndSnow(
            float worldX,
            float worldZ,
            float surfaceHeight,
            ForestVegetationSettings cfg,
            out float blendedTemperature,
            out float blendedHumidity)
        {
            TerrainSample sample = SampleTerrain(worldX, worldZ);
            HexBiomeInfluence neighborInfluence = SampleHexBiomeInfluence(worldX, worldZ, sample);
            blendedTemperature = Mathf.Lerp(sample.Temperature, neighborInfluence.Temperature, hexNeighborInfluence);
            blendedHumidity = Mathf.Lerp(sample.Humidity, neighborInfluence.Humidity, hexNeighborInfluence);
            float blendedRidge = Mathf.Lerp(sample.Ridge, neighborInfluence.Ridge, hexNeighborInfluence);
            float blendedShore = Mathf.Max(sample.BeachBlend, neighborInfluence.ShoreBlend * hexNeighborInfluence);

            float blendHalfWidth = Mathf.Max(biomeBlendWidth, 0.001f) * 0.5f;
            float tempSnow = 1f - SmoothStep01(
                snowTempStart - blendHalfWidth * 0.4f,
                snowTempEnd + blendHalfWidth * 0.5f,
                blendedTemperature);

            float heightSnow = 0f;
            if (cfg.applySnowMaterialOnHighAltitudeSnow)
            {
                float rawHeightSnow = SmoothStep01(
                    snowHeight,
                    snowHeight + Mathf.Max(snowHeightFade, 0.05f),
                    surfaceHeight);
                float peakOrCoolMask = Mathf.Clamp01(Mathf.Max(
                    SmoothStep01(hillRidgeStart - 0.06f, mountainRidgeStart + 0.04f, blendedRidge),
                    SmoothStep01(0.55f, 0.22f, blendedTemperature)));
                heightSnow = rawHeightSnow * peakOrCoolMask;
            }

            float coastalSnowMask = SmoothStep01(0.15f, 0.5f, Mathf.Clamp01(blendedShore));
            float polarCoastFactor = SmoothStep01(snowTempStart * 0.75f, snowTempEnd, blendedTemperature);
            return Mathf.Clamp01(
                Mathf.Max(tempSnow, heightSnow) *
                (1f - coastalSnowMask * coastalSnowSuppression * polarCoastFactor));
        }

        private ForestBiomeCategory ClassifyForestBiomeAtPoint(
            HexTile localTile,
            float worldX,
            float worldZ,
            float temperature,
            float humidity,
            ForestBiomeCategory fallbackBiome,
            ForestVegetationSettings cfg)
        {
            // Strong terrain-locked extremes always stay true to their ground
            if (localTile.Terrain == ProceduralHexTerrain.Snow ||
                localTile.Terrain == ProceduralHexTerrain.Tundra)
            {
                return ForestBiomeCategory.Cold;
            }

            if (localTile.Terrain == ProceduralHexTerrain.Desert)
            {
                return ForestBiomeCategory.Dry;
            }

            // Low-frequency organic patch noise so biome boundaries wind smoothly in groves
            // instead of snapping along rigid lines or hex edges
            float patchFreq = Mathf.Max(0.04f, cfg.biomePatchNoiseFrequency);
            float patchStrength = Mathf.Clamp(cfg.biomePatchNoiseStrength, 0f, 0.2f);
            float tempNoise = (EvaluatePeriodicForestNoise(worldX + 17.3f, worldZ - 43.1f, patchFreq) - 0.5f) * 2f * patchStrength;
            float humNoise = (EvaluatePeriodicForestNoise(worldX - 61.9f, worldZ + 29.7f, patchFreq) - 0.5f) * 2f * patchStrength;
            float tempN = Mathf.Clamp01(temperature + tempNoise);
            float humN = Mathf.Clamp01(humidity + humNoise);

            float tw = Mathf.Max(0.01f, cfg.biomeTransitionWidth);

            float rainforestScore =
                SmoothStep01(cfg.rainforestMinTemperature - tw, cfg.rainforestMinTemperature + tw, tempN) *
                SmoothStep01(cfg.rainforestMinHumidity - tw, cfg.rainforestMinHumidity + tw, humN);

            float coldScore = 1f - SmoothStep01(
                cfg.coldBiomeMaxTemperature - tw,
                cfg.coldBiomeMaxTemperature + tw,
                tempN);

            float dryScore =
                SmoothStep01(cfg.dryBiomeMinTemperature - tw, cfg.dryBiomeMinTemperature + tw, tempN) *
                (1f - SmoothStep01(cfg.dryBiomeMaxHumidity - tw, cfg.dryBiomeMaxHumidity + tw, humN));

            float temperateScore = Mathf.Clamp01(
                1f - Mathf.Max(rainforestScore, Mathf.Max(coldScore, dryScore)));

            // Woodland coherence bonus keeps contiguous woodlands visually unified
            float coherenceBonus = Mathf.Clamp01(cfg.woodlandBiomeCoherence) * 0.60f;
            switch (fallbackBiome)
            {
                case ForestBiomeCategory.Rainforest: rainforestScore += coherenceBonus; break;
                case ForestBiomeCategory.Cold: coldScore += coherenceBonus; break;
                case ForestBiomeCategory.Dry: dryScore += coherenceBonus; break;
                default: temperateScore += coherenceBonus; break;
            }

            ForestBiomeCategory bestBiome = ForestBiomeCategory.Temperate;
            float bestScore = temperateScore;
            if (rainforestScore > bestScore)
            {
                bestScore = rainforestScore;
                bestBiome = ForestBiomeCategory.Rainforest;
            }
            if (coldScore > bestScore)
            {
                bestScore = coldScore;
                bestBiome = ForestBiomeCategory.Cold;
            }
            if (dryScore > bestScore)
            {
                bestBiome = ForestBiomeCategory.Dry;
            }

            return bestBiome;
        }

        private void SmoothTileBiomesForCoherence(
            bool[,] isForestTile,
            ForestBiomeCategory[,] tileBiomes,
            ForestVegetationSettings cfg)
        {
            float coherence = Mathf.Clamp01(cfg.woodlandBiomeCoherence);
            if (coherence <= 0.05f)
                return;

            int passes = coherence >= 0.5f ? 2 : 1;
            var nextBiomes = new ForestBiomeCategory[mapWidth, mapHeight];

            for (int pass = 0; pass < passes; pass++)
            {
                for (int row = 0; row < mapHeight; row++)
                {
                    for (int col = 0; col < mapWidth; col++)
                    {
                        if (!isForestTile[col, row])
                            continue;

                        HexTile tile = tiles[col, row];
                        ForestBiomeCategory current = tileBiomes[col, row];
                        nextBiomes[col, row] = current;

                        // Keep snow/tundra/desert anchored to their own biome
                        if (tile.Terrain == ProceduralHexTerrain.Snow ||
                            tile.Terrain == ProceduralHexTerrain.Tundra ||
                            tile.Terrain == ProceduralHexTerrain.Desert)
                        {
                            continue;
                        }

                        List<Vector2Int> neighbors = GetNeighbors(col, row);
                        int countTemp = 0, countRain = 0, countDry = 0, countCold = 0;
                        int sameCount = 0;
                        int totalWooded = 0;

                        for (int n = 0; n < neighbors.Count; n++)
                        {
                            Vector2Int nb = neighbors[n];
                            if (!isForestTile[nb.x, nb.y])
                                continue;

                            totalWooded++;
                            ForestBiomeCategory nbBiome = tileBiomes[nb.x, nb.y];
                            if (nbBiome == current)
                                sameCount++;
                            switch (nbBiome)
                            {
                                case ForestBiomeCategory.Rainforest: countRain++; break;
                                case ForestBiomeCategory.Dry: countDry++; break;
                                case ForestBiomeCategory.Cold: countCold++; break;
                                default: countTemp++; break;
                            }
                        }

                        if (totalWooded < 2)
                            continue;

                        ForestBiomeCategory majority = ForestBiomeCategory.Temperate;
                        int bestCount = countTemp;
                        if (countRain > bestCount) { bestCount = countRain; majority = ForestBiomeCategory.Rainforest; }
                        if (countDry > bestCount) { bestCount = countDry; majority = ForestBiomeCategory.Dry; }
                        if (countCold > bestCount) { bestCount = countCold; majority = ForestBiomeCategory.Cold; }

                        if (majority != current && bestCount >= sameCount + 2)
                        {
                            nextBiomes[col, row] = majority;
                        }
                    }
                }

                for (int row = 0; row < mapHeight; row++)
                {
                    for (int col = 0; col < mapWidth; col++)
                    {
                        if (isForestTile[col, row])
                            tileBiomes[col, row] = nextBiomes[col, row];
                    }
                }
            }
        }

        private void PruneStrayTrees(
            Dictionary<Vector2Int, List<PlacedTreeInstance>> chunkTrees,
            ref Dictionary<Vector2Int, List<SpatialTreePoint>> spatialGrid,
            int hashGridCols,
            float cellSize,
            float baseMinSpacing,
            ForestVegetationSettings cfg)
        {
            float checkRadius = Mathf.Max(0.15f, cfg.strayTreeCheckRadiusInTileRadii * tileRadius);
            float checkRadiusSq = checkRadius * checkRadius;
            int minNeighbors = Mathf.Clamp(cfg.minNeighborsToKeepTree, 1, 6);
            int searchRange = Mathf.Max(1, Mathf.CeilToInt(checkRadius / cellSize));

            // Run up to 2 passes so isolated 2-tree specks also clean up cleanly
            for (int pass = 0; pass < 2; pass++)
            {
                int removedThisPass = 0;
                foreach (List<PlacedTreeInstance> list in chunkTrees.Values)
                {
                    for (int i = list.Count - 1; i >= 0; i--)
                    {
                        Vector3 pos = list[i].SurfacePosition;
                        int cellX = Mathf.FloorToInt((pos.x + worldWidth * 0.5f) / cellSize) % hashGridCols;
                        if (cellX < 0)
                            cellX += hashGridCols;
                        int cellZ = Mathf.FloorToInt((pos.z + mapDepth * 0.5f) / cellSize);

                        int neighborCount = 0;
                        bool enoughNeighbors = false;

                        for (int dz = -searchRange; dz <= searchRange && !enoughNeighbors; dz++)
                        {
                            int nz = cellZ + dz;
                            for (int dx = -searchRange; dx <= searchRange && !enoughNeighbors; dx++)
                            {
                                int nx = (cellX + dx) % hashGridCols;
                                if (nx < 0)
                                    nx += hashGridCols;

                                if (!spatialGrid.TryGetValue(new Vector2Int(nx, nz), out List<SpatialTreePoint> bucket))
                                    continue;

                                for (int b = 0; b < bucket.Count; b++)
                                {
                                    SpatialTreePoint other = bucket[b];
                                    float ddx = WrappedDeltaX(pos.x, other.X, worldWidth);
                                    float ddz = pos.z - other.Z;
                                    float dSq = ddx * ddx + ddz * ddz;
                                    // Skip self (dSq ~ 0)
                                    if (dSq > 0.00001f && dSq <= checkRadiusSq)
                                    {
                                        neighborCount++;
                                        if (neighborCount >= minNeighbors)
                                        {
                                            enoughNeighbors = true;
                                            break;
                                        }
                                    }
                                }
                            }
                        }

                        if (!enoughNeighbors)
                        {
                            list.RemoveAt(i);
                            removedThisPass++;
                            totalForestTreeCount = Mathf.Max(0, totalForestTreeCount - 1);
                        }
                    }
                }

                if (removedThisPass == 0)
                    break;

                // Rebuild spatial grid from surviving trees so subsequent passes, NavMesh, and Canopy AO stay exact
                var rebuiltGrid = new Dictionary<Vector2Int, List<SpatialTreePoint>>(spatialGrid.Count);
                foreach (List<PlacedTreeInstance> list in chunkTrees.Values)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        PlacedTreeInstance inst = list[i];
                        InsertSpatialTreePoint(
                            rebuiltGrid,
                            hashGridCols,
                            cellSize,
                            inst.SurfacePosition.x,
                            inst.SurfacePosition.z,
                            baseMinSpacing,
                            inst.EstimatedRadius);
                    }
                }
                spatialGrid = rebuiltGrid;
            }
        }

        private void ApplyForestCanopyAOToTerrainMesh(Mesh terrainMesh)
        {
            ForestVegetationSettings cfg = GetForestSettings();
            if (terrainMesh == null ||
                !cfg.enableForestFloorAO ||
                !hasActiveForestVegetation ||
                forestNavSpatialGrid == null ||
                forestNavSpatialGrid.Count == 0 ||
                forestNavGridCols <= 0 ||
                forestNavCellSize <= 0.0001f)
            {
                return;
            }

            Vector3[] vertices = terrainMesh.vertices;
            var surfaceData = new List<Vector4>(vertices.Length);
            terrainMesh.GetUVs(3, surfaceData);
            if (surfaceData.Count != vertices.Length)
                return;

            float baseAoRadius = Mathf.Max(0.12f, cfg.forestFloorAORadiusInTileRadii * tileRadius);
            float maxQueryRadius = baseAoRadius * 1.45f;
            float maxQueryRadiusSq = maxQueryRadius * maxQueryRadius;
            float densityScale = Mathf.Max(0.05f, cfg.forestFloorAODensityScale);
            float refCanopyRadius = Mathf.Max(0.05f, 0.35f * tileRadius);
            int searchRange = Mathf.Max(1, Mathf.CeilToInt(maxQueryRadius / forestNavCellSize));

            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 v = vertices[i];
                if (v.y <= 0.005f)
                    continue;

                float wrappedX = WrapCanonicalX(v.x);
                int cellX = Mathf.FloorToInt((wrappedX + worldWidth * 0.5f) / forestNavCellSize) % forestNavGridCols;
                if (cellX < 0)
                    cellX += forestNavGridCols;
                int cellZ = Mathf.FloorToInt((v.z + mapDepth * 0.5f) / forestNavCellSize);

                float aoAccum = 0f;
                for (int dz = -searchRange; dz <= searchRange; dz++)
                {
                    int nz = cellZ + dz;
                    for (int dx = -searchRange; dx <= searchRange; dx++)
                    {
                        int nx = (cellX + dx) % forestNavGridCols;
                        if (nx < 0)
                            nx += forestNavGridCols;

                        if (!forestNavSpatialGrid.TryGetValue(new Vector2Int(nx, nz), out List<SpatialTreePoint> bucket))
                            continue;

                        for (int b = 0; b < bucket.Count; b++)
                        {
                            SpatialTreePoint pt = bucket[b];
                            float ddx = WrappedDeltaX(wrappedX, pt.X, worldWidth);
                            float ddz = v.z - pt.Z;
                            float dSq = ddx * ddx + ddz * ddz;
                            if (dSq >= maxQueryRadiusSq)
                                continue;

                            float sizeRatio = Mathf.Clamp(pt.CanopyRadius / refCanopyRadius, 0.65f, 1.45f);
                            float effRadius = baseAoRadius * sizeRatio;
                            if (dSq >= effRadius * effRadius)
                                continue;

                            float dist = Mathf.Sqrt(dSq);
                            float t = 1f - Mathf.Clamp01(dist / effRadius);
                            aoAccum += t * t * (3f - 2f * t);
                        }
                    }
                }

                if (aoAccum > 0.0001f)
                {
                    float ao = Mathf.Clamp01(1f - Mathf.Exp(-aoAccum * densityScale));
                    Vector4 s = surfaceData[i];
                    s.z = ao;
                    surfaceData[i] = s;
                }
            }

            terrainMesh.SetUVs(3, surfaceData);
        }

        private int GetOrCreateSnowVariantPrefabIndex(int basePrefabIndex, Material instancedSnowMaterial)
        {
            if (snowVariantPrefabIndices.TryGetValue(basePrefabIndex, out int existingIndex))
                return existingIndex;

            TreePrefabRenderData baseData = compiledTreePrefabs[basePrefabIndex];
            var snowLods = new TreeLodLevel[baseData.LodLevels.Length];
            for (int l = 0; l < baseData.LodLevels.Length; l++)
            {
                TreeSubMeshPart[] baseParts = baseData.LodLevels[l].Parts;
                var snowParts = new TreeSubMeshPart[baseParts.Length];
                for (int p = 0; p < baseParts.Length; p++)
                {
                    TreeSubMeshPart src = baseParts[p];
                    snowParts[p] = new TreeSubMeshPart(
                        src.Mesh,
                        src.SubMeshIndex,
                        instancedSnowMaterial,
                        src.LocalToRoot);
                }
                snowLods[l] = new TreeLodLevel(snowParts);
            }

            int variantIndex = compiledTreePrefabs.Count;
            compiledTreePrefabs.Add(new TreePrefabRenderData(
                baseData.SourcePrefab,
                snowLods,
                baseData.NativeMinY,
                baseData.NativeHeight));
            snowVariantPrefabIndices.Add(basePrefabIndex, variantIndex);
            return variantIndex;
        }

        private void RegisterBiomePrefabs(
            ForestBiomeCategory biome,
            GameObject[] prefabs,
            ForestVegetationSettings cfg,
            Dictionary<(GameObject, ForestBiomeCategory), int> prefabToIndex,
            Dictionary<(Material, ForestBiomeCategory), Material> instancedMaterialCache)
        {
            if (prefabs == null || prefabs.Length == 0)
            {
                biomePrefabIndices[biome] = Array.Empty<int>();
                return;
            }

            Color biomeTint = GetBiomeColorTint(biome, cfg);
            bool applyTint = cfg.enableBiomeColorHarmonization;

            var indices = new List<int>(prefabs.Length);
            for (int i = 0; i < prefabs.Length; i++)
            {
                GameObject prefab = prefabs[i];
                if (prefab == null)
                    continue;

                var key = (prefab, biome);
                if (!prefabToIndex.TryGetValue(key, out int compiledIndex))
                {
                    TreePrefabRenderData data = ExtractTreePrefabRenderData(
                        prefab,
                        biome,
                        biomeTint,
                        applyTint,
                        instancedMaterialCache);
                    if (data == null)
                        continue;

                    compiledIndex = compiledTreePrefabs.Count;
                    compiledTreePrefabs.Add(data);
                    prefabToIndex.Add(key, compiledIndex);
                }

                indices.Add(compiledIndex);
            }

            biomePrefabIndices[biome] = indices.ToArray();
        }

        private TreePrefabRenderData ExtractTreePrefabRenderData(
            GameObject prefab,
            ForestBiomeCategory biome,
            Color biomeTint,
            bool applyTint,
            Dictionary<(Material, ForestBiomeCategory), Material> instancedMaterialCache)
        {
            var lodLevels = new List<TreeLodLevel>();
            Matrix4x4 rootWorldToLocal = prefab.transform.worldToLocalMatrix;

            LODGroup lodGroup = prefab.GetComponentInChildren<LODGroup>(true);
            if (lodGroup != null)
            {
                LOD[] lods = lodGroup.GetLODs();
                for (int l = 0; l < lods.Length; l++)
                {
                    List<TreeSubMeshPart> parts = ExtractPartsFromRenderers(
                        lods[l].renderers,
                        rootWorldToLocal,
                        biome,
                        biomeTint,
                        applyTint,
                        instancedMaterialCache);
                    if (parts.Count > 0)
                        lodLevels.Add(new TreeLodLevel(parts.ToArray()));
                }
            }

            if (lodLevels.Count == 0)
            {
                MeshRenderer[] allRenderers = prefab.GetComponentsInChildren<MeshRenderer>(true);
                List<TreeSubMeshPart> parts = ExtractPartsFromRenderers(
                    allRenderers,
                    rootWorldToLocal,
                    biome,
                    biomeTint,
                    applyTint,
                    instancedMaterialCache);
                if (parts.Count > 0)
                    lodLevels.Add(new TreeLodLevel(parts.ToArray()));
            }

            if (lodLevels.Count == 0)
            {
                Debug.LogWarning(
                    $"[ProceduralHexWorld] Tree prefab '{prefab.name}' has no valid MeshRenderer/MeshFilter parts.",
                    this);
                return null;
            }

            // Compute combined local bounds from LOD0 to normalize height and snap base Y
            bool hasBounds = false;
            Bounds combinedBounds = default;
            TreeSubMeshPart[] lod0Parts = lodLevels[0].Parts;
            for (int i = 0; i < lod0Parts.Length; i++)
            {
                Bounds partBounds = TransformBounds(lod0Parts[i].Mesh.bounds, lod0Parts[i].LocalToRoot);
                if (!hasBounds)
                {
                    combinedBounds = partBounds;
                    hasBounds = true;
                }
                else
                {
                    combinedBounds.Encapsulate(partBounds);
                }
            }

            float nativeMinY = hasBounds ? combinedBounds.min.y : 0f;
            float nativeHeight = hasBounds ? Mathf.Max(0.05f, combinedBounds.size.y) : 1f;

            return new TreePrefabRenderData(
                prefab,
                lodLevels.ToArray(),
                nativeMinY,
                nativeHeight);
        }

        private List<TreeSubMeshPart> ExtractPartsFromRenderers(
            Renderer[] renderers,
            Matrix4x4 rootWorldToLocal,
            ForestBiomeCategory biome,
            Color biomeTint,
            bool applyTint,
            Dictionary<(Material, ForestBiomeCategory), Material> instancedMaterialCache)
        {
            var parts = new List<TreeSubMeshPart>();
            if (renderers == null)
                return parts;

            for (int r = 0; r < renderers.Length; r++)
            {
                MeshRenderer meshRenderer = renderers[r] as MeshRenderer;
                if (meshRenderer == null || !meshRenderer.enabled)
                    continue;

                MeshFilter meshFilter = meshRenderer.GetComponent<MeshFilter>();
                if (meshFilter == null || meshFilter.sharedMesh == null)
                    continue;

                Mesh mesh = meshFilter.sharedMesh;
                Material[] sharedMaterials = meshRenderer.sharedMaterials;
                if (sharedMaterials == null || sharedMaterials.Length == 0)
                    continue;

                Matrix4x4 localToRoot = rootWorldToLocal * meshRenderer.transform.localToWorldMatrix;
                int subMeshCount = Mathf.Min(mesh.subMeshCount, sharedMaterials.Length);

                for (int s = 0; s < subMeshCount; s++)
                {
                    Material sourceMat = sharedMaterials[s];
                    if (sourceMat == null)
                        continue;

                    Material instancedMat = GetOrCreateInstancedMaterial(
                        sourceMat,
                        biome,
                        biomeTint,
                        applyTint,
                        instancedMaterialCache);
                    parts.Add(new TreeSubMeshPart(mesh, s, instancedMat, localToRoot));
                }
            }

            return parts;
        }

        private Material GetOrCreateInstancedMaterial(
            Material sourceMaterial,
            ForestBiomeCategory biome,
            Color biomeTint,
            bool applyTint,
            Dictionary<(Material, ForestBiomeCategory), Material> cache)
        {
            var cacheKey = (sourceMaterial, biome);
            if (cache.TryGetValue(cacheKey, out Material cached))
                return cached;

            bool needsTint = applyTint &&
                             (Mathf.Abs(biomeTint.r - 1f) > 0.005f ||
                              Mathf.Abs(biomeTint.g - 1f) > 0.005f ||
                              Mathf.Abs(biomeTint.b - 1f) > 0.005f);

            bool needsUrpUpgrade = sourceMaterial.shader != null &&
                                   (sourceMaterial.shader.name == "Standard" ||
                                    sourceMaterial.shader.name == "Legacy Shaders/Diffuse") &&
                                   GraphicsSettings.currentRenderPipeline != null;

            if (!needsUrpUpgrade && !needsTint && sourceMaterial.enableInstancing)
            {
                cache.Add(cacheKey, sourceMaterial);
                return sourceMaterial;
            }

            Material clone;
            if (needsUrpUpgrade)
            {
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
                if (urpLit != null)
                {
                    clone = new Material(urpLit)
                    {
                        name = $"{sourceMaterial.name} ({biome} URP Instanced)",
                        hideFlags = HideFlags.DontSave,
                        enableInstancing = true
                    };
                    Texture mainTex = sourceMaterial.HasProperty("_MainTex")
                        ? sourceMaterial.GetTexture("_MainTex")
                        : null;
                    if (mainTex != null && clone.HasProperty("_BaseMap"))
                        clone.SetTexture("_BaseMap", mainTex);
                    if (sourceMaterial.HasProperty("_Color") && clone.HasProperty("_BaseColor"))
                        clone.SetColor("_BaseColor", sourceMaterial.GetColor("_Color"));
                    if (clone.HasProperty("_Smoothness"))
                        clone.SetFloat("_Smoothness", 0.05f);
                    if (clone.HasProperty("_SpecularHighlights"))
                        clone.SetFloat("_SpecularHighlights", 0f);
                }
                else
                {
                    clone = new Material(sourceMaterial)
                    {
                        name = $"{sourceMaterial.name} ({biome} Instanced)",
                        hideFlags = HideFlags.DontSave,
                        enableInstancing = true
                    };
                }
            }
            else
            {
                clone = new Material(sourceMaterial)
                {
                    name = $"{sourceMaterial.name} ({biome} Instanced)",
                    hideFlags = HideFlags.DontSave,
                    enableInstancing = true
                };
            }

            if (needsTint)
            {
                if (clone.HasProperty("_BaseColor"))
                {
                    Color baseCol = clone.GetColor("_BaseColor");
                    clone.SetColor("_BaseColor", new Color(
                        baseCol.r * biomeTint.r,
                        baseCol.g * biomeTint.g,
                        baseCol.b * biomeTint.b,
                        baseCol.a));
                }
                if (clone.HasProperty("_Color"))
                {
                    Color col = clone.GetColor("_Color");
                    clone.SetColor("_Color", new Color(
                        col.r * biomeTint.r,
                        col.g * biomeTint.g,
                        col.b * biomeTint.b,
                        col.a));
                }
            }

            generatedMaterials.Add(clone);
            cache.Add(cacheKey, clone);
            return clone;
        }

        private static Color GetBiomeColorTint(ForestBiomeCategory biome, ForestVegetationSettings cfg)
        {
            switch (biome)
            {
                case ForestBiomeCategory.Rainforest: return cfg.rainforestTreeTint;
                case ForestBiomeCategory.Dry: return cfg.dryBiomeTreeTint;
                case ForestBiomeCategory.Cold: return cfg.coldBiomeTreeTint;
                default: return cfg.temperateTreeTint;
            }
        }

        private ForestBiomeCategory ClassifyForestBiome(HexTile tile, ForestVegetationSettings cfg)
        {
            // 1. Rainforest / Jungle
            if (tile.Feature == ProceduralHexFeature.Jungle ||
                (tile.Temperature >= cfg.rainforestMinTemperature &&
                 tile.Humidity >= cfg.rainforestMinHumidity))
            {
                return ForestBiomeCategory.Rainforest;
            }

            // 2. Cold biomes (Snow, Tundra, Boreal)
            if (tile.Terrain == ProceduralHexTerrain.Snow ||
                tile.Terrain == ProceduralHexTerrain.Tundra ||
                tile.Temperature <= cfg.coldBiomeMaxTemperature)
            {
                return ForestBiomeCategory.Cold;
            }

            // 3. Dry biomes (Savanna, warm dry Plains/Desert)
            if (tile.Terrain == ProceduralHexTerrain.Desert ||
                (tile.Temperature >= cfg.dryBiomeMinTemperature &&
                 tile.Humidity <= cfg.dryBiomeMaxHumidity))
            {
                return ForestBiomeCategory.Dry;
            }

            // 4. All other temperate biomes
            return ForestBiomeCategory.Temperate;
        }

        private int PickTreePrefabIndex(
            ForestBiomeCategory biome,
            float worldX,
            float worldZ,
            ForestVegetationSettings cfg,
            System.Random rng)
        {
            int[] pool = null;
            if (!biomePrefabIndices.TryGetValue(biome, out pool) || pool.Length == 0)
            {
                if (biome != ForestBiomeCategory.Temperate &&
                    biomePrefabIndices.TryGetValue(ForestBiomeCategory.Temperate, out int[] temperatePool) &&
                    temperatePool.Length > 0)
                {
                    pool = temperatePool;
                }
                else
                {
                    return compiledTreePrefabs.Count > 0 ? rng.Next(compiledTreePrefabs.Count) : -1;
                }
            }

            if (pool.Length == 1)
                return pool[0];

            float coherence = Mathf.Clamp01(cfg.speciesGroveCoherence);
            if (coherence <= 0.01f)
                return pool[rng.Next(pool.Length)];

            float groveFreq = Mathf.Max(0.05f, cfg.biomePatchNoiseFrequency * 1.35f);
            float groveNoise = EvaluatePeriodicForestNoise(worldX + 73.1f, worldZ - 51.7f, groveFreq);
            float blended = Mathf.Lerp((float)rng.NextDouble(), groveNoise, coherence);
            int index = Mathf.Clamp(Mathf.FloorToInt(blended * pool.Length), 0, pool.Length - 1);
            return pool[index];
        }

        private static float GetBiomeDensityMultiplier(ForestBiomeCategory biome, ForestVegetationSettings cfg)
        {
            switch (biome)
            {
                case ForestBiomeCategory.Rainforest: return cfg.rainforestDensityMultiplier;
                case ForestBiomeCategory.Dry: return cfg.dryBiomeDensityMultiplier;
                case ForestBiomeCategory.Cold: return cfg.coldDensityMultiplier;
                default: return cfg.temperateDensityMultiplier;
            }
        }

        private static float GetBiomeSpacingMultiplier(ForestBiomeCategory biome, ForestVegetationSettings cfg)
        {
            switch (biome)
            {
                case ForestBiomeCategory.Rainforest: return cfg.rainforestSpacingMultiplier;
                case ForestBiomeCategory.Dry: return cfg.dryBiomeSpacingMultiplier;
                default: return 1f;
            }
        }

        private static float GetBiomeScaleMultiplier(ForestBiomeCategory biome, ForestVegetationSettings cfg)
        {
            switch (biome)
            {
                case ForestBiomeCategory.Rainforest: return cfg.rainforestScaleMultiplier;
                case ForestBiomeCategory.Dry: return cfg.dryBiomeScaleMultiplier;
                case ForestBiomeCategory.Cold: return cfg.coldBiomeScaleMultiplier;
                default: return cfg.temperateScaleMultiplier;
            }
        }

        private static bool IsTileAllowedForTreePlacement(HexTile tile)
        {
            if (!tile.IsLand || tile.IsGlacier)
                return false;

            switch (tile.Terrain)
            {
                case ProceduralHexTerrain.DeepOcean:
                case ProceduralHexTerrain.Coast:
                case ProceduralHexTerrain.Lake:
                case ProceduralHexTerrain.Glacier:
                case ProceduralHexTerrain.Shallows:
                case ProceduralHexTerrain.Mountain:
                case ProceduralHexTerrain.CoastalCliff:
                case ProceduralHexTerrain.CanyonPass:
                    return false;
            }

            if (tile.Feature == ProceduralHexFeature.Marsh ||
                tile.Feature == ProceduralHexFeature.Oasis ||
                tile.Feature == ProceduralHexFeature.Ford)
            {
                return false;
            }

            return true;
        }

        private bool TryGetNearestTileCoords(float worldX, float worldZ, out int column, out int row)
        {
            float mapCenterZ = 1.5f * tileRadius * (mapHeight - 1) * 0.5f;
            float horizontalSpacing = Mathf.Sqrt(3f) * tileRadius;
            int approxRow = Mathf.RoundToInt((worldZ + mapCenterZ) / (1.5f * tileRadius));

            int bestCol = -1;
            int bestRow = -1;
            float bestDistSq = float.MaxValue;

            for (int r = approxRow - 1; r <= approxRow + 1; r++)
            {
                if (r < 0 || r >= mapHeight)
                    continue;

                float rowOffset = r % 2 == 0 ? 0f : 0.5f;
                float shiftedX = (worldX + worldWidth * 0.5f) / horizontalSpacing - rowOffset;
                int approxCol = Mathf.RoundToInt(shiftedX);

                for (int dc = -1; dc <= 1; dc++)
                {
                    int c = (approxCol + dc) % mapWidth;
                    if (c < 0)
                        c += mapWidth;

                    Vector3 center = GetTileCenter(c, r, 0f);
                    float dx = WrappedDeltaX(worldX, center.x, worldWidth);
                    float dz = worldZ - center.z;
                    float distSq = dx * dx + dz * dz;
                    if (distSq < bestDistSq)
                    {
                        bestDistSq = distSq;
                        bestCol = c;
                        bestRow = r;
                    }
                }
            }

            column = bestCol;
            row = bestRow;
            return bestCol >= 0 && bestRow >= 0;
        }

        private float SampleTerrainSlopeDegrees(TerrainHeightGrid heightGrid, float worldX, float worldZ)
        {
            float epsX = Mathf.Max(0.05f, heightGrid.StepX);
            float epsZ = Mathf.Max(0.05f, heightGrid.StepZ);

            float hL = heightGrid.SampleBilinear(worldX - epsX, worldZ, worldWidth);
            float hR = heightGrid.SampleBilinear(worldX + epsX, worldZ, worldWidth);
            float hD = heightGrid.SampleBilinear(worldX, worldZ - epsZ, worldWidth);
            float hU = heightGrid.SampleBilinear(worldX, worldZ + epsZ, worldWidth);

            var normal = new Vector3(
                (hL - hR) / (epsX * 2f),
                1f,
                (hD - hU) / (epsZ * 2f)).normalized;

            return Vector3.Angle(Vector3.up, normal);
        }

        private bool IsPointInsideRiverClearance(
            float worldX,
            float worldZ,
            List<CurvedRiverSegment> riverSegments,
            ForestVegetationSettings cfg)
        {
            if (riverSegments == null || riverSegments.Count == 0)
                return false;

            float widthMult = Mathf.Max(1f, cfg.riverClearanceWidthMultiplier);
            float extraPad = Mathf.Max(0f, cfg.riverExtraClearanceInTileRadii) * tileRadius;
            float maxSearchPad = tileRadius * 0.45f * widthMult + extraPad;

            for (int i = 0; i < riverSegments.Count; i++)
            {
                CurvedRiverSegment seg = riverSegments[i];
                if (worldZ < seg.MinZ - maxSearchPad || worldZ > seg.MaxZ + maxSearchPad)
                    continue;

                float segMidX = (seg.Start.x + seg.End.x) * 0.5f;
                float shiftX = Mathf.Round((worldX - segMidX) / worldWidth) * worldWidth;
                float localX = worldX - shiftX;
                if (localX < seg.MinX - maxSearchPad || localX > seg.MaxX + maxSearchPad)
                    continue;

                float clearance = seg.HalfWidth * widthMult + extraPad;
                float dist = DistanceToRiverSegment(new Vector2(localX, worldZ), seg.Start, seg.End);
                if (dist <= clearance)
                    return true;
            }

            return false;
        }

        private bool IsNearStartingLocation(float worldX, float worldZ, float clearanceSq)
        {
            if (startPositions == null || startPositions.Length == 0)
                return false;

            for (int i = 0; i < startPositions.Length; i++)
            {
                Vector3 start = startPositions[i];
                float dx = WrappedDeltaX(worldX, start.x, worldWidth);
                float dz = worldZ - start.z;
                if (dx * dx + dz * dz < clearanceSq)
                    return true;
            }

            return false;
        }

        private bool HasNearbyTree(
            Dictionary<Vector2Int, List<SpatialTreePoint>> spatialGrid,
            int hashGridCols,
            float cellSize,
            float worldX,
            float worldZ,
            float candidateSpacing)
        {
            int cellX = Mathf.FloorToInt((worldX + worldWidth * 0.5f) / cellSize) % hashGridCols;
            if (cellX < 0)
                cellX += hashGridCols;
            int cellZ = Mathf.FloorToInt((worldZ + mapDepth * 0.5f) / cellSize);

            int searchRange = Mathf.Max(1, Mathf.CeilToInt(candidateSpacing / cellSize));

            for (int dz = -searchRange; dz <= searchRange; dz++)
            {
                int nz = cellZ + dz;
                for (int dx = -searchRange; dx <= searchRange; dx++)
                {
                    int nx = (cellX + dx) % hashGridCols;
                    if (nx < 0)
                        nx += hashGridCols;

                    if (!spatialGrid.TryGetValue(new Vector2Int(nx, nz), out List<SpatialTreePoint> bucket))
                        continue;

                    for (int i = 0; i < bucket.Count; i++)
                    {
                        SpatialTreePoint existing = bucket[i];
                        float deltaX = WrappedDeltaX(worldX, existing.X, worldWidth);
                        float deltaZ = worldZ - existing.Z;
                        float minSpacing = (candidateSpacing + existing.Spacing) * 0.5f;
                        if (deltaX * deltaX + deltaZ * deltaZ < minSpacing * minSpacing)
                            return true;
                    }
                }
            }

            return false;
        }

        private void InsertSpatialTreePoint(
            Dictionary<Vector2Int, List<SpatialTreePoint>> spatialGrid,
            int hashGridCols,
            float cellSize,
            float worldX,
            float worldZ,
            float spacing,
            float canopyRadius)
        {
            int cellX = Mathf.FloorToInt((worldX + worldWidth * 0.5f) / cellSize) % hashGridCols;
            if (cellX < 0)
                cellX += hashGridCols;
            int cellZ = Mathf.FloorToInt((worldZ + mapDepth * 0.5f) / cellSize);

            var key = new Vector2Int(cellX, cellZ);
            if (!spatialGrid.TryGetValue(key, out List<SpatialTreePoint> bucket))
            {
                bucket = new List<SpatialTreePoint>(4);
                spatialGrid.Add(key, bucket);
            }
            bucket.Add(new SpatialTreePoint(worldX, worldZ, spacing, canopyRadius));
        }

        private float EvaluatePeriodicForestNoise(float worldX, float worldZ, float frequency)
        {
            float freq = Mathf.Max(0.05f, frequency);
            float angle = ((worldX + worldWidth * 0.5f) / Mathf.Max(1f, worldWidth)) * Mathf.PI * 2f;
            float ringRadius = Mathf.Max(1f, worldWidth * freq / (Mathf.PI * 2f));
            float nx = Mathf.Cos(angle) * ringRadius + 13.7f;
            float nz = Mathf.Sin(angle) * ringRadius + worldZ * freq + 29.1f;
            return Mathf.PerlinNoise(nx, nz);
        }

        private float WrapCanonicalX(float x)
        {
            return Mathf.Repeat(x + worldWidth * 0.5f, worldWidth) - worldWidth * 0.5f;
        }

        private static float WrappedDeltaX(float a, float b, float period)
        {
            float half = period * 0.5f;
            return Mathf.Repeat(a - b + half, period) - half;
        }

        private static List<Matrix4x4[]> SliceMatrices(List<Matrix4x4> source)
        {
            var batches = new List<Matrix4x4[]>(Mathf.CeilToInt(source.Count / (float)MaxInstancesPerBatch));
            for (int offset = 0; offset < source.Count; offset += MaxInstancesPerBatch)
            {
                int count = Mathf.Min(MaxInstancesPerBatch, source.Count - offset);
                var batch = new Matrix4x4[count];
                source.CopyTo(offset, batch, 0, count);
                batches.Add(batch);
            }
            return batches;
        }

        private static List<Matrix4x4[]> SliceMatricesWithLocalTransform(
            List<Matrix4x4> source,
            Matrix4x4 localToRoot)
        {
            var batches = new List<Matrix4x4[]>(Mathf.CeilToInt(source.Count / (float)MaxInstancesPerBatch));
            for (int offset = 0; offset < source.Count; offset += MaxInstancesPerBatch)
            {
                int count = Mathf.Min(MaxInstancesPerBatch, source.Count - offset);
                var batch = new Matrix4x4[count];
                for (int i = 0; i < count; i++)
                {
                    batch[i] = source[offset + i] * localToRoot;
                }
                batches.Add(batch);
            }
            return batches;
        }

        private static List<Matrix4x4[]> ShiftBatchesX(List<Matrix4x4[]> sourceBatches, float offsetX)
        {
            var shifted = new List<Matrix4x4[]>(sourceBatches.Count);
            for (int b = 0; b < sourceBatches.Count; b++)
            {
                Matrix4x4[] src = sourceBatches[b];
                var dst = new Matrix4x4[src.Length];
                for (int i = 0; i < src.Length; i++)
                {
                    Matrix4x4 m = src[i];
                    m.m03 += offsetX;
                    dst[i] = m;
                }
                shifted.Add(dst);
            }
            return shifted;
        }

        private static bool IsMatrixIdentity(Matrix4x4 m)
        {
            const float eps = 0.0001f;
            return Mathf.Abs(m.m00 - 1f) < eps && Mathf.Abs(m.m01) < eps && Mathf.Abs(m.m02) < eps && Mathf.Abs(m.m03) < eps &&
                   Mathf.Abs(m.m10) < eps && Mathf.Abs(m.m11 - 1f) < eps && Mathf.Abs(m.m12) < eps && Mathf.Abs(m.m13) < eps &&
                   Mathf.Abs(m.m20) < eps && Mathf.Abs(m.m21) < eps && Mathf.Abs(m.m22 - 1f) < eps && Mathf.Abs(m.m23) < eps &&
                   Mathf.Abs(m.m30) < eps && Mathf.Abs(m.m31) < eps && Mathf.Abs(m.m32) < eps && Mathf.Abs(m.m33 - 1f) < eps;
        }

        private static Bounds TransformBounds(Bounds localBounds, Matrix4x4 matrix)
        {
            Vector3 min = localBounds.min;
            Vector3 max = localBounds.max;

            Vector3 c0 = matrix.MultiplyPoint3x4(new Vector3(min.x, min.y, min.z));
            var result = new Bounds(c0, Vector3.zero);
            result.Encapsulate(matrix.MultiplyPoint3x4(new Vector3(max.x, min.y, min.z)));
            result.Encapsulate(matrix.MultiplyPoint3x4(new Vector3(min.x, max.y, min.z)));
            result.Encapsulate(matrix.MultiplyPoint3x4(new Vector3(max.x, max.y, min.z)));
            result.Encapsulate(matrix.MultiplyPoint3x4(new Vector3(min.x, min.y, max.z)));
            result.Encapsulate(matrix.MultiplyPoint3x4(new Vector3(max.x, min.y, max.z)));
            result.Encapsulate(matrix.MultiplyPoint3x4(new Vector3(min.x, max.y, max.z)));
            result.Encapsulate(matrix.MultiplyPoint3x4(new Vector3(max.x, max.y, max.z)));
            return result;
        }

        private void RegisterEditorSceneViewForestRender()
        {
#if UNITY_EDITOR
            if (isRegisteredForSceneViewForestRender)
                return;

            SceneView.duringSceneGui += OnEditorSceneViewForestRender;
            isRegisteredForSceneViewForestRender = true;
#endif
        }

        private void UnregisterEditorSceneViewForestRender()
        {
#if UNITY_EDITOR
            if (!isRegisteredForSceneViewForestRender)
                return;

            SceneView.duringSceneGui -= OnEditorSceneViewForestRender;
            isRegisteredForSceneViewForestRender = false;
#endif
        }

#if UNITY_EDITOR
        private void OnEditorSceneViewForestRender(SceneView sceneView)
        {
            // During Play Mode, LateUpdate submits with camera = null so Scene View receives
            // full shadow + color passes automatically without missing the shadowmap pass.
            if (this == null || !isActiveAndEnabled || Application.isPlaying)
                return;

            if (sceneView != null && sceneView.camera != null && hasActiveForestVegetation)
            {
                RenderLoadedForestChunks(sceneView.camera);
            }
        }
#endif
    }
}

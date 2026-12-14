using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TerraIncognita.World
{
    public sealed partial class ProceduralHexWorld
    {
        private bool[,] openOceanTiles;
        private readonly List<Vector2> cachedRiverMouthPositions = new List<Vector2>();
        private Material activeCoastalOceanMaterial;
        private Material activeRiverWaterMaterial;

        private readonly struct TerrainHeightGrid
        {
            public readonly float[] Heights;
            public readonly int Columns;
            public readonly int Rows;
            public readonly float StartX;
            public readonly float StartZ;
            public readonly float StepX;
            public readonly float StepZ;

            public TerrainHeightGrid(
                float[] heights,
                int columns,
                int rows,
                float startX,
                float startZ,
                float stepX,
                float stepZ)
            {
                Heights = heights;
                Columns = columns;
                Rows = rows;
                StartX = startX;
                StartZ = startZ;
                StepX = stepX;
                StepZ = stepZ;
            }

            public float SampleBilinear(float worldX, float worldZ, float worldWidth)
            {
                if (Heights == null || Columns < 2 || Rows < 2)
                    return 0f;

                float wrappedX = Mathf.Repeat(worldX - StartX, worldWidth);
                float fx = wrappedX / StepX;
                float fz = Mathf.Clamp((worldZ - StartZ) / StepZ, 0f, Rows - 1.0001f);

                int c0 = Mathf.FloorToInt(fx) % (Columns - 1);
                if (c0 < 0) c0 += Columns - 1;
                int c1 = (c0 + 1) % (Columns - 1);
                int r0 = Mathf.Clamp(Mathf.FloorToInt(fz), 0, Rows - 2);
                int r1 = r0 + 1;

                float tx = fx - Mathf.Floor(fx);
                float tz = fz - r0;

                float h00 = Heights[r0 * Columns + c0];
                float h10 = Heights[r0 * Columns + c1];
                float h01 = Heights[r1 * Columns + c0];
                float h11 = Heights[r1 * Columns + c1];

                float h0 = Mathf.Lerp(h00, h10, tx);
                float h1 = Mathf.Lerp(h01, h11, tx);
                return Mathf.Lerp(h0, h1, tz);
            }
        }

        private void ClassifyOpenOceanTiles()
        {
            openOceanTiles = new bool[mapWidth, mapHeight];
            if (tiles == null || mapWidth <= 0 || mapHeight <= 0)
                return;

            int totalWaterTiles = 0;
            for (int r = 0; r < mapHeight; r++)
            {
                for (int c = 0; c < mapWidth; c++)
                {
                    if (!tiles[c, r].IsLand)
                        totalWaterTiles++;
                }
            }

            if (totalWaterTiles == 0)
                return;

            var visited = new bool[mapWidth, mapHeight];
            var frontier = new Queue<Vector2Int>();
            var components = new List<(List<Vector2Int> Tiles, bool TouchesBoundary)>();
            int largestIndex = -1;
            int largestSize = 0;

            for (int r = 0; r < mapHeight; r++)
            {
                for (int c = 0; c < mapWidth; c++)
                {
                    HexTile startTile = tiles[c, r];
                    if (visited[c, r] || startTile.IsLand || startTile.Terrain == ProceduralHexTerrain.Lake)
                        continue;

                    var comp = new List<Vector2Int>();
                    bool touchesBoundary = false;
                    visited[c, r] = true;
                    frontier.Enqueue(new Vector2Int(c, r));

                    while (frontier.Count > 0)
                    {
                        Vector2Int cur = frontier.Dequeue();
                        comp.Add(cur);

                        if (cur.y == 0 || cur.y == mapHeight - 1 ||
                            (forcedOceanTiles != null && forcedOceanTiles[cur.x, cur.y]))
                        {
                            touchesBoundary = true;
                        }

                        List<Vector2Int> neighbors = GetNeighbors(cur.x, cur.y);
                        for (int i = 0; i < neighbors.Count; i++)
                        {
                            Vector2Int n = neighbors[i];
                            if (visited[n.x, n.y])
                                continue;

                            HexTile nTile = tiles[n.x, n.y];
                            if (nTile.IsLand || nTile.Terrain == ProceduralHexTerrain.Lake)
                                continue;

                            visited[n.x, n.y] = true;
                            frontier.Enqueue(n);
                        }
                    }

                    if (comp.Count > largestSize)
                    {
                        largestSize = comp.Count;
                        largestIndex = components.Count;
                    }

                    components.Add((comp, touchesBoundary));
                }
            }

            CoastalGenerationSettings cfg = GetCoastalSettings();
            int minTiles = Mathf.Max(4, cfg.minOpenOceanTileCount);
            float minShare = Mathf.Clamp(cfg.minOpenOceanWaterShare, 0f, 0.5f);

            for (int i = 0; i < components.Count; i++)
            {
                var comp = components[i];
                float share = comp.Tiles.Count / (float)totalWaterTiles;
                bool qualifies = (comp.TouchesBoundary || i == largestIndex) &&
                                 comp.Tiles.Count >= minTiles &&
                                 share >= minShare;
                if (!qualifies)
                    continue;

                for (int j = 0; j < comp.Tiles.Count; j++)
                {
                    Vector2Int t = comp.Tiles[j];
                    openOceanTiles[t.x, t.y] = true;
                }
            }
        }

        private CoastalGenerationSettings GetCoastalSettings()
        {
            if (coastalSettings == null)
                coastalSettings = new CoastalGenerationSettings();
            return coastalSettings;
        }

        private bool HasAdjacentOpenOcean(int column, int row, out int openOceanNeighborCount)
        {
            openOceanNeighborCount = 0;
            if (openOceanTiles == null)
                return false;

            List<Vector2Int> neighbors = GetNeighbors(column, row);
            for (int i = 0; i < neighbors.Count; i++)
            {
                Vector2Int n = neighbors[i];
                if (!tiles[n.x, n.y].IsLand && openOceanTiles[n.x, n.y])
                    openOceanNeighborCount++;
            }

            return openOceanNeighborCount > 0;
        }

        private void CollectRiverMouthPositions()
        {
            cachedRiverMouthPositions.Clear();
            if (tiles == null)
                return;

            for (int r = 0; r < mapHeight; r++)
            {
                for (int c = 0; c < mapWidth; c++)
                {
                    HexTile tile = tiles[c, r];
                    if (!tile.HasRiver || !tile.HasRiverNext)
                        continue;

                    Vector2Int next = tile.RiverNext;
                    if (!IsInsideMap(next.x, next.y))
                        continue;

                    if (IsRiverWaterDestination(tiles[next.x, next.y]))
                    {
                        Vector3 landPos = GetTileCenter(c, r, 0f);
                        Vector3 waterPos = GetWrappedTileCenter(next, landPos);
                        Vector3 mouthMid = Vector3.Lerp(landPos, waterPos, 0.5f);
                        float wrappedX = Mathf.Repeat(mouthMid.x + worldWidth * 0.5f, worldWidth) - worldWidth * 0.5f;
                        cachedRiverMouthPositions.Add(new Vector2(wrappedX, mouthMid.z));
                    }
                }
            }
        }

        private bool IsNearRiverMouth(float worldX, float worldZ, float radiusWorld)
        {
            if (cachedRiverMouthPositions.Count == 0 || radiusWorld <= 0.001f)
                return false;

            float wrappedX = Mathf.Repeat(worldX + worldWidth * 0.5f, worldWidth) - worldWidth * 0.5f;
            float radiusSq = radiusWorld * radiusWorld;

            for (int i = 0; i < cachedRiverMouthPositions.Count; i++)
            {
                Vector2 mouth = cachedRiverMouthPositions[i];
                float dx = Mathf.Abs(wrappedX - mouth.x);
                dx = Mathf.Min(dx, worldWidth - dx);
                float dz = worldZ - mouth.y;
                if (dx * dx + dz * dz <= radiusSq)
                    return true;
            }

            return false;
        }

        private float SampleRiverMouthMask(float worldX, float worldZ)
        {
            if (cachedRiverMouthPositions.Count == 0)
                return 0f;

            CoastalGenerationSettings cfg = GetCoastalSettings();
            float innerRadius = tileRadius * 0.55f;
            float outerRadius = tileRadius * Mathf.Max(0.85f, cfg.riverMouthExclusionRadiusTiles * 0.85f);
            float wrappedX = Mathf.Repeat(worldX + worldWidth * 0.5f, worldWidth) - worldWidth * 0.5f;
            float best = 0f;

            for (int i = 0; i < cachedRiverMouthPositions.Count; i++)
            {
                Vector2 mouth = cachedRiverMouthPositions[i];
                float dx = Mathf.Abs(wrappedX - mouth.x);
                dx = Mathf.Min(dx, worldWidth - dx);
                float dz = worldZ - mouth.y;
                float dist = Mathf.Sqrt(dx * dx + dz * dz);
                if (dist >= outerRadius)
                    continue;

                float mask = 1f - SmoothStep01(innerRadius, outerRadius, dist);
                if (mask > best)
                    best = mask;
            }

            return best;
        }

        private void GenerateSelectiveCoastalCliffs(System.Random random)
        {
            CoastalGenerationSettings cfg = GetCoastalSettings();
            if (coastalCliffMask == null)
                coastalCliffMask = new float[mapWidth, mapHeight];
            else
                Array.Clear(coastalCliffMask, 0, coastalCliffMask.Length);

            if (coastalHighlandMask == null)
                coastalHighlandMask = new float[mapWidth, mapHeight];
            else
                Array.Clear(coastalHighlandMask, 0, coastalHighlandMask.Length);

            if (coastalCliffOffshoreMask == null)
                coastalCliffOffshoreMask = new float[mapWidth, mapHeight];
            else
                Array.Clear(coastalCliffOffshoreMask, 0, coastalCliffOffshoreMask.Length);

            coastalCliffTileCount = 0;
            ClassifyOpenOceanTiles();
            CollectRiverMouthPositions();

            if (!cfg.enableCoastalCliffs || cfg.cliffTargetCoverage <= 0.001f || cliffNoise == null)
                return;

            float riverExclWorld = cfg.excludeNearRiverMouths
                ? cfg.riverMouthExclusionRadiusTiles * tileRadius
                : 0f;
            float fordExclWorld = cfg.excludeNearFords
                ? cfg.fordExclusionRadiusTiles * tileRadius
                : 0f;

            // Collect ford positions if exclusion enabled
            var fordPositions = new List<Vector2>();
            if (cfg.excludeNearFords && fordMask != null)
            {
                for (int r = 0; r < mapHeight; r++)
                {
                    for (int c = 0; c < mapWidth; c++)
                    {
                        if (tiles[c, r].IsFord || fordMask[c, r] > 0.25f)
                        {
                            Vector3 pos = GetTileCenter(c, r, 0f);
                            fordPositions.Add(new Vector2(pos.x, pos.z));
                        }
                    }
                }
            }

            // Precompute solid-land distance to water (treating barely-emergent sandbar bridges as water)
            // and require genuine inland hinterland backing so small islands, sandspit tips, narrow
            // peninsula arms, and thin coastal necks never spawn abnormal cliff pillars or warts.
            bool uninitIslandLimits = cfg.minLandmassTilesForCliffs <= 0;
            int minLandmassTiles = uninitIslandLimits ? 18 : Mathf.Clamp(cfg.minLandmassTilesForCliffs, 4, 200);
            int minInteriorTiles = uninitIslandLimits ? 4 : Mathf.Clamp(cfg.minInteriorTilesForCliffs, 1, 50);
            int[,] distToWater = ComputeSolidLandDistanceToWater();
            bool[,] landmassAllowsCliffs = ComputeLandmassCliffEligibility(distToWater, minLandmassTiles, minInteriorTiles);

            // 1. Score all eligible open-ocean coastal land tiles backed by real inland hinterland
            var eligible = new List<(Vector2Int Coord, float Score)>();
            var scoreGrid = new float[mapWidth, mapHeight];
            var eligibleGrid = new bool[mapWidth, mapHeight];
            bool requireDeepHinterland = mapType != ProceduralHexMapType.Archipelago;

            for (int r = 0; r < mapHeight; r++)
            {
                for (int c = 0; c < mapWidth; c++)
                {
                    if (!landmassAllowsCliffs[c, r] || distToWater[c, r] != 1)
                        continue;

                    HexTile tile = tiles[c, r];
                    if (!tile.IsLand || tile.IsGlacier || tile.HasRiver ||
                        tile.Terrain == ProceduralHexTerrain.CanyonPass)
                    {
                        continue;
                    }

                    if (cfg.excludeHighMountains &&
                        (tile.Terrain == ProceduralHexTerrain.Mountain ||
                         (mountainRangeMask != null && mountainRangeMask[c, r] >= mountainRangeTileThreshold * 0.85f)))
                    {
                        continue;
                    }

                    if (!HasAdjacentOpenOcean(c, r, out int openOceanCount))
                        continue;

                    // Exclude 1-tile-wide peninsula tips surrounded by ocean on 5+ sides, and require
                    // reaching interior land (dist >= 2) within 2 hops (keeps convex capes on continents
                    // unbroken while excluding thin 1-2 tile peninsula arms, spits, and small islands).
                    if (openOceanCount > 4 || !ReachesInteriorWithinTwoHops(c, r, distToWater))
                        continue;

                    Vector3 center = GetTileCenter(c, r, 0f);
                    if (cfg.excludeNearRiverMouths && IsNearRiverMouth(center.x, center.z, riverExclWorld))
                        continue;

                    if (cfg.excludeNearFords && fordPositions.Count > 0 && IsNearAnyPoint(center.x, center.z, fordPositions, fordExclWorld))
                        continue;

                    float noiseVal = Noise01(cliffNoise, center.x, center.z);
                    float headlandBonus = openOceanCount >= cfg.minAdjacentOpenOceanForHeadland
                        ? Mathf.InverseLerp(Mathf.Min(2f, cfg.minAdjacentOpenOceanForHeadland - 1f), 4f, openOceanCount)
                        : 0f;
                    float score = Mathf.Clamp01(
                        noiseVal * (1f - cfg.headlandAffinity * 0.40f) +
                        headlandBonus * (cfg.headlandAffinity * 0.45f));

                    scoreGrid[c, r] = score;
                    eligibleGrid[c, r] = true;
                    eligible.Add((new Vector2Int(c, r), score));
                }
            }

            if (eligible.Count == 0)
                return;

            // 2. Grow cohesive coastal cliff stretches along a single continuous shoreline
            //    (sharing a common open-ocean neighbor so stretches never jump across narrow peninsula necks)
            eligible.Sort((a, b) => b.Score.CompareTo(a.Score));

            int targetCliffTiles = Mathf.Clamp(
                Mathf.RoundToInt(eligible.Count * Mathf.Clamp01(cfg.cliffTargetCoverage)),
                0,
                eligible.Count);
            int minLen = Mathf.Max(3, cfg.minCliffStretchLengthTiles);
            int maxLen = Mathf.Max(minLen, cfg.maxCliffStretchLengthTiles);

            var selectedGrid = new bool[mapWidth, mapHeight];
            var consumedGrid = new bool[mapWidth, mapHeight];
            int selectedCount = 0;

            for (int i = 0; i < eligible.Count && selectedCount < targetCliffTiles; i++)
            {
                Vector2Int seedCoord = eligible[i].Coord;
                if (consumedGrid[seedCoord.x, seedCoord.y])
                    continue;

                bool spawnCliff = random.NextDouble() <= cfg.cliffStretchProbability;
                int desiredLen = spawnCliff
                    ? random.Next(minLen, maxLen + 1)
                    : random.Next(1, 4);
                if (spawnCliff)
                {
                    int remainingBudget = targetCliffTiles - selectedCount;
                    if (remainingBudget < minLen)
                        break;
                    desiredLen = Mathf.Min(desiredLen, remainingBudget);
                }

                // Grow a contiguous coastal stretch strictly along the SAME shoreline
                var stretch = new List<Vector2Int>(desiredLen) { seedCoord };
                var stretchVisited = new HashSet<Vector2Int> { seedCoord };
                var frontier = new List<Vector2Int>();

                void AddEligibleNeighbors(Vector2Int tileCoord)
                {
                    List<Vector2Int> neighbors = GetNeighbors(tileCoord.x, tileCoord.y);
                    for (int nIdx = 0; nIdx < neighbors.Count; nIdx++)
                    {
                        Vector2Int n = neighbors[nIdx];
                        if (eligibleGrid[n.x, n.y] &&
                            !consumedGrid[n.x, n.y] &&
                            SharesCommonOpenOceanNeighbor(tileCoord, n) &&
                            stretchVisited.Add(n))
                        {
                            frontier.Add(n);
                        }
                    }
                }

                AddEligibleNeighbors(seedCoord);

                while (stretch.Count < desiredLen && frontier.Count > 0)
                {
                    int bestIdx = 0;
                    float bestScore = scoreGrid[frontier[0].x, frontier[0].y];
                    for (int f = 1; f < frontier.Count; f++)
                    {
                        float s = scoreGrid[frontier[f].x, frontier[f].y];
                        if (s > bestScore)
                        {
                            bestScore = s;
                            bestIdx = f;
                        }
                    }

                    Vector2Int nextTile = frontier[bestIdx];
                    frontier.RemoveAt(bestIdx);
                    stretch.Add(nextTile);
                    AddEligibleNeighbors(nextTile);
                }

                for (int k = 0; k < stretch.Count; k++)
                    consumedGrid[stretch[k].x, stretch[k].y] = true;

                if (!spawnCliff ||
                    stretch.Count < minLen ||
                    !DoesStretchHaveHinterlandBacking(stretch, distToWater, requireDeepHinterland))
                {
                    continue;
                }

                // Leave a 1-tile beach buffer around finished stretches when possible so cliffs stay distinct
                for (int k = 0; k < stretch.Count; k++)
                {
                    Vector2Int coord = stretch[k];
                    selectedGrid[coord.x, coord.y] = true;
                    selectedCount++;
                }
            }

            // 3. Guarantee every landmass/island retains broad contiguous walkable beach access,
            //    then prune any short (< minLen) cliff speckles globally across the map.
            if (cfg.ensureIslandBeachAccess)
            {
                EnforceIslandBeachAccess(
                    selectedGrid,
                    scoreGrid,
                    cfg.minWalkableCoastFraction,
                    minLandmassTiles,
                    minLen);
            }
            PruneGlobalShortCliffStretches(selectedGrid, minLen);

            // 4. Write smooth cliff mask with 2-tile along-coast end tapering so cliff stretches
            //    ramp gracefully into adjacent beaches instead of forming 90-degree boxy side-walls.
            var isTerminalCliffEnd = new bool[mapWidth, mapHeight];
            for (int r = 0; r < mapHeight; r++)
            {
                for (int c = 0; c < mapWidth; c++)
                {
                    if (!selectedGrid[c, r])
                        continue;

                    List<Vector2Int> nbs = GetNeighbors(c, r);
                    int sameCoastCliffNeighbors = 0;
                    bool bordersOpenShore = false;
                    for (int i = 0; i < nbs.Count; i++)
                    {
                        Vector2Int n = nbs[i];
                        if (!tiles[n.x, n.y].IsLand || !SharesCommonOpenOceanNeighbor(new Vector2Int(c, r), n))
                            continue;

                        if (selectedGrid[n.x, n.y])
                            sameCoastCliffNeighbors++;
                        else if (HasAdjacentOpenOcean(n.x, n.y, out _))
                            bordersOpenShore = true;
                    }

                    if (bordersOpenShore || sameCoastCliffNeighbors <= 1)
                        isTerminalCliffEnd[c, r] = true;
                }
            }

            for (int r = 0; r < mapHeight; r++)
            {
                for (int c = 0; c < mapWidth; c++)
                {
                    if (!selectedGrid[c, r])
                        continue;

                    float endTaper = isTerminalCliffEnd[c, r] ? 0.68f : 1f;
                    float strength = Mathf.Lerp(0.76f, 1f, Mathf.SmoothStep(0.15f, 0.95f, scoreGrid[c, r])) * endTaper;
                    coastalCliffMask[c, r] = strength;
                    coastalCliffTileCount++;
                }
            }

            // 5. Extend a broad, gently-tapering inland highland shelf behind coastal cliff rims
            //    so cliffs form natural coastal tablelands/headlands instead of narrow coastal ridges,
            //    and propagate an offshore seabed suppression mask so the seabed stays flat below the cliff.
            if (coastalCliffTileCount > 0)
            {
                GenerateCoastalHighlandShelf(selectedGrid, cfg, riverExclWorld);
                GenerateCoastalCliffOffshoreSeabed(selectedGrid);
            }
        }

        private void GenerateCoastalCliffOffshoreSeabed(bool[,] selectedCliffGrid)
        {
            if (coastalCliffOffshoreMask == null)
                coastalCliffOffshoreMask = new float[mapWidth, mapHeight];
            else
                Array.Clear(coastalCliffOffshoreMask, 0, coastalCliffOffshoreMask.Length);

            var hopDist = new int[mapWidth, mapHeight];
            var seedStrength = new float[mapWidth, mapHeight];
            var queue = new Queue<Vector2Int>();

            for (int r = 0; r < mapHeight; r++)
            {
                for (int c = 0; c < mapWidth; c++)
                {
                    if (selectedCliffGrid[c, r])
                    {
                        hopDist[c, r] = 0;
                        seedStrength[c, r] = coastalCliffMask[c, r];
                        coastalCliffOffshoreMask[c, r] = coastalCliffMask[c, r];
                        queue.Enqueue(new Vector2Int(c, r));
                    }
                    else
                    {
                        hopDist[c, r] = -1;
                    }
                }
            }

            const int maxOffshoreHops = 3;
            float[] hopFalloff = { 1f, 0.95f, 0.60f, 0.24f };

            while (queue.Count > 0)
            {
                Vector2Int cur = queue.Dequeue();
                int nextHop = hopDist[cur.x, cur.y] + 1;
                if (nextHop > maxOffshoreHops)
                    continue;

                float curStrength = seedStrength[cur.x, cur.y];
                List<Vector2Int> neighbors = GetNeighbors(cur.x, cur.y);
                for (int i = 0; i < neighbors.Count; i++)
                {
                    Vector2Int n = neighbors[i];
                    if (tiles[n.x, n.y].IsLand || openOceanTiles == null || !openOceanTiles[n.x, n.y])
                        continue;

                    float candidateWeight = curStrength * hopFalloff[nextHop];
                    // Soften on water tiles directly bordering a non-cliff beach so beaches remain gentle
                    List<Vector2Int> waterNeighbors = GetNeighbors(n.x, n.y);
                    for (int j = 0; j < waterNeighbors.Count; j++)
                    {
                        Vector2Int wn = waterNeighbors[j];
                        if (tiles[wn.x, wn.y].IsLand && !selectedCliffGrid[wn.x, wn.y])
                        {
                            candidateWeight *= 0.5f;
                            break;
                        }
                    }

                    if (hopDist[n.x, n.y] < 0)
                    {
                        hopDist[n.x, n.y] = nextHop;
                        seedStrength[n.x, n.y] = curStrength;
                        coastalCliffOffshoreMask[n.x, n.y] = candidateWeight;
                        queue.Enqueue(n);
                    }
                    else if (hopDist[n.x, n.y] == nextHop && candidateWeight > coastalCliffOffshoreMask[n.x, n.y])
                    {
                        seedStrength[n.x, n.y] = Mathf.Max(seedStrength[n.x, n.y], curStrength);
                        coastalCliffOffshoreMask[n.x, n.y] = candidateWeight;
                    }
                }
            }
        }

        private void GenerateCoastalHighlandShelf(
            bool[,] selectedCliffGrid,
            CoastalGenerationSettings cfg,
            float riverExclWorld)
        {
            if (coastalHighlandMask == null)
                coastalHighlandMask = new float[mapWidth, mapHeight];
            else
                Array.Clear(coastalHighlandMask, 0, coastalHighlandMask.Length);

            // Guard against zero-initialized fields when upgrading an existing open scene
            bool uninitialized = cfg.cliffInlandExtentTiles <= 0;
            float extentTiles = uninitialized ? 5f : Mathf.Clamp(cfg.cliffInlandExtentTiles, 2, 10);
            float plateauTiles = uninitialized ? 0.9f : Mathf.Clamp(cfg.cliffInlandPlateauTiles, 0f, 5f);
            float noiseVar = uninitialized ? 0.30f : Mathf.Clamp(cfg.cliffInlandNoiseVariation, 0f, 0.7f);
            float slopeExp = cfg.cliffInlandSlopeExponent > 0.01f
                ? Mathf.Clamp(cfg.cliffInlandSlopeExponent, 0.5f, 2.5f)
                : 1.15f;
            int smoothPasses = uninitialized ? 3 : Mathf.Clamp(cfg.cliffInlandSmoothingPasses, 0, 5);

            // Mark non-cliff shoreline tiles (beaches and lake shores) and compute 2-ring BFS hop
            // distance from low shorelines & rivers so highlands taper gently sideways and inland
            // without forming steep bread-loaf side/back ledges.
            var isNonCliffShoreline = new bool[mapWidth, mapHeight];
            var distToLowBoundary = new int[mapWidth, mapHeight];
            var lowQueue = new Queue<Vector2Int>();

            for (int r = 0; r < mapHeight; r++)
            {
                for (int c = 0; c < mapWidth; c++)
                {
                    distToLowBoundary[c, r] = 99;
                    if (!tiles[c, r].IsLand)
                        continue;

                    if (!selectedCliffGrid[c, r])
                    {
                        List<Vector2Int> neighbors = GetNeighbors(c, r);
                        for (int i = 0; i < neighbors.Count; i++)
                        {
                            Vector2Int n = neighbors[i];
                            if (!tiles[n.x, n.y].IsLand)
                            {
                                isNonCliffShoreline[c, r] = true;
                                break;
                            }
                        }
                    }

                    if (isNonCliffShoreline[c, r] || tiles[c, r].HasRiver)
                    {
                        distToLowBoundary[c, r] = 0;
                        lowQueue.Enqueue(new Vector2Int(c, r));
                    }
                }
            }

            while (lowQueue.Count > 0)
            {
                Vector2Int cur = lowQueue.Dequeue();
                int nextD = distToLowBoundary[cur.x, cur.y] + 1;
                if (nextD > 3)
                    continue;

                List<Vector2Int> nbs = GetNeighbors(cur.x, cur.y);
                for (int i = 0; i < nbs.Count; i++)
                {
                    Vector2Int n = nbs[i];
                    if (!tiles[n.x, n.y].IsLand || selectedCliffGrid[n.x, n.y])
                        continue;
                    if (nextD < distToLowBoundary[n.x, n.y])
                    {
                        distToLowBoundary[n.x, n.y] = nextD;
                        lowQueue.Enqueue(n);
                    }
                }
            }

            float hexStep = Mathf.Max(0.001f, Mathf.Sqrt(3f) * tileRadius);
            int maxHops = Mathf.CeilToInt(extentTiles * (1f + noiseVar)) + 2;

            var distTiles = new float[mapWidth, mapHeight];
            var hopCount = new int[mapWidth, mapHeight];
            var seedX = new float[mapWidth, mapHeight];
            var seedZ = new float[mapWidth, mapHeight];
            var seedStrength = new float[mapWidth, mapHeight];
            var queue = new Queue<Vector2Int>();

            for (int r = 0; r < mapHeight; r++)
            {
                for (int c = 0; c < mapWidth; c++)
                {
                    if (selectedCliffGrid[c, r])
                    {
                        Vector3 center = GetTileCenter(c, r, 0f);
                        distTiles[c, r] = 0f;
                        hopCount[c, r] = 0;
                        seedX[c, r] = center.x;
                        seedZ[c, r] = center.z;
                        seedStrength[c, r] = coastalCliffMask[c, r];
                        queue.Enqueue(new Vector2Int(c, r));
                    }
                    else
                    {
                        distTiles[c, r] = float.PositiveInfinity;
                        hopCount[c, r] = -1;
                    }
                }
            }

            // Propagate land-connected Euclidean distance from the nearest coastal cliff rim
            while (queue.Count > 0)
            {
                Vector2Int cur = queue.Dequeue();
                int curHops = hopCount[cur.x, cur.y];
                if (curHops >= maxHops)
                    continue;

                float curSeedX = seedX[cur.x, cur.y];
                float curSeedZ = seedZ[cur.x, cur.y];
                float curStrength = seedStrength[cur.x, cur.y];

                List<Vector2Int> neighbors = GetNeighbors(cur.x, cur.y);
                for (int i = 0; i < neighbors.Count; i++)
                {
                    Vector2Int n = neighbors[i];
                    if (selectedCliffGrid[n.x, n.y] || isNonCliffShoreline[n.x, n.y])
                        continue;

                    HexTile nTile = tiles[n.x, n.y];
                    if (!nTile.IsLand || nTile.IsGlacier || nTile.HasRiver)
                    {
                        continue;
                    }

                    Vector3 nCenter = GetTileCenter(n.x, n.y, 0f);
                    float dx = Mathf.Abs(nCenter.x - curSeedX);
                    dx = Mathf.Min(dx, worldWidth - dx);
                    float dz = nCenter.z - curSeedZ;
                    float candDist = Mathf.Sqrt(dx * dx + dz * dz) / hexStep;

                    if (candDist + 0.001f < distTiles[n.x, n.y])
                    {
                        distTiles[n.x, n.y] = candDist;
                        hopCount[n.x, n.y] = curHops + 1;
                        seedX[n.x, n.y] = curSeedX;
                        seedZ[n.x, n.y] = curSeedZ;
                        seedStrength[n.x, n.y] = curStrength;
                        queue.Enqueue(n);
                    }
                }
            }

            // Evaluate plateau + gentle inland falloff profile with organic noise & feature attenuation
            for (int r = 0; r < mapHeight; r++)
            {
                for (int c = 0; c < mapWidth; c++)
                {
                    if (selectedCliffGrid[c, r])
                    {
                        coastalHighlandMask[c, r] = coastalCliffMask[c, r];
                        continue;
                    }

                    float d = distTiles[c, r];
                    if (float.IsPositiveInfinity(d))
                        continue;

                    Vector3 center = GetTileCenter(c, r, 0f);
                    float noiseSample = cliffNoise != null
                        ? Noise01(cliffNoise, center.x * 0.85f + 17.3f, center.z * 0.85f - 11.7f)
                        : 0.5f;
                    float localExtent = Mathf.Max(3.0f, extentTiles * (1f + (noiseSample - 0.5f) * 2f * noiseVar));
                    float localPlateau = Mathf.Min(
                        plateauTiles * (1f + (noiseSample - 0.5f) * noiseVar),
                        localExtent * 0.38f);

                    if (d >= localExtent)
                        continue;

                    float profile;
                    if (d <= localPlateau)
                    {
                        profile = 1f;
                    }
                    else
                    {
                        float falloffT = Mathf.Clamp01((d - localPlateau) / Mathf.Max(0.5f, localExtent - localPlateau));
                        float smoothFalloff = 1f - falloffT * falloffT * (3f - 2f * falloffT);
                        profile = Mathf.Pow(smoothFalloff, slopeExp);
                    }

                    float attenuation = 1f;
                    int lowDist = distToLowBoundary[c, r];
                    if (lowDist <= 0)
                        attenuation = 0f;
                    else if (lowDist == 1)
                        attenuation *= 0.28f;
                    else if (lowDist == 2)
                        attenuation *= 0.65f;

                    if (cfg.excludeNearRiverMouths && riverExclWorld > 0.001f &&
                        IsNearRiverMouth(center.x, center.z, riverExclWorld * 1.25f))
                    {
                        attenuation *= 0.30f;
                    }

                    float lowFeature = 0f;
                    if (wetlandMask != null)
                        lowFeature = Mathf.Max(lowFeature, wetlandMask[c, r]);
                    if (basinMask != null)
                        lowFeature = Mathf.Max(lowFeature, basinMask[c, r]);
                    if (lowFeature > 0.01f)
                        attenuation *= 1f - Mathf.Clamp01(lowFeature) * 0.85f;

                    coastalHighlandMask[c, r] = Mathf.Clamp01(seedStrength[c, r] * profile * attenuation);
                }
            }

            // Smooth interior highland mask so the headland shelf rolls gently into the interior
            if (smoothPasses > 0)
            {
                var buffer = new float[mapWidth, mapHeight];
                for (int pass = 0; pass < smoothPasses; pass++)
                {
                    Array.Copy(coastalHighlandMask, buffer, coastalHighlandMask.Length);
                    for (int r = 0; r < mapHeight; r++)
                    {
                        for (int c = 0; c < mapWidth; c++)
                        {
                            if (selectedCliffGrid[c, r])
                            {
                                buffer[c, r] = Mathf.Max(coastalHighlandMask[c, r], coastalCliffMask[c, r]);
                                continue;
                            }

                            HexTile tile = tiles[c, r];
                            if (!tile.IsLand || tile.IsGlacier || tile.HasRiver ||
                                isNonCliffShoreline[c, r])
                            {
                                buffer[c, r] = 0f;
                                continue;
                            }

                            float sum = coastalHighlandMask[c, r] * 4f;
                            float weightSum = 4f;
                            List<Vector2Int> neighbors = GetNeighbors(c, r);
                            for (int i = 0; i < neighbors.Count; i++)
                            {
                                Vector2Int n = neighbors[i];
                                if (!tiles[n.x, n.y].IsLand)
                                    continue;
                                sum += coastalHighlandMask[n.x, n.y];
                                weightSum += 1f;
                            }

                            float avg = sum / weightSum;
                            float smoothed = Mathf.Lerp(coastalHighlandMask[c, r], avg, 0.60f);
                            if (distToLowBoundary[c, r] == 1)
                                smoothed = Mathf.Min(smoothed, 0.36f);
                            buffer[c, r] = smoothed;
                        }
                    }

                    Array.Copy(buffer, coastalHighlandMask, coastalHighlandMask.Length);
                }
            }
        }

        private int[,] ComputeSolidLandDistanceToWater()
        {
            var dist = new int[mapWidth, mapHeight];
            var queue = new Queue<Vector2Int>();

            for (int r = 0; r < mapHeight; r++)
            {
                for (int c = 0; c < mapWidth; c++)
                {
                    HexTile tile = tiles[c, r];
                    if (!tile.IsLand || tile.IsGlacier)
                    {
                        dist[c, r] = 0;
                        queue.Enqueue(new Vector2Int(c, r));
                    }
                    else
                    {
                        dist[c, r] = -1;
                    }
                }
            }

            while (queue.Count > 0)
            {
                Vector2Int cur = queue.Dequeue();
                int nextDist = dist[cur.x, cur.y] + 1;
                List<Vector2Int> nbs = GetNeighbors(cur.x, cur.y);
                for (int i = 0; i < nbs.Count; i++)
                {
                    Vector2Int n = nbs[i];
                    if (dist[n.x, n.y] < 0)
                    {
                        dist[n.x, n.y] = nextDist;
                        queue.Enqueue(n);
                    }
                }
            }

            return dist;
        }

        private bool[,] ComputeLandmassCliffEligibility(int[,] distToWater, int minLandmassTiles, int minInteriorTiles)
        {
            var allowsCliffs = new bool[mapWidth, mapHeight];
            var visited = new bool[mapWidth, mapHeight];
            var queue = new Queue<Vector2Int>();
            var component = new List<Vector2Int>();
            bool requireDeepCore = mapType != ProceduralHexMapType.Archipelago;

            for (int r = 0; r < mapHeight; r++)
            {
                for (int c = 0; c < mapWidth; c++)
                {
                    if (visited[c, r] || distToWater[c, r] <= 0)
                        continue;

                    component.Clear();
                    int interiorCount = 0;
                    int deepCoreCount = 0;
                    visited[c, r] = true;
                    queue.Enqueue(new Vector2Int(c, r));

                    while (queue.Count > 0)
                    {
                        Vector2Int cur = queue.Dequeue();
                        component.Add(cur);
                        int d = distToWater[cur.x, cur.y];
                        if (d >= 2)
                            interiorCount++;
                        if (d >= 3)
                            deepCoreCount++;

                        List<Vector2Int> neighbors = GetNeighbors(cur.x, cur.y);
                        for (int i = 0; i < neighbors.Count; i++)
                        {
                            Vector2Int n = neighbors[i];
                            if (!visited[n.x, n.y] && distToWater[n.x, n.y] >= 1)
                            {
                                visited[n.x, n.y] = true;
                                queue.Enqueue(n);
                            }
                        }
                    }

                    if (component.Count < minLandmassTiles ||
                        interiorCount < minInteriorTiles ||
                        (requireDeepCore && deepCoreCount < 1))
                    {
                        continue;
                    }

                    for (int i = 0; i < component.Count; i++)
                    {
                        Vector2Int coord = component[i];
                        allowsCliffs[coord.x, coord.y] = true;
                    }
                }
            }

            return allowsCliffs;
        }

        private bool ReachesInteriorWithinTwoHops(int col, int row, int[,] distToWater)
        {
            List<Vector2Int> nbs = GetNeighbors(col, row);
            for (int i = 0; i < nbs.Count; i++)
            {
                Vector2Int n1 = nbs[i];
                int d1 = distToWater[n1.x, n1.y];
                if (d1 >= 2)
                    return true;

                if (d1 == 1)
                {
                    List<Vector2Int> nbs2 = GetNeighbors(n1.x, n1.y);
                    for (int j = 0; j < nbs2.Count; j++)
                    {
                        Vector2Int n2 = nbs2[j];
                        if (distToWater[n2.x, n2.y] >= 2)
                            return true;
                    }
                }
            }

            return false;
        }

        private bool DoesStretchHaveHinterlandBacking(
            List<Vector2Int> stretch,
            int[,] distToWater,
            bool requireDeepHinterland)
        {
            var seenInterior = new HashSet<Vector2Int>();
            int deepCount = 0;

            for (int k = 0; k < stretch.Count; k++)
            {
                Vector2Int pt = stretch[k];
                List<Vector2Int> nbs1 = GetNeighbors(pt.x, pt.y);
                for (int i = 0; i < nbs1.Count; i++)
                {
                    Vector2Int n1 = nbs1[i];
                    int d1 = distToWater[n1.x, n1.y];
                    if (d1 <= 0)
                        continue;

                    if (d1 >= 2 && seenInterior.Add(n1) && d1 >= 3)
                        deepCount++;

                    List<Vector2Int> nbs2 = GetNeighbors(n1.x, n1.y);
                    for (int j = 0; j < nbs2.Count; j++)
                    {
                        Vector2Int n2 = nbs2[j];
                        int d2 = distToWater[n2.x, n2.y];
                        if (d2 >= 2 && seenInterior.Add(n2) && d2 >= 3)
                            deepCount++;
                    }
                }
            }

            if (seenInterior.Count < 3)
                return false;

            return !requireDeepHinterland || deepCount >= 1;
        }

        private bool SharesCommonOpenOceanNeighbor(Vector2Int a, Vector2Int b)
        {
            if (openOceanTiles == null)
                return false;

            List<Vector2Int> nbsA = GetNeighbors(a.x, a.y);
            List<Vector2Int> nbsB = GetNeighbors(b.x, b.y);
            for (int i = 0; i < nbsA.Count; i++)
            {
                Vector2Int na = nbsA[i];
                if (tiles[na.x, na.y].IsLand || !openOceanTiles[na.x, na.y])
                    continue;

                for (int j = 0; j < nbsB.Count; j++)
                {
                    if (nbsB[j] == na)
                        return true;
                }
            }

            return false;
        }

        private void PruneGlobalShortCliffStretches(bool[,] selectedGrid, int minStretchLen)
        {
            if (minStretchLen <= 1)
                return;

            var visited = new bool[mapWidth, mapHeight];
            var bfs = new Queue<Vector2Int>();
            var group = new List<Vector2Int>();

            for (int r = 0; r < mapHeight; r++)
            {
                for (int c = 0; c < mapWidth; c++)
                {
                    if (!selectedGrid[c, r] || visited[c, r])
                        continue;

                    group.Clear();
                    visited[c, r] = true;
                    bfs.Enqueue(new Vector2Int(c, r));

                    while (bfs.Count > 0)
                    {
                        Vector2Int cur = bfs.Dequeue();
                        group.Add(cur);
                        List<Vector2Int> nbs = GetNeighbors(cur.x, cur.y);
                        for (int i = 0; i < nbs.Count; i++)
                        {
                            Vector2Int n = nbs[i];
                            if (!visited[n.x, n.y] &&
                                selectedGrid[n.x, n.y] &&
                                SharesCommonOpenOceanNeighbor(cur, n))
                            {
                                visited[n.x, n.y] = true;
                                bfs.Enqueue(n);
                            }
                        }
                    }

                    if (group.Count < minStretchLen)
                    {
                        for (int k = 0; k < group.Count; k++)
                            selectedGrid[group[k].x, group[k].y] = false;
                    }
                }
            }
        }

        private void EnforceIslandBeachAccess(
            bool[,] selectedGrid,
            float[,] scoreGrid,
            float minWalkableFraction,
            int minLandmassTiles,
            int minStretchLen)
        {
            var landmassId = new int[mapWidth, mapHeight];
            int nextId = 1;
            var queue = new Queue<Vector2Int>();

            for (int r = 0; r < mapHeight; r++)
            {
                for (int c = 0; c < mapWidth; c++)
                {
                    if (landmassId[c, r] != 0 || !tiles[c, r].IsLand || tiles[c, r].IsGlacier)
                        continue;

                    int totalLandTiles = 0;
                    var coastTiles = new List<Vector2Int>();
                    var coastSet = new HashSet<Vector2Int>();
                    var cliffTiles = new List<Vector2Int>();
                    landmassId[c, r] = nextId;
                    queue.Enqueue(new Vector2Int(c, r));

                    while (queue.Count > 0)
                    {
                        Vector2Int cur = queue.Dequeue();
                        totalLandTiles++;
                        if (HasAdjacentOpenOcean(cur.x, cur.y, out _))
                        {
                            coastTiles.Add(cur);
                            coastSet.Add(cur);
                            if (selectedGrid[cur.x, cur.y])
                                cliffTiles.Add(cur);
                        }

                        List<Vector2Int> neighbors = GetNeighbors(cur.x, cur.y);
                        for (int i = 0; i < neighbors.Count; i++)
                        {
                            Vector2Int n = neighbors[i];
                            if (landmassId[n.x, n.y] != 0 || !tiles[n.x, n.y].IsLand || tiles[n.x, n.y].IsGlacier)
                                continue;
                            landmassId[n.x, n.y] = nextId;
                            queue.Enqueue(n);
                        }
                    }

                    nextId++;
                    if (coastTiles.Count == 0 || cliffTiles.Count == 0)
                        continue;

                    // Scale down allowed cliff coverage on smaller/medium islands so islands never look
                    // ringed by cliffs, and always keep a contiguous >= 4-tile open shoreline arc.
                    float baseMaxCliffShare = 1f - Mathf.Clamp01(minWalkableFraction);
                    float islandSizeT = Mathf.InverseLerp(minLandmassTiles, minLandmassTiles + 36f, totalLandTiles);
                    float effectiveMaxCliffShare = Mathf.Lerp(
                        Mathf.Min(0.36f, baseMaxCliffShare),
                        baseMaxCliffShare,
                        islandSizeT);

                    int minContiguousOpen = Mathf.Min(coastTiles.Count, 4);
                    int requiredOpenCoast = Mathf.Clamp(
                        Mathf.Max(minContiguousOpen, Mathf.CeilToInt(coastTiles.Count * (1f - effectiveMaxCliffShare))),
                        1,
                        coastTiles.Count);
                    int maxAllowedCliffs = Mathf.Max(0, coastTiles.Count - requiredOpenCoast);

                    // Measure largest existing contiguous non-cliff coastal stretch on this landmass
                    int largestOpenStretch = GetLargestContiguousCoastStretch(coastTiles, coastSet, selectedGrid, wantSelected: false);

                    if (cliffTiles.Count > maxAllowedCliffs || largestOpenStretch < minContiguousOpen)
                    {
                        // Seed a contiguous open beach stretch at an existing open coast tile (or lowest-scoring coast tile)
                        Vector2Int beachSeed = coastTiles[0];
                        float bestSeedScore = float.MaxValue;
                        bool foundOpenSeed = false;
                        for (int i = 0; i < coastTiles.Count; i++)
                        {
                            Vector2Int ct = coastTiles[i];
                            bool isOpen = !selectedGrid[ct.x, ct.y];
                            float s = scoreGrid[ct.x, ct.y];
                            if (isOpen && (!foundOpenSeed || s < bestSeedScore))
                            {
                                foundOpenSeed = true;
                                bestSeedScore = s;
                                beachSeed = ct;
                            }
                            else if (!foundOpenSeed && s < bestSeedScore)
                            {
                                bestSeedScore = s;
                                beachSeed = ct;
                            }
                        }

                        var openVisited = new HashSet<Vector2Int> { beachSeed };
                        var openFrontier = new List<Vector2Int>();
                        if (selectedGrid[beachSeed.x, beachSeed.y])
                        {
                            selectedGrid[beachSeed.x, beachSeed.y] = false;
                        }

                        void AddCoastNeighbors(Vector2Int coord)
                        {
                            List<Vector2Int> nbs = GetNeighbors(coord.x, coord.y);
                            for (int i = 0; i < nbs.Count; i++)
                            {
                                Vector2Int n = nbs[i];
                                if (coastSet.Contains(n) && openVisited.Add(n))
                                    openFrontier.Add(n);
                            }
                        }

                        AddCoastNeighbors(beachSeed);
                        int openStretchCount = 1;
                        int currentCliffCount = 0;
                        for (int i = 0; i < coastTiles.Count; i++)
                        {
                            if (selectedGrid[coastTiles[i].x, coastTiles[i].y])
                                currentCliffCount++;
                        }

                        while ((openStretchCount < minContiguousOpen || currentCliffCount > maxAllowedCliffs) &&
                               openFrontier.Count > 0)
                        {
                            // Prefer already-open coastal neighbors first, then lowest-scoring cliff neighbors
                            int pickIdx = 0;
                            bool pickIsOpen = !selectedGrid[openFrontier[0].x, openFrontier[0].y];
                            float pickScore = scoreGrid[openFrontier[0].x, openFrontier[0].y];
                            for (int f = 1; f < openFrontier.Count; f++)
                            {
                                Vector2Int cand = openFrontier[f];
                                bool candOpen = !selectedGrid[cand.x, cand.y];
                                float candScore = scoreGrid[cand.x, cand.y];
                                if ((candOpen && !pickIsOpen) ||
                                    (candOpen == pickIsOpen && candScore < pickScore))
                                {
                                    pickIdx = f;
                                    pickIsOpen = candOpen;
                                    pickScore = candScore;
                                }
                            }

                            Vector2Int nextCoast = openFrontier[pickIdx];
                            openFrontier.RemoveAt(pickIdx);
                            if (selectedGrid[nextCoast.x, nextCoast.y])
                            {
                                selectedGrid[nextCoast.x, nextCoast.y] = false;
                                currentCliffCount--;
                            }
                            openStretchCount++;
                            AddCoastNeighbors(nextCoast);
                        }

                        // If disconnected pockets prevent frontier from reaching maxAllowedCliffs, clear remaining lowest-scoring cliffs
                        if (currentCliffCount > maxAllowedCliffs)
                        {
                            var remainingCliffs = new List<Vector2Int>();
                            for (int i = 0; i < coastTiles.Count; i++)
                            {
                                if (selectedGrid[coastTiles[i].x, coastTiles[i].y])
                                    remainingCliffs.Add(coastTiles[i]);
                            }
                            remainingCliffs.Sort((a, b) => scoreGrid[a.x, a.y].CompareTo(scoreGrid[b.x, b.y]));
                            int extraToRemove = currentCliffCount - maxAllowedCliffs;
                            for (int i = 0; i < extraToRemove && i < remainingCliffs.Count; i++)
                            {
                                selectedGrid[remainingCliffs[i].x, remainingCliffs[i].y] = false;
                            }
                        }

                        // Clean up any isolated 1-tile cliff speckles (< minStretchLen) left behind on this island
                        if (minStretchLen > 1)
                        {
                            PruneShortCliffFragments(coastTiles, coastSet, selectedGrid, minStretchLen);
                        }
                    }
                }
            }
        }

        private int GetLargestContiguousCoastStretch(
            List<Vector2Int> coastTiles,
            HashSet<Vector2Int> coastSet,
            bool[,] selectedGrid,
            bool wantSelected)
        {
            var seen = new HashSet<Vector2Int>();
            var bfs = new Queue<Vector2Int>();
            int largest = 0;

            for (int i = 0; i < coastTiles.Count; i++)
            {
                Vector2Int start = coastTiles[i];
                if (selectedGrid[start.x, start.y] != wantSelected || !seen.Add(start))
                    continue;

                int count = 0;
                bfs.Enqueue(start);
                while (bfs.Count > 0)
                {
                    Vector2Int cur = bfs.Dequeue();
                    count++;
                    List<Vector2Int> nbs = GetNeighbors(cur.x, cur.y);
                    for (int j = 0; j < nbs.Count; j++)
                    {
                        Vector2Int n = nbs[j];
                        if (coastSet.Contains(n) && selectedGrid[n.x, n.y] == wantSelected && seen.Add(n))
                            bfs.Enqueue(n);
                    }
                }

                if (count > largest)
                    largest = count;
            }

            return largest;
        }

        private void PruneShortCliffFragments(
            List<Vector2Int> coastTiles,
            HashSet<Vector2Int> coastSet,
            bool[,] selectedGrid,
            int minStretchLen)
        {
            var seen = new HashSet<Vector2Int>();
            var bfs = new Queue<Vector2Int>();
            var group = new List<Vector2Int>();

            for (int i = 0; i < coastTiles.Count; i++)
            {
                Vector2Int start = coastTiles[i];
                if (!selectedGrid[start.x, start.y] || !seen.Add(start))
                    continue;

                group.Clear();
                bfs.Enqueue(start);
                while (bfs.Count > 0)
                {
                    Vector2Int cur = bfs.Dequeue();
                    group.Add(cur);
                    List<Vector2Int> nbs = GetNeighbors(cur.x, cur.y);
                    for (int j = 0; j < nbs.Count; j++)
                    {
                        Vector2Int n = nbs[j];
                        if (coastSet.Contains(n) && selectedGrid[n.x, n.y] && seen.Add(n))
                            bfs.Enqueue(n);
                    }
                }

                if (group.Count < minStretchLen)
                {
                    for (int k = 0; k < group.Count; k++)
                        selectedGrid[group[k].x, group[k].y] = false;
                }
            }
        }

        private bool IsNearAnyPoint(float worldX, float worldZ, List<Vector2> points, float radiusWorld)
        {
            float wrappedX = Mathf.Repeat(worldX + worldWidth * 0.5f, worldWidth) - worldWidth * 0.5f;
            float radiusSq = radiusWorld * radiusWorld;
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 pt = points[i];
                float dx = Mathf.Abs(wrappedX - pt.x);
                dx = Mathf.Min(dx, worldWidth - dx);
                float dz = worldZ - pt.y;
                if (dx * dx + dz * dz <= radiusSq)
                    return true;
            }
            return false;
        }

        private bool IsPointInOpenOcean(float worldX, float worldZ)
        {
            if (openOceanTiles == null || !TryGetNearestTileCoords(new Vector3(worldX, 0f, worldZ), out int col, out int row))
                return false;

            if (openOceanTiles[col, row])
                return true;

            // Check immediate neighbors in case the point straddles a hex boundary
            List<Vector2Int> neighbors = GetNeighbors(col, row);
            for (int i = 0; i < neighbors.Count; i++)
            {
                if (openOceanTiles[neighbors[i].x, neighbors[i].y])
                    return true;
            }

            return false;
        }

        private float SampleLakeWaterMask(float worldX, float worldZ)
        {
            if (tiles == null || openOceanTiles == null)
                return 0f;

            float wrappedX = Mathf.Repeat(worldX + worldWidth * 0.5f, worldWidth) - worldWidth * 0.5f;
            float centerZ = 1.5f * tileRadius * (mapHeight - 1) * 0.5f;
            int nearestRow = Mathf.RoundToInt((worldZ + centerZ) / (1.5f * tileRadius));
            float centerX = wrappedX + worldWidth * 0.5f;
            float horizontalSpacing = Mathf.Sqrt(3f) * tileRadius;
            float radius = 1.55f * tileRadius;

            float totalW = 0f;
            float lakeW = 0f;
            int rowMin = Mathf.Max(0, nearestRow - 1);
            int rowMax = Mathf.Min(mapHeight - 1, nearestRow + 1);

            for (int row = rowMin; row <= rowMax; row++)
            {
                float colOffset = row % 2 == 0 ? 0f : 0.5f;
                int nearestCol = Mathf.RoundToInt(centerX / horizontalSpacing - colOffset);
                for (int dc = -1; dc <= 1; dc++)
                {
                    int col = ((nearestCol + dc) % mapWidth + mapWidth) % mapWidth;
                    HexTile tile = tiles[col, row];
                    if (tile.IsLand)
                        continue;

                    Vector3 tileCenter = GetTileCenter(col, row, 0f);
                    float dx = Mathf.Abs(wrappedX - tileCenter.x);
                    dx = Mathf.Min(dx, worldWidth - dx);
                    float dz = worldZ - tileCenter.z;
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);
                    if (dist >= radius)
                        continue;

                    float norm = 1f - dist / radius;
                    float w = norm * norm * (3f - 2f * norm);
                    totalW += w;
                    if (tile.Terrain == ProceduralHexTerrain.Lake || !openOceanTiles[col, row])
                        lakeW += w;
                }
            }

            return totalW > 0.0001f ? Mathf.Clamp01(lakeW / totalW) : 0f;
        }

        private Mesh BuildCoastalOceanMesh(TerrainHeightGrid heightGrid)
        {
            CoastalGenerationSettings cfg = GetCoastalSettings();
            if (!cfg.useCoastalOceanShader || heightGrid.Heights == null)
                return BuildOceanMesh();

            int oceanSubdiv = Mathf.Clamp(cfg.oceanMeshSubdivisions, 1, 6);
            int segX = mapWidth * oceanSubdiv;
            int segZ = mapHeight * oceanSubdiv;
            int cols = segX + 1;
            int rows = segZ + 1;
            float stepX = worldWidth / segX;
            float stepZ = mapDepth / segZ;
            float startX = -worldWidth * 0.5f;
            float startZ = -mapDepth * 0.5f;

            int vertexCount = cols * rows;
            var vertices = new Vector3[vertexCount];
            var normals = new Vector3[vertexCount];
            var colors = new Color[vertexCount];
            var uvs = new Vector2[vertexCount];

            float deepDepth = Mathf.Max(0.10f, cfg.deepWaterDepth > 0.01f ? cfg.deepWaterDepth : 0.55f);

            for (int r = 0; r < rows; r++)
            {
                float worldZ = startZ + r * stepZ;
                float v = r / (float)segZ;
                for (int c = 0; c < cols; c++)
                {
                    float worldX = startX + c * stepX;
                    int idx = r * cols + c;

                    vertices[idx] = new Vector3(worldX, 0f, worldZ);
                    normals[idx] = Vector3.up;
                    uvs[idx] = new Vector2(c / (float)segX, v);

                    if (c == segX)
                    {
                        int seamSource = r * cols;
                        colors[idx] = colors[seamSource];
                        continue;
                    }

                    float seabedHeight = heightGrid.SampleBilinear(worldX, worldZ, worldWidth);
                    float waterDepth = Mathf.Max(0f, -seabedHeight);
                    float normalizedDepth = Mathf.Clamp01(waterDepth / deepDepth);
                    float cliffProx = SampleTerrainFeatureWeights(worldX, worldZ).CoastalCliff;
                    float lakeMask = SampleLakeWaterMask(worldX, worldZ);
                    float riverMouthMask = SampleRiverMouthMask(worldX, worldZ);

                    colors[idx] = new Color(normalizedDepth, cliffProx, lakeMask, riverMouthMask);
                }
            }

            var triangles = new int[segX * segZ * 6];
            int triIdx = 0;
            for (int r = 0; r < segZ; r++)
            {
                for (int c = 0; c < segX; c++)
                {
                    int bl = r * cols + c;
                    int br = bl + 1;
                    int tl = bl + cols;
                    int tr = tl + 1;

                    triangles[triIdx++] = bl;
                    triangles[triIdx++] = tl;
                    triangles[triIdx++] = br;
                    triangles[triIdx++] = br;
                    triangles[triIdx++] = tl;
                    triangles[triIdx++] = tr;
                }
            }

            var mesh = new Mesh
            {
                name = "Wrapped Coastal Ocean Surface",
                indexFormat = vertexCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0, false);
            mesh.RecalculateBounds();
            return mesh;
        }

        private Material CreateCoastalOceanMaterial()
        {
            CoastalGenerationSettings cfg = GetCoastalSettings();
            if (!cfg.useCoastalOceanShader)
                return oceanMaterial;

            Material material;
            if (oceanMaterial != null &&
                oceanMaterial.shader != null &&
                oceanMaterial.shader.name == "TerraIncognita/CoastalOcean")
            {
                material = new Material(oceanMaterial);
            }
            else
            {
                Shader shader = Shader.Find("TerraIncognita/CoastalOcean");
                if (shader == null)
                    return oceanMaterial;
                material = new Material(shader);
            }

            material.name = "Generated Coastal Ocean Surface";
            material.hideFlags = HideFlags.DontSave;
            ApplyCoastalOceanMaterialProperties(material, cfg);
            activeCoastalOceanMaterial = material;
            generatedMaterials.Add(material);
            return material;
        }

        private void ApplyCoastalOceanMaterialProperties(Material material, CoastalGenerationSettings cfg)
        {
            if (material == null || cfg == null)
                return;

            // Guard against zero-initialized serialized fields when upgrading an existing open scene
            bool hasValidShallow = (cfg.shallowWaterColor.r + cfg.shallowWaterColor.g + cfg.shallowWaterColor.b) > 0.001f;
            bool hasValidMid = (cfg.midOceanColor.r + cfg.midOceanColor.g + cfg.midOceanColor.b) > 0.001f;
            bool hasValidDeep = (cfg.deepOceanColor.r + cfg.deepOceanColor.g + cfg.deepOceanColor.b) > 0.001f;
            bool hasValidLakeShallow = (cfg.lakeShallowColor.r + cfg.lakeShallowColor.g + cfg.lakeShallowColor.b) > 0.001f;
            bool hasValidLake = (cfg.lakeWaterColor.r + cfg.lakeWaterColor.g + cfg.lakeWaterColor.b) > 0.001f;
            bool hasValidFresnel = (cfg.waterFresnelColor.r + cfg.waterFresnelColor.g + cfg.waterFresnelColor.b) > 0.001f;
            bool hasValidFoam = (cfg.shorelineFoamColor.r + cfg.shorelineFoamColor.g + cfg.shorelineFoamColor.b) > 0.001f;

            Color safeShallow = hasValidShallow ? cfg.shallowWaterColor : new Color(0.18f, 0.68f, 0.72f, 1f);
            Color safeMid = hasValidMid ? cfg.midOceanColor : new Color(0.08f, 0.34f, 0.50f, 1f);
            Color safeDeep = hasValidDeep ? cfg.deepOceanColor : new Color(0.045f, 0.145f, 0.285f, 1f);
            Color safeLakeShallow = hasValidLakeShallow ? cfg.lakeShallowColor : new Color(0.14f, 0.48f, 0.58f, 1f);
            Color safeLake = hasValidLake ? cfg.lakeWaterColor : new Color(0.08f, 0.34f, 0.49f, 1f);
            Color safeFresnel = hasValidFresnel ? cfg.waterFresnelColor : new Color(0.45f, 0.70f, 0.86f, 1f);
            Color safeFoam = hasValidFoam ? cfg.shorelineFoamColor : new Color(0.91f, 0.96f, 0.98f, 0.62f);

            float safeShallowDepth = cfg.shallowWaterDepth > 0.005f ? cfg.shallowWaterDepth : 0.14f;
            float safeMidDepth = cfg.midWaterDepth > 0.01f
                ? Mathf.Max(cfg.midWaterDepth, safeShallowDepth + 0.02f)
                : Mathf.Max(0.30f, safeShallowDepth + 0.12f);
            float safeDeepDepth = cfg.deepWaterDepth > 0.02f
                ? Mathf.Max(cfg.deepWaterDepth, safeMidDepth + 0.02f)
                : Mathf.Max(0.55f, safeMidDepth + 0.18f);
            float safeAbsorption = cfg.waterAbsorptionStrength > 0.01f ? cfg.waterAbsorptionStrength : 2.6f;
            float safeVisibility = (cfg.shallowSeabedVisibility > 0.001f || cfg.waterMaxOpacity > 0.01f)
                ? Mathf.Clamp01(cfg.shallowSeabedVisibility)
                : 0.88f;
            float safeMinOpacity = cfg.waterMaxOpacity > 0.01f ? Mathf.Clamp01(cfg.waterMinOpacity) : 0.04f;
            float safeMaxOpacity = cfg.waterMaxOpacity > 0.01f ? Mathf.Clamp(cfg.waterMaxOpacity, 0.5f, 1f) : 0.97f;
            float safeDepthNoise = cfg.waterMaxOpacity > 0.01f ? Mathf.Clamp(cfg.waterDepthNoiseStrength, 0f, 0.35f) : 0.08f;
            float safeRefraction = cfg.waterMaxOpacity > 0.01f ? Mathf.Clamp(cfg.waterRefractionStrength, 0f, 0.06f) : 0.014f;
            float safeCausticsStrength = cfg.waterMaxOpacity > 0.01f ? Mathf.Clamp(cfg.waterCausticsStrength, 0f, 0.6f) : 0.16f;
            float safeCausticsScale = cfg.waterCausticsScale > 0.05f ? cfg.waterCausticsScale : 4.2f;
            float safeCausticsSpeed = cfg.waterMaxOpacity > 0.01f ? Mathf.Max(0f, cfg.waterCausticsSpeed) : 0.65f;
            float safeFoamWidth = cfg.shorelineFoamWidth > 0.001f ? cfg.shorelineFoamWidth : 0.065f;
            float safeFoamSoftness = cfg.shorelineFoamSoftness > 0.01f ? cfg.shorelineFoamSoftness : 0.45f;
            float safeNormalStrength = cfg.waterNormalStrength > 0.001f ? cfg.waterNormalStrength : 0.24f;
            float safeWaveChoppiness = cfg.waterWaveChoppiness > 0.001f ? cfg.waterWaveChoppiness : 0.72f;
            float safeSpecularSparkle = (cfg.waterSpecularSparkle > 0.001f || cfg.waterWaveChoppiness > 0.001f)
                ? Mathf.Clamp(cfg.waterSpecularSparkle, 0f, 1.5f)
                : 0.42f;
            float safeFresnelPower = cfg.waterFresnelPower > 0.1f ? cfg.waterFresnelPower : 4.2f;
            float safeFresnelStrength = cfg.waterMaxOpacity > 0.01f ? Mathf.Clamp01(cfg.waterFresnelStrength) : 0.34f;
            bool useRefraction = cfg.waterMaxOpacity > 0.01f ? cfg.useSceneColorRefraction : true;
            float safeLakeSurfaceOpacity = cfg.lakeSurfaceOpacity > 0.01f ? Mathf.Clamp(cfg.lakeSurfaceOpacity, 0.4f, 1f) : 0.88f;
            float safeLakeSeabedVisibility = cfg.lakeSurfaceOpacity > 0.01f ? Mathf.Clamp01(cfg.lakeSeabedVisibility) : 0.15f;
            float safeLakeSmoothness = cfg.lakeSmoothness > 0.01f ? Mathf.Clamp01(cfg.lakeSmoothness) : 0.90f;
            float safeLakeNormalStrength = cfg.lakeSurfaceOpacity > 0.01f ? Mathf.Clamp(cfg.lakeNormalStrength, 0f, 0.4f) : 0.10f;
            float safeLakeFresnelStrength = cfg.lakeSurfaceOpacity > 0.01f ? Mathf.Clamp01(cfg.lakeFresnelStrength) : 0.42f;
            int renderQueue = cfg.oceanRenderQueue >= 2450 ? Mathf.Clamp(cfg.oceanRenderQueue, 2450, 3500) : 2980;

            material.renderQueue = renderQueue;
            material.SetColor("_DeepColor", safeDeep);
            material.SetColor("_MidColor", safeMid);
            material.SetColor("_ShallowColor", safeShallow);
            material.SetColor("_LakeShallowColor", safeLakeShallow);
            material.SetColor("_LakeColor", safeLake);
            material.SetColor("_FresnelColor", safeFresnel);
            material.SetColor("_FoamColor", safeFoam);

            material.SetFloat("_LakeSurfaceOpacity", safeLakeSurfaceOpacity);
            material.SetFloat("_LakeSeabedVisibility", safeLakeSeabedVisibility);
            material.SetFloat("_LakeSmoothness", safeLakeSmoothness);
            material.SetFloat("_LakeNormalStrength", safeLakeNormalStrength);
            material.SetFloat("_LakeFresnelStrength", safeLakeFresnelStrength);

            material.SetFloat("_DepthMode", (float)cfg.waterDepthSourceMode);
            material.SetFloat("_ShallowDepth", safeShallowDepth);
            material.SetFloat("_MidDepth", safeMidDepth);
            material.SetFloat("_DeepDepth", safeDeepDepth);
            material.SetFloat("_ShallowThreshold", Mathf.Clamp01(safeShallowDepth / Mathf.Max(0.06f, safeDeepDepth)));
            material.SetFloat("_AbsorptionStrength", safeAbsorption);
            material.SetFloat("_ShallowVisibility", safeVisibility);
            material.SetFloat("_MinOpacity", safeMinOpacity);
            material.SetFloat("_MaxOpacity", safeMaxOpacity);
            material.SetFloat("_DepthNoiseStrength", safeDepthNoise);
            material.SetFloat("_FallbackMaxDepth", safeDeepDepth);
            material.SetFloat("_UseSceneColorRefraction", useRefraction ? 1f : 0f);

            material.SetFloat("_RefractionStrength", safeRefraction);
            material.SetFloat("_CausticsStrength", safeCausticsStrength);
            material.SetFloat("_CausticsScale", safeCausticsScale);
            material.SetFloat("_CausticsSpeed", safeCausticsSpeed);

            material.SetFloat("_FoamWidth", safeFoamWidth);
            material.SetFloat("_FoamSoftness", safeFoamSoftness);
            material.SetFloat("_CliffFoamBoost", cfg.cliffFoamBoost);
            material.SetFloat("_WaveSpeed", cfg.foamWaveSpeed);
            material.SetFloat("_FoamNoiseScale", cfg.foamNoiseScale);
            material.SetFloat("_RippleScale", cfg.waterRippleScale);
            material.SetFloat("_RippleStrength", cfg.waterRippleStrength);
            material.SetFloat("_NormalStrength", safeNormalStrength);
            material.SetFloat("_WaveChoppiness", safeWaveChoppiness);
            material.SetFloat("_SpecularSparkle", safeSpecularSparkle);
            material.SetFloat("_Smoothness", cfg.waterSmoothness);
            material.SetFloat("_FresnelPower", safeFresnelPower);
            material.SetFloat("_FresnelStrength", safeFresnelStrength);
            material.SetFloat("_WorldWidth", worldWidth);
        }

        [ContextMenu("Apply Water Settings Live")]
        public void ApplyWaterMaterialSettings()
        {
            CoastalGenerationSettings cfg = coastalConfig != null && coastalConfig.settings != null
                ? coastalConfig.settings
                : GetCoastalSettings();

            if (activeCoastalOceanMaterial != null)
            {
                ApplyCoastalOceanMaterialProperties(activeCoastalOceanMaterial, cfg);
            }

            if (activeRiverWaterMaterial != null)
            {
                ApplyRiverMaterialProperties(activeRiverWaterMaterial, cfg);
            }
        }
    }
}

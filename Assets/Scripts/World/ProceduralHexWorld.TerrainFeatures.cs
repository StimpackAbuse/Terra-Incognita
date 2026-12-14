using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerraIncognita.World
{
    public readonly struct TerrainTraversalInfo
    {
        public readonly ProceduralHexTerrain Terrain;
        public readonly ProceduralHexFeature Feature;
        public readonly bool IsWalkable;
        public readonly int NavMeshAreaIndex;
        public readonly float SpeedMultiplier;
        public readonly float MountainMask;
        public readonly float CanyonPassMask;
        public readonly float CoastalCliffMask;
        public readonly float PolarGlacierMask;
        public readonly float PlateauMask;
        public readonly float BasinMask;
        public readonly float WetlandMask;
        public readonly float FordMask;

        public TerrainTraversalInfo(
            ProceduralHexTerrain terrain,
            ProceduralHexFeature feature,
            bool isWalkable,
            int navMeshAreaIndex,
            float speedMultiplier,
            float mountainMask,
            float canyonPassMask,
            float coastalCliffMask,
            float polarGlacierMask,
            float plateauMask,
            float basinMask,
            float wetlandMask,
            float fordMask)
        {
            Terrain = terrain;
            Feature = feature;
            IsWalkable = isWalkable;
            NavMeshAreaIndex = navMeshAreaIndex;
            SpeedMultiplier = speedMultiplier;
            MountainMask = mountainMask;
            CanyonPassMask = canyonPassMask;
            CoastalCliffMask = coastalCliffMask;
            PolarGlacierMask = polarGlacierMask;
            PlateauMask = plateauMask;
            BasinMask = basinMask;
            WetlandMask = wetlandMask;
            FordMask = fordMask;
        }
    }

    public sealed partial class ProceduralHexWorld
    {
        private readonly struct TerrainFeatureWeights
        {
            public readonly float MountainRange;
            public readonly float CanyonPass;
            public readonly float CoastalCliff;
            public readonly float CoastalCliffOffshore;
            public readonly float CoastalHighland;
            public readonly float PolarGlacier;
            public readonly float Plateau;
            public readonly float Basin;
            public readonly float Wetland;
            public readonly float Ford;

            public TerrainFeatureWeights(
                float mountainRange,
                float canyonPass,
                float coastalCliff,
                float coastalCliffOffshore,
                float coastalHighland,
                float polarGlacier,
                float plateau,
                float basin,
                float wetland,
                float ford)
            {
                MountainRange = mountainRange;
                CanyonPass = canyonPass;
                CoastalCliff = coastalCliff;
                CoastalCliffOffshore = coastalCliffOffshore;
                CoastalHighland = coastalHighland;
                PolarGlacier = polarGlacier;
                Plateau = plateau;
                Basin = basin;
                Wetland = wetland;
                Ford = ford;
            }
        }

        private PeriodicTerrainNoise landformNoise;
        private PeriodicTerrainNoise cliffNoise;
        private PeriodicTerrainNoise glacierEdgeNoise;
        private PeriodicTerrainNoise mountainWarpXNoise;
        private PeriodicTerrainNoise mountainWarpZNoise;

        private float[,] mountainRangeMask;
        private float[,] canyonPassMask;
        private float[,] coastalCliffMask;
        private float[,] coastalCliffOffshoreMask;
        private float[,] coastalHighlandMask;
        private float[,] polarGlacierMask;
        private float[,] plateauMask;
        private float[,] basinMask;
        private float[,] wetlandMask;
        private float[,] fordMask;

        private int mountainRangeTileCount;
        private int canyonPassTileCount;
        private int coastalCliffTileCount;
        private int polarGlacierTileCount;
        private int plateauTileCount;
        private int basinTileCount;
        private int wetlandTileCount;
        private int fordTileCount;
        private int autoCarvedPassCount;

        public int MountainRangeTileCount => mountainRangeTileCount;
        public int CanyonPassTileCount => canyonPassTileCount;
        public int CoastalCliffTileCount => coastalCliffTileCount;
        public int PolarGlacierTileCount => polarGlacierTileCount;
        public int PlateauTileCount => plateauTileCount;
        public int BasinTileCount => basinTileCount;
        public int WetlandTileCount => wetlandTileCount;
        public int FordTileCount => fordTileCount;

        private void ResetTerrainFeatureFields()
        {
            mountainRangeMask = null;
            canyonPassMask = null;
            coastalCliffMask = null;
            coastalCliffOffshoreMask = null;
            coastalHighlandMask = null;
            polarGlacierMask = null;
            plateauMask = null;
            basinMask = null;
            wetlandMask = null;
            fordMask = null;
            openOceanTiles = null;
            cachedRiverMouthPositions.Clear();

            mountainRangeTileCount = 0;
            canyonPassTileCount = 0;
            coastalCliffTileCount = 0;
            polarGlacierTileCount = 0;
            plateauTileCount = 0;
            basinTileCount = 0;
            wetlandTileCount = 0;
            fordTileCount = 0;
            autoCarvedPassCount = 0;
        }

        private void CreateFeatureNoiseFields(int noiseSeed)
        {
            landformNoise = CreateNoise(
                noiseSeed ^ 0x51F2A83D,
                Mathf.Max(2, landformNoiseCycles),
                3,
                0.5f);
            cliffNoise = CreateNoise(
                noiseSeed ^ 0x3C71B925,
                Mathf.Max(2, GetCoastalSettings().cliffClusterNoiseCycles),
                2,
                0.5f);
            glacierEdgeNoise = CreateNoise(
                noiseSeed ^ 0x6B43D1E7,
                Mathf.Max(3, mapWidth / 8),
                3,
                0.5f);
            int mountainWarpCycles = Mathf.Max(3, Mathf.RoundToInt(Mathf.Max(2, landformNoiseCycles) * 1.5f));
            mountainWarpXNoise = CreateNoise(
                noiseSeed ^ 0x2A91E4D3,
                mountainWarpCycles,
                2,
                0.5f);
            mountainWarpZNoise = CreateNoise(
                noiseSeed ^ 0x7D42C819,
                mountainWarpCycles,
                2,
                0.5f);
        }

        private void GenerateMacroTerrainFeatures(System.Random random)
        {
            mountainRangeMask = new float[mapWidth, mapHeight];
            canyonPassMask = new float[mapWidth, mapHeight];
            coastalCliffMask = new float[mapWidth, mapHeight];
            coastalCliffOffshoreMask = new float[mapWidth, mapHeight];
            coastalHighlandMask = new float[mapWidth, mapHeight];
            polarGlacierMask = new float[mapWidth, mapHeight];
            plateauMask = new float[mapWidth, mapHeight];
            basinMask = new float[mapWidth, mapHeight];
            wetlandMask = new float[mapWidth, mapHeight];
            fordMask = new float[mapWidth, mapHeight];

            ClassifyOpenOceanTiles();

            if (enablePolarGlaciers)
                GeneratePolarGlaciers(random);

            if (enablePlateausAndBasins)
                GeneratePlateausAndBasins();

            RefreshTileDataFromTerrainFeatures();
        }

        private void GenerateMountainRangeFeatures(System.Random random)
        {
            if (tiles == null || mountainRangeMask == null || canyonPassMask == null)
                return;

            List<List<Vector2Int>> mountainSpines = enableMountainRanges
                ? GenerateMountainRanges(random)
                : new List<List<Vector2Int>>();

            if (enableCanyonPasses)
                GenerateCanyonsAndPasses(random, mountainSpines);

            RefreshTileDataFromTerrainFeatures();
        }

        private void GeneratePostRiverTerrainFeatures(System.Random random)
        {
            if (tiles == null || wetlandMask == null || fordMask == null)
                return;

            if (enableWetlands)
                GenerateWetlandsAndMarshes(random);

            if (enableFordsAndShallows)
                GenerateFordsAndShallows(random);

            RefreshTileDataFromTerrainFeatures();
        }

        private void GeneratePolarGlaciers(System.Random random)
        {
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    HexTile tile = tiles[column, row];
                    // Glaciers only generate in ocean areas; polar landmasses keep all their properties.
                    if (tile.IsLand ||
                        tile.Terrain == ProceduralHexTerrain.Lake ||
                        tile.Terrain == ProceduralHexTerrain.Shallows)
                    {
                        continue;
                    }

                    Vector3 center = GetTileCenter(column, row, 0f);
                    float mask = EvaluatePolarGlacierMask(center.x, center.z);
                    if (mask <= 0.08f)
                        continue;

                    // Higher iceberg density deeper into the polar seas, scattered floes near the edge
                    float spawnChance = Mathf.Clamp01(mask * polarGlacierDensity * 1.25f);
                    if (random.NextDouble() > spawnChance)
                        continue;

                    polarGlacierMask[column, row] = mask;
                    tile.IsGlacier = true;
                    tile.IsLand = false;
                    tile.Terrain = ProceduralHexTerrain.Glacier;
                    tile.Feature = ProceduralHexFeature.None;
                    polarGlacierTileCount++;
                }
            }
        }

        private float EvaluatePolarGlacierMask(float worldX, float worldZ)
        {
            if (!enablePolarGlaciers)
                return 0f;

            float ny = Mathf.Clamp01((worldZ + mapDepth * 0.5f) / Mathf.Max(0.001f, mapDepth));
            float latitude = Mathf.Abs(ny * 2f - 1f);
            float edgeNoise = glacierEdgeNoise != null
                ? (Noise01(glacierEdgeNoise, worldX, worldZ) - 0.5f) * 2f * polarGlacierEdgeNoiseStrength
                : 0f;
            float startLat = Mathf.Clamp(polarGlacierLatitudeStart + edgeNoise, 0.55f, 0.99f);
            float transition = Mathf.Max(0.01f, polarGlacierTransitionWidth);
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(startLat, startLat + transition, latitude));
        }

        private void GeneratePlateausAndBasins()
        {
            if (landformNoise == null)
                return;

            int[,] distanceToWater = CalculateDistanceToWater(false);
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    HexTile tile = tiles[column, row];
                    if (!tile.IsLand || tile.IsGlacier || tile.Terrain == ProceduralHexTerrain.Mountain)
                        continue;

                    int waterDist = distanceToWater[column, row];
                    if (waterDist < 2)
                        continue;

                    Vector3 center = GetTileCenter(column, row, 0f);
                    float landform = Noise01(landformNoise, center.x, center.z);
                    float inlandFactor = Mathf.SmoothStep(1f, 3.5f, waterDist);

                    if (landform > plateauThreshold)
                    {
                        float raw = Mathf.InverseLerp(plateauThreshold, Mathf.Min(0.99f, plateauThreshold + 0.18f), landform);
                        float shaped = Mathf.SmoothStep(0f, 1f, Mathf.Pow(raw, 1f / Mathf.Max(0.5f, plateauEdgeSharpness)));
                        float weight = shaped * inlandFactor;
                        plateauMask[column, row] = weight;
                        if (weight >= 0.45f)
                        {
                            tile.Terrain = ProceduralHexTerrain.Plateau;
                            plateauTileCount++;
                        }
                    }
                    else if (landform < basinThreshold)
                    {
                        float raw = Mathf.InverseLerp(basinThreshold, Mathf.Max(0.01f, basinThreshold - 0.18f), landform);
                        float weight = Mathf.SmoothStep(0f, 1f, raw) * inlandFactor;
                        basinMask[column, row] = weight;
                        if (weight >= 0.45f)
                        {
                            tile.Humidity = Mathf.Clamp01(tile.Humidity + basinHumidityBoost * weight);
                            tile.Terrain = ProceduralHexTerrain.Basin;
                            basinTileCount++;
                        }
                    }
                }
            }
        }

        private List<List<Vector2Int>> GenerateMountainRanges(System.Random random)
        {
            var spines = new List<List<Vector2Int>>();
            if (mountainRangeCount <= 0)
                return spines;

            int[,] distanceToWater = CalculateDistanceToWater(false);
            int[,] distanceToRivers = CalculateDistanceToExistingRivers();
            int minMargin = Mathf.Max(0, mountainRangeCoastMargin);
            int minRiverMargin = Mathf.Max(1, mountainRangeRiverMargin);
            var candidates = new List<Vector2Int>();

            for (int row = 2; row < mapHeight - 2; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    HexTile tile = tiles[column, row];
                    if (!tile.IsLand ||
                        tile.IsGlacier ||
                        tile.HasRiver ||
                        distanceToWater[column, row] < minMargin ||
                        distanceToRivers[column, row] < minRiverMargin)
                    {
                        continue;
                    }

                    candidates.Add(new Vector2Int(column, row));
                }
            }

            if (candidates.Count == 0)
                return spines;

            // Sort candidates by ridge noise so ranges seed along natural tectonic ridges
            candidates.Sort((a, b) =>
            {
                Vector3 ca = GetTileCenter(a.x, a.y, 0f);
                Vector3 cb = GetTileCenter(b.x, b.y, 0f);
                float ra = ridgeNoise != null ? Noise01(ridgeNoise, ca.x, ca.z) : 0.5f;
                float rb = ridgeNoise != null ? Noise01(ridgeNoise, cb.x, cb.z) : 0.5f;
                return rb.CompareTo(ra);
            });

            int minSeedSpacing = Mathf.Max(4, Mathf.RoundToInt(mountainRangeWidthInTiles * 3.5f));
            var usedSeeds = new List<Vector2Int>();
            int minLen = Mathf.Max(3, Mathf.Min(mountainRangeMinLength, mountainRangeMaxLength));
            int maxLen = Mathf.Max(minLen, mountainRangeMaxLength);

            for (int i = 0; i < candidates.Count && spines.Count < mountainRangeCount; i++)
            {
                Vector2Int seedTile = candidates[i];
                bool tooClose = false;
                for (int j = 0; j < usedSeeds.Count; j++)
                {
                    if (GetWrappedCellDistance(seedTile, usedSeeds[j]) < minSeedSpacing)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (tooClose)
                    continue;

                int targetLength = random.Next(minLen, maxLen + 1);
                List<Vector2Int> spine = TraceMountainSpine(
                    seedTile,
                    targetLength,
                    distanceToWater,
                    minMargin,
                    distanceToRivers,
                    minRiverMargin,
                    random);
                if (spine.Count < 3)
                    continue;

                usedSeeds.Add(seedTile);
                spines.Add(spine);
                StampMountainSpine(spine, distanceToRivers);

                // Occasionally spawn a naturally curved spur/branch ridge off the main range
                if (mountainRangeBranchChance > 0f &&
                    spine.Count >= 6 &&
                    random.NextDouble() < mountainRangeBranchChance)
                {
                    int branchIndex = random.Next(2, spine.Count - 2);
                    int branchLength = Mathf.Max(3, targetLength / 2);
                    List<Vector2Int> branch = TraceMountainSpine(
                        spine[branchIndex],
                        branchLength,
                        distanceToWater,
                        minMargin,
                        distanceToRivers,
                        minRiverMargin,
                        random);
                    if (branch.Count >= 3)
                    {
                        spines.Add(branch);
                        StampMountainSpine(branch, distanceToRivers);
                    }
                }
            }

            // Apply mountain and foothill classifications to tiles
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    HexTile tile = tiles[column, row];
                    if (!tile.IsLand || tile.IsGlacier || tile.HasRiver || distanceToRivers[column, row] == 0)
                        continue;

                    float mask = mountainRangeMask[column, row];
                    if (mask >= mountainRangeTileThreshold)
                    {
                        if (coastalCliffMask != null && coastalCliffMask[column, row] > 0f)
                        {
                            coastalCliffMask[column, row] = 0f;
                            coastalCliffTileCount = Mathf.Max(0, coastalCliffTileCount - 1);
                        }

                        if (wetlandMask[column, row] > 0f || tile.Feature == ProceduralHexFeature.Marsh)
                        {
                            wetlandMask[column, row] = 0f;
                            wetlandTileCount = Mathf.Max(0, wetlandTileCount - 1);
                        }

                        tile.Terrain = ProceduralHexTerrain.Mountain;
                        tile.Feature = ProceduralHexFeature.None;
                        mountainRangeTileCount++;
                    }
                    else if (mask >= mountainFoothillThreshold && tile.Terrain != ProceduralHexTerrain.Mountain)
                    {
                        if (wetlandMask[column, row] > 0f || tile.Feature == ProceduralHexFeature.Marsh)
                        {
                            wetlandMask[column, row] = 0f;
                            if (tile.Feature == ProceduralHexFeature.Marsh)
                                tile.Feature = ProceduralHexFeature.None;
                            wetlandTileCount = Mathf.Max(0, wetlandTileCount - 1);
                        }

                        tile.Terrain = ProceduralHexTerrain.Hills;
                    }
                }
            }

            return spines;
        }

        private List<Vector2Int> TraceMountainSpine(
            Vector2Int start,
            int targetLength,
            int[,] distanceToWater,
            int minMargin,
            int[,] distanceToRivers,
            int minRiverMargin,
            System.Random random)
        {
            var spine = new List<Vector2Int>(targetLength) { start };
            var visited = new HashSet<Vector2Int> { start };
            float initialAngle = (float)(random.NextDouble() * Math.PI * 2.0);
            Vector2 heading = new Vector2(Mathf.Cos(initialAngle), Mathf.Sin(initialAngle)).normalized;

            // Smooth arc + sinusoidal S-curve angular drift so mountain ranges curve organically
            float curvature = Mathf.Clamp01(mountainRangeCurvature);
            float baseArcTurn = ((float)random.NextDouble() * 2f - 1f) * 0.28f * curvature;
            float waveFrequency = Mathf.Lerp(0.35f, 0.75f, (float)random.NextDouble());
            float wavePhase = (float)(random.NextDouble() * Math.PI * 2.0);
            float waveAmplitude = 0.42f * curvature;

            Vector2Int current = start;
            for (int step = 1; step < targetLength; step++)
            {
                float stepTurn = baseArcTurn + Mathf.Sin(step * waveFrequency + wavePhase) * waveAmplitude;
                float cosT = Mathf.Cos(stepTurn);
                float sinT = Mathf.Sin(stepTurn);
                heading = new Vector2(
                    heading.x * cosT - heading.y * sinT,
                    heading.x * sinT + heading.y * cosT).normalized;

                List<Vector2Int> neighbors = GetNeighbors(current.x, current.y);
                Vector3 currentCenter = GetTileCenter(current.x, current.y, 0f);
                Vector2Int bestNext = new Vector2Int(-1, -1);
                float bestScore = float.NegativeInfinity;

                for (int i = 0; i < neighbors.Count; i++)
                {
                    Vector2Int n = neighbors[i];
                    if (visited.Contains(n))
                        continue;

                    HexTile nTile = tiles[n.x, n.y];
                    int riverDist = distanceToRivers[n.x, n.y];
                    if (!nTile.IsLand ||
                        nTile.IsGlacier ||
                        nTile.HasRiver ||
                        distanceToWater[n.x, n.y] < minMargin ||
                        riverDist < minRiverMargin)
                    {
                        continue;
                    }

                    Vector3 nCenter = GetWrappedTileCenter(n, currentCenter);
                    Vector2 dir = new Vector2(nCenter.x - currentCenter.x, nCenter.z - currentCenter.z).normalized;
                    float alignment = Vector2.Dot(heading, dir);
                    if (alignment < -0.25f)
                        continue;

                    float ridgeVal = ridgeNoise != null ? Noise01(ridgeNoise, nCenter.x, nCenter.z) : 0.5f;
                    float existingPenalty = mountainRangeMask[n.x, n.y] * 0.85f;
                    float riverProximityPenalty = riverDist == minRiverMargin ? 0.45f : 0f;
                    float jitter = (float)(random.NextDouble() - 0.5) * (0.35f + 0.35f * curvature);
                    float score = alignment * 0.68f + ridgeVal * 0.85f - existingPenalty - riverProximityPenalty + jitter;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestNext = n;
                    }
                }

                if (bestNext.x < 0)
                    break;

                Vector3 nextCenter = GetWrappedTileCenter(bestNext, currentCenter);
                Vector2 stepDir = new Vector2(nextCenter.x - currentCenter.x, nextCenter.z - currentCenter.z).normalized;
                heading = Vector2.Lerp(heading, stepDir, 0.32f).normalized;
                current = bestNext;
                visited.Add(current);
                spine.Add(current);
            }

            return spine;
        }

        private void StampMountainSpine(List<Vector2Int> spine, int[,] distanceToRivers)
        {
            float widthTiles = Mathf.Max(0.75f, mountainRangeWidthInTiles);
            float radiusWorld = widthTiles * tileRadius * 1.75f;
            int searchRadius = Mathf.CeilToInt(widthTiles) + 1;

            for (int s = 0; s < spine.Count; s++)
            {
                Vector2Int spineTile = spine[s];
                // Taper range ends slightly for natural mountain chain silhouettes
                float endTaper = spine.Count <= 2
                    ? 1f
                    : Mathf.Sin(Mathf.Lerp(0.18f, Mathf.PI - 0.18f, s / (float)(spine.Count - 1)));
                float spineStrength = Mathf.Lerp(0.65f, 1f, endTaper);
                Vector3 spineCenter = GetTileCenter(spineTile.x, spineTile.y, 0f);

                int rowMin = Mathf.Max(0, spineTile.y - searchRadius);
                int rowMax = Mathf.Min(mapHeight - 1, spineTile.y + searchRadius);
                for (int r = rowMin; r <= rowMax; r++)
                {
                    for (int dc = -searchRadius; dc <= searchRadius; dc++)
                    {
                        int c = ((spineTile.x + dc) % mapWidth + mapWidth) % mapWidth;
                        HexTile tile = tiles[c, r];
                        int riverDist = distanceToRivers[c, r];
                        if (!tile.IsLand || tile.IsGlacier || tile.HasRiver || riverDist == 0)
                            continue;

                        Vector3 tileCenter = GetWrappedTileCenter(new Vector2Int(c, r), spineCenter);
                        float dist = Vector2.Distance(
                            new Vector2(tileCenter.x, tileCenter.z),
                            new Vector2(spineCenter.x, spineCenter.z));
                        if (dist > radiusWorld)
                            continue;

                        float t = 1f - dist / radiusWorld;
                        float ridgeShape = Mathf.Pow(Mathf.Clamp01(t), 1.35f) * spineStrength;
                        if (riverDist == 1)
                        {
                            // Taper mountain slopes down along riverbanks so peaks never overhang rivers
                            ridgeShape = Mathf.Min(ridgeShape * 0.3f, mountainRangeTileThreshold * 0.75f);
                        }
                        if (ridgeShape > mountainRangeMask[c, r])
                            mountainRangeMask[c, r] = ridgeShape;
                    }
                }
            }
        }

        private void GenerateCanyonsAndPasses(System.Random random, List<List<Vector2Int>> mountainSpines)
        {
            // 1. Carve deliberate strategic passes across generated mountain spines
            if (maxPassesPerRange > 0 && canyonPassFrequency > 0f)
            {
                for (int i = 0; i < mountainSpines.Count; i++)
                {
                    List<Vector2Int> spine = mountainSpines[i];
                    if (spine.Count < 4)
                        continue;

                    int passCount = 0;
                    for (int p = 0; p < maxPassesPerRange; p++)
                    {
                        if (random.NextDouble() <= canyonPassFrequency)
                            passCount++;
                    }
                    if (passCount <= 0)
                        continue;

                    for (int p = 0; p < passCount; p++)
                    {
                        float frac = (p + 1f) / (passCount + 1f);
                        int idx = Mathf.Clamp(Mathf.RoundToInt(frac * (spine.Count - 1)), 1, spine.Count - 2);
                        Vector2Int passCenter = spine[idx];
                        Vector2Int prev = spine[Mathf.Max(0, idx - 1)];
                        Vector2Int next = spine[Mathf.Min(spine.Count - 1, idx + 1)];

                        Vector3 prevPos = GetTileCenter(prev.x, prev.y, 0f);
                        Vector3 nextPos = GetWrappedTileCenter(next, prevPos);
                        Vector2 tangent = new Vector2(nextPos.x - prevPos.x, nextPos.z - prevPos.z);
                        Vector2 perp = tangent.sqrMagnitude > 0.001f
                            ? new Vector2(-tangent.y, tangent.x).normalized
                            : Vector2.right;

                        CarvePassAcrossDirection(passCenter, perp);
                    }
                }
            }

            // 2. Connectivity safeguard: ensure mountain ranges don't unintentionally seal off regions
            if (ensureLandmassConnectivity)
                EnsureWalkableLandConnectivity();
        }

        private void CarvePassAcrossDirection(Vector2Int centerTile, Vector2 direction)
        {
            Vector3 centerPos = GetTileCenter(centerTile.x, centerTile.y, 0f);
            float halfLength = (mountainRangeWidthInTiles + 1.2f) * tileRadius * 1.75f;
            float passRadius = Mathf.Max(0.6f, canyonPassWidthInTiles) * tileRadius * 1.15f;
            int searchRadius = Mathf.CeilToInt(mountainRangeWidthInTiles + canyonPassWidthInTiles) + 2;

            int rowMin = Mathf.Max(0, centerTile.y - searchRadius);
            int rowMax = Mathf.Min(mapHeight - 1, centerTile.y + searchRadius);

            for (int r = rowMin; r <= rowMax; r++)
            {
                for (int dc = -searchRadius; dc <= searchRadius; dc++)
                {
                    int c = ((centerTile.x + dc) % mapWidth + mapWidth) % mapWidth;
                    HexTile tile = tiles[c, r];
                    if (!tile.IsLand || tile.IsGlacier)
                        continue;

                    Vector3 tilePos = GetWrappedTileCenter(new Vector2Int(c, r), centerPos);
                    Vector2 rel = new Vector2(tilePos.x - centerPos.x, tilePos.z - centerPos.z);
                    float along = Vector2.Dot(rel, direction);
                    float across = Mathf.Abs(rel.x * (-direction.y) + rel.y * direction.x);

                    if (Mathf.Abs(along) > halfLength || across > passRadius)
                        continue;

                    float alongWeight = 1f - Mathf.SmoothStep(halfLength * 0.55f, halfLength, Mathf.Abs(along));
                    float acrossWeight = 1f - Mathf.SmoothStep(passRadius * 0.25f, passRadius, across);
                    float weight = alongWeight * acrossWeight;
                    if (weight <= 0.05f)
                        continue;

                    ApplyCanyonPassToTile(c, r, weight);
                }
            }
        }

        private void ApplyCanyonPassToTile(int column, int row, float weight)
        {
            HexTile tile = tiles[column, row];
            if (!tile.IsLand || tile.IsGlacier || tile.HasRiver)
                return;

            float clamped = Mathf.Clamp01(weight);
            if (clamped > canyonPassMask[column, row])
                canyonPassMask[column, row] = clamped;

            // Suppress mountain height inside the pass corridor
            mountainRangeMask[column, row] *= 1f - clamped * canyonPassCarveStrength;

            if (clamped >= 0.35f)
            {
                if (coastalCliffMask != null && coastalCliffMask[column, row] > 0f)
                {
                    coastalCliffMask[column, row] = 0f;
                    coastalCliffTileCount = Mathf.Max(0, coastalCliffTileCount - 1);
                }

                if (wetlandMask[column, row] > 0f || tile.Feature == ProceduralHexFeature.Marsh)
                {
                    wetlandMask[column, row] = 0f;
                    wetlandTileCount = Mathf.Max(0, wetlandTileCount - 1);
                }

                tile.Feature = ProceduralHexFeature.None;
                if (tile.Terrain != ProceduralHexTerrain.CanyonPass)
                {
                    tile.Terrain = ProceduralHexTerrain.CanyonPass;
                    canyonPassTileCount++;
                }
            }
        }

        private void EnsureWalkableLandConnectivity()
        {
            const int maxRepairPasses = 24;
            for (int iteration = 0; iteration < maxRepairPasses; iteration++)
            {
                // Label land continents (all non-glacier land tiles, including mountains)
                int[,] continentId = new int[mapWidth, mapHeight];
                int nextContinent = 1;
                var queue = new Queue<Vector2Int>();

                for (int r = 0; r < mapHeight; r++)
                {
                    for (int c = 0; c < mapWidth; c++)
                    {
                        if (continentId[c, r] != 0 || !tiles[c, r].IsLand || tiles[c, r].IsGlacier)
                            continue;

                        continentId[c, r] = nextContinent;
                        queue.Enqueue(new Vector2Int(c, r));
                        while (queue.Count > 0)
                        {
                            Vector2Int cur = queue.Dequeue();
                            List<Vector2Int> neighbors = GetNeighbors(cur.x, cur.y);
                            for (int i = 0; i < neighbors.Count; i++)
                            {
                                Vector2Int n = neighbors[i];
                                if (continentId[n.x, n.y] != 0 || !tiles[n.x, n.y].IsLand || tiles[n.x, n.y].IsGlacier)
                                    continue;
                                continentId[n.x, n.y] = nextContinent;
                                queue.Enqueue(n);
                            }
                        }
                        nextContinent++;
                    }
                }

                // Label walkable sub-regions (non-mountain, non-glacier land)
                int[,] walkableRegionId = new int[mapWidth, mapHeight];
                var regionSizes = new List<int> { 0 };
                var regionContinent = new List<int> { 0 };
                var regionSeeds = new List<Vector2Int> { Vector2Int.zero };
                int nextRegion = 1;

                for (int r = 0; r < mapHeight; r++)
                {
                    for (int c = 0; c < mapWidth; c++)
                    {
                        if (walkableRegionId[c, r] != 0 || !IsTileWalkableLand(c, r))
                            continue;

                        int size = 0;
                        walkableRegionId[c, r] = nextRegion;
                        queue.Enqueue(new Vector2Int(c, r));
                        while (queue.Count > 0)
                        {
                            Vector2Int cur = queue.Dequeue();
                            size++;
                            List<Vector2Int> neighbors = GetNeighbors(cur.x, cur.y);
                            for (int i = 0; i < neighbors.Count; i++)
                            {
                                Vector2Int n = neighbors[i];
                                if (walkableRegionId[n.x, n.y] != 0 || !IsTileWalkableLand(n.x, n.y))
                                    continue;
                                walkableRegionId[n.x, n.y] = nextRegion;
                                queue.Enqueue(n);
                            }
                        }

                        regionSizes.Add(size);
                        regionContinent.Add(continentId[c, r]);
                        regionSeeds.Add(new Vector2Int(c, r));
                        nextRegion++;
                    }
                }

                // Find the largest continent that has 2+ significant disconnected walkable regions
                var regionsByContinent = new Dictionary<int, List<int>>();
                for (int reg = 1; reg < nextRegion; reg++)
                {
                    if (regionSizes[reg] < minRegionTilesForAutoPass)
                        continue;

                    int cont = regionContinent[reg];
                    if (!regionsByContinent.TryGetValue(cont, out List<int> list))
                    {
                        list = new List<int>();
                        regionsByContinent.Add(cont, list);
                    }
                    list.Add(reg);
                }

                bool carvedAny = false;
                foreach (KeyValuePair<int, List<int>> entry in regionsByContinent)
                {
                    List<int> regions = entry.Value;
                    if (regions.Count < 2)
                        continue;

                    // Sort descending by size and connect the second-largest to the largest
                    regions.Sort((a, b) => regionSizes[b].CompareTo(regionSizes[a]));
                    int targetRegion = regions[0];
                    int isolatedRegion = regions[1];

                    if (CarveShortestPassBetweenRegions(walkableRegionId, isolatedRegion, targetRegion))
                    {
                        autoCarvedPassCount++;
                        carvedAny = true;
                        break;
                    }
                }

                if (!carvedAny)
                    break;
            }
        }

        private bool IsTileWalkableLand(int column, int row)
        {
            HexTile tile = tiles[column, row];
            if (!tile.IsLand || tile.IsGlacier)
                return false;
            return tile.Terrain != ProceduralHexTerrain.Mountain;
        }

        private bool CarveShortestPassBetweenRegions(
            int[,] walkableRegionId,
            int sourceRegion,
            int targetRegion)
        {
            var dist = new int[mapWidth, mapHeight];
            var parent = new Vector2Int[mapWidth, mapHeight];
            for (int r = 0; r < mapHeight; r++)
            {
                for (int c = 0; c < mapWidth; c++)
                {
                    dist[c, r] = int.MaxValue;
                    parent[c, r] = new Vector2Int(-1, -1);
                }
            }

            var frontier = new Queue<Vector2Int>();
            for (int r = 0; r < mapHeight; r++)
            {
                for (int c = 0; c < mapWidth; c++)
                {
                    if (walkableRegionId[c, r] == sourceRegion)
                    {
                        dist[c, r] = 0;
                        frontier.Enqueue(new Vector2Int(c, r));
                    }
                }
            }

            Vector2Int reached = new Vector2Int(-1, -1);
            while (frontier.Count > 0)
            {
                Vector2Int cur = frontier.Dequeue();
                int curDist = dist[cur.x, cur.y];
                List<Vector2Int> neighbors = GetNeighbors(cur.x, cur.y);
                for (int i = 0; i < neighbors.Count; i++)
                {
                    Vector2Int n = neighbors[i];
                    HexTile nTile = tiles[n.x, n.y];
                    if (!nTile.IsLand || nTile.IsGlacier)
                        continue;

                    int nextDist = curDist + 1;
                    if (nextDist >= dist[n.x, n.y])
                        continue;

                    dist[n.x, n.y] = nextDist;
                    parent[n.x, n.y] = cur;
                    if (walkableRegionId[n.x, n.y] == targetRegion)
                    {
                        reached = n;
                        break;
                    }
                    frontier.Enqueue(n);
                }
                if (reached.x >= 0)
                    break;
            }

            if (reached.x < 0)
                return false;

            // Backtrack and carve canyon pass along the shortest bridge
            Vector2Int step = reached;
            while (step.x >= 0)
            {
                if (!IsTileWalkableLand(step.x, step.y) || mountainRangeMask[step.x, step.y] > 0.2f)
                {
                    ApplyCanyonPassToTile(step.x, step.y, 1f);
                    List<Vector2Int> neighbors = GetNeighbors(step.x, step.y);
                    for (int i = 0; i < neighbors.Count; i++)
                    {
                        Vector2Int n = neighbors[i];
                        if (mountainRangeMask[n.x, n.y] > 0.25f)
                            ApplyCanyonPassToTile(n.x, n.y, 0.55f);
                    }
                }
                step = parent[step.x, step.y];
            }

            return true;
        }

        private void GenerateWetlandsAndMarshes(System.Random random)
        {
            if (wetlandDensity <= 0.001f)
                return;

            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    HexTile tile = tiles[column, row];
                    if (!tile.IsLand || tile.IsGlacier ||
                        tile.Terrain == ProceduralHexTerrain.Mountain ||
                        tile.Terrain == ProceduralHexTerrain.CanyonPass ||
                        tile.Terrain == ProceduralHexTerrain.CoastalCliff ||
                        tile.Terrain == ProceduralHexTerrain.Plateau ||
                        tile.Terrain == ProceduralHexTerrain.Snow)
                    {
                        continue;
                    }

                    if (tile.Elevation > wetlandMaxElevation)
                        continue;

                    bool nearWater = tile.HasRiver || tile.HasFreshWater || HasAdjacentLake(column, row);
                    bool inBasin = basinMask[column, row] > 0.25f;
                    if (tile.Humidity < wetlandMinHumidity && !nearWater && !inBasin)
                        continue;

                    float chance = wetlandDensity;
                    if (nearWater)
                        chance = Mathf.Lerp(chance, 0.95f, wetlandRiverAffinity * 0.65f);
                    if (inBasin)
                        chance = Mathf.Clamp01(chance + 0.2f);
                    if (tile.Feature == ProceduralHexFeature.Marsh)
                        chance = 1f;

                    if (random.NextDouble() <= chance)
                    {
                        float strength = Mathf.Clamp01(
                            0.55f + (tile.Humidity - wetlandMinHumidity) * 0.8f +
                            (nearWater ? 0.25f : 0f) + (inBasin ? 0.15f : 0f));
                        wetlandMask[column, row] = Mathf.Max(wetlandMask[column, row], strength);
                        tile.Feature = ProceduralHexFeature.Marsh;
                        wetlandTileCount++;
                    }
                }
            }
        }

        private void GenerateFordsAndShallows(System.Random random)
        {
            // 1. River fords at strategic intervals along rivers
            int spacing = Mathf.Max(2, riverFordSpacing);
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    HexTile tile = tiles[column, row];
                    if (!tile.HasRiver || tile.HasRiverPrevious)
                        continue;

                    int stepIndex = 0;
                    Vector2Int current = new Vector2Int(column, row);
                    int guard = mapWidth + mapHeight;
                    while (guard-- > 0)
                    {
                        HexTile curTile = tiles[current.x, current.y];
                        if (stepIndex > 0 && stepIndex % spacing == 0 &&
                            curTile.IsLand && !curTile.IsGlacier &&
                            curTile.Terrain != ProceduralHexTerrain.Mountain)
                        {
                            fordMask[current.x, current.y] = Mathf.Max(fordMask[current.x, current.y], 0.9f);
                            curTile.IsFord = true;
                            if (curTile.Feature == ProceduralHexFeature.None)
                                curTile.Feature = ProceduralHexFeature.Ford;
                            fordTileCount++;
                        }

                        if (!curTile.HasRiverNext)
                            break;
                        current = curTile.RiverNext;
                        stepIndex++;
                    }
                }
            }

            // 2. Coastal shallows / wading crossings on non-glacier Coast tiles
            if (coastalShallowsDensity <= 0.001f)
                return;

            for (int row = 1; row < mapHeight - 1; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    HexTile tile = tiles[column, row];
                    if (tile.IsLand || tile.IsGlacier || tile.Terrain != ProceduralHexTerrain.Coast)
                        continue;

                    List<Vector2Int> neighbors = GetNeighbors(column, row);
                    int adjacentLandCount = 0;
                    bool adjacentCliff = false;
                    bool adjacentRiverMouth = false;
                    for (int i = 0; i < neighbors.Count; i++)
                    {
                        Vector2Int n = neighbors[i];
                        HexTile nTile = tiles[n.x, n.y];
                        if (nTile.IsLand && !nTile.IsGlacier)
                        {
                            adjacentLandCount++;
                            if (coastalCliffMask[n.x, n.y] > 0.4f)
                                adjacentCliff = true;
                            if (nTile.HasRiver)
                                adjacentRiverMouth = true;
                        }
                    }

                    if (adjacentLandCount == 0 || adjacentRiverMouth || (GetCoastalSettings().excludeNearFords && adjacentCliff))
                        continue;

                    // Higher chance for natural shallow coves and narrow channel crossings
                    float chance = coastalShallowsDensity * (adjacentLandCount >= 3 ? 1.35f : 0.75f);
                    if (maxShallowBridgeWidth >= 1 && adjacentLandCount >= 2 && random.NextDouble() <= chance)
                    {
                        fordMask[column, row] = 0.85f;
                        tile.IsFord = true;
                        tile.Terrain = ProceduralHexTerrain.Shallows;
                        fordTileCount++;
                    }
                }
            }
        }

        private bool HasAdjacentLake(int column, int row)
        {
            List<Vector2Int> neighbors = GetNeighbors(column, row);
            for (int i = 0; i < neighbors.Count; i++)
            {
                if (tiles[neighbors[i].x, neighbors[i].y].Terrain == ProceduralHexTerrain.Lake)
                    return true;
            }
            return false;
        }

        private void RefreshTileDataFromTerrainFeatures()
        {
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    Vector3 center = GetTileCenter(column, row, 0f);
                    TerrainSample sample = SampleTerrain(center.x, center.z);
                    HexTile tile = tiles[column, row];
                    tile.Elevation = sample.Height;
                    tile.Temperature = sample.Temperature;
                    tile.Humidity = sample.Humidity;
                }
            }
        }

        private HexMeshBuilder BuildPolarGlacierIcebergMesh()
        {
            var builder = new HexMeshBuilder();
            if (!enablePolarGlaciers || tiles == null || polarGlacierTileCount == 0)
                return builder;

            float baseScale = Mathf.Max(0.35f, polarIcebergScale) * tileRadius;
            float maxHeight = Mathf.Max(0.25f, polarGlacierHeight);

            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    HexTile tile = tiles[column, row];
                    if (!tile.IsGlacier || tile.IsLand)
                        continue;

                    float mask = polarGlacierMask != null ? polarGlacierMask[column, row] : 0.7f;
                    int tileSeed = unchecked(seed ^ (column * 73856093) ^ (row * 19349663) ^ 0x4A19C3B);
                    var rng = new System.Random(tileSeed);
                    Vector3 tileCenter = GetTileCenter(column, row, 0f);

                    // Primary tabular/faceted iceberg + 1-2 smaller satellite ice floes
                    int clusterCount = mask > 0.65f ? 3 : (mask > 0.35f ? 2 : 1);
                    for (int k = 0; k < clusterCount; k++)
                    {
                        float offsetRadius = k == 0
                            ? tileRadius * 0.18f * (float)rng.NextDouble()
                            : tileRadius * Mathf.Lerp(0.32f, 0.62f, (float)rng.NextDouble());
                        float offsetAngle = (float)(rng.NextDouble() * Math.PI * 2.0);
                        Vector3 pos = tileCenter + new Vector3(
                            Mathf.Cos(offsetAngle) * offsetRadius,
                            0f,
                            Mathf.Sin(offsetAngle) * offsetRadius);

                        float sizeFactor = k == 0
                            ? Mathf.Lerp(0.65f, 1.05f, mask)
                            : Mathf.Lerp(0.32f, 0.58f, (float)rng.NextDouble());
                        float radius = baseScale * sizeFactor * Mathf.Lerp(0.62f, 0.88f, (float)rng.NextDouble());
                        float height = maxHeight * sizeFactor * Mathf.Lerp(0.45f, 1.0f, (float)rng.NextDouble());
                        float yaw = (float)(rng.NextDouble() * Math.PI * 2.0);
                        int sides = rng.Next(5, 8);

                        AddFloatingIcebergGeometry(builder, pos, radius, height, yaw, sides, rng);
                    }
                }
            }

            return builder;
        }

        private static void AddFloatingIcebergGeometry(
            HexMeshBuilder builder,
            Vector3 center,
            float radius,
            float height,
            float yawRadians,
            int sides,
            System.Random rng)
        {
            // Submerged skirt below ocean surface (y = -0.18) up to a faceted tabular shelf
            float baseY = -0.18f;
            float shelfHeight = height * Mathf.Lerp(0.32f, 0.55f, (float)rng.NextDouble());
            float topRadius = radius * Mathf.Lerp(0.62f, 0.82f, (float)rng.NextDouble());

            builder.AddFacetedIceberg(
                center,
                radius,
                topRadius,
                baseY,
                shelfHeight,
                height,
                yawRadians,
                sides,
                rng);
        }

        private TerrainFeatureWeights SampleTerrainFeatureWeights(float worldX, float worldZ)
        {
            if (mountainRangeMask == null || mapWidth <= 0 || mapHeight <= 0)
            {
                return new TerrainFeatureWeights(0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            }

            // Smooth periodic domain warp bends mountain ranges & passes into natural flowing curves
            // without breaking horizontal world-wrap continuity at x = +-worldWidth/2.
            float mountainWarpX = 0f;
            float mountainWarpZ = 0f;
            if (mountainRangeWarpStrength > 0.001f && mountainWarpXNoise != null && mountainWarpZNoise != null)
            {
                mountainWarpX = (Noise01(mountainWarpXNoise, worldX, worldZ) - 0.5f) *
                                2f * mountainRangeWarpStrength;
                mountainWarpZ = (Noise01(mountainWarpZNoise, worldX, worldZ) - 0.5f) *
                                2f * mountainRangeWarpStrength;
            }

            SampleLocalFeatureFields(
                worldX,
                worldZ,
                out _,
                out _,
                out float cliff,
                out float cliffOffshore,
                out float highland,
                out float glacier,
                out float plateau,
                out float basin,
                out float wetland,
                out float ford,
                out float river);

            float mountain;
            float pass;
            if (mountainRangeWarpStrength > 0.001f)
            {
                SampleLocalFeatureFields(
                    worldX + mountainWarpX,
                    worldZ + mountainWarpZ,
                    out mountain,
                    out pass,
                    out _,
                    out _,
                    out _,
                    out _,
                    out _,
                    out _,
                    out _,
                    out _,
                    out _);
            }
            else
            {
                SampleLocalFeatureFields(
                    worldX,
                    worldZ,
                    out mountain,
                    out pass,
                    out _,
                    out _,
                    out _,
                    out _,
                    out _,
                    out _,
                    out _,
                    out _,
                    out _);
            }

            // Prevent domain-warped mountain elevation from bleeding onto existing rivers
            if (river > 0.001f)
            {
                float riverSuppression = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(river * 1.35f));
                mountain *= riverSuppression;
                pass *= riverSuppression;
            }

            return new TerrainFeatureWeights(
                mountain,
                pass,
                cliff,
                cliffOffshore,
                highland,
                glacier,
                plateau,
                basin,
                wetland,
                ford);
        }

        private void SampleLocalFeatureFields(
            float worldX,
            float worldZ,
            out float mountain,
            out float pass,
            out float cliff,
            out float cliffOffshore,
            out float highland,
            out float glacier,
            out float plateau,
            out float basin,
            out float wetland,
            out float ford,
            out float river)
        {
            float wrappedWorldX =
                Mathf.Repeat(worldX + worldWidth * 0.5f, worldWidth) -
                worldWidth * 0.5f;
            float centerZ = 1.5f * tileRadius * (mapHeight - 1) * 0.5f;
            int nearestRow = Mathf.RoundToInt(
                (worldZ + centerZ) / (1.5f * tileRadius));
            float centerX = wrappedWorldX + worldWidth * 0.5f;
            float horizontalSpacing = Mathf.Sqrt(3f) * tileRadius;
            float influenceRadius = 1.65f * tileRadius;

            float totalWeight = 0f;
            float landTotalWeight = 0f;
            float openOceanWeight = 0f;
            float lakeWaterWeight = 0f;
            float mountainSum = 0f;
            float passSum = 0f;
            float cliffSum = 0f;
            float cliffOffshoreSum = 0f;
            float highlandSum = 0f;
            float glacierSum = 0f;
            float plateauSum = 0f;
            float basinSum = 0f;
            float wetlandSum = 0f;
            float fordSum = 0f;
            float riverSum = 0f;

            int rowMin = Mathf.Max(0, nearestRow - 1);
            int rowMax = Mathf.Min(mapHeight - 1, nearestRow + 1);
            for (int row = rowMin; row <= rowMax; row++)
            {
                float columnOffset = row % 2 == 0 ? 0f : 0.5f;
                int nearestColumn = Mathf.RoundToInt(
                    centerX / horizontalSpacing - columnOffset);
                for (int dc = -1; dc <= 1; dc++)
                {
                    int column = ((nearestColumn + dc) % mapWidth + mapWidth) % mapWidth;
                    Vector3 tileCenter = GetTileCenter(column, row, 0f);
                    float dx = Mathf.Abs(wrappedWorldX - tileCenter.x);
                    dx = Mathf.Min(dx, worldWidth - dx);
                    float dz = worldZ - tileCenter.z;
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);
                    if (dist >= influenceRadius)
                        continue;

                    float normalized = 1f - dist / influenceRadius;
                    float weight = normalized * normalized * (3f - 2f * normalized);
                    if (weight <= 0.0001f)
                        continue;

                    totalWeight += weight;
                    mountainSum += mountainRangeMask[column, row] * weight;
                    passSum += canyonPassMask[column, row] * weight;
                    if (coastalCliffOffshoreMask != null)
                        cliffOffshoreSum += coastalCliffOffshoreMask[column, row] * weight;
                    if (tiles != null && tiles[column, row].IsLand)
                    {
                        landTotalWeight += weight;
                        cliffSum += coastalCliffMask[column, row] * weight;
                        if (coastalHighlandMask != null)
                            highlandSum += coastalHighlandMask[column, row] * weight;
                    }
                    else if (tiles != null)
                    {
                        if (openOceanTiles != null && openOceanTiles[column, row])
                            openOceanWeight += weight;
                        else
                            lakeWaterWeight += weight;
                    }
                    glacierSum += polarGlacierMask[column, row] * weight;
                    plateauSum += plateauMask[column, row] * weight;
                    basinSum += basinMask[column, row] * weight;
                    wetlandSum += wetlandMask[column, row] * weight;
                    fordSum += fordMask[column, row] * weight;
                    if (tiles != null && tiles[column, row].HasRiver)
                        riverSum += weight;
                }
            }

            if (totalWeight <= 0.0001f)
            {
                mountain = 0f;
                pass = 0f;
                cliff = 0f;
                cliffOffshore = 0f;
                highland = 0f;
                glacier = 0f;
                plateau = 0f;
                basin = 0f;
                wetland = 0f;
                ford = 0f;
                river = 0f;
                return;
            }

            float inv = 1f / totalWeight;
            mountain = mountainSum * inv;
            pass = passSum * inv;
            // Normalize coastal cliff & highland weights over land tiles so they stay at full strength right up to the shoreline,
            // and smoothly hand off to the offshore seabed mask out in open water so no underwater shoal or flat bench forms.
            cliff = landTotalWeight > 0.0001f ? cliffSum / landTotalWeight : 0f;
            highland = landTotalWeight > 0.0001f ? highlandSum / landTotalWeight : 0f;
            float rawOffshore = cliffOffshoreSum * inv;
            float landPresence = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.15f, landTotalWeight));
            cliffOffshore = Mathf.Lerp(rawOffshore, cliff, landPresence);
            if (lakeWaterWeight > 0.001f && lakeWaterWeight > openOceanWeight)
            {
                float lakeDominance = Mathf.Clamp01(lakeWaterWeight / (lakeWaterWeight + openOceanWeight + 0.001f));
                cliff *= 1f - lakeDominance;
                cliffOffshore *= 1f - lakeDominance;
                highland *= 1f - lakeDominance;
            }
            glacier = glacierSum * inv;
            plateau = plateauSum * inv;
            basin = basinSum * inv;
            wetland = wetlandSum * inv;
            ford = fordSum * inv;
            river = riverSum * inv;
        }

        public bool TryGetNearestTileCoords(Vector3 worldPosition, out int column, out int row)
        {
            column = 0;
            row = 0;
            if (tiles == null || mapWidth <= 0 || mapHeight <= 0)
                return false;

            float wrappedWorldX =
                Mathf.Repeat(worldPosition.x + worldWidth * 0.5f, worldWidth) -
                worldWidth * 0.5f;
            float centerZ = 1.5f * tileRadius * (mapHeight - 1) * 0.5f;
            row = Mathf.Clamp(
                Mathf.RoundToInt((worldPosition.z + centerZ) / (1.5f * tileRadius)),
                0,
                mapHeight - 1);
            float centerX = wrappedWorldX + worldWidth * 0.5f;
            float horizontalSpacing = Mathf.Sqrt(3f) * tileRadius;
            float columnOffset = row % 2 == 0 ? 0f : 0.5f;
            int rawColumn = Mathf.RoundToInt(centerX / horizontalSpacing - columnOffset);
            column = ((rawColumn % mapWidth) + mapWidth) % mapWidth;
            return true;
        }

        public bool TryGetTerrainTraversalInfo(Vector3 worldPosition, out TerrainTraversalInfo info)
        {
            if (tiles == null || !TryGetNearestTileCoords(worldPosition, out int col, out int row))
            {
                info = new TerrainTraversalInfo(
                    ProceduralHexTerrain.Grassland,
                    ProceduralHexFeature.None,
                    true,
                    0,
                    1f,
                    0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
                return false;
            }

            HexTile tile = tiles[col, row];
            TerrainSample sample = SampleTerrain(worldPosition.x, worldPosition.z);
            TerrainFeatureWeights weights = SampleTerrainFeatureWeights(worldPosition.x, worldPosition.z);
            float slope = EstimateTerrainSlopeDegrees(worldPosition.x, worldPosition.z);
            bool isRiverChannel = IsPointInRiverNavChannel(worldPosition.x, worldPosition.z, cachedRiverNavSegments);
            int navArea = ClassifyNavMeshArea(sample.Height, slope, sample.Ridge, weights, isRiverChannel);
            bool walkable = navArea != NotWalkableNavArea;
            float speedMult = GetSpeedMultiplierForNavArea(navArea);

            info = new TerrainTraversalInfo(
                tile.Terrain,
                tile.Feature,
                walkable,
                navArea,
                speedMult,
                weights.MountainRange,
                weights.CanyonPass,
                weights.CoastalCliff,
                weights.PolarGlacier,
                weights.Plateau,
                weights.Basin,
                weights.Wetland,
                weights.Ford);
            return true;
        }

        public float GetMovementSpeedMultiplier(Vector3 worldPosition)
        {
            return TryGetTerrainTraversalInfo(worldPosition, out TerrainTraversalInfo info)
                ? info.SpeedMultiplier
                : 1f;
        }

        private float GetSpeedMultiplierForNavArea(int areaIndex)
        {
            if (areaIndex == wetlandNavAreaIndex)
                return Mathf.Clamp(wetlandSpeedMultiplier, 0.2f, 1.5f);
            if (areaIndex == fordNavAreaIndex)
                return Mathf.Clamp(fordSpeedMultiplier, 0.2f, 1.5f);
            if (areaIndex == mountainPassNavAreaIndex)
                return Mathf.Clamp(mountainPassSpeedMultiplier, 0.2f, 1.5f);
            if (areaIndex == polarIceNavAreaIndex)
                return Mathf.Clamp(polarIceSpeedMultiplier, 0.2f, 1.5f);
            if (areaIndex == riverNavAreaIndex)
                return Mathf.Clamp(riverSpeedMultiplier, 0.2f, 1.5f);
            if (areaIndex == waterNavAreaIndex)
                return Mathf.Clamp(waterSpeedMultiplier, 0.2f, 1.5f);
            return 1f;
        }

        private float EstimateTerrainSlopeDegrees(float worldX, float worldZ)
        {
            float eps = Mathf.Max(0.15f, tileRadius * 0.25f);
            float hL = SampleTerrain(worldX - eps, worldZ).Height;
            float hR = SampleTerrain(worldX + eps, worldZ).Height;
            float hD = SampleTerrain(worldX, worldZ - eps).Height;
            float hU = SampleTerrain(worldX, worldZ + eps).Height;
            Vector3 normal = new Vector3((hL - hR) / (2f * eps), 1f, (hD - hU) / (2f * eps)).normalized;
            return Vector3.Angle(normal, Vector3.up);
        }
    }
}

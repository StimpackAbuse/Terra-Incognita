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

                float mask = 1f - Mathf.SmoothStep(innerRadius, outerRadius, dist);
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

            // 1. Score all eligible open-ocean coastal land tiles
            var eligible = new List<(Vector2Int Coord, float Score)>();
            var scoreGrid = new float[mapWidth, mapHeight];
            var eligibleGrid = new bool[mapWidth, mapHeight];

            for (int r = 0; r < mapHeight; r++)
            {
                for (int c = 0; c < mapWidth; c++)
                {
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

                    Vector3 center = GetTileCenter(c, r, 0f);
                    if (cfg.excludeNearRiverMouths && IsNearRiverMouth(center.x, center.z, riverExclWorld))
                        continue;

                    if (cfg.excludeNearFords && fordPositions.Count > 0 && IsNearAnyPoint(center.x, center.z, fordPositions, fordExclWorld))
                        continue;

                    float noiseVal = Noise01(cliffNoise, center.x, center.z);
                    float headlandBonus = openOceanCount >= cfg.minAdjacentOpenOceanForHeadland
                        ? Mathf.InverseLerp(cfg.minAdjacentOpenOceanForHeadland - 1f, 4f, openOceanCount)
                        : 0f;
                    float score = Mathf.Clamp01(
                        noiseVal * (1f - cfg.headlandAffinity * 0.45f) +
                        headlandBonus * (cfg.headlandAffinity * 0.55f) +
                        (openOceanCount >= 3 ? 0.08f * cfg.headlandAffinity : 0f));

                    scoreGrid[c, r] = score;
                    eligibleGrid[c, r] = true;
                    eligible.Add((new Vector2Int(c, r), score));
                }
            }

            if (eligible.Count == 0)
                return;

            // 2. Grow cohesive coastal cliff stretches seeded at high-scoring headlands/coasts
            //    so actual coverage tracks cliffTargetCoverage predictably without losing tiles to fragmentation
            eligible.Sort((a, b) => b.Score.CompareTo(a.Score));

            int targetCliffTiles = Mathf.Clamp(
                Mathf.RoundToInt(eligible.Count * Mathf.Clamp01(cfg.cliffTargetCoverage)),
                0,
                eligible.Count);
            int minLen = Mathf.Max(1, cfg.minCliffStretchLengthTiles);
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

                // Grow a contiguous coastal stretch along highest-scoring adjacent eligible coastal tiles
                var stretch = new List<Vector2Int>(desiredLen) { seedCoord };
                var stretchVisited = new HashSet<Vector2Int> { seedCoord };
                var frontier = new List<Vector2Int>();

                void AddEligibleNeighbors(Vector2Int tileCoord)
                {
                    List<Vector2Int> neighbors = GetNeighbors(tileCoord.x, tileCoord.y);
                    for (int nIdx = 0; nIdx < neighbors.Count; nIdx++)
                    {
                        Vector2Int n = neighbors[nIdx];
                        if (eligibleGrid[n.x, n.y] && !consumedGrid[n.x, n.y] && stretchVisited.Add(n))
                            frontier.Add(n);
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

                if (!spawnCliff || stretch.Count < minLen)
                    continue;

                // Leave a 1-tile beach buffer around finished stretches when possible so cliffs stay distinct
                for (int k = 0; k < stretch.Count; k++)
                {
                    Vector2Int coord = stretch[k];
                    selectedGrid[coord.x, coord.y] = true;
                    selectedCount++;
                }
            }

            // 3. Guarantee every landmass/island retains walkable non-cliff beach access
            if (cfg.ensureIslandBeachAccess)
            {
                EnforceIslandBeachAccess(selectedGrid, scoreGrid, cfg.minWalkableCoastFraction);
            }

            // 4. Write smooth cliff mask (without overwriting underlying biome Terrain type)
            for (int r = 0; r < mapHeight; r++)
            {
                for (int c = 0; c < mapWidth; c++)
                {
                    if (!selectedGrid[c, r])
                        continue;

                    float strength = Mathf.Lerp(0.72f, 1f, Mathf.SmoothStep(0.15f, 0.95f, scoreGrid[c, r]));
                    coastalCliffMask[c, r] = strength;
                    coastalCliffTileCount++;
                }
            }
        }

        private void EnforceIslandBeachAccess(bool[,] selectedGrid, float[,] scoreGrid, float minWalkableFraction)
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

                    var coastTiles = new List<Vector2Int>();
                    var cliffTiles = new List<Vector2Int>();
                    landmassId[c, r] = nextId;
                    queue.Enqueue(new Vector2Int(c, r));

                    while (queue.Count > 0)
                    {
                        Vector2Int cur = queue.Dequeue();
                        if (HasAdjacentOpenOcean(cur.x, cur.y, out _))
                        {
                            coastTiles.Add(cur);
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

                    int minOpenCoast = Mathf.Max(1, Mathf.CeilToInt(coastTiles.Count * Mathf.Clamp01(minWalkableFraction)));
                    int maxAllowedCliffs = Mathf.Max(0, coastTiles.Count - minOpenCoast);
                    if (cliffTiles.Count > maxAllowedCliffs)
                    {
                        // Clear lowest-scoring cliff tiles on this landmass until walkable beach access is restored
                        cliffTiles.Sort((a, b) => scoreGrid[a.x, a.y].CompareTo(scoreGrid[b.x, b.y]));
                        int toRemove = cliffTiles.Count - maxAllowedCliffs;
                        for (int i = 0; i < toRemove; i++)
                        {
                            selectedGrid[cliffTiles[i].x, cliffTiles[i].y] = false;
                        }
                    }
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

            float deepDepth = Mathf.Max(0.06f, cfg.deepWaterDepth);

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

            Shader shader = Shader.Find("TerraIncognita/CoastalOcean");
            if (shader == null)
                return oceanMaterial;

            var material = new Material(shader)
            {
                name = "Generated Coastal Ocean Surface",
                hideFlags = HideFlags.DontSave
            };

            material.SetColor("_DeepColor", cfg.deepOceanColor);
            material.SetColor("_MidColor", cfg.midOceanColor);
            material.SetColor("_ShallowColor", cfg.shallowWaterColor);
            material.SetColor("_LakeColor", cfg.lakeWaterColor);
            material.SetColor("_FoamColor", cfg.shorelineFoamColor);
            material.SetFloat("_ShallowThreshold", Mathf.Clamp01(cfg.shallowWaterDepth / Mathf.Max(0.06f, cfg.deepWaterDepth)));
            material.SetFloat("_FoamWidth", cfg.shorelineFoamWidth);
            material.SetFloat("_CliffFoamBoost", cfg.cliffFoamBoost);
            material.SetFloat("_WaveSpeed", cfg.foamWaveSpeed);
            material.SetFloat("_FoamNoiseScale", cfg.foamNoiseScale);
            material.SetFloat("_RippleScale", cfg.waterRippleScale);
            material.SetFloat("_RippleStrength", cfg.waterRippleStrength);
            material.SetFloat("_Smoothness", cfg.waterSmoothness);
            material.SetFloat("_WorldWidth", worldWidth);
            generatedMaterials.Add(material);
            return material;
        }
    }
}

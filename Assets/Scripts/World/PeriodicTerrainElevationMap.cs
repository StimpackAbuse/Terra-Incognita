using System.Collections.Generic;
using UnityEngine;

namespace TerraIncognita.World
{
    public readonly struct ElevationCellData
    {
        public int ElevationLevel { get; }
        public float HeightOffset { get; }
        public bool IsRamp { get; }
        public int RampFromLevel { get; }
        public int RampToLevel { get; }
        public float RampStartHeightOffset { get; }
        public float RampEndHeightOffset { get; }
        public Vector2Int RampDirection { get; }
        public Vector2Int RampOriginCell { get; }
        public int RampRunCells { get; }
        public int RampRunIndex { get; }
        public int RampWidthCells { get; }
        public int RampWidthIndex { get; }

        internal ElevationCellData(
            int elevationLevel,
            float heightOffset,
            bool isRamp,
            int rampFromLevel,
            int rampToLevel,
            float rampStartHeightOffset,
            float rampEndHeightOffset,
            Vector2Int rampDirection,
            Vector2Int rampOriginCell,
            int rampRunCells,
            int rampRunIndex,
            int rampWidthCells,
            int rampWidthIndex)
        {
            ElevationLevel = elevationLevel;
            HeightOffset = heightOffset;
            IsRamp = isRamp;
            RampFromLevel = rampFromLevel;
            RampToLevel = rampToLevel;
            RampStartHeightOffset = rampStartHeightOffset;
            RampEndHeightOffset = rampEndHeightOffset;
            RampDirection = rampDirection;
            RampOriginCell = rampOriginCell;
            RampRunCells = rampRunCells;
            RampRunIndex = rampRunIndex;
            RampWidthCells = rampWidthCells;
            RampWidthIndex = rampWidthIndex;
        }
    }

    public sealed class PeriodicTerrainElevationMap
    {
        private const int CacheCapacity = 16384;

        private static readonly Vector2Int[] Directions =
        {
            Vector2Int.right,
            Vector2Int.left,
            Vector2Int.up,
            Vector2Int.down
        };

        private readonly PeriodicTerrainNoise terrainNoise;
        private readonly PeriodicTerrainNoise elevationNoise;
        private readonly PeriodicTerrainNoise elevationWarpNoiseX;
        private readonly PeriodicTerrainNoise elevationWarpNoiseZ;
        private readonly float cellSize;
        private readonly float minimumRampSpacingCells;
        private readonly float elevationWarpStrength;
        private readonly int worldCellCount;
        private readonly int maximumLevel;
        private readonly int rampRunCells;
        private readonly int minimumRampWidthCells;
        private readonly int maximumRampWidthCells;
        private readonly int minimumRegionWidthCells;
        private readonly int minimumRegionDepthCells;
        private readonly float heightStep;
        private readonly float seaLevel;
        private readonly float rampChance;
        private readonly Dictionary<Vector2Int, int> rawLevelCache = new();
        private readonly Dictionary<Vector2Int, int> baseLevelCache = new();
        private readonly Dictionary<Vector2Int, RampCandidate> rampCandidateCache = new();
        private readonly Dictionary<Vector2Int, bool> rampAcceptanceCache = new();
        private readonly Dictionary<Vector2Int, ElevationCellData> cellCache = new();

        public float CellSize => cellSize;
        public int MaximumLevel => maximumLevel;
        public float MinimumRampSpacingCells => minimumRampSpacingCells;
        public int RampRunCells => rampRunCells;
        public int MinimumRampWidthCells => minimumRampWidthCells;
        public int MaximumRampWidthCells => maximumRampWidthCells;

        public PeriodicTerrainElevationMap(
            PeriodicTerrainNoise terrainNoise,
            PeriodicTerrainNoise elevationNoise,
            PeriodicTerrainNoise elevationWarpNoiseX,
            PeriodicTerrainNoise elevationWarpNoiseZ,
            float worldWidth,
            float cellSize,
            int maximumLevel,
            float heightStep,
            float seaLevel,
            float rampChance,
            float minimumRampSpacingCells,
            int rampRunCells,
            int minimumRampWidthCells,
            int maximumRampWidthCells,
            float elevationWarpStrength,
            int minimumRegionWidthCells,
            int minimumRegionDepthCells)
        {
            this.terrainNoise = terrainNoise;
            this.elevationNoise = elevationNoise;
            this.elevationWarpNoiseX = elevationWarpNoiseX;
            this.elevationWarpNoiseZ = elevationWarpNoiseZ;
            worldWidth = Mathf.Max(1f, worldWidth);
            this.cellSize = Mathf.Max(0.01f, cellSize);
            worldCellCount = Mathf.Max(
                1,
                Mathf.RoundToInt(worldWidth / this.cellSize));
            this.maximumLevel = Mathf.Max(2, maximumLevel);
            this.heightStep = Mathf.Max(0f, heightStep);
            this.seaLevel = seaLevel;
            this.rampChance = Mathf.Clamp01(rampChance);
            this.minimumRampSpacingCells = Mathf.Max(1f, minimumRampSpacingCells);
            this.rampRunCells = Mathf.Max(1, rampRunCells);
            this.minimumRampWidthCells = Mathf.Max(1, minimumRampWidthCells);
            this.maximumRampWidthCells = Mathf.Max(
                this.minimumRampWidthCells,
                maximumRampWidthCells);
            this.elevationWarpStrength = Mathf.Max(0f, elevationWarpStrength);
            this.minimumRegionWidthCells = Mathf.Max(1, minimumRegionWidthCells);
            this.minimumRegionDepthCells = Mathf.Max(1, minimumRegionDepthCells);
        }

        public ElevationCellData GetCell(int cellX, int cellZ)
        {
            cellX = Modulo(cellX, worldCellCount);
            var key = new Vector2Int(cellX, cellZ);
            if (cellCache.TryGetValue(key, out ElevationCellData cachedCell))
                return cachedCell;

            int level = GetBaseLevel(cellX, cellZ);
            float heightOffset = GetHeightOffset(level);
            ElevationCellData cell = CreateCellWithoutRamp(level, heightOffset);
            if (level > 0 && level < maximumLevel && rampChance > 0f)
                cell = GetRampCell(cellX, cellZ, level, heightOffset);

            Cache(cellCache, key, cell);
            return cell;
        }

        public float GetHeightOffset(
            ElevationCellData cell,
            int cellX,
            int cellZ,
            float worldX,
            float worldZ)
        {
            if (!cell.IsRamp)
                return cell.HeightOffset;

            float amount;
            if (cell.RampDirection.x != 0)
            {
                amount = (worldX - cellX * cellSize) / cellSize;
                if (cell.RampDirection.x < 0)
                    amount = 1f - amount;
            }
            else
            {
                amount = (worldZ - cellZ * cellSize) / cellSize;
                if (cell.RampDirection.y < 0)
                    amount = 1f - amount;
            }

            return Mathf.Lerp(
                cell.RampStartHeightOffset,
                cell.RampEndHeightOffset,
                Mathf.Clamp01(amount));
        }

        public float GetHeightOffset(int level)
        {
            return level <= 0 ? 0f : (level - 1) * heightStep;
        }

        private ElevationCellData GetRampCell(
            int cellX,
            int cellZ,
            int level,
            float heightOffset)
        {
            for (int directionIndex = 0; directionIndex < Directions.Length; directionIndex++)
            {
                Vector2Int direction = Directions[directionIndex];
                Vector2Int perpendicular = new Vector2Int(-direction.y, direction.x);
                for (int runIndex = 0; runIndex < rampRunCells; runIndex++)
                {
                    int maximumWidthStart = GetRampWidthStart(maximumRampWidthCells);
                    for (int widthOffset = maximumWidthStart;
                         widthOffset < maximumWidthStart + maximumRampWidthCells;
                         widthOffset++)
                    {
                        int originX = cellX + direction.x * runIndex -
                                      perpendicular.x * widthOffset;
                        int originZ = cellZ + direction.y * runIndex -
                                      perpendicular.y * widthOffset;
                        RampCandidate candidate = GetRampCandidate(originX, originZ);
                        int widthStart = GetRampWidthStart(candidate.WidthCells);
                        if (!candidate.IsValid ||
                            candidate.Direction != direction ||
                            candidate.Level != level ||
                            runIndex >= candidate.RunCells ||
                            widthOffset < widthStart ||
                            widthOffset >= widthStart + candidate.WidthCells ||
                            !IsRampCandidateAccepted(candidate))
                        {
                            continue;
                        }

                        float segmentStart = GetHeightOffset(level) +
                                             heightStep *
                                             (candidate.RunCells - runIndex - 1) /
                                             candidate.RunCells;
                        float segmentEnd = GetHeightOffset(level) +
                                           heightStep *
                                           (candidate.RunCells - runIndex) /
                                           candidate.RunCells;
                        return new ElevationCellData(
                            level,
                            segmentStart,
                            true,
                            level,
                            level + 1,
                            segmentStart,
                            segmentEnd,
                            direction,
                            new Vector2Int(candidate.CellX, candidate.CellZ),
                            candidate.RunCells,
                            runIndex,
                            candidate.WidthCells,
                            widthOffset - widthStart);
                    }
                }
            }

            return CreateCellWithoutRamp(level, heightOffset);
        }

        private RampCandidate GetRampCandidate(int cellX, int cellZ)
        {
            cellX = Modulo(cellX, worldCellCount);
            var key = new Vector2Int(cellX, cellZ);
            if (rampCandidateCache.TryGetValue(key, out RampCandidate cachedCandidate))
                return cachedCandidate;

            int level = GetBaseLevel(cellX, cellZ);
            if (level <= 0 || level >= maximumLevel)
                return CacheInvalidCandidate(key);

            RampCandidate bestCandidate = default;
            float bestPriority = float.MaxValue;
            foreach (Vector2Int direction in Directions)
            {
                float priority = Hash01(cellX, cellZ, direction);
                if (rampChance < 1f && priority >= rampChance)
                    continue;
                if (priority >= bestPriority)
                    continue;

                int widthRange = maximumRampWidthCells - minimumRampWidthCells + 1;
                float widthSample = Hash01(
                    cellX,
                    cellZ,
                    new Vector2Int(direction.x + 5, direction.y + 5));
                int widthHash = Mathf.FloorToInt(widthSample * widthRange);
                int requestedWidth =
                    minimumRampWidthCells + Mathf.Min(widthHash, widthRange - 1);
                Vector2Int perpendicular = new Vector2Int(-direction.y, direction.x);
                int availableWidth = 0;
                for (int width = requestedWidth;
                     width >= minimumRampWidthCells;
                     width--)
                {
                    if (RampFootprintHasLevels(
                            cellX,
                            cellZ,
                            direction,
                            perpendicular,
                            level,
                            width))
                    {
                        availableWidth = width;
                        break;
                    }
                }

                if (availableWidth == 0)
                    continue;

                bestPriority = priority;
                bestCandidate = new RampCandidate(
                    cellX,
                    cellZ,
                    level,
                    direction,
                    rampRunCells,
                    availableWidth,
                    priority);
            }

            Cache(rampCandidateCache, key, bestCandidate);
            return bestCandidate;
        }

        private RampCandidate CacheInvalidCandidate(Vector2Int key)
        {
            Cache(rampCandidateCache, key, default);
            return default;
        }

        private bool RampFootprintHasLevels(
            int originX,
            int originZ,
            Vector2Int direction,
            Vector2Int perpendicular,
            int level,
            int width)
        {
            int widthStart = GetRampWidthStart(width);
            for (int widthIndex = 0; widthIndex < width; widthIndex++)
            {
                int lateralOffset = widthStart + widthIndex;
                int columnX = originX + perpendicular.x * lateralOffset;
                int columnZ = originZ + perpendicular.y * lateralOffset;
                if (GetBaseLevel(columnX + direction.x, columnZ + direction.y) !=
                    level + 1)
                {
                    return false;
                }

                for (int runIndex = 0; runIndex < rampRunCells; runIndex++)
                {
                    int rampX = columnX - direction.x * runIndex;
                    int rampZ = columnZ - direction.y * runIndex;
                    if (GetBaseLevel(rampX, rampZ) != level)
                        return false;
                }
            }

            return true;
        }

        private bool IsRampCandidateAccepted(RampCandidate candidate)
        {
            var key = new Vector2Int(candidate.CellX, candidate.CellZ);
            if (rampAcceptanceCache.TryGetValue(key, out bool cachedAcceptance))
                return cachedAcceptance;

            int searchRadius = Mathf.CeilToInt(minimumRampSpacingCells) +
                               2 * Mathf.Max(
                                   rampRunCells - 1,
                                   maximumRampWidthCells / 2);
            for (int offsetZ = -searchRadius; offsetZ <= searchRadius; offsetZ++)
            {
                for (int offsetX = -searchRadius; offsetX <= searchRadius; offsetX++)
                {
                    if (offsetX == 0 && offsetZ == 0)
                        continue;

                    RampCandidate other = GetRampCandidate(
                        candidate.CellX + offsetX,
                        candidate.CellZ + offsetZ);
                    if (!other.IsValid ||
                        !HasHigherPriority(other, candidate) ||
                        !RampsAreTooClose(candidate, other))
                    {
                        continue;
                    }

                    if (IsRampCandidateAccepted(other))
                    {
                        Cache(rampAcceptanceCache, key, false);
                        return false;
                    }
                }
            }

            Cache(rampAcceptanceCache, key, true);
            return true;
        }

        private bool RampsAreTooClose(RampCandidate first, RampCandidate second)
        {
            float minimumDistanceSquared =
                minimumRampSpacingCells * minimumRampSpacingCells;
            for (int firstRun = 0; firstRun < first.RunCells; firstRun++)
            {
                for (int firstWidth = 0; firstWidth < first.WidthCells; firstWidth++)
                {
                    Vector2Int firstCell = GetRampFootprintCell(
                        first,
                        firstRun,
                        firstWidth);
                    for (int secondRun = 0; secondRun < second.RunCells; secondRun++)
                    {
                        for (int secondWidth = 0;
                             secondWidth < second.WidthCells;
                             secondWidth++)
                        {
                            Vector2Int secondCell = GetRampFootprintCell(
                                second,
                                secondRun,
                                secondWidth);
                            int deltaX = Mathf.Abs(
                                Modulo(firstCell.x - secondCell.x, worldCellCount));
                            deltaX = Mathf.Min(deltaX, worldCellCount - deltaX);
                            int deltaZ = firstCell.y - secondCell.y;
                            if (deltaX * deltaX + deltaZ * deltaZ <
                                minimumDistanceSquared)
                            {
                                return true;
                            }
                        }
                    }
                }
            }

            return false;
        }

        private Vector2Int GetRampFootprintCell(
            RampCandidate candidate,
            int runIndex,
            int widthIndex)
        {
            Vector2Int perpendicular = new Vector2Int(
                -candidate.Direction.y,
                candidate.Direction.x);
            int lateralOffset = GetRampWidthStart(candidate.WidthCells) + widthIndex;
            return new Vector2Int(
                candidate.CellX - candidate.Direction.x * runIndex +
                perpendicular.x * lateralOffset,
                candidate.CellZ - candidate.Direction.y * runIndex +
                perpendicular.y * lateralOffset);
        }

        private static int GetRampWidthStart(int width)
        {
            return -(width - 1) / 2;
        }

        private static bool HasHigherPriority(
            RampCandidate first,
            RampCandidate second)
        {
            if (first.Priority != second.Priority)
                return first.Priority < second.Priority;
            if (first.CellX != second.CellX)
                return first.CellX < second.CellX;
            if (first.CellZ != second.CellZ)
                return first.CellZ < second.CellZ;
            if (first.Direction.x != second.Direction.x)
                return first.Direction.x < second.Direction.x;
            return first.Direction.y < second.Direction.y;
        }

        private int GetBaseLevel(int cellX, int cellZ)
        {
            cellX = Modulo(cellX, worldCellCount);
            var key = new Vector2Int(cellX, cellZ);
            if (baseLevelCache.TryGetValue(key, out int cachedLevel))
                return cachedLevel;

            int sourceLevel = GetSmoothedRawLevel(cellX, cellZ);
            if (sourceLevel == 0)
            {
                Cache(baseLevelCache, key, 0);
                return 0;
            }

            int bestLevel = maximumLevel;
            for (int offsetZ = -maximumLevel; offsetZ <= maximumLevel; offsetZ++)
            {
                int remainingRadius = maximumLevel - Mathf.Abs(offsetZ);
                for (int offsetX = -remainingRadius; offsetX <= remainingRadius; offsetX++)
                {
                    int candidateLevel = GetSmoothedRawLevel(
                        cellX + offsetX,
                        cellZ + offsetZ);
                    if (candidateLevel == 0)
                        continue;

                    int distance = Mathf.Abs(offsetX) + Mathf.Abs(offsetZ);
                    bestLevel = Mathf.Min(bestLevel, candidateLevel + distance);
                }
            }

            bestLevel = Mathf.Clamp(bestLevel, 1, sourceLevel);
            Cache(baseLevelCache, key, bestLevel);
            return bestLevel;
        }

        private int GetSmoothedRawLevel(int cellX, int cellZ)
        {
            int sourceLevel = GetRawBaseLevel(cellX, cellZ);
            if (sourceLevel == 0)
                return 0;

            int bestLevel = sourceLevel;
            int bestCount = -1;
            int startX = -(minimumRegionWidthCells - 1) / 2;
            int startZ = -(minimumRegionDepthCells - 1) / 2;
            for (int candidateLevel = 1; candidateLevel <= maximumLevel; candidateLevel++)
            {
                int count = 0;
                for (int offsetZ = startZ;
                     offsetZ < startZ + minimumRegionDepthCells;
                     offsetZ++)
                {
                    for (int offsetX = startX;
                         offsetX < startX + minimumRegionWidthCells;
                         offsetX++)
                    {
                        if (GetRawBaseLevel(cellX + offsetX, cellZ + offsetZ) ==
                            candidateLevel)
                        {
                            count++;
                        }
                    }
                }

                if (count > bestCount ||
                    (count == bestCount &&
                     Mathf.Abs(candidateLevel - sourceLevel) <
                     Mathf.Abs(bestLevel - sourceLevel)))
                {
                    bestLevel = candidateLevel;
                    bestCount = count;
                }
            }

            return bestLevel;
        }

        private int GetRawBaseLevel(int cellX, int cellZ)
        {
            cellX = Modulo(cellX, worldCellCount);
            var key = new Vector2Int(cellX, cellZ);
            if (rawLevelCache.TryGetValue(key, out int cachedLevel))
                return cachedLevel;

            float worldX = (cellX + 0.5f) * cellSize;
            float worldZ = (cellZ + 0.5f) * cellSize;
            if (terrainNoise.GetHeight(worldX, worldZ) <= seaLevel)
            {
                Cache(rawLevelCache, key, 0);
                return 0;
            }

            float warpedX = worldX +
                            elevationWarpNoiseX.GetHeight(worldX, worldZ) *
                            elevationWarpStrength;
            float warpedZ = worldZ +
                            elevationWarpNoiseZ.GetHeight(worldX, worldZ) *
                            elevationWarpStrength;
            float normalized = Mathf.InverseLerp(
                -0.45f,
                0.45f,
                elevationNoise.GetHeight(warpedX, warpedZ));
            int level = Mathf.Clamp(
                1 + Mathf.FloorToInt(normalized * maximumLevel),
                1,
                maximumLevel);
            Cache(rawLevelCache, key, level);
            return level;
        }

        private static ElevationCellData CreateCellWithoutRamp(
            int level,
            float heightOffset)
        {
            return new ElevationCellData(
                level,
                heightOffset,
                false,
                0,
                0,
                0f,
                0f,
                Vector2Int.zero,
                Vector2Int.zero,
                0,
                0,
                0,
                0);
        }

        private static float Hash01(int x, int z, Vector2Int direction)
        {
            unchecked
            {
                uint hash = (uint)x * 0x8DA6B343u;
                hash ^= (uint)z * 0xD8163841u;
                hash ^= (uint)(direction.x + 2) * 0xCB1AB31Fu;
                hash ^= (uint)(direction.y + 2) * 0x165667B1u;
                hash ^= hash >> 16;
                hash *= 0x7FEB352Du;
                hash ^= hash >> 15;
                hash *= 0x846CA68Bu;
                hash ^= hash >> 16;
                return hash / (float)uint.MaxValue;
            }
        }

        private static int Modulo(int value, int divisor)
        {
            int result = value % divisor;
            return result < 0 ? result + divisor : result;
        }

        private static void Cache<TValue>(
            Dictionary<Vector2Int, TValue> cache,
            Vector2Int key,
            TValue value)
        {
            if (cache.Count >= CacheCapacity)
                cache.Clear();
            cache[key] = value;
        }

        private readonly struct RampCandidate
        {
            public bool IsValid { get; }
            public int CellX { get; }
            public int CellZ { get; }
            public int Level { get; }
            public Vector2Int Direction { get; }
            public int RunCells { get; }
            public int WidthCells { get; }
            public float Priority { get; }

            public RampCandidate(
                int cellX,
                int cellZ,
                int level,
                Vector2Int direction,
                int runCells,
                int widthCells,
                float priority)
            {
                IsValid = true;
                CellX = cellX;
                CellZ = cellZ;
                Level = level;
                Direction = direction;
                RunCells = runCells;
                WidthCells = widthCells;
                Priority = priority;
            }
        }
    }
}

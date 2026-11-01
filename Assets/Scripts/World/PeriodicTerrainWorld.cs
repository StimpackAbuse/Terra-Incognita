using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Unity.Profiling;

namespace TerraIncognita.World
{
    [DisallowMultipleComponent]
    public sealed class PeriodicTerrainWorld : MonoBehaviour
    {
        private static readonly ProfilerMarker UpdateChunksMarker =
            new ProfilerMarker("PeriodicTerrainWorld.UpdateChunks");

        [Header("World")]
        [SerializeField] private Camera targetCamera;
        [SerializeField] private float worldWidth = 256f;
        [SerializeField] private int seed = 13579;
        [SerializeField] private float seaLevel = 0f;
        [SerializeField] private float heightOffset = 4f;
        [SerializeField] private float heightAmplitude = 18f;

        [Header("Elevation Levels")]
        [SerializeField, Min(2)] private int maximumElevationLevel = 4;
        [SerializeField, Min(0.01f)] private float elevationCellSize = 16f;
        [SerializeField, Min(0f)] private float elevationHeightStep = 4f;
        [SerializeField, Range(0f, 1f)] private float rampChance = 0.35f;
        [SerializeField, Min(1f)] private float minimumRampSpacingCells = 1.4f;
        [SerializeField, Min(1)] private int rampRunCells = 1;
        [SerializeField, Min(1)] private int minimumRampWidthCells = 2;
        [SerializeField, Min(1)] private int maximumRampWidthCells = 3;
        [SerializeField, Min(1)] private int elevationNoiseCycles = 2;
        [SerializeField, Min(0f)] private float elevationWarpStrength = 20f;
        [SerializeField, Min(1)] private int minimumElevationRegionWidthCells = 3;
        [SerializeField, Min(1)] private int minimumElevationRegionDepthCells = 3;

        [Header("Periodic Perlin Noise")]
        [SerializeField] private int baseCycles = 3;
        [SerializeField, Range(1, 8)] private int octaveCount = 4;
        [SerializeField, Range(0f, 1f)] private float persistence = 0.5f;

        [Header("Terrain Chunks")]
        [SerializeField] private float chunkSize = 32f;
        [SerializeField, Range(8, 128)] private int chunkResolution = 32;
        [SerializeField, Min(0)] private int extraChunkMargin = 1;
        [SerializeField, Min(1)] private int maxChunksPerFrame = 3;
        [SerializeField] private bool createTerrainColliders = true;
        [SerializeField] private Material terrainMaterial;
        [SerializeField] private Material oceanMaterial;

        private readonly Dictionary<Vector2Int, PeriodicTerrainChunk> chunks = new();
        private readonly HashSet<Vector2Int> requiredChunks = new();
        private readonly Stack<PeriodicTerrainChunk> chunkPool = new();
        private readonly List<Vector2Int> chunksToCreate = new();
        private readonly List<Vector2Int> chunksToRemove = new();
        private readonly ChunkDistanceComparer chunkDistanceComparer = new();
        private PeriodicTerrainNoise noise;
        private PeriodicTerrainNoise elevationNoise;
        private PeriodicTerrainElevationMap elevationMap;
        private Transform chunkRoot;
        private Transform navigationInterest;
        private int chunkVersion;
        private float nextWrapDiagnosticTime;
        private int elevationCellsPerChunk;
        private int meshSamplesPerElevationCell;

        public float WorldWidth => worldWidth;
        public float SeaLevel => seaLevel;
        public float ChunkSize => chunkSize;
        public float ElevationCellSize => elevationCellSize;
        public float ElevationHeightStep => elevationHeightStep;
        public int MaximumElevationLevel => maximumElevationLevel;
        public float MinimumRampSpacingCells => minimumRampSpacingCells;
        public int RampRunCells => rampRunCells;
        public int MinimumRampWidthCells => minimumRampWidthCells;
        public int MaximumRampWidthCells => maximumRampWidthCells;
        public int MinimumElevationRegionWidthCells => minimumElevationRegionWidthCells;
        public int MinimumElevationRegionDepthCells => minimumElevationRegionDepthCells;
        public int ActiveChunkCount => chunks.Count;
        public int PooledChunkCount => chunkPool.Count;
        public int ChunkVersion => chunkVersion;
        public float LastChunkChangeTime { get; private set; }
        public bool AreRequiredChunksLoaded
        {
            get
            {
                foreach (Vector2Int key in requiredChunks)
                {
                    if (!chunks.ContainsKey(key))
                        return false;
                }

                return true;
            }
        }

        private void Awake()
        {
            if (targetCamera == null)
                targetCamera = Camera.main;

            if (targetCamera == null)
            {
                Debug.LogError(
                    "[PeriodicTerrainWorld] Assign a camera or tag one as MainCamera.",
                    this);
                enabled = false;
                return;
            }

            if (terrainMaterial == null || oceanMaterial == null)
            {
                Debug.LogError(
                    "[PeriodicTerrainWorld] Terrain and ocean materials must be assigned.",
                    this);
                enabled = false;
                return;
            }

            worldWidth = Mathf.Max(1f, worldWidth);
            chunkSize = Mathf.Max(1f, chunkSize);
            chunkResolution = Mathf.Max(2, chunkResolution);
            worldWidth = Mathf.Max(
                chunkSize,
                Mathf.Round(worldWidth / chunkSize) * chunkSize);
            baseCycles = Mathf.Max(1, baseCycles);
            octaveCount = Mathf.Clamp(octaveCount, 1, 8);
            NormalizeElevationSettings();
            noise = new PeriodicTerrainNoise(
                seed,
                worldWidth,
                baseCycles,
                octaveCount,
                persistence,
                heightOffset,
                heightAmplitude,
                seaLevel);
            CreateElevationMap();

            GameObject root = new GameObject("Generated Terrain Chunks");
            chunkRoot = root.transform;
            chunkRoot.SetParent(transform, false);
        }

        private void LateUpdate()
        {
            if (targetCamera != null)
                UpdateVisibleChunks();
        }

        public void RegisterNavigationInterest(Transform interest)
        {
            navigationInterest = interest;
        }

        public void RefreshChunks()
        {
            if (targetCamera != null)
                UpdateVisibleChunks();
        }

        public float GetHeight(float worldX, float worldZ)
        {
            EnsureNoiseInitialized();
            float baseHeight = noise.GetHeight(worldX, worldZ);
            if (baseHeight <= seaLevel)
                return baseHeight;

            ElevationCellData cell = GetElevationCellData(worldX, worldZ);
            int cellX = Mathf.FloorToInt(worldX / elevationCellSize);
            int cellZ = Mathf.FloorToInt(worldZ / elevationCellSize);
            return baseHeight + elevationMap.GetHeightOffset(
                cell,
                cellX,
                cellZ,
                worldX,
                worldZ);
        }

        public float GetBaseHeight(float worldX, float worldZ)
        {
            EnsureNoiseInitialized();
            return noise.GetHeight(worldX, worldZ);
        }

        public int GetElevationLevel(float worldX, float worldZ)
        {
            return GetElevationCellData(worldX, worldZ).ElevationLevel;
        }

        public ElevationCellData GetElevationCellData(float worldX, float worldZ)
        {
            EnsureNoiseInitialized();
            return elevationMap.GetCell(
                Mathf.FloorToInt(worldX / elevationCellSize),
                Mathf.FloorToInt(worldZ / elevationCellSize));
        }

        public bool IsOcean(float worldX, float worldZ)
        {
            return GetBaseHeight(worldX, worldZ) <= seaLevel;
        }

        public Vector3 GetNearestWrappedPosition(Vector3 origin, Vector3 destination)
        {
            float halfWidth = worldWidth * 0.5f;
            float deltaX = Mathf.Repeat(
                destination.x - origin.x + halfWidth,
                worldWidth) - halfWidth;
            destination.x = origin.x + deltaX;
            return destination;
        }

        public bool TryWrapPosition(ref Vector3 position)
        {
            float halfWidth = worldWidth * 0.5f;
            if (position.x >= halfWidth)
                position.x -= worldWidth;
            else if (position.x < -halfWidth)
                position.x += worldWidth;
            else
                return false;

            return true;
        }

        public bool TryWrapAgent(NavMeshAgent agent)
        {
            if (agent == null || !agent.enabled)
                return false;

            Vector3 wrappedPosition = agent.transform.position;
            if (!TryWrapPosition(ref wrappedPosition))
                return false;

            if (!NavMesh.SamplePosition(
                    wrappedPosition,
                    out NavMeshHit hit,
                    Mathf.Max(2f, agent.radius * 2f),
                    agent.areaMask))
            {
                LogWrapDiagnostic(
                    $"Could not wrap {agent.name}: no nearby land NavMesh.",
                    agent);
                return false;
            }

            Vector3 agentPosition = hit.position + Vector3.up * agent.baseOffset;
            if (!agent.Warp(agentPosition))
            {
                LogWrapDiagnostic($"NavMeshAgent.Warp failed for {agent.name}.", agent);
                return false;
            }

            return true;
        }

        private void LogWrapDiagnostic(string message, NavMeshAgent agent)
        {
            if (Time.time < nextWrapDiagnosticTime)
                return;

            nextWrapDiagnosticTime = Time.time + 1f;
            Debug.LogWarning($"[PeriodicTerrainWorld] {message}", agent);
        }

        private void UpdateVisibleChunks()
        {
            using (UpdateChunksMarker.Auto())
            {
                UpdateVisibleChunksInternal();
            }
        }

        private void UpdateVisibleChunksInternal()
        {
            float viewDown = Mathf.Abs(Vector3.Dot(targetCamera.transform.forward, Vector3.down));
            float halfHeight = targetCamera.orthographic
                ? targetCamera.orthographicSize
                : targetCamera.transform.position.y * 0.5f;
            float halfDepth = halfHeight / Mathf.Max(0.25f, viewDown);
            float halfWidth = halfHeight * targetCamera.aspect + halfDepth *
                Mathf.Abs(targetCamera.transform.forward.x);
            Vector3 cameraPosition = targetCamera.transform.position;

            requiredChunks.Clear();
            AddCameraChunks(cameraPosition.x, cameraPosition.z, halfWidth, halfDepth);
            AddCameraChunks(cameraPosition.x - worldWidth, cameraPosition.z, halfWidth, halfDepth);
            AddCameraChunks(cameraPosition.x + worldWidth, cameraPosition.z, halfWidth, halfDepth);

            if (navigationInterest != null)
            {
                float interestRadius = chunkSize * (extraChunkMargin + 2);
                AddInterestChunks(navigationInterest.position, interestRadius);
                AddInterestChunks(
                    navigationInterest.position + Vector3.left * worldWidth,
                    interestRadius);
                AddInterestChunks(
                    navigationInterest.position + Vector3.right * worldWidth,
                    interestRadius);
            }

            chunksToCreate.Clear();
            foreach (Vector2Int key in requiredChunks)
            {
                if (chunks.ContainsKey(key))
                    continue;

                chunksToCreate.Add(key);
            }

            chunkDistanceComparer.SetReference(
                cameraPosition,
                chunkSize);
            chunksToCreate.Sort(chunkDistanceComparer);

            int createCount = Mathf.Min(maxChunksPerFrame, chunksToCreate.Count);
            for (int index = 0; index < createCount; index++)
            {
                CreateChunk(chunksToCreate[index]);
            }

            chunksToRemove.Clear();
            if (createCount == chunksToCreate.Count)
            {
                foreach (KeyValuePair<Vector2Int, PeriodicTerrainChunk> entry in chunks)
                {
                    if (!requiredChunks.Contains(entry.Key))
                        chunksToRemove.Add(entry.Key);
                }
            }

            for (int index = 0; index < chunksToRemove.Count; index++)
            {
                Vector2Int key = chunksToRemove[index];
                PeriodicTerrainChunk chunk = chunks[key];
                chunk.gameObject.SetActive(false);
                chunkPool.Push(chunk);
                chunks.Remove(key);
            }

            if (createCount > 0 || chunksToRemove.Count > 0)
            {
                chunkVersion++;
                LastChunkChangeTime = Time.time;
            }
        }

        private void AddCameraChunks(
            float cameraX,
            float cameraZ,
            float halfWidth,
            float halfDepth)
        {
            float margin = chunkSize * (extraChunkMargin + 1);
            AddChunksInBounds(
                cameraX - halfWidth - margin,
                cameraX + halfWidth + margin,
                cameraZ - halfDepth - margin,
                cameraZ + halfDepth + margin);
        }

        private void AddInterestChunks(Vector3 position, float radius)
        {
            AddChunksInBounds(
                position.x - radius,
                position.x + radius,
                position.z - radius,
                position.z + radius);
        }

        private void AddChunksInBounds(
            float minX,
            float maxX,
            float minZ,
            float maxZ)
        {
            int minChunkX = Mathf.FloorToInt(minX / chunkSize);
            int maxChunkX = Mathf.FloorToInt(maxX / chunkSize);
            int minChunkZ = Mathf.FloorToInt(minZ / chunkSize);
            int maxChunkZ = Mathf.FloorToInt(maxZ / chunkSize);

            for (int z = minChunkZ; z <= maxChunkZ; z++)
            {
                for (int x = minChunkX; x <= maxChunkX; x++)
                    requiredChunks.Add(new Vector2Int(x, z));
            }
        }

        private void CreateChunk(Vector2Int key)
        {
            PeriodicTerrainChunk chunk;
            if (chunkPool.Count > 0)
            {
                chunk = chunkPool.Pop();
                chunk.gameObject.SetActive(true);
            }
            else
            {
                GameObject chunkObject = new GameObject();
                chunkObject.transform.SetParent(chunkRoot, false);
                chunk = chunkObject.AddComponent<PeriodicTerrainChunk>();
            }

            chunk.Build(
                key.x,
                key.y,
                chunkSize,
                worldWidth,
                chunkResolution,
                seaLevel,
                noise,
                terrainMaterial,
                oceanMaterial,
                createTerrainColliders,
                elevationMap,
                elevationCellsPerChunk,
                meshSamplesPerElevationCell);
            chunks.Add(key, chunk);
        }

        private void EnsureNoiseInitialized()
        {
            if (noise != null && elevationMap != null)
                return;

            if (noise == null)
            {
                noise = new PeriodicTerrainNoise(
                    seed,
                    worldWidth,
                    baseCycles,
                    octaveCount,
                    persistence,
                    heightOffset,
                    heightAmplitude,
                    seaLevel);
            }

            NormalizeElevationSettings();
            CreateElevationMap();
        }

        private void CreateElevationMap()
        {
            elevationNoise = new PeriodicTerrainNoise(
                unchecked(seed ^ 0x5F356495),
                worldWidth,
                elevationNoiseCycles,
                1,
                0f,
                0f,
                1f,
                seaLevel);
            int warpCycles = Mathf.Max(1, elevationNoiseCycles + 1);
            PeriodicTerrainNoise elevationWarpNoiseX = new PeriodicTerrainNoise(
                unchecked(seed ^ 0x2C9277B5),
                worldWidth,
                warpCycles,
                1,
                0f,
                0f,
                1f,
                seaLevel);
            PeriodicTerrainNoise elevationWarpNoiseZ = new PeriodicTerrainNoise(
                unchecked(seed ^ 0x6E624EB7),
                worldWidth,
                warpCycles,
                1,
                0f,
                0f,
                1f,
                seaLevel);
            elevationMap = new PeriodicTerrainElevationMap(
                noise,
                elevationNoise,
                elevationWarpNoiseX,
                elevationWarpNoiseZ,
                worldWidth,
                elevationCellSize,
                maximumElevationLevel,
                elevationHeightStep,
                seaLevel,
                rampChance,
                minimumRampSpacingCells,
                rampRunCells,
                minimumRampWidthCells,
                maximumRampWidthCells,
                elevationWarpStrength,
                minimumElevationRegionWidthCells,
                minimumElevationRegionDepthCells);
        }

        private void NormalizeElevationSettings()
        {
            maximumElevationLevel = Mathf.Max(2, maximumElevationLevel);
            elevationHeightStep = Mathf.Max(0f, elevationHeightStep);
            elevationNoiseCycles = Mathf.Max(1, elevationNoiseCycles);
            rampChance = Mathf.Clamp01(rampChance);
            minimumRampSpacingCells = Mathf.Max(1f, minimumRampSpacingCells);
            rampRunCells = Mathf.Max(1, rampRunCells);
            minimumRampWidthCells = Mathf.Max(1, minimumRampWidthCells);
            maximumRampWidthCells = Mathf.Max(
                minimumRampWidthCells,
                maximumRampWidthCells);
            elevationWarpStrength = Mathf.Max(0f, elevationWarpStrength);
            minimumElevationRegionWidthCells = Mathf.Max(
                1,
                minimumElevationRegionWidthCells);
            minimumElevationRegionDepthCells = Mathf.Max(
                1,
                minimumElevationRegionDepthCells);

            int maximumCellsPerChunk = Mathf.Max(1, chunkResolution);
            int cellsPerChunk = Mathf.Clamp(
                Mathf.RoundToInt(chunkSize / Mathf.Max(0.01f, elevationCellSize)),
                1,
                maximumCellsPerChunk);
            while (chunkResolution % cellsPerChunk != 0)
                cellsPerChunk--;

            elevationCellsPerChunk = cellsPerChunk;
            elevationCellSize = chunkSize / cellsPerChunk;
            meshSamplesPerElevationCell = chunkResolution / cellsPerChunk;
        }

        private void OnValidate()
        {
            chunkSize = Mathf.Max(1f, chunkSize);
            worldWidth = Mathf.Max(chunkSize, worldWidth);
            worldWidth = Mathf.Max(
                chunkSize,
                Mathf.Round(worldWidth / chunkSize) * chunkSize);
            chunkResolution = Mathf.Clamp(chunkResolution, 8, 128);
            baseCycles = Mathf.Max(1, baseCycles);
            octaveCount = Mathf.Clamp(octaveCount, 1, 8);
            persistence = Mathf.Clamp01(persistence);
            heightAmplitude = Mathf.Max(0f, heightAmplitude);
            NormalizeElevationSettings();
            extraChunkMargin = Mathf.Max(0, extraChunkMargin);
            maxChunksPerFrame = Mathf.Max(1, maxChunksPerFrame);
        }

        private sealed class ChunkDistanceComparer : IComparer<Vector2Int>
        {
            private Vector3 referencePosition;
            private float chunkSize;

            public void SetReference(Vector3 position, float size)
            {
                referencePosition = position;
                chunkSize = size;
            }

            public int Compare(Vector2Int first, Vector2Int second)
            {
                float firstX = (first.x + 0.5f) * chunkSize - referencePosition.x;
                float firstZ = (first.y + 0.5f) * chunkSize - referencePosition.z;
                float secondX = (second.x + 0.5f) * chunkSize - referencePosition.x;
                float secondZ = (second.y + 0.5f) * chunkSize - referencePosition.z;
                float firstDistance = firstX * firstX + firstZ * firstZ;
                float secondDistance = secondX * secondX + secondZ * secondZ;
                return firstDistance.CompareTo(secondDistance);
            }
        }
    }
}

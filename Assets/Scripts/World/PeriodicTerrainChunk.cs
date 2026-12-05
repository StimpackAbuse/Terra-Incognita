using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.Profiling;

namespace TerraIncognita.World
{
    [DisallowMultipleComponent]
    public sealed class PeriodicTerrainChunk : MonoBehaviour
    {
        private static readonly ProfilerMarker BuildMarker =
            new ProfilerMarker("PeriodicTerrainChunk.Build");

        private static readonly int[] OceanTriangles = { 0, 1, 2, 2, 1, 3 };
        private static readonly List<Vector3> LandVertices = new List<Vector3>();
        private static readonly List<Vector3> LandNormals = new List<Vector3>();
        private static readonly List<Vector2> LandUvs = new List<Vector2>();
        private static readonly List<Vector4> TerrainClimateData = new List<Vector4>();
        private static readonly List<Vector4> TerrainSurfaceData = new List<Vector4>();
        private static readonly List<Vector4> TerrainBiomeColors = new List<Vector4>();
        private static readonly List<int> LandTriangles = new List<int>();
        private static readonly int WorldWidthProperty = Shader.PropertyToID("_WorldWidth");
        private static readonly int BiomeDebugViewProperty =
            Shader.PropertyToID("_BiomeDebugView");
        private static readonly int BaseColorProperty = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorProperty = Shader.PropertyToID("_Color");

        private Mesh terrainMesh;
        private Mesh landMesh;
        private Mesh oceanMesh;
        private Vector3[] terrainVertices;
        private Vector3[] terrainNormals;
        private Vector2[] terrainUvs;
        private Color[] terrainColors;
        private int[] terrainTriangles;
        private float[] sampledHeights;
        private Vector3[] oceanVertices = new Vector3[4];
        private readonly TerrainVertex[] clipInput = new TerrainVertex[8];
        private readonly TerrainVertex[] clipOutput = new TerrainVertex[8];
        private int bufferResolution = -1;
        private MeshFilter terrainFilter;
        private MeshRenderer terrainRenderer;
        private MaterialPropertyBlock terrainProperties;
        private MeshCollider terrainCollider;
        private Transform oceanSurface;
        private MeshFilter oceanFilter;
        private MeshRenderer oceanRenderer;
        private Transform decorationRoot;
        private readonly List<GameObject> decorationPool = new List<GameObject>();
        private MaterialPropertyBlock decorationProperties;

        public void Build(
            int chunkX,
            int chunkZ,
            float chunkSize,
            int resolution,
            float seaLevel,
            PeriodicTerrainNoise noise,
            Material terrainMaterial,
            Material oceanMaterial,
            bool createCollider,
            float worldWidth,
            PeriodicTerrainClimate climate,
            BiomeDebugView biomeDebugView,
            int seed,
            bool createBiomeDecorations,
            float decorationSpacing)
        {
            using (BuildMarker.Auto())
            {
                EnsureComponents(createCollider);
                DetachMeshes();
                EnsureBuffers(resolution);

                name = $"Terrain Chunk ({chunkX}, {chunkZ})";
                transform.position = new Vector3(chunkX * chunkSize, 0f, chunkZ * chunkSize);

                CreateTerrainMesh(
                    chunkX,
                    chunkZ,
                    chunkSize,
                    resolution,
                    seaLevel,
                    noise,
                    climate);
                CreateLandMesh(seaLevel);
                terrainFilter.sharedMesh = terrainMesh;
                terrainRenderer.sharedMaterial = terrainMaterial;
                terrainRenderer.shadowCastingMode = ShadowCastingMode.On;
                terrainRenderer.receiveShadows = true;
                if (terrainProperties == null)
                    terrainProperties = new MaterialPropertyBlock();
                terrainProperties.SetFloat(WorldWidthProperty, worldWidth);
                terrainProperties.SetFloat(
                    BiomeDebugViewProperty,
                    (float)biomeDebugView);
                terrainRenderer.SetPropertyBlock(terrainProperties);

                if (terrainCollider != null)
                {
                    bool hasColliderGeometry =
                        createCollider && landMesh.vertexCount > 0;
                    terrainCollider.sharedMesh =
                        hasColliderGeometry ? landMesh : null;
                    terrainCollider.enabled = hasColliderGeometry;
                }

                CreateOceanMesh(chunkSize, seaLevel + 0.02f);
                oceanFilter.sharedMesh = oceanMesh;
                oceanRenderer.sharedMaterial = oceanMaterial;
                oceanRenderer.shadowCastingMode = ShadowCastingMode.Off;
                oceanRenderer.receiveShadows = false;
                BuildDecorations(
                    chunkX,
                    chunkZ,
                    chunkSize,
                    seaLevel,
                    worldWidth,
                    noise,
                    climate,
                    seed,
                    createBiomeDecorations,
                    decorationSpacing);
            }
        }

        public void SetBiomeDebugView(BiomeDebugView biomeDebugView)
        {
            if (terrainRenderer == null)
                return;

            if (terrainProperties == null)
            {
                terrainProperties = new MaterialPropertyBlock();
                terrainRenderer.GetPropertyBlock(terrainProperties);
            }

            terrainProperties.SetFloat(
                BiomeDebugViewProperty,
                (float)biomeDebugView);
            terrainRenderer.SetPropertyBlock(terrainProperties);
        }

        private void EnsureComponents(bool createCollider)
        {
            if (terrainFilter == null)
                terrainFilter = gameObject.AddComponent<MeshFilter>();
            if (terrainRenderer == null)
                terrainRenderer = gameObject.AddComponent<MeshRenderer>();
            if (createCollider && terrainCollider == null)
                terrainCollider = gameObject.AddComponent<MeshCollider>();

            if (oceanSurface == null)
            {
                GameObject oceanObject = new GameObject("Ocean Surface");
                oceanSurface = oceanObject.transform;
                oceanSurface.SetParent(transform, false);
                oceanFilter = oceanObject.AddComponent<MeshFilter>();
                oceanRenderer = oceanObject.AddComponent<MeshRenderer>();
            }
        }

        private void DetachMeshes()
        {
            if (terrainCollider != null)
                terrainCollider.sharedMesh = null;
            if (terrainFilter != null)
                terrainFilter.sharedMesh = null;
            if (oceanFilter != null)
                oceanFilter.sharedMesh = null;
        }

        private static void DestroyMesh(Mesh mesh)
        {
            if (Application.isPlaying)
                Destroy(mesh);
            else
                DestroyImmediate(mesh);
        }

        private void CreateTerrainMesh(
            int chunkX,
            int chunkZ,
            float chunkSize,
            int resolution,
            float seaLevel,
            PeriodicTerrainNoise noise,
            PeriodicTerrainClimate climate)
        {
            int side = resolution + 1;
            float spacing = chunkSize / resolution;
            float derivativeStep = spacing * 0.5f;
            int sampleSide = resolution * 2 + 3;
            float worldBaseX = chunkX * chunkSize;
            float worldBaseZ = chunkZ * chunkSize;

            for (int zIndex = 0; zIndex < sampleSide; zIndex++)
            {
                float worldZ = worldBaseZ + (zIndex - 1) * derivativeStep;
                int rowStart = zIndex * sampleSide;
                for (int xIndex = 0; xIndex < sampleSide; xIndex++)
                {
                    float worldX = worldBaseX + (xIndex - 1) * derivativeStep;
                    sampledHeights[rowStart + xIndex] = noise.GetHeight(worldX, worldZ);
                }
            }

            for (int zIndex = 0; zIndex <= resolution; zIndex++)
            {
                for (int xIndex = 0; xIndex <= resolution; xIndex++)
                {
                    int vertexIndex = zIndex * side + xIndex;
                    float localX = xIndex * spacing;
                    float localZ = zIndex * spacing;
                    int sampleIndex = (zIndex * 2 + 1) * sampleSide + xIndex * 2 + 1;
                    terrainVertices[vertexIndex] = new Vector3(
                        localX,
                        sampledHeights[sampleIndex],
                        localZ);

                    terrainNormals[vertexIndex] = new Vector3(
                        sampledHeights[sampleIndex - 1] - sampledHeights[sampleIndex + 1],
                        derivativeStep * 2f,
                        sampledHeights[sampleIndex - sampleSide] -
                        sampledHeights[sampleIndex + sampleSide]).normalized;
                    terrainUvs[vertexIndex] = new Vector2(
                        localX / chunkSize,
                        localZ / chunkSize);
                }
            }

            terrainMesh.Clear(true);
            TerrainClimateData.Clear();
            TerrainSurfaceData.Clear();
            TerrainBiomeColors.Clear();
            TerrainClimateData.Capacity = Mathf.Max(
                TerrainClimateData.Capacity,
                terrainVertices.Length);
            TerrainBiomeColors.Capacity = Mathf.Max(
                TerrainBiomeColors.Capacity,
                terrainVertices.Length);
            TerrainSurfaceData.Capacity = Mathf.Max(
                TerrainSurfaceData.Capacity,
                terrainVertices.Length);
            for (int i = 0; i < terrainVertices.Length; i++)
            {
                Vector3 position = terrainVertices[i];
                TerrainClimateData climateData = climate.Sample(
                    worldBaseX + position.x,
                    worldBaseZ + position.z,
                    position.y,
                    position.y,
                    0f);
                TerrainClimateData.Add(climateData.ToClimateVector());
                TerrainSurfaceData.Add(climateData.ToSurfaceVector());
                TerrainBiomeColors.Add(climateData.ToBiomeColorVector());
                float beachBlend = 1f - Mathf.InverseLerp(
                    seaLevel,
                    seaLevel + 3f,
                    position.y);
                terrainColors[i] = new Color(
                    noise.GetRiverStrength(
                        worldBaseX + position.x,
                        worldBaseZ + position.z),
                    0f,
                    beachBlend,
                    1f);
            }

            terrainMesh.vertices = terrainVertices;
            terrainMesh.normals = terrainNormals;
            terrainMesh.uv = terrainUvs;
            terrainMesh.colors = terrainColors;
            terrainMesh.SetUVs(1, TerrainClimateData);
            terrainMesh.SetUVs(2, TerrainBiomeColors);
            terrainMesh.SetUVs(3, TerrainSurfaceData);
            terrainMesh.triangles = terrainTriangles;
            terrainMesh.RecalculateBounds();
        }

        private void BuildDecorations(
            int chunkX,
            int chunkZ,
            float chunkSize,
            float seaLevel,
            float worldWidth,
            PeriodicTerrainNoise noise,
            PeriodicTerrainClimate climate,
            int seed,
            bool enabled,
            float spacing)
        {
            if (decorationRoot == null)
            {
                GameObject root = new GameObject("Biome Decorations");
                decorationRoot = root.transform;
                decorationRoot.SetParent(transform, false);
            }

            decorationRoot.gameObject.SetActive(enabled);
            for (int i = 0; i < decorationPool.Count; i++)
                decorationPool[i].SetActive(false);
            if (!enabled)
                return;

            int worldChunkCount = Mathf.Max(1, Mathf.RoundToInt(worldWidth / chunkSize));
            int canonicalChunkX = Modulo(chunkX, worldChunkCount);
            int randomSeed = unchecked(
                seed ^ (canonicalChunkX * 73856093) ^ (chunkZ * 19349663));
            System.Random random = new System.Random(randomSeed);
            float worldBaseX = chunkX * chunkSize;
            float worldBaseZ = chunkZ * chunkSize;
            int decorationIndex = 0;
            float halfSpacing = spacing * 0.5f;

            for (float localZ = halfSpacing; localZ < chunkSize; localZ += spacing)
            {
                for (float localX = halfSpacing; localX < chunkSize; localX += spacing)
                {
                    float x = Mathf.Min(
                        chunkSize - 0.1f,
                        localX + ((float)random.NextDouble() - 0.5f) * spacing * 0.7f);
                    float z = Mathf.Min(
                        chunkSize - 0.1f,
                        localZ + ((float)random.NextDouble() - 0.5f) * spacing * 0.7f);
                    float worldX = worldBaseX + x;
                    float worldZ = worldBaseZ + z;
                    float height = noise.GetHeight(worldX, worldZ);
                    if (height <= seaLevel + 0.2f ||
                        noise.GetRiverStrength(worldX, worldZ) > 0.65f)
                    {
                        continue;
                    }

                    TerrainClimateData climateData = climate.Sample(
                        worldX,
                        worldZ,
                        height,
                        height,
                        0f);
                    float spawnChance = GetDecorationSpawnChance(
                        climateData.Biome,
                        climateData.ForestDensity,
                        climateData.PrairieDensity);
                    if (random.NextDouble() > spawnChance)
                        continue;

                    DecorationStyle style = GetDecorationStyle(
                        climateData.Biome,
                        random);
                    ConfigureDecoration(
                        decorationIndex++,
                        new Vector3(x, height, z),
                        random,
                        style,
                        climateData.Biome);
                }
            }
        }

        private static float GetDecorationSpawnChance(
            BiomeType biome,
            float forestDensity,
            float prairieDensity)
        {
            switch (biome)
            {
                case BiomeType.Wetland:
                    return 0.48f + forestDensity * 0.25f;
                case BiomeType.TropicalRainforest:
                    return 0.68f + forestDensity * 0.3f;
                case BiomeType.Savanna:
                    return 0.2f + forestDensity * 0.35f;
                case BiomeType.Desert:
                    return 0.18f + prairieDensity * 0.12f;
                case BiomeType.TemperateForest:
                case BiomeType.BorealForest:
                    return 0.55f + forestDensity * 0.4f;
                case BiomeType.Tundra:
                case BiomeType.Alpine:
                    return 0.12f + forestDensity * 0.18f;
                default:
                    return 0.16f + prairieDensity * 0.15f;
            }
        }

        private static DecorationStyle GetDecorationStyle(
            BiomeType biome,
            System.Random random)
        {
            switch (biome)
            {
                case BiomeType.Wetland:
                    return DecorationStyle.Reed;
                case BiomeType.Desert:
                    return random.NextDouble() < 0.55
                        ? DecorationStyle.Cactus
                        : DecorationStyle.Rock;
                case BiomeType.Tundra:
                case BiomeType.Alpine:
                    return DecorationStyle.Rock;
                case BiomeType.Grassland:
                    return random.NextDouble() < 0.55
                        ? DecorationStyle.Shrub
                        : DecorationStyle.Rock;
                case BiomeType.Savanna:
                    return random.NextDouble() < 0.65
                        ? DecorationStyle.Tree
                        : DecorationStyle.Shrub;
                default:
                    return DecorationStyle.Tree;
            }
        }

        private void ConfigureDecoration(
            int index,
            Vector3 position,
            System.Random random,
            DecorationStyle style,
            BiomeType biome)
        {
            GameObject decoration = GetDecoration(index);
            decoration.SetActive(true);
            decoration.transform.localPosition = position;
            decoration.transform.localRotation = Quaternion.Euler(
                0f,
                (float)random.NextDouble() * 360f,
                0f);

            Transform first = decoration.transform.GetChild(0);
            Transform second = decoration.transform.GetChild(1);
            Renderer firstRenderer = first.GetComponent<Renderer>();
            Renderer secondRenderer = second.GetComponent<Renderer>();
            first.localRotation = Quaternion.identity;
            second.localRotation = Quaternion.identity;
            float scale = Mathf.Lerp(0.75f, 1.35f, (float)random.NextDouble());
            Color foliage = GetFoliageColor(biome);
            Color bark = new Color(0.28f, 0.18f, 0.1f);

            firstRenderer.enabled = style != DecorationStyle.Rock &&
                                    style != DecorationStyle.Shrub;
            secondRenderer.enabled = true;
            switch (style)
            {
                case DecorationStyle.Tree:
                    first.localPosition = Vector3.up * (0.65f * scale);
                    first.localScale = new Vector3(0.22f, 0.8f, 0.22f) * scale;
                    second.localPosition = Vector3.up * (1.55f * scale);
                    second.localScale = Vector3.one * (1.25f * scale);
                    SetDecorationColor(firstRenderer, bark);
                    SetDecorationColor(secondRenderer, foliage);
                    break;
                case DecorationStyle.Cactus:
                    first.localPosition = Vector3.up * (0.55f * scale);
                    first.localScale = new Vector3(0.22f, 0.72f, 0.22f) * scale;
                    second.localPosition = new Vector3(0.22f, 0.7f, 0f) * scale;
                    second.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    second.localScale = new Vector3(0.16f, 0.36f, 0.16f) * scale;
                    SetDecorationColor(firstRenderer, new Color(0.24f, 0.43f, 0.2f));
                    SetDecorationColor(secondRenderer, new Color(0.29f, 0.49f, 0.24f));
                    break;
                case DecorationStyle.Reed:
                    first.localPosition = Vector3.up * (0.34f * scale);
                    first.localScale = new Vector3(0.08f, 0.45f, 0.08f) * scale;
                    second.localPosition = new Vector3(0.12f, 0.42f, 0f) * scale;
                    second.localScale = new Vector3(0.07f, 0.58f, 0.07f) * scale;
                    SetDecorationColor(firstRenderer, new Color(0.38f, 0.45f, 0.19f));
                    SetDecorationColor(secondRenderer, new Color(0.48f, 0.5f, 0.22f));
                    break;
                case DecorationStyle.Shrub:
                    second.localPosition = Vector3.up * (0.32f * scale);
                    second.localScale = new Vector3(0.72f, 0.58f, 0.72f) * scale;
                    SetDecorationColor(secondRenderer, foliage);
                    break;
                case DecorationStyle.Rock:
                    second.localPosition = Vector3.up * (0.22f * scale);
                    second.localRotation = Quaternion.Euler(
                        (float)random.NextDouble() * 25f,
                        0f,
                        (float)random.NextDouble() * 25f);
                    second.localScale = new Vector3(0.75f, 0.48f, 0.68f) * scale;
                    SetDecorationColor(
                        secondRenderer,
                        biome == BiomeType.Desert
                            ? new Color(0.58f, 0.43f, 0.28f)
                            : new Color(0.42f, 0.43f, 0.4f));
                    break;
            }
        }

        private GameObject GetDecoration(int index)
        {
            while (decorationPool.Count <= index)
            {
                GameObject decoration = new GameObject(
                    $"Biome Decoration {decorationPool.Count}");
                decoration.transform.SetParent(decorationRoot, false);
                CreateDecorationPart(decoration.transform, PrimitiveType.Cylinder);
                CreateDecorationPart(decoration.transform, PrimitiveType.Sphere);
                decorationPool.Add(decoration);
            }

            return decorationPool[index];
        }

        private static void CreateDecorationPart(
            Transform parent,
            PrimitiveType primitiveType)
        {
            GameObject part = GameObject.CreatePrimitive(primitiveType);
            part.name = primitiveType.ToString();
            part.transform.SetParent(parent, false);
            Collider partCollider = part.GetComponent<Collider>();
            if (partCollider != null)
                partCollider.enabled = false;
        }

        private void SetDecorationColor(Renderer renderer, Color color)
        {
            if (decorationProperties == null)
                decorationProperties = new MaterialPropertyBlock();

            decorationProperties.Clear();
            decorationProperties.SetColor(BaseColorProperty, color);
            decorationProperties.SetColor(LegacyColorProperty, color);
            renderer.SetPropertyBlock(decorationProperties);
        }

        private static Color GetFoliageColor(BiomeType biome)
        {
            switch (biome)
            {
                case BiomeType.TropicalRainforest:
                    return new Color(0.11f, 0.36f, 0.12f);
                case BiomeType.Savanna:
                    return new Color(0.43f, 0.43f, 0.18f);
                case BiomeType.BorealForest:
                case BiomeType.Tundra:
                    return new Color(0.17f, 0.29f, 0.26f);
                case BiomeType.Wetland:
                    return new Color(0.2f, 0.38f, 0.2f);
                default:
                    return new Color(0.2f, 0.39f, 0.17f);
            }
        }

        private static int Modulo(int value, int divisor)
        {
            int result = value % divisor;
            return result < 0 ? result + divisor : result;
        }

        private void CreateOceanMesh(float chunkSize, float seaLevel)
        {
            oceanVertices[0] = new Vector3(0f, seaLevel, 0f);
            oceanVertices[1] = new Vector3(0f, seaLevel, chunkSize);
            oceanVertices[2] = new Vector3(chunkSize, seaLevel, 0f);
            oceanVertices[3] = new Vector3(chunkSize, seaLevel, chunkSize);

            oceanMesh.Clear(true);
            oceanMesh.vertices = oceanVertices;
            oceanMesh.triangles = OceanTriangles;
            oceanMesh.RecalculateNormals();
            oceanMesh.RecalculateBounds();
        }

        private void CreateLandMesh(float seaLevel)
        {
            LandVertices.Clear();
            LandNormals.Clear();
            LandUvs.Clear();
            LandTriangles.Clear();

            for (int index = 0; index < terrainTriangles.Length; index += 3)
            {
                for (int corner = 0; corner < 3; corner++)
                {
                    int vertexIndex = terrainTriangles[index + corner];
                    clipInput[corner] = new TerrainVertex(
                        terrainVertices[vertexIndex],
                        terrainNormals[vertexIndex],
                        terrainUvs[vertexIndex]);
                }

                int count = ClipAboveSeaLevel(clipInput, 3, clipOutput, seaLevel);
                if (count < 3)
                    continue;

                int firstVertex = LandVertices.Count;
                for (int vertexIndex = 0; vertexIndex < count; vertexIndex++)
                {
                    LandVertices.Add(clipOutput[vertexIndex].position);
                    LandNormals.Add(clipOutput[vertexIndex].normal);
                    LandUvs.Add(clipOutput[vertexIndex].uv);
                }

                for (int vertexIndex = 1; vertexIndex < count - 1; vertexIndex++)
                {
                    LandTriangles.Add(firstVertex);
                    LandTriangles.Add(firstVertex + vertexIndex);
                    LandTriangles.Add(firstVertex + vertexIndex + 1);
                }
            }

            landMesh.Clear(true);
            if (LandVertices.Count == 0)
                return;

            landMesh.indexFormat = LandVertices.Count > 65535
                ? IndexFormat.UInt32
                : IndexFormat.UInt16;
            landMesh.SetVertices(LandVertices);
            landMesh.SetNormals(LandNormals);
            landMesh.SetUVs(0, LandUvs);
            landMesh.SetTriangles(LandTriangles, 0, false);
            landMesh.RecalculateBounds();
        }

        private static int ClipAboveSeaLevel(
            TerrainVertex[] input,
            int inputCount,
            TerrainVertex[] output,
            float seaLevel)
        {
            int outputCount = 0;
            TerrainVertex previous = input[inputCount - 1];
            bool previousIsLand = previous.position.y > seaLevel;

            for (int index = 0; index < inputCount; index++)
            {
                TerrainVertex current = input[index];
                bool currentIsLand = current.position.y > seaLevel;

                if (currentIsLand != previousIsLand)
                {
                    float interpolation = Mathf.Clamp01(
                        (seaLevel - previous.position.y) /
                        (current.position.y - previous.position.y));
                    output[outputCount++] = TerrainVertex.Lerp(
                        previous,
                        current,
                        interpolation);
                }

                if (currentIsLand)
                    output[outputCount++] = current;

                previous = current;
                previousIsLand = currentIsLand;
            }

            return outputCount;
        }

        private void OnDestroy()
        {
            DetachMeshes();
            if (terrainMesh != null)
                DestroyMesh(terrainMesh);
            if (landMesh != null)
                DestroyMesh(landMesh);
            if (oceanMesh != null)
                DestroyMesh(oceanMesh);
        }

        private void EnsureBuffers(int resolution)
        {
            if (terrainMesh == null)
            {
                terrainMesh = new Mesh();
                terrainMesh.MarkDynamic();
            }
            if (landMesh == null)
            {
                landMesh = new Mesh();
                landMesh.MarkDynamic();
            }
            if (oceanMesh == null)
            {
                oceanMesh = new Mesh();
                oceanMesh.MarkDynamic();
            }

            if (bufferResolution == resolution)
                return;

            int side = resolution + 1;
            terrainVertices = new Vector3[side * side];
            terrainNormals = new Vector3[terrainVertices.Length];
            terrainUvs = new Vector2[terrainVertices.Length];
            terrainColors = new Color[terrainVertices.Length];
            terrainTriangles = new int[resolution * resolution * 6];
            sampledHeights = new float[(resolution * 2 + 3) * (resolution * 2 + 3)];

            int triangleIndex = 0;
            for (int zIndex = 0; zIndex < resolution; zIndex++)
            {
                for (int xIndex = 0; xIndex < resolution; xIndex++)
                {
                    int bottomLeft = zIndex * side + xIndex;
                    int bottomRight = bottomLeft + 1;
                    int topLeft = bottomLeft + side;
                    int topRight = topLeft + 1;

                    terrainTriangles[triangleIndex++] = bottomLeft;
                    terrainTriangles[triangleIndex++] = topLeft;
                    terrainTriangles[triangleIndex++] = bottomRight;
                    terrainTriangles[triangleIndex++] = bottomRight;
                    terrainTriangles[triangleIndex++] = topLeft;
                    terrainTriangles[triangleIndex++] = topRight;
                }
            }

            LandVertices.Capacity = Mathf.Max(
                LandVertices.Capacity,
                resolution * resolution * 8);
            LandNormals.Capacity = Mathf.Max(LandNormals.Capacity, resolution * resolution * 8);
            LandUvs.Capacity = Mathf.Max(LandUvs.Capacity, resolution * resolution * 8);
            LandTriangles.Capacity = Mathf.Max(
                LandTriangles.Capacity,
                resolution * resolution * 12);
            bufferResolution = resolution;
        }

        private readonly struct TerrainVertex
        {
            public readonly Vector3 position;
            public readonly Vector3 normal;
            public readonly Vector2 uv;

            public TerrainVertex(Vector3 position, Vector3 normal, Vector2 uv)
            {
                this.position = position;
                this.normal = normal;
                this.uv = uv;
            }

            public static TerrainVertex Lerp(
                TerrainVertex start,
                TerrainVertex end,
                float interpolation)
            {
                return new TerrainVertex(
                    Vector3.Lerp(start.position, end.position, interpolation),
                    Vector3.Slerp(start.normal, end.normal, interpolation).normalized,
                    Vector2.Lerp(start.uv, end.uv, interpolation));
            }

        }

        private enum DecorationStyle
        {
            Tree,
            Cactus,
            Reed,
            Shrub,
            Rock
        }
    }
}

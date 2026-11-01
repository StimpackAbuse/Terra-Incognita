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
        private static readonly List<Color> LandColors = new List<Color>();
        private static readonly List<int> LandTriangles = new List<int>();
        private static readonly List<Vector3> CliffVertices = new List<Vector3>();
        private static readonly List<Color> CliffColors = new List<Color>();
        private static readonly List<int> CliffTriangles = new List<int>();
        private static readonly int WorldWidthProperty = Shader.PropertyToID("_WorldWidth");

        private Mesh terrainMesh;
        private Mesh landMesh;
        private Mesh oceanMesh;
        private Mesh cliffMesh;
        private Vector3[] terrainVertices;
        private Vector3[] terrainNormals;
        private Vector2[] terrainUvs;
        private Color[] terrainColors;
        private float[] terrainBaseHeights;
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
        private Transform cliffSurface;
        private MeshFilter cliffFilter;
        private MeshRenderer cliffRenderer;
        private ElevationCellData[] elevationCells;

        public void Build(
            int chunkX,
            int chunkZ,
            float chunkSize,
            float worldWidth,
            int resolution,
            float seaLevel,
            PeriodicTerrainNoise noise,
            Material terrainMaterial,
            Material oceanMaterial,
            bool createCollider,
            PeriodicTerrainElevationMap elevationMap,
            int elevationCellsPerChunk,
            int meshSamplesPerElevationCell)
        {
            using (BuildMarker.Auto())
            {
                EnsureComponents(createCollider);
                DetachMeshes();
                EnsureBuffers(resolution, elevationCellsPerChunk);

                name = $"Terrain Chunk ({chunkX}, {chunkZ})";
                transform.position = new Vector3(chunkX * chunkSize, 0f, chunkZ * chunkSize);

                CacheElevationCells(
                    chunkX,
                    chunkZ,
                    elevationCellsPerChunk,
                    elevationMap);
                CreateTerrainMesh(
                    chunkX,
                    chunkZ,
                    chunkSize,
                    resolution,
                    seaLevel,
                    noise,
                    elevationMap,
                    elevationCellsPerChunk,
                    meshSamplesPerElevationCell);
                CreateLandMesh(seaLevel);
                CreateCliffMesh(
                    chunkX,
                    chunkZ,
                    chunkSize,
                    resolution,
                    seaLevel,
                    noise,
                    elevationMap,
                    elevationCellsPerChunk,
                    meshSamplesPerElevationCell);
                terrainFilter.sharedMesh = terrainMesh;
                terrainRenderer.sharedMaterial = terrainMaterial;
                terrainRenderer.shadowCastingMode = ShadowCastingMode.On;
                terrainRenderer.receiveShadows = true;
                if (terrainProperties == null)
                    terrainProperties = new MaterialPropertyBlock();
                terrainProperties.SetFloat(WorldWidthProperty, worldWidth);
                terrainRenderer.SetPropertyBlock(terrainProperties);

                if (terrainCollider != null)
                {
                    bool hasLandGeometry = landMesh.vertexCount > 0;
                    terrainCollider.sharedMesh = hasLandGeometry ? landMesh : null;
                    terrainCollider.enabled = hasLandGeometry;
                }

                cliffFilter.sharedMesh = cliffMesh;
                cliffRenderer.sharedMaterial = terrainMaterial;
                cliffRenderer.shadowCastingMode = ShadowCastingMode.On;
                cliffRenderer.receiveShadows = true;
                cliffRenderer.SetPropertyBlock(terrainProperties);

                CreateOceanMesh(chunkSize, seaLevel + 0.02f);
                oceanFilter.sharedMesh = oceanMesh;
                oceanRenderer.sharedMaterial = oceanMaterial;
                oceanRenderer.shadowCastingMode = ShadowCastingMode.Off;
                oceanRenderer.receiveShadows = false;
            }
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

            if (cliffSurface == null)
            {
                GameObject cliffObject = new GameObject("Elevation Cliffs");
                cliffSurface = cliffObject.transform;
                cliffSurface.SetParent(transform, false);
                cliffFilter = cliffObject.AddComponent<MeshFilter>();
                cliffRenderer = cliffObject.AddComponent<MeshRenderer>();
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
            if (cliffFilter != null)
                cliffFilter.sharedMesh = null;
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
            PeriodicTerrainElevationMap elevationMap,
            int elevationCellsPerChunk,
            int meshSamplesPerElevationCell)
        {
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

            for (int cellZ = 0; cellZ < elevationCellsPerChunk; cellZ++)
            {
                for (int cellX = 0; cellX < elevationCellsPerChunk; cellX++)
                {
                    ElevationCellData cell = elevationCells[
                        cellZ * elevationCellsPerChunk + cellX];
                    int cellWorldX = chunkX * elevationCellsPerChunk + cellX;
                    int cellWorldZ = chunkZ * elevationCellsPerChunk + cellZ;
                    int startX = cellX * meshSamplesPerElevationCell;
                    int startZ = cellZ * meshSamplesPerElevationCell;

                    for (int zIndex = startZ;
                         zIndex < startZ + meshSamplesPerElevationCell;
                         zIndex++)
                    {
                        for (int xIndex = startX;
                             xIndex < startX + meshSamplesPerElevationCell;
                             xIndex++)
                        {
                            int baseSampleIndex =
                                (zIndex * 2 + 1) * sampleSide + xIndex * 2 + 1;
                            int firstVertex = (zIndex * resolution + xIndex) * 4;
                            AddTerrainQuadVertex(
                                firstVertex,
                                xIndex,
                                zIndex,
                                baseSampleIndex,
                                cell,
                                cellWorldX,
                                cellWorldZ,
                                worldBaseX,
                                worldBaseZ,
                                chunkSize,
                                spacing,
                                derivativeStep,
                                sampleSide,
                                seaLevel,
                                elevationMap);
                            AddTerrainQuadVertex(
                                firstVertex + 1,
                                xIndex,
                                zIndex + 1,
                                baseSampleIndex + sampleSide * 2,
                                cell,
                                cellWorldX,
                                cellWorldZ,
                                worldBaseX,
                                worldBaseZ,
                                chunkSize,
                                spacing,
                                derivativeStep,
                                sampleSide,
                                seaLevel,
                                elevationMap);
                            AddTerrainQuadVertex(
                                firstVertex + 2,
                                xIndex + 1,
                                zIndex,
                                baseSampleIndex + 2,
                                cell,
                                cellWorldX,
                                cellWorldZ,
                                worldBaseX,
                                worldBaseZ,
                                chunkSize,
                                spacing,
                                derivativeStep,
                                sampleSide,
                                seaLevel,
                                elevationMap);
                            AddTerrainQuadVertex(
                                firstVertex + 3,
                                xIndex + 1,
                                zIndex + 1,
                                baseSampleIndex + sampleSide * 2 + 2,
                                cell,
                                cellWorldX,
                                cellWorldZ,
                                worldBaseX,
                                worldBaseZ,
                                chunkSize,
                                spacing,
                                derivativeStep,
                                sampleSide,
                                seaLevel,
                                elevationMap);
                        }
                    }
                }
            }

            terrainMesh.Clear(true);
            terrainMesh.indexFormat = terrainVertices.Length > 65535
                ? IndexFormat.UInt32
                : IndexFormat.UInt16;
            terrainMesh.SetVertices(terrainVertices);
            terrainMesh.SetNormals(terrainNormals);
            terrainMesh.SetUVs(0, terrainUvs);
            terrainMesh.SetColors(terrainColors);
            terrainMesh.SetTriangles(terrainTriangles, 0, false);
            terrainMesh.RecalculateBounds();
        }

        private void AddTerrainQuadVertex(
            int vertexIndex,
            int xIndex,
            int zIndex,
            int sampleIndex,
            ElevationCellData cell,
            int cellWorldX,
            int cellWorldZ,
            float worldBaseX,
            float worldBaseZ,
            float chunkSize,
            float spacing,
            float derivativeStep,
            int sampleSide,
            float seaLevel,
            PeriodicTerrainElevationMap elevationMap)
        {
            float localX = xIndex * spacing;
            float localZ = zIndex * spacing;
            float worldX = worldBaseX + localX;
            float worldZ = worldBaseZ + localZ;
            float baseHeight = sampledHeights[sampleIndex];
            float heightOffset = baseHeight > seaLevel
                ? elevationMap.GetHeightOffset(
                    cell,
                    cellWorldX,
                    cellWorldZ,
                    worldX,
                    worldZ)
                : 0f;
            float leftHeight = GetSurfaceHeight(
                sampleIndex - 1,
                cell,
                cellWorldX,
                cellWorldZ,
                worldX - derivativeStep,
                worldZ,
                seaLevel,
                elevationMap);
            float rightHeight = GetSurfaceHeight(
                sampleIndex + 1,
                cell,
                cellWorldX,
                cellWorldZ,
                worldX + derivativeStep,
                worldZ,
                seaLevel,
                elevationMap);
            float downHeight = GetSurfaceHeight(
                sampleIndex - sampleSide,
                cell,
                cellWorldX,
                cellWorldZ,
                worldX,
                worldZ - derivativeStep,
                seaLevel,
                elevationMap);
            float upHeight = GetSurfaceHeight(
                sampleIndex + sampleSide,
                cell,
                cellWorldX,
                cellWorldZ,
                worldX,
                worldZ + derivativeStep,
                seaLevel,
                elevationMap);

            terrainVertices[vertexIndex] = new Vector3(
                localX,
                baseHeight + heightOffset,
                localZ);
            terrainBaseHeights[vertexIndex] = baseHeight;
            terrainNormals[vertexIndex] = new Vector3(
                leftHeight - rightHeight,
                derivativeStep * 2f,
                downHeight - upHeight).normalized;
            terrainUvs[vertexIndex] = new Vector2(worldX, worldZ);
            float elevationRange = Mathf.Max(1, elevationMap.MaximumLevel - 1);
            float normalizedLevel = Mathf.Clamp01((cell.ElevationLevel - 1f) / elevationRange);
            float shoreBlend = Mathf.Clamp01(1f - (baseHeight - seaLevel) / 4f);
            terrainColors[vertexIndex] = new Color(
                normalizedLevel,
                cell.IsRamp ? 1f : 0f,
                shoreBlend,
                1f);
        }

        private float GetSurfaceHeight(
            int sampleIndex,
            ElevationCellData cell,
            int cellWorldX,
            int cellWorldZ,
            float worldX,
            float worldZ,
            float seaLevel,
            PeriodicTerrainElevationMap elevationMap)
        {
            float baseHeight = sampledHeights[sampleIndex];
            if (baseHeight <= seaLevel)
                return baseHeight;

            return baseHeight + elevationMap.GetHeightOffset(
                cell,
                cellWorldX,
                cellWorldZ,
                worldX,
                worldZ);
        }

        private void CacheElevationCells(
            int chunkX,
            int chunkZ,
            int elevationCellsPerChunk,
            PeriodicTerrainElevationMap elevationMap)
        {
            int requiredCellCount = elevationCellsPerChunk * elevationCellsPerChunk;
            if (elevationCells == null || elevationCells.Length != requiredCellCount)
                elevationCells = new ElevationCellData[requiredCellCount];

            for (int z = 0; z < elevationCellsPerChunk; z++)
            {
                for (int x = 0; x < elevationCellsPerChunk; x++)
                {
                    elevationCells[z * elevationCellsPerChunk + x] = elevationMap.GetCell(
                        chunkX * elevationCellsPerChunk + x,
                        chunkZ * elevationCellsPerChunk + z);
                }
            }
        }

        private void CreateCliffMesh(
            int chunkX,
            int chunkZ,
            float chunkSize,
            int resolution,
            float seaLevel,
            PeriodicTerrainNoise noise,
            PeriodicTerrainElevationMap elevationMap,
            int elevationCellsPerChunk,
            int meshSamplesPerElevationCell)
        {
            CliffVertices.Clear();
            CliffColors.Clear();
            CliffTriangles.Clear();

            float spacing = chunkSize / resolution;
            float worldBaseX = chunkX * chunkSize;
            float worldBaseZ = chunkZ * chunkSize;
            for (int z = 0; z < elevationCellsPerChunk; z++)
            {
                for (int x = 0; x < elevationCellsPerChunk; x++)
                {
                    int cellX = chunkX * elevationCellsPerChunk + x;
                    int cellZ = chunkZ * elevationCellsPerChunk + z;
                    ElevationCellData cell = elevationCells[z * elevationCellsPerChunk + x];

                    for (int sample = 0; sample < meshSamplesPerElevationCell; sample++)
                    {
                        float along = sample * spacing;
                        AddCliffSegment(
                            worldBaseX + (x + 1) * elevationMap.CellSize,
                            worldBaseZ + z * elevationMap.CellSize + along,
                            worldBaseX + (x + 1) * elevationMap.CellSize,
                            worldBaseZ + z * elevationMap.CellSize + along + spacing,
                            Vector2Int.right,
                            cell,
                            elevationMap.GetCell(cellX + 1, cellZ),
                            cellX,
                            cellZ,
                            seaLevel,
                            noise,
                            elevationMap,
                            worldBaseX,
                            worldBaseZ);

                        AddCliffSegment(
                            worldBaseX + x * elevationMap.CellSize + along,
                            worldBaseZ + (z + 1) * elevationMap.CellSize,
                            worldBaseX + x * elevationMap.CellSize + along + spacing,
                            worldBaseZ + (z + 1) * elevationMap.CellSize,
                            Vector2Int.up,
                            cell,
                            elevationMap.GetCell(cellX, cellZ + 1),
                            cellX,
                            cellZ,
                            seaLevel,
                            noise,
                            elevationMap,
                            worldBaseX,
                            worldBaseZ);
                    }
                }
            }

            if (cliffMesh == null)
                cliffMesh = new Mesh { name = "Elevation Cliff Mesh" };
            cliffMesh.Clear(true);
            if (CliffVertices.Count > 65535)
                cliffMesh.indexFormat = IndexFormat.UInt32;
            cliffMesh.SetVertices(CliffVertices);
            cliffMesh.SetColors(CliffColors);
            cliffMesh.SetTriangles(CliffTriangles, 0, false);
            if (CliffVertices.Count > 0)
                cliffMesh.RecalculateNormals();
            cliffMesh.RecalculateBounds();
        }

        private void AddCliffSegment(
            float startX,
            float startZ,
            float endX,
            float endZ,
            Vector2Int neighborDirection,
            ElevationCellData firstCell,
            ElevationCellData secondCell,
            int firstCellX,
            int firstCellZ,
            float seaLevel,
            PeriodicTerrainNoise noise,
            PeriodicTerrainElevationMap elevationMap,
            float worldBaseX,
            float worldBaseZ)
        {
            float startBaseHeight = noise.GetHeight(startX, startZ);
            float endBaseHeight = noise.GetHeight(endX, endZ);
            if (startBaseHeight <= seaLevel && endBaseHeight <= seaLevel)
                return;

            float firstStart = GetCellSurfaceHeight(
                firstCell,
                firstCellX,
                firstCellZ,
                startBaseHeight,
                startX,
                startZ,
                seaLevel,
                elevationMap);
            float secondStart = GetCellSurfaceHeight(
                secondCell,
                firstCellX + neighborDirection.x,
                firstCellZ + neighborDirection.y,
                startBaseHeight,
                startX,
                startZ,
                seaLevel,
                elevationMap);
            float firstEnd = GetCellSurfaceHeight(
                firstCell,
                firstCellX,
                firstCellZ,
                endBaseHeight,
                endX,
                endZ,
                seaLevel,
                elevationMap);
            float secondEnd = GetCellSurfaceHeight(
                secondCell,
                firstCellX + neighborDirection.x,
                firstCellZ + neighborDirection.y,
                endBaseHeight,
                endX,
                endZ,
                seaLevel,
                elevationMap);

            if (Mathf.Abs(firstStart - secondStart) < 0.001f &&
                Mathf.Abs(firstEnd - secondEnd) < 0.001f)
            {
                return;
            }

            int firstVertex = CliffVertices.Count;
            float startLow = Mathf.Min(firstStart, secondStart);
            float startHigh = Mathf.Max(firstStart, secondStart);
            float endLow = Mathf.Min(firstEnd, secondEnd);
            float endHigh = Mathf.Max(firstEnd, secondEnd);
            CliffVertices.Add(new Vector3(startX - worldBaseX, startLow, startZ - worldBaseZ));
            CliffVertices.Add(new Vector3(startX - worldBaseX, startHigh, startZ - worldBaseZ));
            CliffVertices.Add(new Vector3(endX - worldBaseX, endLow, endZ - worldBaseZ));
            CliffVertices.Add(new Vector3(endX - worldBaseX, endHigh, endZ - worldBaseZ));
            for (int vertex = 0; vertex < 4; vertex++)
                CliffColors.Add(Color.black);

            CliffTriangles.Add(firstVertex);
            CliffTriangles.Add(firstVertex + 1);
            CliffTriangles.Add(firstVertex + 2);
            CliffTriangles.Add(firstVertex + 2);
            CliffTriangles.Add(firstVertex + 1);
            CliffTriangles.Add(firstVertex + 3);
            CliffTriangles.Add(firstVertex + 2);
            CliffTriangles.Add(firstVertex + 1);
            CliffTriangles.Add(firstVertex);
            CliffTriangles.Add(firstVertex + 3);
            CliffTriangles.Add(firstVertex + 1);
            CliffTriangles.Add(firstVertex + 2);
        }

        private static float GetCellSurfaceHeight(
            ElevationCellData cell,
            int cellX,
            int cellZ,
            float baseHeight,
            float worldX,
            float worldZ,
            float seaLevel,
            PeriodicTerrainElevationMap elevationMap)
        {
            if (baseHeight <= seaLevel)
                return baseHeight;

            return baseHeight + elevationMap.GetHeightOffset(
                cell,
                cellX,
                cellZ,
                worldX,
                worldZ);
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
            LandColors.Clear();
            LandTriangles.Clear();

            for (int index = 0; index < terrainTriangles.Length; index += 3)
            {
                for (int corner = 0; corner < 3; corner++)
                {
                    int vertexIndex = terrainTriangles[index + corner];
                    clipInput[corner] = new TerrainVertex(
                        terrainVertices[vertexIndex],
                        terrainNormals[vertexIndex],
                        terrainUvs[vertexIndex],
                        terrainColors[vertexIndex],
                        terrainBaseHeights[vertexIndex]);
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
                    LandColors.Add(clipOutput[vertexIndex].color);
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
            landMesh.SetColors(LandColors);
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
            bool previousIsLand = previous.baseHeight > seaLevel;

            for (int index = 0; index < inputCount; index++)
            {
                TerrainVertex current = input[index];
                bool currentIsLand = current.baseHeight > seaLevel;

                if (currentIsLand != previousIsLand)
                {
                    float interpolation = Mathf.Clamp01(
                        (seaLevel - previous.baseHeight) /
                        (current.baseHeight - previous.baseHeight));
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
            if (cliffMesh != null)
                DestroyMesh(cliffMesh);
        }

        private void EnsureBuffers(int resolution, int elevationCellsPerChunk)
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

            int currentCellCount = elevationCellsPerChunk * elevationCellsPerChunk;
            if (bufferResolution == resolution &&
                elevationCells != null &&
                elevationCells.Length == currentCellCount)
                return;

            terrainVertices = new Vector3[resolution * resolution * 4];
            terrainNormals = new Vector3[terrainVertices.Length];
            terrainUvs = new Vector2[terrainVertices.Length];
            terrainColors = new Color[terrainVertices.Length];
            terrainBaseHeights = new float[terrainVertices.Length];
            terrainTriangles = new int[resolution * resolution * 6];
            sampledHeights = new float[(resolution * 2 + 3) * (resolution * 2 + 3)];
            elevationCells = new ElevationCellData[currentCellCount];

            int triangleIndex = 0;
            for (int zIndex = 0; zIndex < resolution; zIndex++)
            {
                for (int xIndex = 0; xIndex < resolution; xIndex++)
                {
                    int firstVertex = (zIndex * resolution + xIndex) * 4;
                    terrainTriangles[triangleIndex++] = firstVertex;
                    terrainTriangles[triangleIndex++] = firstVertex + 1;
                    terrainTriangles[triangleIndex++] = firstVertex + 2;
                    terrainTriangles[triangleIndex++] = firstVertex + 2;
                    terrainTriangles[triangleIndex++] = firstVertex + 1;
                    terrainTriangles[triangleIndex++] = firstVertex + 3;
                }
            }

            LandVertices.Capacity = Mathf.Max(
                LandVertices.Capacity,
                resolution * resolution * 8);
            LandNormals.Capacity = Mathf.Max(LandNormals.Capacity, resolution * resolution * 8);
            LandUvs.Capacity = Mathf.Max(LandUvs.Capacity, resolution * resolution * 8);
            LandColors.Capacity = Mathf.Max(LandColors.Capacity, resolution * resolution * 8);
            LandTriangles.Capacity = Mathf.Max(
                LandTriangles.Capacity,
                resolution * resolution * 12);
            CliffVertices.Capacity = Mathf.Max(
                CliffVertices.Capacity,
                resolution * resolution * 8);
            CliffTriangles.Capacity = Mathf.Max(
                CliffTriangles.Capacity,
                resolution * resolution * 24);
            bufferResolution = resolution;
        }

        private readonly struct TerrainVertex
        {
            public readonly Vector3 position;
            public readonly Vector3 normal;
            public readonly Vector2 uv;
            public readonly Color color;
            public readonly float baseHeight;

            public TerrainVertex(
                Vector3 position,
                Vector3 normal,
                Vector2 uv,
                Color color,
                float baseHeight)
            {
                this.position = position;
                this.normal = normal;
                this.uv = uv;
                this.color = color;
                this.baseHeight = baseHeight;
            }

            public static TerrainVertex Lerp(
                TerrainVertex start,
                TerrainVertex end,
                float interpolation)
            {
                return new TerrainVertex(
                    Vector3.Lerp(start.position, end.position, interpolation),
                    Vector3.Slerp(start.normal, end.normal, interpolation).normalized,
                    Vector2.Lerp(start.uv, end.uv, interpolation),
                    Color.Lerp(start.color, end.color, interpolation),
                    Mathf.Lerp(start.baseHeight, end.baseHeight, interpolation));
            }
        }
    }
}

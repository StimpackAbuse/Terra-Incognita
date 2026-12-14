using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace TerraIncognita.World
{
    public enum ForestBiomeCategory
    {
        Temperate = 0,
        Rainforest = 1,
        Dry = 2,
        Cold = 3
    }

    public enum ForestNavMeshMode
    {
        None = 0,
        NavMeshObstacles = 1,
        StaticBakeBlock = 2,
        SlowMovementArea = 3
    }

    [Serializable]
    public sealed class ForestVegetationSettings
    {
        [Header("General")]
        [Tooltip("Master toggle for spawning 3D forest vegetation across forest and jungle tiles.")]
        public bool enableForestVegetation = true;

        [Tooltip("Optional debug toggle to keep the legacy placeholder cone markers visible alongside or instead of 3D trees.")]
        public bool showPlaceholderForestMarkers = false;

        [Tooltip("Optional seed offset applied only to forest tree scatter so forests can be re-rolled independently of terrain.")]
        public int scatterSeedOffset = 48271;

        [Header("Biome-to-Folder Mapping (Editor Auto-Populate)")]
        [Tooltip("Project folder path containing Rainforest / Jungle low-poly tree prefabs.")]
        public string rainforestPrefabFolder = "Assets/Models/Tree/Prefabs/Rainforest";

        [Tooltip("Project folder path containing Dry biome (e.g., Savanna) low-poly tree prefabs.")]
        public string dryBiomePrefabFolder = "Assets/Models/Tree/Prefabs/Dry";

        [Tooltip("Project folder path containing Cold biome (e.g., Snow / Tundra) low-poly tree prefabs.")]
        public string coldBiomePrefabFolder = "Assets/Models/Tree/Prefabs/Cold";

        [Tooltip("Project folder path containing Temperate biome low-poly tree prefabs.")]
        public string temperatePrefabFolder = "Assets/Models/Tree/Prefabs/Temperate";

        [Header("Biome-Based Tree Prefabs")]
        [Tooltip("Rainforest / Jungle biome tree prefabs (populated from Rainforest folder).")]
        public GameObject[] rainforestTreePrefabs = Array.Empty<GameObject>();

        [Tooltip("Dry biome (e.g., Savanna) tree prefabs (populated from Dry folder).")]
        public GameObject[] dryBiomeTreePrefabs = Array.Empty<GameObject>();

        [Tooltip("Cold biome (e.g., Snow / Tundra / Boreal) tree prefabs (populated from Cold folder).")]
        public GameObject[] coldBiomeTreePrefabs = Array.Empty<GameObject>();

        [Tooltip("All other temperate biome tree prefabs (populated from Temperate folder).")]
        public GameObject[] temperateTreePrefabs = Array.Empty<GameObject>();

        [Header("Snow Biome Tree Material Override")]
        [Tooltip("Material applied per-tree to every tree standing on snow-covered ground (white snow-covered leaves).")]
        public Material snowTreeMaterial;

        [Tooltip("Apply Snow Tree Material per-tree wherever the ground beneath the tree is snow-covered.")]
        public bool applySnowMaterialOnSnowBiome = true;

        [Tooltip("Minimum continuous ground snow weight (0-1, matching the terrain shader) required for an individual tree to use the Snow material.")]
        [Range(0.05f, 0.95f)] public float snowMaterialGroundThreshold = 0.32f;

        [Tooltip("Also apply Snow Tree Material to trees standing on high-altitude snow-covered slopes above the world snow elevation.")]
        public bool applySnowMaterialOnHighAltitudeSnow = true;

        [Header("Tile Feature Generation Rates (Jungle / Forest / Snow)")]
        [Tooltip("Minimum tile temperature (0-1) required for Jungle (Rainforest) tile generation.")]
        [Range(0f, 1f)] public float jungleMinTemperature = 0.60f;

        [Tooltip("Minimum tile humidity (0-1) required for Jungle (Rainforest) tile generation.")]
        [Range(0f, 1f)] public float jungleMinHumidity = 0.56f;

        [Tooltip("Probability (0-1) that an eligible warm, humid land tile becomes Jungle (Rainforest).")]
        [Range(0f, 1f)] public float jungleGenerationChance = 0.80f;

        [Tooltip("Minimum tile humidity (0-1) required for standard Forest tile generation.")]
        [Range(0f, 1f)] public float forestMinHumidity = 0.46f;

        [Tooltip("Probability (0-1) that an eligible humid land tile becomes Forest.")]
        [Range(0f, 1f)] public float forestGenerationChance = 0.44f;

        [Tooltip("Allow cold forests to generate on Snow biome tiles so snow-covered trees populate snowy woodlands.")]
        public bool allowForestOnSnowBiome = true;

        [Tooltip("Probability (0-1) that an eligible Snow biome tile becomes a snowy Forest.")]
        [Range(0f, 1f)] public float snowForestGenerationChance = 0.34f;

        [Header("Woodland Tile Clustering")]
        [Tooltip("World-space frequency of macro noise that groups forest/jungle tiles into cohesive woodland masses instead of scattered specks.")]
        [Range(0.03f, 0.6f)] public float woodlandClusterNoiseFrequency = 0.14f;

        [Tooltip("How strongly macro woodland noise clusters forest tiles together (0 = pure per-tile random, 1 = strongly grouped woodlands).")]
        [Range(0f, 1f)] public float woodlandClusterNoiseStrength = 0.62f;

        [Tooltip("Cellular automata smoothing passes applied to forest/jungle tile masks to round out narrow strips and fill 1-tile holes.")]
        [Range(0, 3)] public int forestClusterSmoothingPasses = 1;

        [Tooltip("Remove isolated single forest tiles that have fewer than Min Forest Tile Neighbors To Keep.")]
        public bool pruneIsolatedForestTiles = true;

        [Tooltip("Minimum adjacent forest/jungle tiles required to keep a forest tile when isolated-tile pruning is enabled.")]
        [Range(1, 3)] public int minForestTileNeighborsToKeep = 1;

        [Header("Biome Classification & Color Balance")]
        [Tooltip("Minimum temperature (0-1) to classify a humid forest as Rainforest (aligned with hot terrain threshold).")]
        [Range(0f, 1f)] public float rainforestMinTemperature = 0.60f;

        [Tooltip("Minimum humidity (0-1) to classify a warm forest as Rainforest.")]
        [Range(0f, 1f)] public float rainforestMinHumidity = 0.56f;

        [Tooltip("Maximum temperature (0-1) for Cold / Boreal / Tundra / Snow spruce forests.")]
        [Range(0f, 1f)] public float coldBiomeMaxTemperature = 0.36f;

        [Tooltip("Minimum temperature (0-1) for Dry / Savanna forests.")]
        [Range(0f, 1f)] public float dryBiomeMinTemperature = 0.58f;

        [Tooltip("Maximum humidity (0-1) for Dry / Savanna forests (kept below humid grassland so yellow savanna trees stay in dry zones).")]
        [Range(0f, 1f)] public float dryBiomeMaxHumidity = 0.46f;

        [Tooltip("How strongly adjacent forest tiles harmonize toward a shared dominant biome so woodlands read as cohesive stands rather than clashing patches.")]
        [Range(0f, 1f)] public float woodlandBiomeCoherence = 0.72f;

        [Tooltip("Climate transition width (0-1) over which neighboring forest biomes blend gradually instead of snapping along a hard line.")]
        [Range(0.01f, 0.25f)] public float biomeTransitionWidth = 0.08f;

        [Tooltip("Low-frequency organic noise offset applied to biome boundaries so transitions wind naturally.")]
        [Range(0f, 0.15f)] public float biomePatchNoiseStrength = 0.05f;

        [Tooltip("World-space frequency of the organic biome boundary noise.")]
        [Range(0.04f, 0.6f)] public float biomePatchNoiseFrequency = 0.16f;

        [Tooltip("How strongly trees of the same prefab/species cluster into small natural groves within a biome (0 = uniform random, 1 = strong species stands).")]
        [Range(0f, 1f)] public float speciesGroveCoherence = 0.65f;

        [Tooltip("Apply subtle per-biome material color tinting to harmonize foliage palettes with the terrain (zero extra draw calls).")]
        public bool enableBiomeColorHarmonization = true;

        [Tooltip("Subtle color tint multiplier for Temperate biome trees.")]
        public Color temperateTreeTint = new Color(0.95f, 0.98f, 0.92f, 1f);

        [Tooltip("Subtle color tint multiplier for Rainforest / Jungle biome trees.")]
        public Color rainforestTreeTint = new Color(0.92f, 1.00f, 0.90f, 1f);

        [Tooltip("Subtle color tint multiplier for Dry / Savanna biome trees (softens bright yellow foliage so it blends naturally with terrain).")]
        public Color dryBiomeTreeTint = new Color(0.84f, 0.86f, 0.72f, 1f);

        [Tooltip("Subtle color tint multiplier for Cold / Boreal biome trees.")]
        public Color coldBiomeTreeTint = new Color(0.90f, 0.96f, 0.96f, 1f);

        [Header("Density & Organic Clustering")]
        [Tooltip("Minimum target tree count per forest hex tile (before clearance/spacing rejection).")]
        [Range(1, 60)] public int minTreesPerTile = 15;

        [Tooltip("Maximum target tree count per forest hex tile (before clearance/spacing rejection).")]
        [Range(1, 80)] public int maxTreesPerTile = 24;

        [Tooltip("Density multiplier for Rainforest / Jungle tiles.")]
        [Range(0.2f, 2.5f)] public float rainforestDensityMultiplier = 1.25f;

        [Tooltip("Density multiplier for Temperate forest tiles.")]
        [Range(0.2f, 2.5f)] public float temperateDensityMultiplier = 1.05f;

        [Tooltip("Density multiplier for Cold / Spruce forest tiles.")]
        [Range(0.2f, 2.5f)] public float coldDensityMultiplier = 1.12f;

        [Tooltip("Density multiplier for Dry / Savanna forest tiles.")]
        [Range(0.2f, 2.5f)] public float dryBiomeDensityMultiplier = 0.72f;

        [Tooltip("Minimum center-to-center spacing between adjacent trees, expressed in tile radii (Poisson-disc threshold).")]
        [Range(0.08f, 0.8f)] public float minTreeSpacingInTileRadii = 0.21f;

        [Tooltip("Minimum spacing multiplier applied to Rainforest trees (lower = tighter overlapping jungle canopy).")]
        [Range(0.5f, 1.5f)] public float rainforestSpacingMultiplier = 0.88f;

        [Tooltip("Minimum spacing multiplier applied to Dry / Savanna trees (higher = slightly more open canopy).")]
        [Range(0.5f, 2f)] public float dryBiomeSpacingMultiplier = 1.18f;

        [Tooltip("Candidate dart-throwing attempts per target tree when packing via Poisson-disc scatter.")]
        [Range(1, 8)] public int candidatesPerTree = 3;

        [Tooltip("Scatter radius around each forest tile center in tile radii (> 1.0 creates organic border bleed so adjacent forest tiles merge into continuous woodlands).")]
        [Range(0.75f, 1.45f)] public float borderBleedRadiusInTileRadii = 1.16f;

        [Tooltip("Extra radial reach into neighboring forest tiles to seamlessly fill seams between adjacent woodland hexes.")]
        [Range(0f, 0.45f)] public float adjacentForestSeamFillStrength = 0.25f;

        [Tooltip("Organic noise strength that feathers outer forest boundaries so edges look natural rather than hexagonal.")]
        [Range(0f, 1f)] public float edgeOrganicNoiseStrength = 0.32f;

        [Tooltip("Internal grove/glade clustering noise strength within dense woodlands.")]
        [Range(0f, 0.8f)] public float groveClusterNoiseStrength = 0.22f;

        [Tooltip("World-space noise frequency controlling organic woodland edges and groves.")]
        [Range(0.1f, 2f)] public float clusterNoiseFrequency = 0.45f;

        [Tooltip("How strongly tree density tapers off near outer non-forest boundaries so woodlands feather out softly instead of stopping abruptly.")]
        [Range(0f, 1f)] public float edgeDensityFalloffStrength = 0.68f;

        [Tooltip("Normalized radial distance (0-1) from an outer forest tile center where perimeter density falloff begins.")]
        [Range(0.15f, 0.85f)] public float edgeFalloffStartRatio = 0.48f;

        [Header("Stray Tree Pruning")]
        [Tooltip("Remove awkward isolated single trees or tiny specks left out in open terrain after scatter and clearance checks.")]
        public bool enableStrayTreePruning = true;

        [Tooltip("Neighbor search radius (in tile radii) used to detect isolated stray trees.")]
        [Range(0.25f, 1.5f)] public float strayTreeCheckRadiusInTileRadii = 0.78f;

        [Tooltip("Minimum nearby trees within Stray Tree Check Radius required to keep a placed tree.")]
        [Range(1, 5)] public int minNeighborsToKeepTree = 2;

        [Header("Cluster Bridging (Connect Nearby Forests)")]
        [Tooltip("Vegetate organic woodland corridors between nearby forest clusters so close clusters merge instead of looking isolated.")]
        public bool enableClusterBridging = true;

        [Tooltip("Maximum center-to-center distance (in tile radii) between two forest tiles to bridge with vegetation (~1.73 = adjacent, ~2.45 = close neighbors without long narrow strips).")]
        [Range(1.5f, 5.5f)] public float clusterBridgeMaxDistanceInTileRadii = 2.45f;

        [Tooltip("Half-width (in tile radii) of the organic wooded corridor scattered between two close forest tiles.")]
        [Range(0.25f, 1.5f)] public float bridgeCorridorHalfWidthInTileRadii = 0.78f;

        [Tooltip("Target tree count scattered along each bridge corridor between close forest clusters (before spacing/clearance checks).")]
        [Range(2, 36)] public int bridgeTreesPerLink = 8;

        [Tooltip("Only draw corridor bridges between forest tiles that share the same dominant biome (prevents clashing strips between Dry and Rainforest).")]
        public bool bridgeOnlyCompatibleBiomes = true;

        [Tooltip("Minimum number of adjacent forest tiles around a non-forest gap tile to fill the gap tile as continuous woodland.")]
        [Range(2, 5)] public int bridgeGapTileMinForestNeighbors = 2;

        [Tooltip("Density multiplier for filling gap tiles nestled between nearby forest clusters.")]
        [Range(0.1f, 1.5f)] public float bridgeGapTileDensityMultiplier = 0.85f;

        [Header("Scale & Rotation Randomization")]
        [Tooltip("Automatically normalizes each prefab's native mesh height to Target Tree Height so multi-meter asset packs match hex scale.")]
        public bool normalizePrefabHeights = true;

        [Tooltip("Target average tree height expressed in tile radii (Civilization VI reference ~0.48-0.60).")]
        [Range(0.12f, 1.5f)] public float targetTreeHeightInTileRadii = 0.54f;

        [Tooltip("Global scale multiplier applied after height normalization (or directly to prefab scale if normalization is disabled).")]
        [Range(0.02f, 3f)] public float globalScaleMultiplier = 1.0f;

        [Tooltip("Per-biome scale multiplier for Rainforest trees.")]
        [Range(0.4f, 2f)] public float rainforestScaleMultiplier = 1.08f;

        [Tooltip("Per-biome scale multiplier for Dry / Savanna trees.")]
        [Range(0.4f, 2f)] public float dryBiomeScaleMultiplier = 0.90f;

        [Tooltip("Per-biome scale multiplier for Cold / Spruce trees.")]
        [Range(0.4f, 2f)] public float coldBiomeScaleMultiplier = 1.05f;

        [Tooltip("Per-biome scale multiplier for Temperate trees.")]
        [Range(0.4f, 2f)] public float temperateScaleMultiplier = 1.0f;

        [Tooltip("Random uniform scale multiplier range (min, max) per tree instance.")]
        public Vector2 scaleVarianceRange = new Vector2(0.76f, 1.26f);

        [Tooltip("Subtle horizontal (X/Z) canopy width multiplier range (min, max) for extra silhouette variety.")]
        public Vector2 canopyWidthVarianceRange = new Vector2(0.88f, 1.14f);

        [Tooltip("Random Y-axis rotation range in degrees (min, max).")]
        public Vector2 rotationYRangeDegrees = new Vector2(0f, 360f);

        [Tooltip("Maximum subtle random tilt angle (degrees) away from vertical for organic posture.")]
        [Range(0f, 15f)] public float maxTiltAngleDegrees = 4.0f;

        [Tooltip("Scale multiplier applied to trees on outer feathered forest edges (smaller border saplings create a natural domed silhouette).")]
        [Range(0.45f, 1.0f)] public float edgeTreeScaleMultiplier = 0.74f;

        [Tooltip("Low-frequency spatial scale variation across groves so pockets of mature and younger trees break up flat canopy tops.")]
        [Range(0f, 0.4f)] public float clusterScaleNoiseStrength = 0.18f;

        [Tooltip("Depth (in tile radii) to sink the tree base into the terrain surface so trunks never float on hills.")]
        [Range(0f, 0.15f)] public float groundSinkOffsetInTileRadii = 0.038f;

        [Header("Forest Floor Grounding & Ambient Occlusion (Shadowless)")]
        [Tooltip("Bake subtle per-vertex canopy ambient occlusion into the terrain mesh underneath placed trees to ground them visually with shadows off (zero runtime draw-call cost).")]
        public bool enableForestFloorAO = true;

        [Tooltip("Radius (in tile radii) around each placed tree over which ground ambient darkening spreads.")]
        [Range(0.2f, 1.5f)] public float forestFloorAORadiusInTileRadii = 0.75f;

        [Tooltip("Accumulation rate controlling how quickly dense tree canopies reach full forest-floor occlusion.")]
        [Range(0.1f, 2.0f)] public float forestFloorAODensityScale = 0.55f;

        [Tooltip("Albedo darkening strength applied to the terrain surface underneath dense tree canopies.")]
        [Range(0f, 0.65f)] public float forestFloorAODarkening = 0.28f;

        [Tooltip("PBR ambient occlusion strength applied to the terrain surface underneath dense tree canopies.")]
        [Range(0f, 1f)] public float forestFloorAOStrength = 0.55f;

        [Tooltip("Subtle shadow tint applied to the shaded woodland floor beneath dense trees.")]
        public Color forestFloorTint = new Color(0.76f, 0.80f, 0.72f, 1f);

        [Header("Terrain & Feature Clearance")]
        [Tooltip("Minimum terrain height above sea level (y = 0) required to place a tree.")]
        [Range(0.01f, 0.35f)] public float minElevationAboveSeaLevel = 0.06f;

        [Tooltip("Clearance radius (in tile radii) kept dry around ocean, coast, and lake shorelines.")]
        [Range(0f, 0.6f)] public float shorelineClearanceInTileRadii = 0.14f;

        [Tooltip("Multiplier applied to river half-width when clearing trees out of river channels.")]
        [Range(1f, 3f)] public float riverClearanceWidthMultiplier = 1.35f;

        [Tooltip("Extra clearance margin (in tile radii) beyond river banks so tree trunks never stand in river water.")]
        [Range(0f, 0.5f)] public float riverExtraClearanceInTileRadii = 0.10f;

        [Tooltip("Maximum terrain slope (degrees) on which trees are allowed to spawn.")]
        [Range(5f, 65f)] public float maxTerrainSlopeDegrees = 34f;

        [Tooltip("Maximum mountain-range mask weight allowed for tree placement.")]
        [Range(0.05f, 1f)] public float maxMountainMaskWeight = 0.34f;

        [Tooltip("Maximum coastal-cliff mask weight allowed on sloped cliff edges.")]
        [Range(0.05f, 1f)] public float maxCoastalCliffMaskWeight = 0.25f;

        [Tooltip("Maximum terrain height above which alpine rock/peaks exclude trees (0 = disabled).")]
        [Range(0f, 4f)] public float maxTreeElevation = 1.45f;

        [Tooltip("Keep trees out of starting location center footprints (in tile radii).")]
        [Range(0f, 1f)] public float startingLocationClearanceInTileRadii = 0.42f;

        [Tooltip("Keep trees slightly clear of resource marker centers (in tile radii, 0 = allow overlap).")]
        [Range(0f, 0.6f)] public float resourceClearanceInTileRadii = 0.24f;

        [Header("NavMesh Obstacle & Movement Integration")]
        [Tooltip("How placed forest trees affect ground unit NavMesh navigation: NavMeshObstacles uses dynamic carving NavMeshObstacle components (supports runtime forest removal), StaticBakeBlock bakes NotWalkable terrain, SlowMovementArea marks a higher-cost walkable area.")]
        public ForestNavMeshMode forestNavMeshMode = ForestNavMeshMode.NavMeshObstacles;

        [Tooltip("NavMesh footprint radius (in tile radii) around each placed tree trunk.")]
        [Range(0.08f, 0.6f)] public float forestNavFootprintRadiusInTileRadii = 0.24f;

        [Tooltip("Cell size (in tile radii) used to merge tightly packed trees into shared carving NavMeshObstacles for smooth performance (0 = 1 NavMeshObstacle per individual tree).")]
        [Range(0f, 1.2f)] public float navObstacleMergeCellSizeInTileRadii = 0.42f;

        [Tooltip("Vertical height of each forest NavMeshObstacle.")]
        [Range(0.5f, 6f)] public float navObstacleHeight = 2.0f;

        [Tooltip("Carve only when stationary (recommended for static/destructible forest obstacles).")]
        public bool navObstacleCarveOnlyStationary = true;

        [Tooltip("Time (seconds) before a newly spawned forest NavMeshObstacle carves into the NavMesh.")]
        [Range(0f, 0.5f)] public float navObstacleTimeToStationary = 0.05f;

        [Tooltip("NavMesh area index used when Forest NavMesh Mode is set to SlowMovementArea.")]
        [Range(0, 31)] public int forestNavAreaIndex = 9;

        [Tooltip("NavMesh pathfinding cost multiplier when Forest NavMesh Mode is set to SlowMovementArea.")]
        [Range(1f, 10f)] public float forestNavAreaCost = 2.5f;

        [Tooltip("Unit speed multiplier inside forests when Forest NavMesh Mode is set to SlowMovementArea.")]
        [Range(0.2f, 1.2f)] public float forestSpeedMultiplier = 0.6f;

        [Header("Performance & GPU Instancing")]
        [Tooltip("Also render GPU-instanced trees in the Editor Scene View during Play Mode.")]
        public bool renderInSceneViewDuringPlayMode = true;
        [Tooltip("Cast shadows from instanced trees (Off recommended for high performance; use Forest Floor AO to ground trees).")]
        public ShadowCastingMode shadowCastingMode = ShadowCastingMode.Off;

        [Tooltip("Receive shadows on instanced trees.")]
        public bool receiveShadows = true;

        [Tooltip("Maximum camera distance to chunk center for rendering LOD0 (most detailed).")]
        [Min(1f)] public float lod0MaxDistance = 26f;

        [Tooltip("Maximum camera distance to chunk center for rendering LOD1.")]
        [Min(2f)] public float lod1MaxDistance = 52f;

        [Tooltip("Maximum camera distance to chunk center for rendering LOD2 (beyond this uses lowest available LOD).")]
        [Min(4f)] public float lod2MaxDistance = 95f;

        [Tooltip("Optional manual LOD override (-1 = automatic distance-based LOD selection).")]
        [Range(-1, 3)] public int forcedLodLevel = -1;

        [Tooltip("Maximum camera distance at which tree chunks are rendered (0 = render all loaded chunks).")]
        [Min(0f)] public float maxRenderDistance = 0f;

        public ForestVegetationSettings Clone()
        {
            var copy = (ForestVegetationSettings)MemberwiseClone();
            copy.rainforestTreePrefabs = CloneArray(rainforestTreePrefabs);
            copy.dryBiomeTreePrefabs = CloneArray(dryBiomeTreePrefabs);
            copy.coldBiomeTreePrefabs = CloneArray(coldBiomeTreePrefabs);
            copy.temperateTreePrefabs = CloneArray(temperateTreePrefabs);
            return copy;
        }

        public bool HasAnyPrefabsAssigned()
        {
            return HasValidEntry(rainforestTreePrefabs) ||
                   HasValidEntry(dryBiomeTreePrefabs) ||
                   HasValidEntry(coldBiomeTreePrefabs) ||
                   HasValidEntry(temperateTreePrefabs);
        }

        public GameObject[] GetPrefabsForBiome(ForestBiomeCategory biome)
        {
            switch (biome)
            {
                case ForestBiomeCategory.Rainforest:
                    return rainforestTreePrefabs;
                case ForestBiomeCategory.Dry:
                    return dryBiomeTreePrefabs;
                case ForestBiomeCategory.Cold:
                    return coldBiomeTreePrefabs;
                default:
                    return temperateTreePrefabs;
            }
        }

        private static GameObject[] CloneArray(GameObject[] source)
        {
            if (source == null || source.Length == 0)
                return Array.Empty<GameObject>();

            var copy = new GameObject[source.Length];
            Array.Copy(source, copy, source.Length);
            return copy;
        }

        private static bool HasValidEntry(GameObject[] prefabs)
        {
            if (prefabs == null)
                return false;

            for (int i = 0; i < prefabs.Length; i++)
            {
                if (prefabs[i] != null)
                    return true;
            }

            return false;
        }
    }

    [CreateAssetMenu(
        fileName = "ForestVegetationConfig",
        menuName = "Terra Incognita/Forest Vegetation Config")]
    public sealed class ForestVegetationConfig : ScriptableObject
    {
        public ForestVegetationSettings settings = new ForestVegetationSettings();
    }
}

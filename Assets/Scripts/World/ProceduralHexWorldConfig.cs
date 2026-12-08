using UnityEngine;

namespace TerraIncognita.World
{
    [CreateAssetMenu(
        fileName = "ProceduralHexWorldConfig",
        menuName = "Terra Incognita/Procedural Hex World Config")]
    public sealed class ProceduralHexWorldConfig : ScriptableObject
    {
        [Header("Organic Landmass Noise & Coastlines")]
        [Range(0f, 16f)] public float landDomainWarpStrength = 6.5f;
        [Range(0f, 0.45f)] public float coastDetailStrength = 0.16f;
        [Range(0.5f, 0.9f)] public float broadNoiseWeight = 0.72f;
        [Range(0.1f, 0.5f)] public float minimumHemisphereLandShare = 0.3f;
        [Range(0.1f, 1.5f)] public float maximumHemisphereLandScoreBias = 0.8f;

        [Header("Isthmus Separation (Continents, Small Continents, Archipelago)")]
        public bool enableIsthmusSeparation = true;
        [Range(1, 6)] public int narrowConnectionMaxDistanceToWater = 3;
        [Range(1, 4)] public int archipelagoNarrowConnectionMaxDistanceToWater = 2;
        [Range(2, 30)] public int isthmusMinimumCoreTiles = 6;
        [Range(0, 3)] public int isthmusChannelExpansionPasses = 1;
        [Range(0f, 0.6f)] public float isthmusCoastNoiseStrength = 0.22f;
        public bool removePinchPointBridges = true;

        [Header("Continents")]
        [Range(2, 8)] public int continentsNoiseCycles = 3;
        [Range(0.42f, 0.62f)] public float continentsLandThreshold = 0.53f;
        [Range(2, 6)] public int continentsMinMajorCount = 2;
        [Range(0.08f, 0.35f)] public float continentsMajorMinShare = 0.15f;
        [Range(0.35f, 0.75f)] public float continentsMaxDominantShare = 0.60f;
        [Range(1, 64)] public int continentsGenerationAttempts = 28;

        [Header("Small Continents (Organic Variation)")]
        [Range(3, 10)] public int smallContinentsNoiseCycles = 5;
        [Range(0.45f, 0.62f)] public float smallContinentsLandThreshold = 0.535f;
        [Range(3, 8)] public int smallContinentsMinMajorCount = 4;
        [Range(0.05f, 0.2f)] public float smallContinentsMajorMinShare = 0.085f;
        [Range(0.22f, 0.55f)] public float smallContinentsMaxDominantShare = 0.38f;
        [Range(1, 64)] public int smallContinentsGenerationAttempts = 36;
        [Range(0f, 0.3f)] public float smallContinentsHumidityBoost = 0.06f;
        [Range(2, 8)] public int smallContinentsClimateNoiseCycles = 4;

        [Header("Archipelago")]
        [Range(0.03f, 0.2f)] public float archipelagoMaxIslandShare = 0.12f;
        [Range(0.45f, 0.65f)] public float archipelagoLandThreshold = 0.53f;
        [Range(4, 12)] public int archipelagoNoiseCycles = 8;
        [Range(1, 64)] public int archipelagoGenerationAttempts = 16;

        [Header("Pangaea (Organic Supercontinent)")]
        [Range(2, 6)] public int pangaeaNoiseCycles = 3;
        [Range(0.42f, 0.60f)] public float pangaeaLandThreshold = 0.5f;
        [Range(0.6f, 1.5f)] public float pangaeaContinentScale = 1f;
        [Range(0f, 0.8f)] public float pangaeaCoastIrregularity = 0.32f;
        [Range(0.2f, 0.8f)] public float pangaeaNoiseInfluence = 0.54f;
        [Range(2, 5)] public int pangaeaLobeCount = 3;
        [Range(0f, 0.8f)] public float pangaeaGulfStrength = 0.38f;
        [Range(0f, 0.25f)] public float pangaeaPolarMargin = 0f;
        [Range(0.2f, 0.5f)] public float pangaeaMinLandCoverage = 0.34f;
        [Range(0.35f, 0.75f)] public float pangaeaMaxLandCoverage = 0.56f;
        [Range(0.55f, 0.95f)] public float pangaeaMinDominantShare = 0.74f;
        [Range(0.75f, 1f)] public float pangaeaMaxDominantShare = 1f;
        [Range(1f, 3f)] public float pangaeaMinShapeIrregularity = 1.65f;
        [Range(1, 64)] public int pangaeaGenerationAttempts = 24;

        [Header("Rivers & Meandering")]
        [Range(0.01f, 0.12f)] public float riverHeadwaterHalfWidth = 0.032f;
        [Range(0.04f, 0.25f)] public float riverMouthHalfWidth = 0.115f;
        [Range(0.5f, 1.8f)] public float riverMouthWidthScale = 1.35f;
        [Range(2, 5)] public int riverArcMinimumTileSpan = 2;
        [Range(3, 7)] public int riverArcMaximumTileSpan = 4;
        [Range(5f, 45f)] public float riverMinimumBendAngle = 22f;
        [Range(45f, 120f)] public float riverMaximumBendAngle = 85f;
        [Range(1f, 20f)] public float riverBendSearchStepDegrees = 8f;
        [Range(0, 3)] public int riverCornerSmoothingPasses = 2;
        [Range(0.2f, 1.2f)] public float riverMouthExtensionInTileRadii = 0.65f;
        [Min(0f)] public float riverLandSurfaceOffset = 0.032f;
        [Min(0f)] public float riverWaterSurfaceOffset = 0.018f;
        [Range(0f, 0.2f)] public float riverbedCarveDepth = 0.035f;
        [Range(0f, 3f)] public float riverFlowSpeed = 0.85f;
        public bool enableTributaries = true;
        [Range(0f, 1f)] public float tributaryDensity = 0.65f;

        [Header("Mountain Ranges")]
        public bool enableMountainRanges = true;
        [Range(0, 24)] public int mountainRangeCount = 8;
        [Range(3, 28)] public int mountainRangeMinLength = 6;
        [Range(5, 40)] public int mountainRangeMaxLength = 16;
        [Range(0.75f, 4f)] public float mountainRangeWidthInTiles = 1.65f;
        [Range(0.4f, 4f)] public float mountainRangeHeight = 1.95f;
        [Range(1f, 4f)] public float mountainRangeRidgeSharpness = 2.1f;
        [Range(0f, 1f)] public float mountainRangeCurvature = 0.58f;
        [Range(0f, 8f)] public float mountainRangeWarpStrength = 2.8f;
        [Range(0f, 0.6f)] public float mountainRangeBranchChance = 0.28f;
        [Range(0, 4)] public int mountainRangeCoastMargin = 1;
        [Range(0.25f, 0.85f)] public float mountainRangeTileThreshold = 0.45f;
        [Range(0.15f, 0.6f)] public float mountainFoothillThreshold = 0.22f;

        [Header("Canyons & Mountain Passes")]
        public bool enableCanyonPasses = true;
        [Range(0, 5)] public int maxPassesPerRange = 2;
        [Range(0f, 1f)] public float canyonPassFrequency = 0.7f;
        [Range(0.6f, 3f)] public float canyonPassWidthInTiles = 1.15f;
        [Range(0.15f, 1.2f)] public float canyonPassFloorHeight = 0.48f;
        [Range(0.2f, 1f)] public float canyonPassCarveStrength = 0.88f;
        public bool ensureLandmassConnectivity = true;
        [Range(2, 40)] public int minRegionTilesForAutoPass = 6;

        [Header("Coastal Cliffs")]
        public bool enableCoastalCliffs = true;
        [Range(0f, 1f)] public float coastalCliffCoverage = 0.36f;
        [Range(2, 16)] public int coastalCliffNoiseCycles = 7;
        [Range(0.15f, 1.6f)] public float coastalCliffHeight = 0.62f;
        [Range(1.2f, 6f)] public float coastalCliffSteepness = 3.2f;
        public bool excludeCliffsNearRiverMouths = true;
        public bool excludeCliffsNearFords = true;

        [Header("Polar Glaciers (Floating Ocean Icebergs)")]
        public bool enablePolarGlaciers = true;
        [Range(0.68f, 0.96f)] public float polarGlacierLatitudeStart = 0.85f;
        [Range(0f, 0.14f)] public float polarGlacierEdgeNoiseStrength = 0.055f;
        [Range(0.1f, 1f)] public float polarGlacierDensity = 0.72f;
        [Range(0.3f, 2.5f)] public float polarGlacierHeight = 0.95f;
        [Range(0.35f, 1.5f)] public float polarIcebergScale = 0.85f;
        [Range(0.02f, 0.14f)] public float polarGlacierTransitionWidth = 0.045f;
        public bool polarGlaciersWalkable = false;

        [Header("Plateaus & Basins")]
        public bool enablePlateausAndBasins = true;
        [Range(2, 12)] public int landformNoiseCycles = 4;
        [Range(0.55f, 0.9f)] public float plateauThreshold = 0.68f;
        [Range(0.15f, 1.4f)] public float plateauHeight = 0.58f;
        [Range(1f, 6f)] public float plateauEdgeSharpness = 2.6f;
        [Range(0.1f, 0.45f)] public float basinThreshold = 0.32f;
        [Range(0.05f, 0.6f)] public float basinDepth = 0.24f;
        [Range(0.05f, 0.4f)] public float basinMinElevation = 0.12f;
        [Range(0f, 0.35f)] public float basinHumidityBoost = 0.16f;

        [Header("Wetlands & Marshes")]
        public bool enableWetlands = true;
        [Range(0f, 1f)] public float wetlandDensity = 0.42f;
        [Range(0f, 1f)] public float wetlandRiverAffinity = 0.72f;
        [Range(0.3f, 0.85f)] public float wetlandMinHumidity = 0.52f;
        [Range(0.2f, 1.2f)] public float wetlandMaxElevation = 0.62f;
        [Range(0f, 0.35f)] public float wetlandFlattenHeight = 0.16f;

        [Header("Fords & Shallows")]
        public bool enableFordsAndShallows = true;
        [Range(0f, 1f)] public float coastalShallowsDensity = 0.32f;
        [Range(1, 3)] public int maxShallowBridgeWidth = 2;
        [Range(0.01f, 0.16f)] public float fordShallowHeight = 0.045f;
        [Range(2, 12)] public int riverFordSpacing = 4;
        public bool riversRequireFords = false;

        [Header("NavMesh Movement Integration")]
        public bool autoBuildNavMesh = true;
        public bool generateTerrainColliders = true;
        [Range(0f, 3f)] public float navMeshRebuildDelay = 0.35f;
        public bool overrideNavMeshBuildSettings = true;
        [Range(0.05f, 1.5f)] public float navMeshAgentRadius = 0.15f;
        [Range(0.5f, 4f)] public float navMeshAgentHeight = 1.8f;
        [Range(10f, 70f)] public float navMeshMaxWalkableSlope = 55f;
        [Range(0.1f, 1.5f)] public float navMeshMaxStepHeight = 0.85f;
        [Range(0.04f, 0.25f)] public float navMeshVoxelSize = 0.08f;
        [Range(-0.1f, 0.3f)] public float walkableSeaLevel = 0f;
        [Range(1.2f, 4.5f)] public float mountainObstacleMinHeight = 2.25f;
        [Range(20f, 75f)] public float mountainObstacleSlope = 52f;
        [Range(0.2f, 0.9f)] public float mountainNavObstacleThreshold = 0.42f;
        [Range(20f, 75f)] public float coastalCliffNavSlope = 48f;
        [Range(0.2f, 0.9f)] public float canyonPassNavThreshold = 0.32f;
        [Range(0.2f, 0.9f)] public float wetlandNavThreshold = 0.35f;
        public bool bakeFordNavArea = false;
        [Range(0.2f, 0.9f)] public float fordNavThreshold = 0.32f;
        [Range(0.2f, 0.9f)] public float polarGlacierNavThreshold = 0.4f;
        [Range(0.5f, 2f)] public float riverNavWidthMultiplier = 1.05f;
        [Range(0.03f, 0.3f)] public float riverNavMinHalfWidth = 0.08f;
        public bool applyNavMeshAreaCosts = true;
        [Range(0, 31)] public int wetlandNavAreaIndex = 3;
        [Range(1f, 10f)] public float wetlandNavAreaCost = 2.5f;
        [Range(0, 31)] public int fordNavAreaIndex = 4;
        [Range(1f, 10f)] public float fordNavAreaCost = 1.6f;
        [Range(0, 31)] public int mountainPassNavAreaIndex = 5;
        [Range(1f, 10f)] public float mountainPassNavAreaCost = 1.3f;
        [Range(0, 31)] public int polarIceNavAreaIndex = 6;
        [Range(1f, 10f)] public float polarIceNavAreaCost = 3.0f;
        [Range(0, 31)] public int riverNavAreaIndex = 7;
        [Range(1f, 10f)] public float riverNavAreaCost = 2.2f;
        [Range(0, 31)] public int waterNavAreaIndex = 8;
        [Range(1f, 10f)] public float waterNavAreaCost = 1.0f;

        [Header("Unit Terrain Speed Multipliers")]
        [Range(0.2f, 1.2f)] public float wetlandSpeedMultiplier = 0.55f;
        [Range(0.2f, 1.2f)] public float fordSpeedMultiplier = 0.75f;
        [Range(0.2f, 1.2f)] public float mountainPassSpeedMultiplier = 0.9f;
        [Range(0.2f, 1.2f)] public float polarIceSpeedMultiplier = 0.5f;
        [Range(0.2f, 1.2f)] public float riverSpeedMultiplier = 0.6f;
        [Range(0.2f, 1.5f)] public float waterSpeedMultiplier = 1.0f;
    }
}

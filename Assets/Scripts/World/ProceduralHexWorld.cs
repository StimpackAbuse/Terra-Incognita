using System;
using System.Collections.Generic;
using TerraIncognita.Core;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace TerraIncognita.World
{
    public enum ProceduralHexMapSize
    {
        Tiny,
        Small,
        Standard,
        Large,
        Huge
    }

    public enum ProceduralHexMapType
    {
        Continents,
        Pangaea,
        SmallContinents,
        Archipelago
    }

    public enum ProceduralHexTerrain
    {
        DeepOcean,
        Coast,
        Grassland,
        Plains,
        Desert,
        Tundra,
        Snow,
        Hills,
        Mountain,
        Lake,
        Glacier,
        Plateau,
        Basin,
        CanyonPass,
        CoastalCliff,
        Shallows
    }

    public enum ProceduralHexFeature
    {
        None,
        Forest,
        Jungle,
        Marsh,
        Oasis,
        Ford
    }

    public enum ProceduralHexResource
    {
        None,
        Bonus,
        Strategic,
        Luxury,
        Marine
    }

    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed partial class ProceduralHexWorld : MonoBehaviour
    {
        private static readonly int WorldWidthProperty = Shader.PropertyToID("_WorldWidth");
        private static readonly int BiomeBlendWidthProperty = Shader.PropertyToID("_BiomeBlendWidth");
        private static readonly int ClimateBiomeBlendWidthProperty = Shader.PropertyToID("_ClimateBiomeBlendWidth");
        private static readonly int BiomeBoundaryNoiseScaleProperty = Shader.PropertyToID("_BiomeBoundaryNoiseScale");
        private static readonly int BiomeBoundaryNoiseStrengthProperty = Shader.PropertyToID("_BiomeBoundaryNoiseStrength");
        private static readonly int SlopeStartProperty = Shader.PropertyToID("_SlopeStart");
        private static readonly int SlopeEndProperty = Shader.PropertyToID("_SlopeEnd");
        private static readonly int RockHeightStartProperty = Shader.PropertyToID("_RockHeightStart");
        private static readonly int RockHeightBlendProperty = Shader.PropertyToID("_RockHeightBlend");
        private static readonly int AlpineHeightStartProperty = Shader.PropertyToID("_AlpineHeightStart");
        private static readonly int AlpineHeightBlendProperty = Shader.PropertyToID("_AlpineHeightBlend");
        private static readonly int MountainRidgeStartProperty = Shader.PropertyToID("_MountainRidgeStart");
        private static readonly int HillRidgeStartProperty = Shader.PropertyToID("_HillRidgeStart");
        private static readonly int SnowHeightProperty = Shader.PropertyToID("_SnowHeight");
        private static readonly int SnowHeightFadeProperty = Shader.PropertyToID("_SnowHeightFade");
        private static readonly int SnowTempStartProperty = Shader.PropertyToID("_SnowTempStart");
        private static readonly int SnowTempEndProperty = Shader.PropertyToID("_SnowTempEnd");
        private static readonly int CoastalSnowSuppressionProperty = Shader.PropertyToID("_CoastalSnowSuppression");
        private static readonly int RiverbankBlendStrengthProperty = Shader.PropertyToID("_RiverbankBlendStrength");
        private static readonly int ShoreBlendProperty = Shader.PropertyToID("_ShoreBlend");
        private static readonly int CoastalCliffBaseColorProperty = Shader.PropertyToID("_CoastalCliffBaseColor");
        private static readonly int CoastalCliffHighlightColorProperty = Shader.PropertyToID("_CoastalCliffHighlightColor");
        private static readonly int CoastalCliffCreviceColorProperty = Shader.PropertyToID("_CoastalCliffCreviceColor");
        private static readonly int CoastalCliffSlopeStartProperty = Shader.PropertyToID("_CoastalCliffSlopeStart");
        private static readonly int CoastalCliffSlopeEndProperty = Shader.PropertyToID("_CoastalCliffSlopeEnd");
        private static readonly int CoastalCliffStrataScaleProperty = Shader.PropertyToID("_CoastalCliffStrataScale");
        private static readonly int CoastalCliffWetHeightProperty = Shader.PropertyToID("_CoastalCliffWetHeight");
        private static readonly int ForestFloorAODarkeningProperty = Shader.PropertyToID("_ForestFloorAODarkening");
        private static readonly int ForestFloorAOStrengthProperty = Shader.PropertyToID("_ForestFloorAOStrength");
        private static readonly int ForestFloorTintProperty = Shader.PropertyToID("_ForestFloorTint");
        private static readonly int OverlayOpacityProperty = Shader.PropertyToID("_Opacity");
        private static readonly int OverlayFadeStartProperty = Shader.PropertyToID("_DistanceFadeStart");
        private static readonly int OverlayFadeEndProperty = Shader.PropertyToID("_DistanceFadeEnd");

        [Header("Map")]
        [SerializeField] private ProceduralHexWorldConfig worldConfig;
        [SerializeField] private ProceduralHexMapSize mapSize = ProceduralHexMapSize.Standard;
        [SerializeField] private ProceduralHexMapType mapType = ProceduralHexMapType.Continents;
        [SerializeField] private int seed = 13579;
        [SerializeField, Min(1)] private int playerCount = 6;

        [Header("Organic Landmass Noise & Coastlines")]
        [SerializeField, Range(0f, 16f)] private float landDomainWarpStrength = 6.5f;
        [SerializeField, Range(0f, 0.45f)] private float coastDetailStrength = 0.16f;
        [SerializeField, Range(0.5f, 0.9f)] private float broadNoiseWeight = 0.72f;
        [SerializeField, Range(0.1f, 0.5f)] private float minimumHemisphereLandShare = 0.3f;
        [SerializeField, Range(0.1f, 1.5f)] private float maximumHemisphereLandScoreBias = 0.8f;

        [Header("Isthmus Separation (Continents, Small Continents, Archipelago)")]
        [SerializeField] private bool enableIsthmusSeparation = true;
        [SerializeField, Range(1, 6)] private int narrowConnectionMaxDistanceToWater = 3;
        [SerializeField, Range(1, 4)] private int archipelagoNarrowConnectionMaxDistanceToWater = 2;
        [SerializeField, Range(2, 30)] private int isthmusMinimumCoreTiles = 6;
        [SerializeField, Range(0, 3)] private int isthmusChannelExpansionPasses = 0;
        [SerializeField, Range(0f, 0.6f)] private float isthmusCoastNoiseStrength = 0.34f;
        [SerializeField] private bool removePinchPointBridges = true;

        [Header("Continents")]
        [SerializeField, Range(2, 8)] private int continentsNoiseCycles = 3;
        [SerializeField, Range(0.42f, 0.62f)] private float continentsLandThreshold = 0.53f;
        [SerializeField, Range(2, 6)] private int continentsMinMajorCount = 2;
        [SerializeField, Range(0.08f, 0.35f)] private float continentsMajorMinShare = 0.15f;
        [SerializeField, Range(0.35f, 0.75f)] private float continentsMaxDominantShare = 0.60f;
        [SerializeField, Range(1, 64)] private int continentsGenerationAttempts = 28;

        [Header("Small Continents (Organic Variation)")]
        [SerializeField, Range(3, 10)] private int smallContinentsNoiseCycles = 5;
        [SerializeField, Range(0.45f, 0.62f)] private float smallContinentsLandThreshold = 0.535f;
        [SerializeField, Range(3, 8)] private int smallContinentsMinMajorCount = 4;
        [SerializeField, Range(0.05f, 0.2f)] private float smallContinentsMajorMinShare = 0.085f;
        [SerializeField, Range(0.22f, 0.55f)] private float smallContinentsMaxDominantShare = 0.38f;
        [SerializeField, Range(1, 64)] private int smallContinentsGenerationAttempts = 36;
        [SerializeField, Range(0f, 0.3f)] private float smallContinentsHumidityBoost = 0.06f;
        [SerializeField, Range(2, 8)] private int smallContinentsClimateNoiseCycles = 4;

        [Header("Archipelago")]
        [SerializeField, Range(0.03f, 0.2f)] private float archipelagoMaxIslandShare = 0.12f;
        [SerializeField, Range(0.45f, 0.65f)] private float archipelagoLandThreshold = 0.53f;
        [SerializeField, Range(4, 12)] private int archipelagoNoiseCycles = 8;
        [SerializeField, Range(1, 64)] private int archipelagoGenerationAttempts = 16;

        [Header("Pangaea (Organic Supercontinent)")]
        [SerializeField, Range(2, 6)] private int pangaeaNoiseCycles = 3;
        [SerializeField, Range(0.42f, 0.60f)] private float pangaeaLandThreshold = 0.5f;
        [SerializeField, Range(0.6f, 1.5f)] private float pangaeaContinentScale = 1f;
        [SerializeField, Range(0f, 0.8f)] private float pangaeaCoastIrregularity = 0.32f;
        [SerializeField, Range(0.2f, 0.8f)] private float pangaeaNoiseInfluence = 0.54f;
        [SerializeField, Range(2, 5)] private int pangaeaLobeCount = 3;
        [SerializeField, Range(0f, 0.8f)] private float pangaeaGulfStrength = 0.38f;
        [SerializeField, Range(0f, 0.25f)] private float pangaeaPolarMargin = 0f;
        [SerializeField, Range(0.2f, 0.5f)] private float pangaeaMinLandCoverage = 0.34f;
        [SerializeField, Range(0.35f, 0.75f)] private float pangaeaMaxLandCoverage = 0.56f;
        [SerializeField, Range(0.55f, 0.95f)] private float pangaeaMinDominantShare = 0.74f;
        [SerializeField, Range(0.75f, 1f)] private float pangaeaMaxDominantShare = 1f;
        [SerializeField, Range(1f, 3f)] private float pangaeaMinShapeIrregularity = 1.65f;
        [SerializeField, Range(1, 64)] private int pangaeaGenerationAttempts = 24;

        [Header("Display")]
        [SerializeField, Min(0.25f)] private float tileRadius = 1f;
        [SerializeField, Range(2, 10)] private int renderSubdivisions = 5;
        [SerializeField] private bool generateOnStart = true;
        [SerializeField] private Material terrainMaterial;
        [SerializeField] private Material oceanMaterial;

        [Header("Biome Region Boundaries")]
        [SerializeField, Min(0f)] private float biomeDomainWarpStrength = 14f;
        [SerializeField, Range(0f, 1f)] private float hexNeighborInfluence = 0.3f;
        [SerializeField, Range(0.6f, 2f)] private float hexBlendRadiusInTileRadii = 1.25f;

        [Header("Shader Biome & Elevation Blending")]
        [SerializeField] private bool overrideMaterialBlendSettings = true;
        [SerializeField, Range(0.01f, 0.5f)] private float biomeBlendWidth = 0.24f;
        [SerializeField, Range(0.1f, 0.8f)] private float climateBiomeBlendWidth = 0.22f;
        [SerializeField, Min(0.5f)] private float biomeBoundaryNoiseScale = 18f;
        [SerializeField, Range(0f, 0.5f)] private float biomeBoundaryNoiseStrength = 0.36f;
        [SerializeField, Range(0f, 1f)] private float slopeStart = 0.04f;
        [SerializeField, Range(0f, 1f)] private float slopeEnd = 0.18f;
        [SerializeField, Min(0f)] private float rockHeightStart = 0.95f;
        [SerializeField, Min(0.05f)] private float rockHeightBlend = 0.45f;
        [SerializeField, Min(0f)] private float alpineHeightStart = 0.72f;
        [SerializeField, Min(0.05f)] private float alpineHeightBlend = 0.38f;
        [SerializeField, Range(0f, 1f)] private float mountainRidgeStart = 0.74f;
        [SerializeField, Range(0f, 1f)] private float hillRidgeStart = 0.6f;
        [SerializeField, Min(0f)] private float snowHeight = 1.48f;
        [SerializeField, Min(0.05f)] private float snowHeightFade = 0.55f;
        [SerializeField, Range(0f, 1f)] private float snowTempStart = 0.18f;
        [SerializeField, Range(0f, 1f)] private float snowTempEnd = 0.30f;
        [SerializeField, Range(0f, 1f)] private float coastalSnowSuppression = 0.85f;
        [SerializeField, Range(0f, 1f)] private float riverbankBlendStrength = 0f;
        [SerializeField, Range(0f, 1f)] private float shoreBlend = 0.85f;

        [Header("Hex Grid Overlay")]
        [SerializeField] private bool showHexGridOverlay = true;
        [SerializeField] private Material hexBoundaryMaterial;
        [SerializeField] private Color hexBoundaryColor = new Color(0.18f, 0.25f, 0.2f, 0.2f);
        [SerializeField, Range(0f, 1f)] private float hexBoundaryOpacity = 0.85f;
        [SerializeField, Range(0.001f, 0.02f)] private float hexBoundaryLineWidth = 0.005f;
        [SerializeField, Range(0f, 0.1f)] private float hexBoundaryDistortion = 0.03f;
        [SerializeField, Min(1f)] private float hexBoundaryFadeStart = 45f;
        [SerializeField, Min(2f)] private float hexBoundaryFadeEnd = 140f;

        [Header("Riverbank Blending")]
        [SerializeField, Range(0.005f, 0.2f)] private float riverbankWidthInTileRadii = 0.01f;

        [Header("Rivers & Hydrology")]
        [SerializeField] private Material riverMaterial;
        [SerializeField] private Color riverDeepColor = new Color(0.08f, 0.36f, 0.58f, 0.92f);
        [SerializeField] private Color riverShallowColor = new Color(0.16f, 0.54f, 0.76f, 0.78f);
        [SerializeField, Range(0.01f, 0.12f)] private float riverHeadwaterHalfWidth = 0.032f;
        [SerializeField, Range(0.04f, 0.25f)] private float riverMouthHalfWidth = 0.115f;
        [SerializeField, Range(0f, 0.6f)] private float riverMeanderAmplitude = 0.28f;
        [SerializeField, Range(0.4f, 3f)] private float riverMeanderFrequency = 1.45f;
        [SerializeField, Range(0f, 0.2f)] private float riverbedCarveDepth = 0.035f;
        [SerializeField, Range(0f, 3f)] private float riverFlowSpeed = 0.85f;
        [SerializeField, Range(2, 5)] private int riverArcMinimumTileSpan = 2;
        [SerializeField, Range(3, 7)] private int riverArcMaximumTileSpan = 4;
        [SerializeField, Range(5f, 45f)] private float riverMinimumBendAngle = 25f;
        [SerializeField, Range(45f, 120f)] private float riverMaximumBendAngle = 90f;
        [SerializeField, Range(1f, 20f)] private float riverBendSearchStepDegrees = 10f;
        [SerializeField, Range(0, 3)] private int riverCornerSmoothingPasses = 2;
        [SerializeField, Range(0.1f, 1.2f)] private float riverMouthExtensionInTileRadii = 0.65f;
        [SerializeField, Min(0f)] private float riverLandSurfaceOffset = 0.032f;
        [SerializeField, Min(0f)] private float riverWaterSurfaceOffset = 0.018f;
        [SerializeField, Range(2, 12)] private int riverSplineSubdivisions = 4;
        [SerializeField, Range(0.15f, 0.8f)] private float riverSplineSampleSpacingInTileRadii = 0.4f;
        [SerializeField, Range(0.05f, 0.25f)] private float riverArcSampleSpacingInTileRadii = 0.12f;
        [SerializeField, Range(1, 24)] private int riverArcSearchAttempts = 10;
        [SerializeField, Range(0.1f, 1f)] private float riverSplineTangentScaleStrong = 0.5f;
        [SerializeField, Range(0.1f, 0.8f)] private float riverSplineTangentScaleMedium = 0.35f;
        [SerializeField, Range(0.05f, 0.6f)] private float riverSplineTangentScaleSoft = 0.2f;
        [SerializeField, Range(0.5f, 1.8f)] private float riverMouthWidthScale = 1.35f;
        [SerializeField, Range(2, 14)] private int initialRiverSourceSpacing = 6;
        [SerializeField, Range(1, 8)] private int minimumRiverSourceSpacing = 2;
        [SerializeField, Range(1, 8)] private int minimumRiverPathSpacing = 2;
        [SerializeField, Range(1, 10)] private int minimumRiverConfluenceDistanceFromSource = 4;
        [SerializeField, Range(2, 16)] private int continentsInitialRiverSourceSpacing = 8;
        [SerializeField, Range(1, 10)] private int continentsMinimumRiverSourceSpacing = 4;
        [SerializeField, Range(1, 10)] private int continentsMinimumRiverPathSpacing = 3;
        [SerializeField] private bool enableTributaries = true;
        [SerializeField, Range(0f, 1f)] private float tributaryDensity = 0.65f;

        [Header("Mountain Ranges")]
        [SerializeField] private bool enableMountainRanges = true;
        [SerializeField, Range(0, 24)] private int mountainRangeCount = 8;
        [SerializeField, Range(3, 28)] private int mountainRangeMinLength = 6;
        [SerializeField, Range(5, 40)] private int mountainRangeMaxLength = 16;
        [SerializeField, Range(0.75f, 4f)] private float mountainRangeWidthInTiles = 1.65f;
        [SerializeField, Range(0.4f, 4f)] private float mountainRangeHeight = 1.95f;
        [SerializeField, Range(1f, 4f)] private float mountainRangeRidgeSharpness = 2.1f;
        [SerializeField, Range(0f, 1f)] private float mountainRangeCurvature = 0.58f;
        [SerializeField, Range(0f, 8f)] private float mountainRangeWarpStrength = 2.8f;
        [SerializeField, Range(0f, 0.6f)] private float mountainRangeBranchChance = 0.28f;
        [SerializeField, Range(0, 4)] private int mountainRangeCoastMargin = 1;
        [SerializeField, Range(1, 5)] private int mountainRangeRiverMargin = 2;
        [SerializeField, Range(0.25f, 0.85f)] private float mountainRangeTileThreshold = 0.45f;
        [SerializeField, Range(0.15f, 0.6f)] private float mountainFoothillThreshold = 0.22f;

        [Header("Canyons & Mountain Passes")]
        [SerializeField] private bool enableCanyonPasses = true;
        [SerializeField, Range(0, 5)] private int maxPassesPerRange = 2;
        [SerializeField, Range(0f, 1f)] private float canyonPassFrequency = 0.7f;
        [SerializeField, Range(0.6f, 3f)] private float canyonPassWidthInTiles = 1.15f;
        [SerializeField, Range(0.15f, 1.2f)] private float canyonPassFloorHeight = 0.48f;
        [SerializeField, Range(0.2f, 1f)] private float canyonPassCarveStrength = 0.88f;
        [SerializeField] private bool ensureLandmassConnectivity = true;
        [SerializeField, Range(2, 40)] private int minRegionTilesForAutoPass = 6;

        [Header("Coastal Generation & Cliffs")]
        [SerializeField] private CoastalGenerationConfig coastalConfig;
        [SerializeField] private CoastalGenerationSettings coastalSettings = new CoastalGenerationSettings();

        [Header("Forest Vegetation")]
        [SerializeField] private ForestVegetationConfig forestConfig;
        [SerializeField] private ForestVegetationSettings forestSettings = new ForestVegetationSettings();

        [Header("Polar Glaciers (Floating Ocean Icebergs)")]
        [SerializeField] private bool enablePolarGlaciers = true;
        [SerializeField, Range(0.68f, 0.96f)] private float polarGlacierLatitudeStart = 0.85f;
        [SerializeField, Range(0f, 0.14f)] private float polarGlacierEdgeNoiseStrength = 0.055f;
        [SerializeField, Range(0.1f, 1f)] private float polarGlacierDensity = 0.72f;
        [SerializeField, Range(0.3f, 2.5f)] private float polarGlacierHeight = 0.95f;
        [SerializeField, Range(0.35f, 1.5f)] private float polarIcebergScale = 0.85f;
        [SerializeField, Range(0.02f, 0.14f)] private float polarGlacierTransitionWidth = 0.045f;
        [SerializeField] private Color polarGlacierColor = new Color(0.82f, 0.93f, 0.99f, 1f);
        [SerializeField] private bool polarGlaciersWalkable = false;

        [Header("Plateaus & Basins")]
        [SerializeField] private bool enablePlateausAndBasins = true;
        [SerializeField, Range(2, 12)] private int landformNoiseCycles = 4;
        [SerializeField, Range(0.55f, 0.9f)] private float plateauThreshold = 0.68f;
        [SerializeField, Range(0.15f, 1.4f)] private float plateauHeight = 0.58f;
        [SerializeField, Range(1f, 6f)] private float plateauEdgeSharpness = 2.6f;
        [SerializeField, Range(0.1f, 0.45f)] private float basinThreshold = 0.32f;
        [SerializeField, Range(0.05f, 0.6f)] private float basinDepth = 0.24f;
        [SerializeField, Range(0.05f, 0.4f)] private float basinMinElevation = 0.12f;
        [SerializeField, Range(0f, 0.35f)] private float basinHumidityBoost = 0.16f;

        [Header("Wetlands & Marshes")]
        [SerializeField] private bool enableWetlands = true;
        [SerializeField, Range(0f, 1f)] private float wetlandDensity = 0.42f;
        [SerializeField, Range(0f, 1f)] private float wetlandRiverAffinity = 0.72f;
        [SerializeField, Range(0.3f, 0.85f)] private float wetlandMinHumidity = 0.52f;
        [SerializeField, Range(0.2f, 1.2f)] private float wetlandMaxElevation = 0.62f;
        [SerializeField, Range(0f, 0.35f)] private float wetlandFlattenHeight = 0.16f;

        [Header("Fords & Shallows")]
        [SerializeField] private bool enableFordsAndShallows = true;
        [SerializeField, Range(0f, 1f)] private float coastalShallowsDensity = 0.32f;
        [SerializeField, Range(1, 3)] private int maxShallowBridgeWidth = 2;
        [SerializeField, Range(0.01f, 0.16f)] private float fordShallowHeight = 0.045f;
        [SerializeField, Range(2, 12)] private int riverFordSpacing = 4;
        [SerializeField] private bool riversRequireFords = false;

        [Header("NavMesh Movement Integration")]
        [SerializeField] private bool autoBuildNavMesh = true;
        [SerializeField] private bool generateTerrainColliders = true;
        [SerializeField, Range(0f, 3f)] private float navMeshRebuildDelay = 0.35f;
        [SerializeField] private bool overrideNavMeshBuildSettings = true;
        [SerializeField, Range(0.05f, 1.5f)] private float navMeshAgentRadius = 0.15f;
        [SerializeField, Range(0.5f, 4f)] private float navMeshAgentHeight = 1.8f;
        [SerializeField, Range(10f, 70f)] private float navMeshMaxWalkableSlope = 55f;
        [SerializeField, Range(0.1f, 1.5f)] private float navMeshMaxStepHeight = 0.85f;
        [SerializeField, Range(0.04f, 0.25f)] private float navMeshVoxelSize = 0.08f;
        [SerializeField, Range(-0.1f, 0.3f)] private float walkableSeaLevel = 0f;
        [SerializeField, Range(1.2f, 4.5f)] private float mountainObstacleMinHeight = 2.25f;
        [SerializeField, Range(20f, 75f)] private float mountainObstacleSlope = 52f;
        [SerializeField, Range(0.2f, 0.9f)] private float mountainNavObstacleThreshold = 0.42f;
        [SerializeField, Range(0.2f, 0.9f)] private float canyonPassNavThreshold = 0.32f;
        [SerializeField, Range(0.2f, 0.9f)] private float wetlandNavThreshold = 0.35f;
        [SerializeField] private bool bakeFordNavArea = false;
        [SerializeField, Range(0.2f, 0.9f)] private float fordNavThreshold = 0.32f;
        [SerializeField, Range(0.2f, 0.9f)] private float polarGlacierNavThreshold = 0.4f;
        [SerializeField, Range(0.5f, 2f)] private float riverNavWidthMultiplier = 1.05f;
        [SerializeField, Range(0.03f, 0.3f)] private float riverNavMinHalfWidth = 0.08f;
        [SerializeField] private bool applyNavMeshAreaCosts = true;
        [SerializeField, Range(0, 31)] private int wetlandNavAreaIndex = 3;
        [SerializeField, Range(1f, 10f)] private float wetlandNavAreaCost = 2.5f;
        [SerializeField, Range(0, 31)] private int fordNavAreaIndex = 4;
        [SerializeField, Range(1f, 10f)] private float fordNavAreaCost = 1.6f;
        [SerializeField, Range(0, 31)] private int mountainPassNavAreaIndex = 5;
        [SerializeField, Range(1f, 10f)] private float mountainPassNavAreaCost = 1.3f;
        [SerializeField, Range(0, 31)] private int polarIceNavAreaIndex = 6;
        [SerializeField, Range(1f, 10f)] private float polarIceNavAreaCost = 3.0f;
        [SerializeField, Range(0, 31)] private int riverNavAreaIndex = 7;
        [SerializeField, Range(1f, 10f)] private float riverNavAreaCost = 2.2f;
        [SerializeField, Range(0, 31)] private int waterNavAreaIndex = 8;
        [SerializeField, Range(1f, 10f)] private float waterNavAreaCost = 1.0f;

        [Header("Unit Terrain Speed Multipliers")]
        [SerializeField, Range(0.2f, 1.2f)] private float wetlandSpeedMultiplier = 0.55f;
        [SerializeField, Range(0.2f, 1.2f)] private float fordSpeedMultiplier = 0.75f;
        [SerializeField, Range(0.2f, 1.2f)] private float mountainPassSpeedMultiplier = 0.9f;
        [SerializeField, Range(0.2f, 1.2f)] private float polarIceSpeedMultiplier = 0.5f;
        [SerializeField, Range(0.2f, 1.2f)] private float riverSpeedMultiplier = 0.6f;
        [SerializeField, Range(0.2f, 1.5f)] private float waterSpeedMultiplier = 1.0f;

        [Header("Chunk Loading")]
        [SerializeField] private Camera targetCamera;
        [SerializeField, Min(4f)] private float chunkWorldSize = 32f;
        [SerializeField, Min(0)] private int extraChunkMargin = 1;
        [SerializeField, Min(1)] private int maxChunksPerFrame = 3;

        private readonly List<Mesh> generatedMeshes = new List<Mesh>();
        private readonly List<Material> generatedMaterials = new List<Material>();
        private readonly Dictionary<Vector2Int, List<ChunkLayerMeshData>> chunkMeshData =
            new Dictionary<Vector2Int, List<ChunkLayerMeshData>>();
        private readonly Dictionary<Vector3Int, GameObject> loadedChunks =
            new Dictionary<Vector3Int, GameObject>();
        private readonly HashSet<Vector3Int> requiredChunks = new HashSet<Vector3Int>();
        private readonly List<Vector3Int> chunksToCreate = new List<Vector3Int>();
        private readonly List<Vector3Int> chunksToRemove = new List<Vector3Int>();
        private HexTile[,] tiles;
        private bool[,] forcedOceanTiles;
        private Transform generatedRoot;
        private PeriodicTerrainNoise landNoise;
        private PeriodicTerrainNoise detailNoise;
        private PeriodicTerrainNoise landWarpXNoise;
        private PeriodicTerrainNoise landWarpZNoise;
        private PeriodicTerrainNoise coastNoise;
        private PeriodicTerrainNoise boundaryNoise;
        private PeriodicTerrainNoise moistureNoise;
        private PeriodicTerrainNoise ridgeNoise;
        private PeriodicTerrainNoise biomeWarpXNoise;
        private PeriodicTerrainNoise biomeWarpZNoise;
        private int mapWidth;
        private int mapHeight;
        private float worldWidth;
        private float mapDepth;
        private int landTileCount;
        private int desertTileCount;
        private int lakeTileCount;
        private int marineResourceCount;
        private int riverCount;
        private float northernLandScoreBias;
        private float southernLandScoreBias;
        private PangaeaLobe[] pangaeaPositiveLobes = Array.Empty<PangaeaLobe>();
        private PangaeaLobe[] pangaeaGulfLobes = Array.Empty<PangaeaLobe>();
        private float pangaeaOceanMeridian = 0.5f;
        private Vector3[] startPositions = Array.Empty<Vector3>();
        private int chunkCountX;
        private int chunkCountZ;
        private float actualChunkWidth;
        private float actualChunkDepth;
        private float nextWrapDiagnosticTime;

        public float WorldWidth => mapWidth > 0
            ? mapWidth * Mathf.Sqrt(3f) * tileRadius
            : CalculateWorldWidth();
        public int MapWidth => mapWidth;
        public int MapHeight => mapHeight;
        public int LandTileCount => landTileCount;
        public int DesertTileCount => desertTileCount;
        public int LakeTileCount => lakeTileCount;
        public int MarineResourceCount => marineResourceCount;
        public int RiverCount => riverCount;
        public IReadOnlyList<Vector3> StartPositions => startPositions;
        public ProceduralHexMapSize MapSize => mapSize;
        public ProceduralHexMapType MapType => mapType;
        public int Seed => seed;

        private void Start()
        {
            if (generateOnStart)
                GenerateWorld();
        }

        private void LateUpdate()
        {
            if (generatedRoot != null)
            {
                UpdateLoadedChunks();
                RenderLoadedForestChunks(targetCamera);
                UpdateNavMeshIfNeeded();
            }
        }

        [ContextMenu("Generate World")]
        public void GenerateWorld()
        {
            ApplyWorldConfigIfAssigned();
            ClearGeneratedWorld();
            GetDimensions(out mapWidth, out mapHeight);
            worldWidth = mapWidth * Mathf.Sqrt(3f) * tileRadius;
            mapDepth = 1.5f * tileRadius * (mapHeight - 1) + 2f * tileRadius;
            CreateNoiseFields();
            tiles = new HexTile[mapWidth, mapHeight];
            landTileCount = 0;
            desertTileCount = 0;
            lakeTileCount = 0;
            marineResourceCount = 0;
            riverCount = 0;
            forcedOceanTiles = null;
            ResetTerrainFeatureFields();

            var random = new System.Random(seed);
            GenerateLandAndTerrain();
            GenerateMacroTerrainFeatures(random);
            GenerateFeatures(random);
            GenerateRivers(random);
            GeneratePostRiverTerrainFeatures(random);
            GenerateMountainRangeFeatures(random);
            GenerateSelectiveCoastalCliffs(random);
            RefreshTileDataFromTerrainFeatures();
            PlaceResources(random);
            PlaceStartingLocations();
            BuildVisuals();
            ScheduleNavMeshRebuild(immediate: true);

            string hemisphereLandSummary = string.Empty;
            if (IsHemisphereBalancedMap())
            {
                GetHemisphereLandCounts(out int northernLandTiles, out int southernLandTiles);
                int totalHemisphereLandTiles = northernLandTiles + southernLandTiles;
                hemisphereLandSummary = totalHemisphereLandTiles == 0
                    ? " Hemisphere land share unavailable."
                    : $" Hemisphere land share: north " +
                      $"{northernLandTiles / (float)totalHemisphereLandTiles:P1}, south " +
                      $"{southernLandTiles / (float)totalHemisphereLandTiles:P1}.";
            }

            Debug.Log(
                $"[ProceduralHexWorld] Generated {mapWidth}x{mapHeight} {mapType} map " +
                $"(seed {seed}): {landTileCount} land tiles, {desertTileCount} desert tiles, " +
                $"{lakeTileCount} lakes, {marineResourceCount} marine resources, " +
                $"{riverCount} rivers, {mountainRangeTileCount} mountain-range tiles, " +
                $"{canyonPassTileCount} pass tiles ({autoCarvedPassCount} auto-carved), " +
                $"{coastalCliffTileCount} cliff tiles, {polarGlacierTileCount} glacier tiles, " +
                $"{plateauTileCount} plateaus, {basinTileCount} basins, " +
                $"{wetlandTileCount} wetlands, {fordTileCount} fords/shallows, " +
                $"{totalForestTreeCount} forest trees, " +
                $"{startPositions.Length} starting locations.{hemisphereLandSummary}",
                this);

            LogBiomePercentages();
        }

        private void LogBiomePercentages()
        {
            if (tiles == null || mapWidth <= 0 || mapHeight <= 0)
                return;

            int totalTiles = mapWidth * mapHeight;
            var terrainValues = (ProceduralHexTerrain[])Enum.GetValues(typeof(ProceduralHexTerrain));
            var featureValues = (ProceduralHexFeature[])Enum.GetValues(typeof(ProceduralHexFeature));
            var terrainCounts = new int[terrainValues.Length];
            var featureCounts = new int[featureValues.Length];
            int totalLand = 0;

            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    HexTile tile = tiles[column, row];
                    terrainCounts[(int)tile.Terrain]++;
                    featureCounts[(int)tile.Feature]++;
                    if (tile.IsLand)
                        totalLand++;
                }
            }

            var sb = new System.Text.StringBuilder(512);
            sb.Append($"[ProceduralHexWorld] Biome Distribution (Total: {totalTiles}, Land: {totalLand}):\n[Terrain]");
            for (int i = 0; i < terrainValues.Length; i++)
            {
                ProceduralHexTerrain terrain = terrainValues[i];
                int count = terrainCounts[i];
                float totalPct = count * 100f / totalTiles;
                bool isWater = terrain == ProceduralHexTerrain.DeepOcean ||
                               terrain == ProceduralHexTerrain.Coast ||
                               terrain == ProceduralHexTerrain.Lake ||
                               terrain == ProceduralHexTerrain.Glacier ||
                               terrain == ProceduralHexTerrain.Shallows;
                if (!isWater && totalLand > 0)
                {
                    float landPct = count * 100f / totalLand;
                    sb.Append($"\n  - {terrain}: {totalPct:F2}% of map ({landPct:F2}% of land, {count})");
                }
                else
                {
                    sb.Append($"\n  - {terrain}: {totalPct:F2}% of map ({count})");
                }
            }

            sb.Append("\n[Features]");
            for (int i = 0; i < featureValues.Length; i++)
            {
                ProceduralHexFeature feature = featureValues[i];
                if (feature == ProceduralHexFeature.None)
                    continue;

                int count = featureCounts[i];
                float landPct = totalLand > 0 ? count * 100f / totalLand : 0f;
                sb.Append($"\n  - {feature}: {landPct:F2}% of land ({count})");
            }

            Debug.Log(sb.ToString(), this);
        }

        public Vector3 GetTileWorldPosition(int column, int row)
        {
            if (tiles == null || !IsInsideMap(column, row))
                throw new ArgumentOutOfRangeException(
                    nameof(column),
                    $"Tile ({column}, {row}) is outside the generated map.");

            Vector3 center = GetTileCenter(column, row, 0f);
            center.y = GetSurfaceHeight(center.x, center.z);
            return center;
        }

        public Vector3 GetNearestWrappedPosition(Vector3 origin, Vector3 destination)
        {
            float width = WorldWidth;
            if (width <= 0f)
                return destination;

            float halfWidth = width * 0.5f;
            float deltaX = Mathf.Repeat(
                destination.x - origin.x + halfWidth,
                width) - halfWidth;
            destination.x = origin.x + deltaX;
            return destination;
        }

        public bool TryWrapPosition(ref Vector3 position)
        {
            float width = WorldWidth;
            if (width <= 0f)
                return false;

            float halfWidth = width * 0.5f;
            float wrappedX = Mathf.Repeat(position.x + halfWidth, width) - halfWidth;
            if (Mathf.Approximately(position.x, wrappedX))
                return false;

            position.x = wrappedX;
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
                LogWrapDiagnostic($"Could not wrap {agent.name}: no nearby NavMesh.", agent);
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
            Debug.LogWarning($"[ProceduralHexWorld] {message}", agent);
        }

        public float GetSurfaceHeight(float worldX, float worldZ)
        {
            if (landNoise == null)
            {
                GetDimensions(out mapWidth, out mapHeight);
                worldWidth = mapWidth * Mathf.Sqrt(3f) * tileRadius;
                mapDepth = 1.5f * tileRadius * (mapHeight - 1) + 2f * tileRadius;
                CreateNoiseFields();
            }

            return SampleTerrain(worldX, worldZ).Height;
        }

        private void ApplyWorldConfigIfAssigned()
        {
            if (coastalConfig != null && coastalConfig.settings != null)
            {
                coastalSettings = coastalConfig.settings.Clone();
            }

            if (forestConfig != null && forestConfig.settings != null)
            {
                forestSettings = forestConfig.settings.Clone();
            }

            if (worldConfig == null)
                return;

            landDomainWarpStrength = worldConfig.landDomainWarpStrength;
            coastDetailStrength = worldConfig.coastDetailStrength;
            broadNoiseWeight = worldConfig.broadNoiseWeight;
            minimumHemisphereLandShare = worldConfig.minimumHemisphereLandShare;
            maximumHemisphereLandScoreBias = worldConfig.maximumHemisphereLandScoreBias;

            enableIsthmusSeparation = worldConfig.enableIsthmusSeparation;
            narrowConnectionMaxDistanceToWater = worldConfig.narrowConnectionMaxDistanceToWater;
            archipelagoNarrowConnectionMaxDistanceToWater = worldConfig.archipelagoNarrowConnectionMaxDistanceToWater;
            isthmusMinimumCoreTiles = worldConfig.isthmusMinimumCoreTiles;
            isthmusChannelExpansionPasses = worldConfig.isthmusChannelExpansionPasses;
            isthmusCoastNoiseStrength = worldConfig.isthmusCoastNoiseStrength;
            removePinchPointBridges = worldConfig.removePinchPointBridges;

            continentsNoiseCycles = worldConfig.continentsNoiseCycles;
            continentsLandThreshold = worldConfig.continentsLandThreshold;
            continentsMinMajorCount = worldConfig.continentsMinMajorCount;
            continentsMajorMinShare = worldConfig.continentsMajorMinShare;
            continentsMaxDominantShare = worldConfig.continentsMaxDominantShare;
            continentsGenerationAttempts = worldConfig.continentsGenerationAttempts;

            smallContinentsNoiseCycles = worldConfig.smallContinentsNoiseCycles;
            smallContinentsLandThreshold = worldConfig.smallContinentsLandThreshold;
            smallContinentsMinMajorCount = worldConfig.smallContinentsMinMajorCount;
            smallContinentsMajorMinShare = worldConfig.smallContinentsMajorMinShare;
            smallContinentsMaxDominantShare = worldConfig.smallContinentsMaxDominantShare;
            smallContinentsGenerationAttempts = worldConfig.smallContinentsGenerationAttempts;
            smallContinentsHumidityBoost = worldConfig.smallContinentsHumidityBoost;
            smallContinentsClimateNoiseCycles = worldConfig.smallContinentsClimateNoiseCycles;

            archipelagoMaxIslandShare = worldConfig.archipelagoMaxIslandShare;
            archipelagoLandThreshold = worldConfig.archipelagoLandThreshold;
            archipelagoNoiseCycles = worldConfig.archipelagoNoiseCycles;
            archipelagoGenerationAttempts = worldConfig.archipelagoGenerationAttempts;

            pangaeaNoiseCycles = worldConfig.pangaeaNoiseCycles;
            pangaeaLandThreshold = worldConfig.pangaeaLandThreshold;
            pangaeaContinentScale = worldConfig.pangaeaContinentScale;
            pangaeaCoastIrregularity = worldConfig.pangaeaCoastIrregularity;
            pangaeaNoiseInfluence = worldConfig.pangaeaNoiseInfluence;
            pangaeaLobeCount = worldConfig.pangaeaLobeCount;
            pangaeaGulfStrength = worldConfig.pangaeaGulfStrength;
            pangaeaPolarMargin = worldConfig.pangaeaPolarMargin;
            pangaeaMinLandCoverage = worldConfig.pangaeaMinLandCoverage;
            pangaeaMaxLandCoverage = worldConfig.pangaeaMaxLandCoverage;
            pangaeaMinDominantShare = worldConfig.pangaeaMinDominantShare;
            pangaeaMaxDominantShare = worldConfig.pangaeaMaxDominantShare;
            pangaeaMinShapeIrregularity = worldConfig.pangaeaMinShapeIrregularity;
            pangaeaGenerationAttempts = worldConfig.pangaeaGenerationAttempts;

            riverHeadwaterHalfWidth = worldConfig.riverHeadwaterHalfWidth;
            riverMouthHalfWidth = worldConfig.riverMouthHalfWidth;
            riverMouthWidthScale = worldConfig.riverMouthWidthScale;
            riverArcMinimumTileSpan = worldConfig.riverArcMinimumTileSpan;
            riverArcMaximumTileSpan = worldConfig.riverArcMaximumTileSpan;
            riverMinimumBendAngle = worldConfig.riverMinimumBendAngle;
            riverMaximumBendAngle = worldConfig.riverMaximumBendAngle;
            riverBendSearchStepDegrees = worldConfig.riverBendSearchStepDegrees;
            riverCornerSmoothingPasses = worldConfig.riverCornerSmoothingPasses;
            riverMouthExtensionInTileRadii = worldConfig.riverMouthExtensionInTileRadii;
            riverLandSurfaceOffset = worldConfig.riverLandSurfaceOffset;
            riverWaterSurfaceOffset = worldConfig.riverWaterSurfaceOffset;
            riverbedCarveDepth = worldConfig.riverbedCarveDepth;
            riverFlowSpeed = worldConfig.riverFlowSpeed;
            enableTributaries = worldConfig.enableTributaries;
            tributaryDensity = worldConfig.tributaryDensity;

            enableMountainRanges = worldConfig.enableMountainRanges;
            mountainRangeCount = worldConfig.mountainRangeCount;
            mountainRangeMinLength = worldConfig.mountainRangeMinLength;
            mountainRangeMaxLength = worldConfig.mountainRangeMaxLength;
            mountainRangeWidthInTiles = worldConfig.mountainRangeWidthInTiles;
            mountainRangeHeight = worldConfig.mountainRangeHeight;
            mountainRangeRidgeSharpness = worldConfig.mountainRangeRidgeSharpness;
            mountainRangeCurvature = worldConfig.mountainRangeCurvature;
            mountainRangeWarpStrength = worldConfig.mountainRangeWarpStrength;
            mountainRangeBranchChance = worldConfig.mountainRangeBranchChance;
            mountainRangeCoastMargin = worldConfig.mountainRangeCoastMargin;
            mountainRangeRiverMargin = worldConfig.mountainRangeRiverMargin;
            mountainRangeTileThreshold = worldConfig.mountainRangeTileThreshold;
            mountainFoothillThreshold = worldConfig.mountainFoothillThreshold;

            enableCanyonPasses = worldConfig.enableCanyonPasses;
            maxPassesPerRange = worldConfig.maxPassesPerRange;
            canyonPassFrequency = worldConfig.canyonPassFrequency;
            canyonPassWidthInTiles = worldConfig.canyonPassWidthInTiles;
            canyonPassFloorHeight = worldConfig.canyonPassFloorHeight;
            canyonPassCarveStrength = worldConfig.canyonPassCarveStrength;
            ensureLandmassConnectivity = worldConfig.ensureLandmassConnectivity;
            minRegionTilesForAutoPass = worldConfig.minRegionTilesForAutoPass;

            if (coastalConfig == null && worldConfig.coastalSettings != null)
            {
                coastalSettings = worldConfig.coastalSettings.Clone();
            }

            if (forestConfig == null && worldConfig.forestSettings != null && worldConfig.forestSettings.HasAnyPrefabsAssigned())
            {
                forestSettings = worldConfig.forestSettings.Clone();
            }

            enablePolarGlaciers = worldConfig.enablePolarGlaciers;
            polarGlacierLatitudeStart = worldConfig.polarGlacierLatitudeStart;
            polarGlacierEdgeNoiseStrength = worldConfig.polarGlacierEdgeNoiseStrength;
            polarGlacierDensity = worldConfig.polarGlacierDensity;
            polarGlacierHeight = worldConfig.polarGlacierHeight;
            polarIcebergScale = worldConfig.polarIcebergScale;
            polarGlacierTransitionWidth = worldConfig.polarGlacierTransitionWidth;
            polarGlaciersWalkable = worldConfig.polarGlaciersWalkable;

            enablePlateausAndBasins = worldConfig.enablePlateausAndBasins;
            landformNoiseCycles = worldConfig.landformNoiseCycles;
            plateauThreshold = worldConfig.plateauThreshold;
            plateauHeight = worldConfig.plateauHeight;
            plateauEdgeSharpness = worldConfig.plateauEdgeSharpness;
            basinThreshold = worldConfig.basinThreshold;
            basinDepth = worldConfig.basinDepth;
            basinMinElevation = worldConfig.basinMinElevation;
            basinHumidityBoost = worldConfig.basinHumidityBoost;

            enableWetlands = worldConfig.enableWetlands;
            wetlandDensity = worldConfig.wetlandDensity;
            wetlandRiverAffinity = worldConfig.wetlandRiverAffinity;
            wetlandMinHumidity = worldConfig.wetlandMinHumidity;
            wetlandMaxElevation = worldConfig.wetlandMaxElevation;
            wetlandFlattenHeight = worldConfig.wetlandFlattenHeight;

            enableFordsAndShallows = worldConfig.enableFordsAndShallows;
            coastalShallowsDensity = worldConfig.coastalShallowsDensity;
            maxShallowBridgeWidth = worldConfig.maxShallowBridgeWidth;
            fordShallowHeight = worldConfig.fordShallowHeight;
            riverFordSpacing = worldConfig.riverFordSpacing;
            riversRequireFords = worldConfig.riversRequireFords;

            autoBuildNavMesh = worldConfig.autoBuildNavMesh;
            generateTerrainColliders = worldConfig.generateTerrainColliders;
            navMeshRebuildDelay = worldConfig.navMeshRebuildDelay;
            overrideNavMeshBuildSettings = worldConfig.overrideNavMeshBuildSettings;
            navMeshAgentRadius = worldConfig.navMeshAgentRadius;
            navMeshAgentHeight = worldConfig.navMeshAgentHeight;
            navMeshMaxWalkableSlope = worldConfig.navMeshMaxWalkableSlope;
            navMeshMaxStepHeight = worldConfig.navMeshMaxStepHeight;
            navMeshVoxelSize = worldConfig.navMeshVoxelSize;
            walkableSeaLevel = worldConfig.walkableSeaLevel;
            mountainObstacleMinHeight = worldConfig.mountainObstacleMinHeight;
            mountainObstacleSlope = worldConfig.mountainObstacleSlope;
            mountainNavObstacleThreshold = worldConfig.mountainNavObstacleThreshold;
            canyonPassNavThreshold = worldConfig.canyonPassNavThreshold;
            wetlandNavThreshold = worldConfig.wetlandNavThreshold;
            bakeFordNavArea = worldConfig.bakeFordNavArea;
            fordNavThreshold = worldConfig.fordNavThreshold;
            polarGlacierNavThreshold = worldConfig.polarGlacierNavThreshold;
            riverNavWidthMultiplier = worldConfig.riverNavWidthMultiplier;
            riverNavMinHalfWidth = worldConfig.riverNavMinHalfWidth;
            applyNavMeshAreaCosts = worldConfig.applyNavMeshAreaCosts;
            wetlandNavAreaIndex = worldConfig.wetlandNavAreaIndex;
            wetlandNavAreaCost = worldConfig.wetlandNavAreaCost;
            fordNavAreaIndex = worldConfig.fordNavAreaIndex;
            fordNavAreaCost = worldConfig.fordNavAreaCost;
            mountainPassNavAreaIndex = worldConfig.mountainPassNavAreaIndex;
            mountainPassNavAreaCost = worldConfig.mountainPassNavAreaCost;
            polarIceNavAreaIndex = worldConfig.polarIceNavAreaIndex;
            polarIceNavAreaCost = worldConfig.polarIceNavAreaCost;
            riverNavAreaIndex = worldConfig.riverNavAreaIndex;
            riverNavAreaCost = worldConfig.riverNavAreaCost;
            waterNavAreaIndex = worldConfig.waterNavAreaIndex;
            waterNavAreaCost = worldConfig.waterNavAreaCost;

            wetlandSpeedMultiplier = worldConfig.wetlandSpeedMultiplier;
            fordSpeedMultiplier = worldConfig.fordSpeedMultiplier;
            mountainPassSpeedMultiplier = worldConfig.mountainPassSpeedMultiplier;
            polarIceSpeedMultiplier = worldConfig.polarIceSpeedMultiplier;
            riverSpeedMultiplier = worldConfig.riverSpeedMultiplier;
            waterSpeedMultiplier = worldConfig.waterSpeedMultiplier;
        }

        private void CreateNoiseFields(int noiseAttempt = 0)
        {
            int noiseSeed;
            unchecked
            {
                noiseSeed = seed ^ noiseAttempt * 104729;
            }
            int baseCycles = mapType == ProceduralHexMapType.Pangaea ? pangaeaNoiseCycles :
                mapType == ProceduralHexMapType.SmallContinents ? smallContinentsNoiseCycles :
                mapType == ProceduralHexMapType.Archipelago ? archipelagoNoiseCycles :
                continentsNoiseCycles;
            if (mapType == ProceduralHexMapType.Pangaea)
            {
                GeneratePangaeaShapeLobes(noiseSeed);
            }
            else
            {
                pangaeaPositiveLobes = Array.Empty<PangaeaLobe>();
                pangaeaGulfLobes = Array.Empty<PangaeaLobe>();
            }
            landNoise = CreateNoise(noiseSeed, baseCycles, 4, 0.52f);
            detailNoise = CreateNoise(noiseSeed ^ 0x61C88647, baseCycles * 2, 3, 0.5f);
            int landWarpCycles = Mathf.Max(2, baseCycles + 1);
            landWarpXNoise = CreateNoise(noiseSeed ^ 0x35B27A19, landWarpCycles, 3, 0.5f);
            landWarpZNoise = CreateNoise(noiseSeed ^ 0x5A17C9E3, landWarpCycles, 3, 0.5f);
            coastNoise = CreateNoise(
                noiseSeed ^ 0x165667B1,
                Mathf.Max(baseCycles * 4, mapWidth / 5),
                2,
                0.5f);
            boundaryNoise = CreateNoise(
                noiseSeed ^ 0x27D4EB2D,
                Mathf.Max(1, mapWidth / 3),
                2,
                0.5f);
            int moistureCycles = mapType == ProceduralHexMapType.SmallContinents
                ? smallContinentsClimateNoiseCycles
                : 2;
            moistureNoise = CreateNoise(noiseSeed ^ 0x4CF5AD43, moistureCycles, 3, 0.55f);
            ridgeNoise = CreateNoise(noiseSeed ^ 0x2A6B4C31, baseCycles * 4, 4, 0.48f);
            int biomeWarpCycles = Mathf.Max(1, mapWidth / 12);
            biomeWarpXNoise = CreateNoise(noiseSeed ^ 0x7F4A7C15, biomeWarpCycles, 3, 0.5f);
            biomeWarpZNoise = CreateNoise(
                noiseSeed ^ unchecked((int)0x94D049BBu),
                biomeWarpCycles,
                3,
                0.5f);
            CreateFeatureNoiseFields(noiseSeed);
        }

        private PeriodicTerrainNoise CreateNoise(
            int noiseSeed,
            int baseCycles,
            int octaves,
            float persistence)
        {
            return new PeriodicTerrainNoise(
                noiseSeed,
                worldWidth,
                baseCycles,
                octaves,
                persistence,
                0f,
                1f,
                0f);
        }

        private void GenerateLandAndTerrain()
        {
            northernLandScoreBias = 0f;
            southernLandScoreBias = 0f;
            if (IsHemisphereBalancedMap())
            {
                GenerateHemisphereBalancedLand();
            }
            else
            {
                GenerateLandTerrainGrid();
                SeparateNarrowContinentConnections();
            }

            if (mapType == ProceduralHexMapType.Continents)
            {
                SelectBestOrganicContinentCandidate(
                    continentsGenerationAttempts,
                    continentsMinMajorCount,
                    continentsMajorMinShare,
                    continentsMaxDominantShare,
                    "Continents");
            }
            else if (mapType == ProceduralHexMapType.SmallContinents)
            {
                SelectBestOrganicContinentCandidate(
                    smallContinentsGenerationAttempts,
                    smallContinentsMinMajorCount,
                    smallContinentsMajorMinShare,
                    smallContinentsMaxDominantShare,
                    "SmallContinents");
            }
            else if (mapType == ProceduralHexMapType.Archipelago)
            {
                SelectBestArchipelagoCandidate();
            }
            else if (mapType == ProceduralHexMapType.Pangaea)
            {
                SelectBestPangaeaCandidate();
            }

            CalculateTileLandCoverage();

            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    HexTile tile = tiles[column, row];
                    if (tile.IsLand)
                        continue;

                    tile.Terrain = HasAdjacentLand(column, row)
                        ? ProceduralHexTerrain.Coast
                        : ProceduralHexTerrain.DeepOcean;
                }
            }

            MarkInlandLakes();
        }

        private void SelectBestOrganicContinentCandidate(
            int maxAttempts,
            int requiredMajorCount,
            float majorMinShare,
            float maxDominantShare,
            string label)
        {
            int bestAttempt = 0;
            float bestPenalty = EvaluateContinentPenalty(
                requiredMajorCount,
                majorMinShare,
                maxDominantShare,
                out int bestMajorCount,
                out float bestLargestShare);
            if (bestPenalty <= 0f)
                return;

            for (int noiseAttempt = 1; noiseAttempt < maxAttempts; noiseAttempt++)
            {
                CreateNoiseFields(noiseAttempt);
                GenerateHemisphereBalancedLand();
                float penalty = EvaluateContinentPenalty(
                    requiredMajorCount,
                    majorMinShare,
                    maxDominantShare,
                    out int majorCount,
                    out float largestShare);
                if (penalty < bestPenalty)
                {
                    bestPenalty = penalty;
                    bestAttempt = noiseAttempt;
                    bestMajorCount = majorCount;
                    bestLargestShare = largestShare;
                    if (penalty <= 0f)
                        return;
                }
            }

            if (bestAttempt != maxAttempts - 1)
            {
                CreateNoiseFields(bestAttempt);
                GenerateHemisphereBalancedLand();
            }

            if (bestPenalty > 0f)
            {
                Debug.LogWarning(
                    $"[ProceduralHexWorld] {label} best candidate had {bestMajorCount} major continents " +
                    $"(target >= {requiredMajorCount}) and largest share {bestLargestShare:P1} " +
                    $"(limit <= {maxDominantShare:P1}).",
                    this);
            }
        }

        private float EvaluateContinentPenalty(
            int requiredMajorCount,
            float majorMinShare,
            float maxDominantShare,
            out int majorCount,
            out float largestShare)
        {
            majorCount = 0;
            largestShare = 1f;
            int totalLandTiles = 0;
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    if (tiles[column, row].IsLand)
                        totalLandTiles++;
                }
            }

            if (totalLandTiles == 0)
                return 100f;

            var visited = new bool[mapWidth, mapHeight];
            var frontier = new Queue<Vector2Int>();
            int largestContinent = 0;
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    if (!tiles[column, row].IsLand || visited[column, row])
                        continue;

                    int size = 0;
                    frontier.Enqueue(new Vector2Int(column, row));
                    visited[column, row] = true;
                    while (frontier.Count > 0)
                    {
                        Vector2Int current = frontier.Dequeue();
                        size++;
                        List<Vector2Int> neighbors = GetNeighbors(current.x, current.y);
                        for (int i = 0; i < neighbors.Count; i++)
                        {
                            Vector2Int neighbor = neighbors[i];
                            if (!tiles[neighbor.x, neighbor.y].IsLand || visited[neighbor.x, neighbor.y])
                                continue;

                            visited[neighbor.x, neighbor.y] = true;
                            frontier.Enqueue(neighbor);
                        }
                    }

                    float share = size / (float)totalLandTiles;
                    if (share >= majorMinShare)
                        majorCount++;
                    largestContinent = Mathf.Max(largestContinent, size);
                }
            }

            largestShare = largestContinent / (float)totalLandTiles;
            float countPenalty = Mathf.Max(0, requiredMajorCount - majorCount) * 2f;
            float sharePenalty = Mathf.Max(0f, largestShare - maxDominantShare) * 5f;
            return countPenalty + sharePenalty;
        }

        private void SelectBestPangaeaCandidate()
        {
            int bestAttempt = 0;
            float bestPenalty = EvaluatePangaeaPenalty(
                out float bestLargestShare,
                out float bestLandRatio,
                out float bestIrregularity);
            if (bestPenalty <= 0f)
                return;

            for (int noiseAttempt = 1; noiseAttempt < pangaeaGenerationAttempts; noiseAttempt++)
            {
                CreateNoiseFields(noiseAttempt);
                forcedOceanTiles = null;
                GenerateLandTerrainGrid();
                float penalty = EvaluatePangaeaPenalty(
                    out float largestShare,
                    out float landRatio,
                    out float irregularity);
                if (penalty < bestPenalty)
                {
                    bestPenalty = penalty;
                    bestAttempt = noiseAttempt;
                    bestLargestShare = largestShare;
                    bestLandRatio = landRatio;
                    bestIrregularity = irregularity;
                    if (penalty <= 0f)
                        return;
                }
            }

            if (bestAttempt != pangaeaGenerationAttempts - 1)
            {
                CreateNoiseFields(bestAttempt);
                forcedOceanTiles = null;
                GenerateLandTerrainGrid();
            }

            if (bestPenalty > 0f)
            {
                Debug.LogWarning(
                    $"[ProceduralHexWorld] Pangaea best candidate had dominant share {bestLargestShare:P1} " +
                    $"(target {pangaeaMinDominantShare:P1}-{pangaeaMaxDominantShare:P1}), " +
                    $"land coverage {bestLandRatio:P1}, and shape irregularity {bestIrregularity:F2} " +
                    $"(target >= {pangaeaMinShapeIrregularity:F2}).",
                    this);
            }
        }

        private float EvaluatePangaeaPenalty(
            out float largestShare,
            out float landRatio,
            out float shapeIrregularity)
        {
            largestShare = 0f;
            landRatio = 0f;
            shapeIrregularity = 1f;

            int totalTiles = mapWidth * mapHeight;
            if (totalTiles <= 0)
                return 100f;

            int totalLandTiles = 0;
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    if (tiles[column, row].IsLand)
                        totalLandTiles++;
                }
            }

            if (totalLandTiles == 0)
                return 100f;

            landRatio = totalLandTiles / (float)totalTiles;

            var visited = new bool[mapWidth, mapHeight];
            var frontier = new Queue<Vector2Int>();
            int largestContinentSize = 0;
            int largestContinentCoastEdges = 0;

            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    if (!tiles[column, row].IsLand || visited[column, row])
                        continue;

                    int size = 0;
                    int coastEdges = 0;
                    frontier.Enqueue(new Vector2Int(column, row));
                    visited[column, row] = true;

                    while (frontier.Count > 0)
                    {
                        Vector2Int current = frontier.Dequeue();
                        size++;
                        List<Vector2Int> neighbors = GetNeighbors(current.x, current.y);
                        // Missing north/south map-edge neighbors also count as open boundary edges.
                        coastEdges += 6 - neighbors.Count;
                        for (int i = 0; i < neighbors.Count; i++)
                        {
                            Vector2Int neighbor = neighbors[i];
                            if (!tiles[neighbor.x, neighbor.y].IsLand)
                            {
                                coastEdges++;
                                continue;
                            }

                            if (visited[neighbor.x, neighbor.y])
                                continue;

                            visited[neighbor.x, neighbor.y] = true;
                            frontier.Enqueue(neighbor);
                        }
                    }

                    if (size > largestContinentSize)
                    {
                        largestContinentSize = size;
                        largestContinentCoastEdges = coastEdges;
                    }
                }
            }

            largestShare = largestContinentSize / (float)totalLandTiles;
            float idealHexCirclePerimeter = 6.928f * Mathf.Sqrt(Mathf.Max(1, largestContinentSize));
            shapeIrregularity = largestContinentCoastEdges / idealHexCirclePerimeter;

            float minShare = Mathf.Min(pangaeaMinDominantShare, pangaeaMaxDominantShare);
            float maxShare = Mathf.Max(pangaeaMinDominantShare, pangaeaMaxDominantShare);

            float sharePenalty = 0f;
            if (largestShare < minShare)
                sharePenalty += (minShare - largestShare) * 12f;
            else if (largestShare > maxShare)
                sharePenalty += (largestShare - maxShare) * 4f;

            float minCoverage = Mathf.Min(pangaeaMinLandCoverage, pangaeaMaxLandCoverage);
            float maxCoverage = Mathf.Max(pangaeaMinLandCoverage, pangaeaMaxLandCoverage);
            float coveragePenalty = 0f;
            if (landRatio < minCoverage)
                coveragePenalty += (minCoverage - landRatio) * 10f;
            else if (landRatio > maxCoverage)
                coveragePenalty += (landRatio - maxCoverage) * 10f;

            float irregularityPenalty = Mathf.Max(0f, pangaeaMinShapeIrregularity - shapeIrregularity) * 3.5f;

            return sharePenalty + coveragePenalty + irregularityPenalty;
        }

        private void GeneratePangaeaShapeLobes(int noiseSeed)
        {
            var rng = new System.Random(noiseSeed ^ 0x4E67C6A7);
            pangaeaOceanMeridian = (float)rng.NextDouble();
            float anchorX = Mathf.Repeat(pangaeaOceanMeridian + 0.5f, 1f);
            float anchorY = Mathf.Lerp(0.42f, 0.58f, (float)rng.NextDouble());

            int positiveCount = Mathf.Clamp(pangaeaLobeCount, 2, 5);
            pangaeaPositiveLobes = new PangaeaLobe[positiveCount];
            float scale = Mathf.Clamp(pangaeaContinentScale, 0.6f, 1.5f);

            // Primary supercontinent spine (elongated, randomly angled).
            float spineAngle = (float)(rng.NextDouble() * Math.PI);
            float spineRadiusX = Mathf.Lerp(0.46f, 0.62f, (float)rng.NextDouble()) * scale;
            float spineRadiusY = Mathf.Lerp(0.24f, 0.34f, (float)rng.NextDouble()) * scale;
            pangaeaPositiveLobes[0] = new PangaeaLobe(
                anchorX,
                anchorY,
                spineRadiusX,
                spineRadiusY,
                spineAngle,
                1.0f);

            // Secondary lobes/arms placed at asymmetric angles around the spine to form
            // varied C-shapes, L-shapes, S-curves, peninsulas, and multi-lobed supercontinents.
            float aspectScale = mapDepth > 0f ? worldWidth / mapDepth : 1.6f;
            float baseSectorAngle = (float)(rng.NextDouble() * Math.PI * 2.0);
            for (int i = 1; i < positiveCount; i++)
            {
                float sectorStep = (Mathf.PI * 2f) / (positiveCount - 1);
                float offsetAngle = baseSectorAngle +
                                    (i - 1) * sectorStep +
                                    Mathf.Lerp(-0.55f, 0.55f, (float)rng.NextDouble());
                float offsetDistance = Mathf.Lerp(0.28f, 0.48f, (float)rng.NextDouble()) * scale;
                float lobeX = Mathf.Repeat(
                    anchorX + Mathf.Cos(offsetAngle) * (offsetDistance / aspectScale),
                    1f);
                float minLobeY = Mathf.Clamp(0.08f + pangaeaPolarMargin, 0.08f, 0.4f);
                float lobeY = Mathf.Clamp(
                    anchorY + Mathf.Sin(offsetAngle) * offsetDistance,
                    minLobeY,
                    1f - minLobeY);
                float lobeRadiusX = Mathf.Lerp(0.30f, 0.46f, (float)rng.NextDouble()) * scale;
                float lobeRadiusY = Mathf.Lerp(0.18f, 0.29f, (float)rng.NextDouble()) * scale;
                float lobeAngle = (float)(rng.NextDouble() * Math.PI);
                float weight = Mathf.Lerp(0.88f, 1.0f, (float)rng.NextDouble());
                pangaeaPositiveLobes[i] = new PangaeaLobe(
                    lobeX,
                    lobeY,
                    lobeRadiusX,
                    lobeRadiusY,
                    lobeAngle,
                    weight);
            }

            // Gulf/bay carving lobes: indent deep gulfs, bays, or inland seas into the flanks.
            if (pangaeaGulfStrength > 0.01f)
            {
                int gulfCount = rng.NextDouble() < 0.6 ? 2 : 1;
                pangaeaGulfLobes = new PangaeaLobe[gulfCount];
                float gulfBaseAngle = (float)(rng.NextDouble() * Math.PI * 2.0);
                for (int i = 0; i < gulfCount; i++)
                {
                    float gulfAngle = gulfBaseAngle +
                                      i * Mathf.PI +
                                      Mathf.Lerp(-0.75f, 0.75f, (float)rng.NextDouble());
                    float gulfDistance = Mathf.Lerp(0.24f, 0.42f, (float)rng.NextDouble()) * scale;
                    float gulfX = Mathf.Repeat(
                        anchorX + Mathf.Cos(gulfAngle) * (gulfDistance / aspectScale),
                        1f);
                    float gulfY = Mathf.Clamp(
                        anchorY + Mathf.Sin(gulfAngle) * gulfDistance,
                        0.16f,
                        0.84f);
                    float gulfRadiusX = Mathf.Lerp(0.16f, 0.28f, (float)rng.NextDouble()) * scale;
                    float gulfRadiusY = Mathf.Lerp(0.10f, 0.18f, (float)rng.NextDouble()) * scale;
                    float orientation = gulfAngle + Mathf.Lerp(-0.45f, 0.45f, (float)rng.NextDouble());
                    pangaeaGulfLobes[i] = new PangaeaLobe(
                        gulfX,
                        gulfY,
                        gulfRadiusX,
                        gulfRadiusY,
                        orientation,
                        1.0f);
                }
            }
            else
            {
                pangaeaGulfLobes = Array.Empty<PangaeaLobe>();
            }
        }

        private float EvaluatePangaeaMacroEnvelope(float nx, float ny, float broad, float detail)
        {
            if (pangaeaPositiveLobes == null || pangaeaPositiveLobes.Length == 0)
                GeneratePangaeaShapeLobes(seed);

            float wx = Mathf.Repeat(
                nx + (broad - 0.5f) * 0.12f + (detail - 0.5f) * 0.04f,
                1f);
            float wy = Mathf.Clamp01(
                ny + (detail - 0.5f) * 0.12f - (broad - 0.5f) * 0.04f);

            float aspectScale = mapDepth > 0f ? worldWidth / mapDepth : 1.6f;

            float positiveField = 0f;
            for (int i = 0; i < pangaeaPositiveLobes.Length; i++)
            {
                float lobeValue = EvaluatePangaeaLobe(wx, wy, aspectScale, pangaeaPositiveLobes[i]);
                positiveField = SmoothMax(positiveField, lobeValue, 0.22f);
            }

            float gulfField = 0f;
            for (int i = 0; i < pangaeaGulfLobes.Length; i++)
            {
                float gulfValue = EvaluatePangaeaLobe(wx, wy, aspectScale, pangaeaGulfLobes[i]);
                gulfField = SmoothMax(gulfField, gulfValue, 0.18f);
            }

            float envelope = Mathf.Clamp01(positiveField - gulfField * pangaeaGulfStrength);

            float polarFade = 1f;
            if (pangaeaPolarMargin > 0.0001f)
            {
                float polarInnerEdge = pangaeaPolarMargin * 0.2f;
                polarFade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(polarInnerEdge, pangaeaPolarMargin, ny)) *
                            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(polarInnerEdge, pangaeaPolarMargin, 1f - ny));
            }
            float oceanDist = Mathf.Abs(Mathf.Repeat(wx - pangaeaOceanMeridian + 0.5f, 1f) - 0.5f);
            float meridianFade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.11f, oceanDist));

            return envelope * polarFade * meridianFade;
        }

        private static float EvaluatePangaeaLobe(
            float wx,
            float wy,
            float aspectScale,
            PangaeaLobe lobe)
        {
            float dx = (Mathf.Repeat(wx - lobe.CenterX + 0.5f, 1f) - 0.5f) * aspectScale;
            float dy = wy - lobe.CenterY;
            float rx = (dx * lobe.CosAngle + dy * lobe.SinAngle) / lobe.RadiusX;
            float ry = (-dx * lobe.SinAngle + dy * lobe.CosAngle) / lobe.RadiusY;
            float distSq = rx * rx + ry * ry;
            return Mathf.Exp(-0.35f * distSq) * lobe.Weight;
        }

        private static float SmoothMax(float a, float b, float k)
        {
            if (k <= 0.0001f)
                return Mathf.Max(a, b);
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(a, b, h) + k * h * (1f - h);
        }

        private void SelectBestArchipelagoCandidate()
        {
            int bestAttempt = 0;
            float bestLargestShare = GetLargestLandmassShare();
            if (bestLargestShare <= archipelagoMaxIslandShare)
                return;

            for (int noiseAttempt = 1; noiseAttempt < archipelagoGenerationAttempts; noiseAttempt++)
            {
                CreateNoiseFields(noiseAttempt);
                GenerateHemisphereBalancedLand();
                float largestShare = GetLargestLandmassShare();
                if (largestShare < bestLargestShare)
                {
                    bestLargestShare = largestShare;
                    bestAttempt = noiseAttempt;
                    if (largestShare <= archipelagoMaxIslandShare)
                        return;
                }
            }

            if (bestAttempt != archipelagoGenerationAttempts - 1)
            {
                CreateNoiseFields(bestAttempt);
                GenerateHemisphereBalancedLand();
            }

            if (bestLargestShare > archipelagoMaxIslandShare)
            {
                Debug.LogWarning(
                    $"[ProceduralHexWorld] Largest Archipelago island is {bestLargestShare:P1} " +
                    $"of land, above the configured {archipelagoMaxIslandShare:P1} limit. " +
                    "Increase archipelago noise cycles or reduce its land threshold.",
                    this);
            }
        }

        private float GetLargestLandmassShare()
        {
            int totalLandTiles = 0;
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    if (tiles[column, row].IsLand)
                        totalLandTiles++;
                }
            }

            if (totalLandTiles == 0)
                return 1f;

            var visited = new bool[mapWidth, mapHeight];
            var frontier = new Queue<Vector2Int>();
            int largestIsland = 0;
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    if (!tiles[column, row].IsLand || visited[column, row])
                        continue;

                    int islandSize = 0;
                    frontier.Enqueue(new Vector2Int(column, row));
                    visited[column, row] = true;
                    while (frontier.Count > 0)
                    {
                        Vector2Int current = frontier.Dequeue();
                        islandSize++;
                        List<Vector2Int> neighbors = GetNeighbors(current.x, current.y);
                        for (int i = 0; i < neighbors.Count; i++)
                        {
                            Vector2Int neighbor = neighbors[i];
                            if (!tiles[neighbor.x, neighbor.y].IsLand ||
                                visited[neighbor.x, neighbor.y])
                            {
                                continue;
                            }

                            visited[neighbor.x, neighbor.y] = true;
                            frontier.Enqueue(neighbor);
                        }
                    }

                    largestIsland = Mathf.Max(largestIsland, islandSize);
                }
            }

            return largestIsland / (float)totalLandTiles;
        }

        private void GenerateHemisphereBalancedLand()
        {
            GenerateLandCandidate(0f, false, false);
            if (HasHemisphereLandShare(
                    minimumHemisphereLandShare,
                    out bool northernDeficient))
            {
                return;
            }

            GenerateLandCandidate(
                maximumHemisphereLandScoreBias,
                northernDeficient,
                false);
            if (!HasHemisphereLandShare(
                    minimumHemisphereLandShare,
                    out _))
            {
                GenerateLandCandidate(
                    maximumHemisphereLandScoreBias,
                    true,
                    true);
                if (!HasHemisphereLandShare(
                        minimumHemisphereLandShare,
                        out _))
                {
                    Debug.LogWarning(
                        "[ProceduralHexWorld] Could not meet the minimum land share " +
                        "in both hemispheres.",
                        this);
                }
                return;
            }

            float lowBias = 0f;
            float highBias = maximumHemisphereLandScoreBias;
            for (int iteration = 0; iteration < 16; iteration++)
            {
                float bias = (lowBias + highBias) * 0.5f;
                GenerateLandCandidate(bias, northernDeficient, false);
                if (HasHemisphereLandShare(
                        minimumHemisphereLandShare,
                        out _))
                    highBias = bias;
                else
                    lowBias = bias;
            }

            GenerateLandCandidate(highBias, northernDeficient, false);
        }

        private void GenerateLandCandidate(
            float scoreBias,
            bool northernDeficient,
            bool balanceBothHemispheres)
        {
            northernLandScoreBias = balanceBothHemispheres || northernDeficient
                ? scoreBias
                : 0f;
            southernLandScoreBias = balanceBothHemispheres || !northernDeficient
                ? scoreBias
                : 0f;
            forcedOceanTiles = null;
            GenerateLandTerrainGrid();
            SeparateNarrowContinentConnections();
        }

        private bool HasHemisphereLandShare(
            float minimumShare,
            out bool northernDeficient)
        {
            GetHemisphereLandCounts(
                out int northernLandTiles,
                out int southernLandTiles);
            int totalLandTiles = northernLandTiles + southernLandTiles;
            if (totalLandTiles == 0)
            {
                northernDeficient = true;
                return false;
            }

            northernDeficient =
                northernLandTiles / (float)totalLandTiles < minimumShare;
            bool southernDeficient =
                southernLandTiles / (float)totalLandTiles < minimumShare;
            return !northernDeficient && !southernDeficient;
        }

        private void GetHemisphereLandCounts(
            out int northernLandTiles,
            out int southernLandTiles)
        {
            northernLandTiles = 0;
            southernLandTiles = 0;
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    if (!tiles[column, row].IsLand)
                        continue;

                    if (row >= mapHeight / 2)
                        northernLandTiles++;
                    else
                        southernLandTiles++;
                }
            }
        }

        private bool IsHemisphereBalancedMap()
        {
            return mapType == ProceduralHexMapType.Continents ||
                   mapType == ProceduralHexMapType.SmallContinents ||
                   mapType == ProceduralHexMapType.Archipelago;
        }

        private void GenerateLandTerrainGrid()
        {
            landTileCount = 0;
            desertTileCount = 0;
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    Vector3 center = GetTileCenter(column, row, 0f);
                    TerrainSample sample = SampleTerrain(center.x, center.z);
                    bool isLand = sample.IsLand;

                    ProceduralHexTerrain terrain = ClassifyTerrain(
                        isLand,
                        sample.Temperature,
                        sample.Humidity,
                        sample.Height,
                        sample.Ridge);
                    tiles[column, row] = new HexTile
                    {
                        IsLand = isLand,
                        Elevation = sample.Height,
                        Temperature = sample.Temperature,
                        Humidity = sample.Humidity,
                        Terrain = terrain
                    };
                    if (isLand)
                        landTileCount++;
                    if (terrain == ProceduralHexTerrain.Desert)
                        desertTileCount++;
                }
            }
        }

        private void CalculateTileLandCoverage()
        {
            const int directionCount = 12;
            const int radialSampleCount = 2;
            const float apothemRatio = 0.8660254f;
            int sampleCount = 1 + directionCount * radialSampleCount;

            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    Vector3 center = GetTileCenter(column, row, 0f);
                    int landSampleCount = SampleTerrain(center.x, center.z).IsLand ? 1 : 0;
                    for (int direction = 0; direction < directionCount; direction++)
                    {
                        float angleDegrees = direction * 30f;
                        float angle = angleDegrees * Mathf.Deg2Rad;
                        float sideAngle = Mathf.Round(angleDegrees / 60f) * 60f;
                        float sideDelta = Mathf.DeltaAngle(angleDegrees, sideAngle) *
                                          Mathf.Deg2Rad;
                        float boundaryRadius = tileRadius * apothemRatio /
                                               Mathf.Cos(sideDelta);
                        for (int radialSample = 0;
                             radialSample < radialSampleCount;
                             radialSample++)
                        {
                            float radiusScale = radialSample == 0 ? 0.5f : 0.98f;
                            float radius = boundaryRadius * radiusScale;
                            float x = center.x + Mathf.Cos(angle) * radius;
                            float z = center.z + Mathf.Sin(angle) * radius;
                            if (SampleTerrain(x, z).IsLand)
                                landSampleCount++;
                        }
                    }

                    HexTile tile = tiles[column, row];
                    tile.LandCoverage = landSampleCount / (float)sampleCount;
                    tile.IsFullyLand = landSampleCount == sampleCount;
                    tile.IsFullyWater = landSampleCount == 0;
                }
            }
        }

        private void SeparateNarrowContinentConnections()
        {
            if (!enableIsthmusSeparation)
                return;

            if (mapType != ProceduralHexMapType.Continents &&
                mapType != ProceduralHexMapType.SmallContinents &&
                mapType != ProceduralHexMapType.Archipelago)
            {
                return;
            }

            bool isArchipelago = mapType == ProceduralHexMapType.Archipelago;
            int maxErosionDepth = isArchipelago
                ? archipelagoNarrowConnectionMaxDistanceToWater
                : narrowConnectionMaxDistanceToWater;
            int baseMinCoreTiles = isArchipelago
                ? Mathf.Max(2, isthmusMinimumCoreTiles / 2)
                : Mathf.Max(4, isthmusMinimumCoreTiles);

            var accumulatedForcedOcean = new bool[mapWidth, mapHeight];
            bool anyCut = false;

            // Multi-scale progressive erosion: detect narrow necks from 1-tile half-width up to maxErosionDepth.
            // Checking smaller erosion depths first ensures medium/smaller landmasses (which might disappear
            // at larger erosion depths) still get cleanly separated from neighboring landmasses.
            for (int erosionLevel = 1; erosionLevel <= maxErosionDepth; erosionLevel++)
            {
                int[,] distanceToWater = CalculateDistanceToWater();
                int minimumCoreSize = isArchipelago
                    ? baseMinCoreTiles
                    : Mathf.Max(
                        baseMinCoreTiles,
                        landTileCount / (erosionLevel == 1 ? 140 : 90));

                if (SeparateIsthmusesAtErosionLevel(
                        distanceToWater,
                        erosionLevel,
                        minimumCoreSize,
                        accumulatedForcedOcean))
                {
                    anyCut = true;
                }
            }

            // Pinch-point bridge pass: sever remaining 1-tile-wide land bridges (especially between small islands
            // whose interiors are too thin to register as deep cores).
            if (removePinchPointBridges)
            {
                int minSideTiles = isArchipelago ? 4 : 8;
                if (RemovePinchPointLandBridges(minSideTiles, accumulatedForcedOcean))
                    anyCut = true;
            }

            if (!anyCut)
                return;

            // Remove tiny 1-2 tile land debris specks created immediately next to carved straits.
            CleanupStraitDebrisIslands(accumulatedForcedOcean, isArchipelago ? 1 : 2);

            forcedOceanTiles = accumulatedForcedOcean;

            // Re-synchronize tiles whose continuous center sample is pushed underwater by the smooth strait blend.
            landTileCount = 0;
            desertTileCount = 0;
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    HexTile tile = tiles[column, row];
                    if (accumulatedForcedOcean[column, row])
                    {
                        ConvertTileToForcedOcean(tile);
                        continue;
                    }

                    if (tile.IsLand && HasAdjacentForcedOcean(column, row, accumulatedForcedOcean))
                    {
                        Vector3 center = GetTileCenter(column, row, 0f);
                        if (!SampleTerrain(center.x, center.z).IsLand)
                        {
                            ConvertTileToForcedOcean(tile);
                            continue;
                        }
                    }

                    if (tile.IsLand)
                    {
                        landTileCount++;
                        if (tile.Terrain == ProceduralHexTerrain.Desert)
                            desertTileCount++;
                    }
                }
            }
        }

        private bool SeparateIsthmusesAtErosionLevel(
            int[,] distanceToWater,
            int erosionLevel,
            int minimumCoreSize,
            bool[,] accumulatedForcedOcean)
        {
            var labels = new int[mapWidth, mapHeight];
            var visited = new bool[mapWidth, mapHeight];
            var frontier = new Queue<Vector2Int>();
            var component = new List<Vector2Int>();
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                    labels[column, row] = -1;
            }

            int coreCount = 0;
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    if (!tiles[column, row].IsLand ||
                        distanceToWater[column, row] <= erosionLevel ||
                        visited[column, row])
                    {
                        continue;
                    }

                    component.Clear();
                    frontier.Enqueue(new Vector2Int(column, row));
                    visited[column, row] = true;
                    while (frontier.Count > 0)
                    {
                        Vector2Int current = frontier.Dequeue();
                        component.Add(current);
                        List<Vector2Int> neighbors = GetNeighbors(current.x, current.y);
                        for (int i = 0; i < neighbors.Count; i++)
                        {
                            Vector2Int neighbor = neighbors[i];
                            if (!tiles[neighbor.x, neighbor.y].IsLand ||
                                distanceToWater[neighbor.x, neighbor.y] <= erosionLevel ||
                                visited[neighbor.x, neighbor.y])
                            {
                                continue;
                            }

                            visited[neighbor.x, neighbor.y] = true;
                            frontier.Enqueue(neighbor);
                        }
                    }

                    if (component.Count < minimumCoreSize)
                        continue;

                    for (int i = 0; i < component.Count; i++)
                    {
                        Vector2Int coreTile = component[i];
                        labels[coreTile.x, coreTile.y] = coreCount;
                    }
                    coreCount++;
                }
            }

            if (coreCount < 2)
                return false;

            frontier.Clear();
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    if (labels[column, row] >= 0)
                        frontier.Enqueue(new Vector2Int(column, row));
                }
            }

            while (frontier.Count > 0)
            {
                Vector2Int current = frontier.Dequeue();
                List<Vector2Int> neighbors = GetNeighbors(current.x, current.y);
                for (int i = 0; i < neighbors.Count; i++)
                {
                    Vector2Int neighbor = neighbors[i];
                    if (!tiles[neighbor.x, neighbor.y].IsLand ||
                        labels[neighbor.x, neighbor.y] >= 0)
                    {
                        continue;
                    }

                    labels[neighbor.x, neighbor.y] = labels[current.x, current.y];
                    frontier.Enqueue(neighbor);
                }
            }

            var cutTiles = new bool[mapWidth, mapHeight];
            int cutTileCount = 0;
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    if (!tiles[column, row].IsLand || labels[column, row] < 0)
                        continue;

                    List<Vector2Int> neighbors = GetNeighbors(column, row);
                    for (int i = 0; i < neighbors.Count; i++)
                    {
                        Vector2Int neighbor = neighbors[i];
                        if (!tiles[neighbor.x, neighbor.y].IsLand ||
                            labels[neighbor.x, neighbor.y] < 0 ||
                            labels[neighbor.x, neighbor.y] == labels[column, row] ||
                            distanceToWater[column, row] > erosionLevel ||
                            distanceToWater[neighbor.x, neighbor.y] > erosionLevel)
                        {
                            continue;
                        }

                        if (!cutTiles[column, row])
                        {
                            cutTiles[column, row] = true;
                            cutTileCount++;
                        }
                        if (!cutTiles[neighbor.x, neighbor.y])
                        {
                            cutTiles[neighbor.x, neighbor.y] = true;
                            cutTileCount++;
                        }
                    }
                }
            }

            if (cutTileCount == 0)
                return false;

            bool[,] expandedCutTiles = ExpandCutMask(
                cutTiles,
                distanceToWater,
                erosionLevel + 1,
                isthmusChannelExpansionPasses);

            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    if (!expandedCutTiles[column, row])
                        continue;

                    accumulatedForcedOcean[column, row] = true;
                    ConvertTileToForcedOcean(tiles[column, row]);
                }
            }

            return true;
        }

        private bool RemovePinchPointLandBridges(
            int minimumSideTiles,
            bool[,] accumulatedForcedOcean)
        {
            bool anyRemoved = false;
            var cyclicNeighbors = new Vector2Int[6];
            var isLandNeighbor = new bool[6];
            var seedGroups = new List<Vector2Int>(3);

            // Up to 2 passes to catch chained 1-tile pinch bridges without eroding normal coastlines.
            for (int pass = 0; pass < 2; pass++)
            {
                var pinchCuts = new bool[mapWidth, mapHeight];
                int pinchCount = 0;

                for (int row = 0; row < mapHeight; row++)
                {
                    for (int column = 0; column < mapWidth; column++)
                    {
                        if (!tiles[column, row].IsLand)
                            continue;

                        GetCyclicNeighbors(column, row, cyclicNeighbors, isLandNeighbor);

                        int waterRuns = 0;
                        seedGroups.Clear();
                        for (int i = 0; i < 6; i++)
                        {
                            bool currentLand = isLandNeighbor[i];
                            bool prevLand = isLandNeighbor[(i + 5) % 6];
                            if (!currentLand && prevLand)
                                waterRuns++;
                            if (currentLand && !prevLand)
                                seedGroups.Add(cyclicNeighbors[i]);
                        }

                        if (waterRuns < 2 || seedGroups.Count < 2)
                            continue;

                        // Confirm at least two land groups on opposite sides of this pinch tile
                        // reach substantial landmass areas without passing through this tile.
                        int substantialSides = 0;
                        var blockedTile = new Vector2Int(column, row);
                        for (int g = 0; g < seedGroups.Count; g++)
                        {
                            if (CountReachableLandTiles(seedGroups[g], blockedTile, minimumSideTiles) >= minimumSideTiles)
                                substantialSides++;
                        }

                        if (substantialSides >= 2)
                        {
                            pinchCuts[column, row] = true;
                            pinchCount++;
                        }
                    }
                }

                if (pinchCount == 0)
                    break;

                anyRemoved = true;
                int[,] distanceToWater = CalculateDistanceToWater();
                int expansionPasses = Mathf.Min(1, isthmusChannelExpansionPasses);
                bool[,] expandedPinchCuts = ExpandCutMask(
                    pinchCuts,
                    distanceToWater,
                    1,
                    expansionPasses);

                for (int row = 0; row < mapHeight; row++)
                {
                    for (int column = 0; column < mapWidth; column++)
                    {
                        if (!expandedPinchCuts[column, row])
                            continue;

                        accumulatedForcedOcean[column, row] = true;
                        ConvertTileToForcedOcean(tiles[column, row]);
                    }
                }
            }

            return anyRemoved;
        }

        private bool[,] ExpandCutMask(
            bool[,] initialCutTiles,
            int[,] distanceToWater,
            int maxAllowedDistanceToWater,
            int expansionPasses)
        {
            bool[,] currentMask = (bool[,])initialCutTiles.Clone();
            for (int pass = 0; pass < expansionPasses; pass++)
            {
                bool[,] nextMask = (bool[,])currentMask.Clone();
                for (int row = 0; row < mapHeight; row++)
                {
                    for (int column = 0; column < mapWidth; column++)
                    {
                        if (!currentMask[column, row])
                            continue;

                        List<Vector2Int> neighbors = GetNeighbors(column, row);
                        for (int i = 0; i < neighbors.Count; i++)
                        {
                            Vector2Int neighbor = neighbors[i];
                            if (tiles[neighbor.x, neighbor.y].IsLand &&
                                distanceToWater[neighbor.x, neighbor.y] <= maxAllowedDistanceToWater)
                            {
                                nextMask[neighbor.x, neighbor.y] = true;
                            }
                        }
                    }
                }

                currentMask = nextMask;
            }

            return currentMask;
        }

        private void CleanupStraitDebrisIslands(bool[,] accumulatedForcedOcean, int maxDebrisSize)
        {
            if (maxDebrisSize <= 0)
                return;

            var visited = new bool[mapWidth, mapHeight];
            var frontier = new Queue<Vector2Int>();
            var component = new List<Vector2Int>();

            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    if (!tiles[column, row].IsLand || visited[column, row])
                        continue;

                    component.Clear();
                    frontier.Enqueue(new Vector2Int(column, row));
                    visited[column, row] = true;
                    bool touchesCarvedStrait = false;

                    while (frontier.Count > 0)
                    {
                        Vector2Int current = frontier.Dequeue();
                        component.Add(current);
                        if (HasAdjacentForcedOcean(current.x, current.y, accumulatedForcedOcean))
                            touchesCarvedStrait = true;

                        List<Vector2Int> neighbors = GetNeighbors(current.x, current.y);
                        for (int i = 0; i < neighbors.Count; i++)
                        {
                            Vector2Int neighbor = neighbors[i];
                            if (!tiles[neighbor.x, neighbor.y].IsLand || visited[neighbor.x, neighbor.y])
                                continue;

                            visited[neighbor.x, neighbor.y] = true;
                            frontier.Enqueue(neighbor);
                        }
                    }

                    if (touchesCarvedStrait && component.Count <= maxDebrisSize)
                    {
                        for (int i = 0; i < component.Count; i++)
                        {
                            Vector2Int debris = component[i];
                            accumulatedForcedOcean[debris.x, debris.y] = true;
                            ConvertTileToForcedOcean(tiles[debris.x, debris.y]);
                        }
                    }
                }
            }
        }

        private int CountReachableLandTiles(Vector2Int start, Vector2Int blocked, int limit)
        {
            if (start == blocked || !tiles[start.x, start.y].IsLand)
                return 0;

            var visited = new HashSet<Vector2Int> { blocked, start };
            var frontier = new Queue<Vector2Int>();
            frontier.Enqueue(start);
            int count = 0;

            while (frontier.Count > 0 && count < limit)
            {
                Vector2Int current = frontier.Dequeue();
                count++;
                if (count >= limit)
                    return count;

                List<Vector2Int> neighbors = GetNeighbors(current.x, current.y);
                for (int i = 0; i < neighbors.Count; i++)
                {
                    Vector2Int neighbor = neighbors[i];
                    if (!tiles[neighbor.x, neighbor.y].IsLand || !visited.Add(neighbor))
                        continue;

                    frontier.Enqueue(neighbor);
                }
            }

            return count;
        }

        private void GetCyclicNeighbors(
            int column,
            int row,
            Vector2Int[] outNeighbors,
            bool[] outIsLand)
        {
            // Pointy-top odd-r cyclic clockwise order: E, NE, NW, W, SW, SE
            bool isEven = (row & 1) == 0;
            int[] dx = isEven
                ? new[] { 1, 0, -1, -1, -1, 0 }
                : new[] { 1, 1, 0, -1, 0, 1 };
            int[] dy = { 0, 1, 1, 0, -1, -1 };

            for (int i = 0; i < 6; i++)
            {
                int nx = (column + dx[i]) % mapWidth;
                if (nx < 0)
                    nx += mapWidth;
                int ny = row + dy[i];
                if (ny < 0 || ny >= mapHeight)
                {
                    outNeighbors[i] = new Vector2Int(nx, Mathf.Clamp(ny, 0, mapHeight - 1));
                    outIsLand[i] = false;
                }
                else
                {
                    outNeighbors[i] = new Vector2Int(nx, ny);
                    outIsLand[i] = tiles[nx, ny].IsLand;
                }
            }
        }

        private bool HasAdjacentForcedOcean(int column, int row, bool[,] mask)
        {
            List<Vector2Int> neighbors = GetNeighbors(column, row);
            for (int i = 0; i < neighbors.Count; i++)
            {
                Vector2Int neighbor = neighbors[i];
                if (mask[neighbor.x, neighbor.y])
                    return true;
            }

            return false;
        }

        private static void ConvertTileToForcedOcean(HexTile tile)
        {
            tile.IsLand = false;
            tile.Elevation = -0.10f;
            tile.Terrain = ProceduralHexTerrain.Coast;
            tile.Feature = ProceduralHexFeature.None;
            tile.Resource = ProceduralHexResource.None;
        }

        private void MarkInlandLakes()
        {
            var visited = new bool[mapWidth, mapHeight];
            var frontier = new Queue<Vector2Int>();
            var component = new List<Vector2Int>();

            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    if (tiles[column, row].IsLand || visited[column, row])
                        continue;

                    component.Clear();
                    frontier.Enqueue(new Vector2Int(column, row));
                    visited[column, row] = true;
                    bool touchesOceanEdge = false;
                    while (frontier.Count > 0)
                    {
                        Vector2Int current = frontier.Dequeue();
                        component.Add(current);
                        if (current.y == 0 || current.y == mapHeight - 1)
                            touchesOceanEdge = true;
                        if (forcedOceanTiles != null &&
                            forcedOceanTiles[current.x, current.y])
                        {
                            touchesOceanEdge = true;
                        }

                        List<Vector2Int> neighbors = GetNeighbors(current.x, current.y);
                        for (int i = 0; i < neighbors.Count; i++)
                        {
                            Vector2Int neighbor = neighbors[i];
                            if (tiles[neighbor.x, neighbor.y].IsLand ||
                                visited[neighbor.x, neighbor.y])
                            {
                                continue;
                            }

                            visited[neighbor.x, neighbor.y] = true;
                            frontier.Enqueue(neighbor);
                        }
                    }

                    if (!touchesOceanEdge)
                    {
                        for (int i = 0; i < component.Count; i++)
                        {
                            Vector2Int lakeTile = component[i];
                            tiles[lakeTile.x, lakeTile.y].Terrain = ProceduralHexTerrain.Lake;
                            lakeTileCount++;
                        }
                    }
                }
            }
        }

        private static float SmoothStep01(float edge0, float edge1, float value)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge0, edge1, value));
        }

        private float EvaluateRawLandScore(float worldX, float worldZ, float threshold)
        {
            float nx = Mathf.Repeat(worldX + worldWidth * 0.5f, worldWidth) / worldWidth;
            float ny = Mathf.Clamp01((worldZ + mapDepth * 0.5f) / mapDepth);
            float landWarpX = landWarpXNoise != null && landDomainWarpStrength > 0f
                ? (Noise01(landWarpXNoise, worldX, worldZ) - 0.5f) * 2f * landDomainWarpStrength
                : 0f;
            float landWarpZ = landWarpZNoise != null && landDomainWarpStrength > 0f
                ? (Noise01(landWarpZNoise, worldX, worldZ) - 0.5f) * 2f * landDomainWarpStrength
                : 0f;
            float broad = Noise01(landNoise, worldX + landWarpX, worldZ + landWarpZ);
            float detail = Noise01(detailNoise, worldX + landWarpX * 0.5f, worldZ + landWarpZ * 0.5f);
            float coast = mapType == ProceduralHexMapType.Continents ||
                          mapType == ProceduralHexMapType.Pangaea ||
                          mapType == ProceduralHexMapType.SmallContinents
                ? Noise01(coastNoise, worldX, worldZ)
                : 0.5f;
            float score = GetLandScore(nx, ny, broad, detail, coast);
            if (IsHemisphereBalancedMap())
            {
                float northernWeight = Mathf.SmoothStep(
                    0f,
                    1f,
                    Mathf.InverseLerp(0.45f, 0.55f, ny));
                score += Mathf.Lerp(
                    southernLandScoreBias,
                    northernLandScoreBias,
                    northernWeight);
            }
            float forcedOceanBlend = GetForcedOceanBlend(worldX, worldZ);
            if (forcedOceanBlend > 0f)
            {
                float straitTarget = threshold - Mathf.Lerp(0.035f, 0.095f, forcedOceanBlend);
                score = Mathf.Lerp(score, Mathf.Min(score, straitTarget), forcedOceanBlend);
            }
            return score;
        }

        private TerrainSample SampleTerrain(float worldX, float worldZ)
        {
            float nx = Mathf.Repeat(worldX + worldWidth * 0.5f, worldWidth) / worldWidth;
            float ny = Mathf.Clamp01((worldZ + mapDepth * 0.5f) / mapDepth);
            float latitude = Mathf.Abs(ny * 2f - 1f);
            float climateX = worldX +
                (Noise01(biomeWarpXNoise, worldX, worldZ) - 0.5f) *
                2f * biomeDomainWarpStrength;
            float climateZ = worldZ +
                (Noise01(biomeWarpZNoise, worldX, worldZ) - 0.5f) *
                2f * biomeDomainWarpStrength;
            float climateLatitude = Mathf.Abs(
                (climateZ + mapDepth * 0.5f) * (2f / mapDepth) - 1f);
            float landWarpX = landWarpXNoise != null && landDomainWarpStrength > 0f
                ? (Noise01(landWarpXNoise, worldX, worldZ) - 0.5f) * 2f * landDomainWarpStrength
                : 0f;
            float landWarpZ = landWarpZNoise != null && landDomainWarpStrength > 0f
                ? (Noise01(landWarpZNoise, worldX, worldZ) - 0.5f) * 2f * landDomainWarpStrength
                : 0f;
            float broad = Noise01(landNoise, worldX + landWarpX, worldZ + landWarpZ);
            float detail = Noise01(detailNoise, worldX + landWarpX * 0.5f, worldZ + landWarpZ * 0.5f);
            float climateBroad = Noise01(landNoise, climateX, climateZ);
            float coast = mapType == ProceduralHexMapType.Continents ||
                          mapType == ProceduralHexMapType.Pangaea ||
                          mapType == ProceduralHexMapType.SmallContinents
                ? Noise01(coastNoise, worldX, worldZ)
                : 0.5f;
            float moisture = Noise01(moistureNoise, climateX, climateZ);
            float ridge = Noise01(ridgeNoise, climateX, climateZ);
            float threshold = GetLandThreshold();
            float score = GetLandScore(nx, ny, broad, detail, coast);
            if (IsHemisphereBalancedMap())
            {
                float northernWeight = Mathf.SmoothStep(
                    0f,
                    1f,
                    Mathf.InverseLerp(0.45f, 0.55f, ny));
                score += Mathf.Lerp(
                    southernLandScoreBias,
                    northernLandScoreBias,
                    northernWeight);
            }
            float forcedOceanBlend = GetForcedOceanBlend(worldX, worldZ);
            if (forcedOceanBlend > 0f)
            {
                // Gently depress carved isthmuses into natural coastal straits rather than radical deep-ocean cutouts.
                float organicShoreMod = (detail - 0.5f) * 0.032f + (coast - 0.5f) * 0.024f;
                float straitTarget = threshold - Mathf.Lerp(0.035f, 0.095f, forcedOceanBlend) + organicShoreMod * (1f - forcedOceanBlend * 0.45f);
                score = Mathf.Lerp(score, Mathf.Min(score, straitTarget), forcedOceanBlend);
            }
            float nonCliffLandBlend = Mathf.SmoothStep(
                0f,
                1f,
                Mathf.InverseLerp(threshold - 0.12f, threshold + 0.12f, score));
            float landBlend = nonCliffLandBlend;
            TerrainFeatureWeights features = SampleTerrainFeatureWeights(worldX, worldZ);

            // Coastal cliffs form a genuine steep elevation drop/step directly in the terrain mesh:
            // smooth brow at the top, straight steep cliff face plunging directly through sea level (y = 0)
            // without any narrow flat land bench at its foot, continuing underwater down to the flat seabed.
            CoastalGenerationSettings coastalCfg = GetCoastalSettings();
            float cliffBlend = 0f;
            float cliffPlungeBlend = 0f;
            float inlandShelfBlend = 0f;
            float steepLandBlend = nonCliffLandBlend;
            float signedScoreDelta = score - threshold;
            float signedShoreDist = signedScoreDelta >= 0f ? 10f * tileRadius : -10f * tileRadius;

            bool hasCliffInfluence = coastalCfg.enableCoastalCliffs &&
                                     (features.CoastalCliff > 0.001f ||
                                      features.CoastalCliffOffshore > 0.001f ||
                                      features.CoastalHighland > 0.001f);
            if (hasCliffInfluence)
            {
                float minGridRun = (Mathf.Sqrt(3f) * tileRadius / Mathf.Max(2, renderSubdivisions)) *
                                   Mathf.Max(0.8f, coastalCfg.cliffMinRunWidthInGridSteps);
                float cliffRunWidth = Mathf.Clamp(
                    Mathf.Max(tileRadius * 2.4f / Mathf.Max(2f, coastalCfg.cliffDropSteepness), minGridRun),
                    0.22f,
                    1.6f);

                if (Mathf.Abs(signedScoreDelta) < 0.20f)
                {
                    float gradEps = Mathf.Max(0.08f, tileRadius * 0.18f);
                    float dSx = (EvaluateRawLandScore(worldX + gradEps, worldZ, threshold) - score) / gradEps;
                    float dSz = (EvaluateRawLandScore(worldX, worldZ + gradEps, threshold) - score) / gradEps;
                    float gradMag = Mathf.Max(0.006f, Mathf.Sqrt(dSx * dSx + dSz * dSz));
                    signedShoreDist = signedScoreDelta / gradMag;

                    float u = Mathf.Clamp01(
                        Mathf.InverseLerp(-cliffRunWidth * 0.35f, cliffRunWidth * 0.52f, signedShoreDist));
                    float quadPlunge = u * (2f - u);
                    float underwaterFillet = Mathf.Lerp(0.72f, 1f, SmoothStep01(0f, 0.08f, u));
                    steepLandBlend = quadPlunge * underwaterFillet;
                }
                else
                {
                    steepLandBlend = signedScoreDelta > 0f ? 1f : 0f;
                }

                // IMPORTANT: Use SmoothStep01 (normalized 0..1 output), NOT Mathf.SmoothStep(from, to, t)
                // which previously capped cliffBlend at 0.65 and leaked a 35% flat land bench in front of cliffs.
                if (features.CoastalCliff > 0.001f)
                {
                    cliffBlend = SmoothStep01(0.05f, 0.50f, features.CoastalCliff);
                }

                float plungeMask = Mathf.Max(features.CoastalCliff, features.CoastalCliffOffshore);
                if (plungeMask > 0.001f)
                {
                    cliffPlungeBlend = SmoothStep01(0.05f, 0.32f, plungeMask);
                }

                if (features.CoastalHighland > 0.001f)
                {
                    float inlandGate = SmoothStep01(-0.05f * tileRadius, 0.35f * tileRadius, signedShoreDist);
                    if (cliffBlend > 0.001f && steepLandBlend < 0.999f)
                        inlandGate *= steepLandBlend;
                    inlandShelfBlend = Mathf.Pow(Mathf.Clamp01(features.CoastalHighland), 0.85f) * inlandGate;
                }

                landBlend = steepLandBlend < nonCliffLandBlend
                    ? Mathf.Lerp(nonCliffLandBlend, steepLandBlend, Mathf.Max(cliffBlend, cliffPlungeBlend))
                    : Mathf.Lerp(nonCliffLandBlend, steepLandBlend, Mathf.Max(cliffBlend, inlandShelfBlend));
            }

            float inland = Mathf.Clamp01((score - threshold) / 0.42f);
            float elevation = 0.25f + inland * 1.35f +
                              Mathf.Pow(Mathf.Max(0f, ridge - 0.68f), 2f) * 9f;

            // Plateaus & basins
            if (features.Plateau > 0.001f)
            {
                float shapedPlateau = Mathf.SmoothStep(0f, 1f, features.Plateau);
                elevation += plateauHeight * shapedPlateau;
            }
            if (features.Basin > 0.001f)
            {
                elevation = Mathf.Max(basinMinElevation, elevation - basinDepth * features.Basin);
            }

            // Coastal cliff headland highland shelf elevation:
            // Uses the broader inland CoastalHighland mask so cliff headlands extend naturally
            // inland as elevated tablelands/bluffs rather than narrow coastal ridges.
            float highlandBlend = Mathf.Max(cliffBlend, inlandShelfBlend);

            if (highlandBlend > 0.001f)
            {
                float maxCliffHeight = coastalCfg.cliffMaxHeight > 0.05f ? coastalCfg.cliffMaxHeight : 10f;
                float targetRimHeight = Mathf.Min(
                    coastalCfg.cliffMinRimHeight + coastalCfg.cliffShelfHeight * 0.55f,
                    maxCliffHeight);
                float additiveFade = 1f - Mathf.InverseLerp(targetRimHeight, targetRimHeight + 1.2f, elevation);
                float boostedElevation = Mathf.Min(
                    elevation + coastalCfg.cliffShelfHeight * 0.45f * additiveFade,
                    Mathf.Max(elevation, maxCliffHeight));
                float cliffTopElevation = Mathf.Max(boostedElevation, targetRimHeight);
                elevation = Mathf.Lerp(elevation, cliffTopElevation, highlandBlend);
            }

            // Tectonic mountain ranges
            if (features.MountainRange > 0.001f)
            {
                float rangeProfile = Mathf.Pow(Mathf.Clamp01(features.MountainRange), mountainRangeRidgeSharpness);
                elevation += mountainRangeHeight * rangeProfile;
                ridge = Mathf.Clamp01(Mathf.Max(ridge, 0.58f + features.MountainRange * 0.42f));
            }

            // Canyons & mountain passes carve navigable corridors through elevated ranges
            if (features.CanyonPass > 0.001f)
            {
                float passBlend = Mathf.SmoothStep(0f, 1f, features.CanyonPass) * canyonPassCarveStrength;
                elevation = Mathf.Lerp(elevation, Mathf.Min(elevation, canyonPassFloorHeight), passBlend);
                ridge = Mathf.Lerp(ridge, Mathf.Min(ridge, 0.42f), passBlend);
            }

            // Wetlands gently flatten low-lying marsh areas
            if (features.Wetland > 0.001f)
            {
                float marshBlend = Mathf.SmoothStep(0f, 1f, features.Wetland) * 0.65f;
                elevation = Mathf.Lerp(elevation, Mathf.Min(elevation, wetlandFlattenHeight), marshBlend);
            }

            float shelfDepth = coastalCfg.coastalShelfDepth > 0.01f ? coastalCfg.coastalShelfDepth : 0.16f;
            float deepSeabedDepth = coastalCfg.deepOceanSeabedDepth > 0.05f
                ? Mathf.Max(coastalCfg.deepOceanSeabedDepth, shelfDepth + 0.08f)
                : 0.55f;
            // Nearshore ("근해") -> Deep Ocean ("심해") seabed profile:
            // Right below a coastal cliff, the cliff plunges straight through y = 0 onto a flat shallow
            // nearshore coastal shelf (-shelfDepth), which extends across the nearshore zone before
            // sloping smoothly down into the deep ocean (-deepSeabedDepth) further offshore.
            float cliffBaseBlend = Mathf.Max(cliffBlend, cliffPlungeBlend);
            float nearshoreShelfSpan = Mathf.Lerp(0.02f, 0.085f, cliffBaseBlend);
            float offshoreSlope = SmoothStep01(nearshoreShelfSpan, 0.36f, threshold - score);
            // Keep narrow carved straits naturally shallower (coastal shelf) instead of plunging straight into abyssal ocean
            if (forcedOceanBlend > 0.001f)
            {
                float straitMaxSlope = Mathf.Lerp(1f, 0.28f, forcedOceanBlend);
                offshoreSlope = Mathf.Min(offshoreSlope, straitMaxSlope);
            }
            float baseWaterHeight = -Mathf.Lerp(shelfDepth, deepSeabedDepth, offshoreSlope);
            float cliffFaceRelief = 0f;
            if (cliffBlend > 0.001f && coastalCfg.cliffFaceReliefStrength > 0.0001f)
            {
                float faceMid = 4f * steepLandBlend * (1f - steepLandBlend);
                cliffFaceRelief = (detail - 0.5f) * 2f * coastalCfg.cliffFaceReliefStrength * faceMid * cliffBlend;
            }
            float height = Mathf.Lerp(baseWaterHeight, elevation, landBlend) + cliffFaceRelief;

            // Coastal shallows gently raise the submerged seabed (staying below sea level y = 0)
            // so they never protrude into round land peninsulas or block river mouths.
            if (features.Ford > 0.001f && height < 0f)
            {
                float fordBlend = Mathf.SmoothStep(0f, 1f, features.Ford);
                float submergedShallowHeight = -Mathf.Clamp(fordShallowHeight, 0.01f, 0.14f);
                if (height < submergedShallowHeight)
                {
                    height = Mathf.Lerp(height, submergedShallowHeight, fordBlend);
                }
            }

            bool isLand = height > 0f;
            float temperature = Mathf.Clamp01(
                1f - climateLatitude * 0.9f - Mathf.Max(0f, height) * 0.035f +
                (climateBroad - 0.5f) * 0.12f);
            float equatorRain = Mathf.Exp(-Mathf.Pow(climateLatitude / 0.16f, 2f)) * 0.14f;
            float subtropicalDry = Mathf.Exp(-Mathf.Pow((climateLatitude - 0.30f) / 0.14f, 2f)) * 0.18f;
            float humidity = Mathf.Clamp01(
                0.04f + moisture * 0.78f + equatorRain - subtropicalDry +
                features.Basin * basinHumidityBoost +
                features.Wetland * 0.22f +
                (mapType == ProceduralHexMapType.SmallContinents
                    ? smallContinentsHumidityBoost
                    : 0f));
            ProceduralHexTerrain terrain = ClassifyTerrain(
                isLand,
                temperature,
                humidity,
                height,
                ridge);
            Color oceanColor = GetTerrainColor(ProceduralHexTerrain.DeepOcean);
            Color landColor = GetTerrainColor(terrain);
            Color coastColor = GetTerrainColor(ProceduralHexTerrain.Coast);
            Color biomeColor = Color.Lerp(oceanColor, landColor, landBlend);
            float coastBlend = 1f - Mathf.Clamp01(Mathf.Abs(landBlend - 0.5f) * 2f);
            biomeColor = Color.Lerp(biomeColor, coastColor, coastBlend * 0.85f);
            float beachBlend = (1f - Mathf.SmoothStep(
                threshold + 0.01f,
                threshold + 0.17f,
                score)) * (1f - features.CoastalCliff * 0.9f);
            if (features.Ford > 0.001f)
            {
                beachBlend = Mathf.Max(beachBlend, features.Ford * 0.75f);
            }

            return new TerrainSample(
                height,
                temperature,
                humidity,
                latitude,
                ridge,
                isLand,
                beachBlend,
                biomeColor);
        }

        private float GetForcedOceanBlend(float worldX, float worldZ)
        {
            if (forcedOceanTiles == null)
                return 0f;

            float centerZ = 1.5f * tileRadius * (mapHeight - 1) * 0.5f;
            int row = Mathf.RoundToInt(
                (worldZ + centerZ) / (1.5f * tileRadius));
            if (row < -3 || row >= mapHeight + 3)
                return 0f;

            // Strong multi-scale organic domain warp breaks up hex-grid symmetry into natural curving straits
            float effectiveNoise = Mathf.Max(0.18f, isthmusCoastNoiseStrength);
            float warpScale = tileRadius * (0.65f + effectiveNoise * 2.8f);
            float warpX = 0f;
            float warpZ = 0f;
            if (detailNoise != null && coastNoise != null)
            {
                warpX = ((Noise01(detailNoise, worldX, worldZ) - 0.5f) * 1.15f +
                         (Noise01(coastNoise, worldX, worldZ) - 0.5f) * 0.95f) * warpScale;
                warpZ = ((Noise01(detailNoise, worldX + 37.3f, worldZ - 19.7f) - 0.5f) * 1.15f +
                         (Noise01(coastNoise, worldX - 23.1f, worldZ + 41.9f) - 0.5f) * 0.95f) * warpScale;
            }

            float warpedWorldX =
                Mathf.Repeat(worldX + warpX + worldWidth * 0.5f, worldWidth) -
                worldWidth * 0.5f;
            float warpedWorldZ = worldZ + warpZ;
            float centerX = warpedWorldX + worldWidth * 0.5f;
            int warpedRow = Mathf.RoundToInt(
                (warpedWorldZ + centerZ) / (1.5f * tileRadius));

            // Smooth metaball-style cubic density field instead of flat circular SDF stamps:
            // eliminates scalloped circular holes and creates continuous organic coastal channels.
            float invTileRadius = 1f / Mathf.Max(0.0001f, tileRadius);
            const float influenceRadius = 2.35f;
            float density = 0f;
            int rowMin = Mathf.Max(0, warpedRow - 3);
            int rowMax = Mathf.Min(mapHeight - 1, warpedRow + 3);

            for (int candidateRow = rowMin; candidateRow <= rowMax; candidateRow++)
            {
                float columnOffset = candidateRow % 2 == 0 ? 0f : 0.5f;
                int nearestColumn = Mathf.RoundToInt(
                    centerX / (Mathf.Sqrt(3f) * tileRadius) - columnOffset);
                for (int columnOffsetIndex = -3;
                     columnOffsetIndex <= 3;
                     columnOffsetIndex++)
                {
                    int column = nearestColumn + columnOffsetIndex;
                    column = (column % mapWidth + mapWidth) % mapWidth;
                    if (!forcedOceanTiles[column, candidateRow])
                        continue;

                    Vector3 tileCenter = GetTileCenter(column, candidateRow, 0f);
                    float dx = Mathf.Abs(warpedWorldX - tileCenter.x);
                    dx = Mathf.Min(dx, worldWidth - dx);
                    float dz = warpedWorldZ - tileCenter.z;
                    float dist = Mathf.Sqrt(dx * dx + dz * dz) * invTileRadius;
                    if (dist >= influenceRadius)
                        continue;

                    float t = 1f - dist / influenceRadius;
                    // Smooth cubic kernel (peaks softly at center, tapers smoothly to 0 with zero flat circle rim)
                    density += t * t * (3f - 2f * t);
                }
            }

            if (density <= 0.0001f)
                return 0f;

            // Smooth soft-saturation curve: single carved tiles gently form shallow straits,
            // wider carved corridors blend seamlessly without hard circular edges.
            return Mathf.SmoothStep(0f, 1f, 1f - Mathf.Exp(-density * 1.45f));
        }

        private float GetLandScore(float nx, float ny, float broad, float detail, float coast)
        {
            switch (mapType)
            {
                case ProceduralHexMapType.Pangaea:
                {
                    float organicNoise = broadNoiseWeight * broad + (1f - broadNoiseWeight) * detail;
                    float macroEnvelope = EvaluatePangaeaMacroEnvelope(nx, ny, broad, detail);
                    float shapeScore = macroEnvelope + (organicNoise - 0.5f) * (pangaeaNoiseInfluence * 1.45f);
                    return AddCoastIrregularity(shapeScore, coast, pangaeaLandThreshold, pangaeaCoastIrregularity);
                }
                case ProceduralHexMapType.Continents:
                case ProceduralHexMapType.SmallContinents:
                {
                    float baseScore = broadNoiseWeight * broad + (1f - broadNoiseWeight) * detail;
                    return AddCoastIrregularity(baseScore, coast, GetLandThreshold(), coastDetailStrength);
                }
                default:
                    return broadNoiseWeight * broad + (1f - broadNoiseWeight) * detail;
            }
        }

        private static float AddCoastIrregularity(
            float shapeScore,
            float coast,
            float threshold,
            float strength)
        {
            float distanceFromShore = Mathf.Abs(shapeScore - threshold);
            float shoreWeight = 1f - Mathf.SmoothStep(0.025f, 0.11f, distanceFromShore);
            return shapeScore + (coast - 0.5f) * strength * shoreWeight;
        }

        private float GetLandThreshold()
        {
            if (mapType == ProceduralHexMapType.SmallContinents)
                return smallContinentsLandThreshold;
            if (mapType == ProceduralHexMapType.Archipelago)
                return archipelagoLandThreshold;
            return mapType == ProceduralHexMapType.Continents
                ? continentsLandThreshold
                : pangaeaLandThreshold;
        }

        private static float Noise01(PeriodicTerrainNoise noise, float worldX, float worldZ)
        {
            return noise.GetHeight(worldX, worldZ) * 0.5f + 0.5f;
        }

        private static ProceduralHexTerrain ClassifyTerrain(
            bool isLand,
            float temperature,
            float humidity,
            float elevation,
            float ridge)
        {
            if (!isLand)
                return ProceduralHexTerrain.DeepOcean;
            if (ridge > 0.83f && elevation > 0.55f)
                return ProceduralHexTerrain.Mountain;
            if (ridge > 0.66f && elevation > 0.38f)
                return ProceduralHexTerrain.Hills;
            if (temperature < 0.18f)
                return ProceduralHexTerrain.Snow;
            if (temperature < 0.30f)
                return ProceduralHexTerrain.Tundra;
            if (temperature > 0.52f && humidity < 0.33f)
                return ProceduralHexTerrain.Desert;
            if (humidity < 0.47f)
                return ProceduralHexTerrain.Plains;
            return ProceduralHexTerrain.Grassland;
        }

        private void GenerateFeatures(System.Random random)
        {
            ForestVegetationSettings forestCfg = GetForestSettings();
            float jungleMinTemp = Mathf.Clamp01(forestCfg.jungleMinTemperature);
            float jungleMinHum = Mathf.Clamp01(forestCfg.jungleMinHumidity);
            float jungleChance = Mathf.Clamp01(forestCfg.jungleGenerationChance);
            float forestMinHum = Mathf.Clamp01(forestCfg.forestMinHumidity);
            float forestChance = Mathf.Clamp01(forestCfg.forestGenerationChance);
            bool allowSnowForest = forestCfg.allowForestOnSnowBiome;
            float snowForestChance = Mathf.Clamp01(forestCfg.snowForestGenerationChance);
            float clusterFreq = Mathf.Max(0.03f, forestCfg.woodlandClusterNoiseFrequency);
            float clusterStrength = Mathf.Clamp01(forestCfg.woodlandClusterNoiseStrength);

            var eligibleForForest = new bool[mapWidth, mapHeight];
            var isWooded = new bool[mapWidth, mapHeight];

            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    HexTile tile = tiles[column, row];
                    if (!tile.IsLand ||
                        tile.IsGlacier ||
                        tile.Terrain == ProceduralHexTerrain.Mountain ||
                        tile.Terrain == ProceduralHexTerrain.Glacier ||
                        tile.Terrain == ProceduralHexTerrain.CoastalCliff ||
                        tile.Terrain == ProceduralHexTerrain.CanyonPass)
                    {
                        continue;
                    }

                    Vector3 tileCenter = GetTileCenter(column, row, 0f);
                    float clusterNoise = EvaluatePeriodicForestNoise(
                        tileCenter.x + seed * 0.13f,
                        tileCenter.z - seed * 0.09f,
                        clusterFreq);
                    // Blend macro woodland noise with per-tile jitter so forests form natural organic groves
                    float stochasticRoll = (float)random.NextDouble();
                    float score = Mathf.Lerp(1f - stochasticRoll, clusterNoise, clusterStrength);

                    if (tile.Terrain == ProceduralHexTerrain.Snow)
                    {
                        if (allowSnowForest && tile.Humidity >= forestMinHum * 0.85f)
                        {
                            eligibleForForest[column, row] = true;
                            if (score >= 1f - snowForestChance)
                            {
                                tile.Feature = ProceduralHexFeature.Forest;
                                isWooded[column, row] = true;
                            }
                        }
                        continue;
                    }

                    bool canJungle = tile.Temperature >= jungleMinTemp && tile.Humidity >= jungleMinHum;
                    bool canForest = tile.Humidity >= forestMinHum;
                    if (canJungle || canForest)
                    {
                        eligibleForForest[column, row] = true;
                    }

                    if (canJungle && score >= 1f - jungleChance)
                    {
                        tile.Feature = ProceduralHexFeature.Jungle;
                        isWooded[column, row] = true;
                    }
                    else if (canForest && score >= 1f - forestChance)
                    {
                        tile.Feature = ProceduralHexFeature.Forest;
                        isWooded[column, row] = true;
                    }
                    else if (tile.Humidity > 0.64f && stochasticRoll < 0.35f)
                    {
                        tile.Feature = ProceduralHexFeature.Marsh;
                    }
                    else if (tile.Terrain == ProceduralHexTerrain.Desert && tile.Humidity < 0.22f && stochasticRoll < 0.05f)
                    {
                        tile.Feature = ProceduralHexFeature.Oasis;
                    }
                }
            }

            // Cellular automata smoothing passes: fill small 1-tile holes and round out choppy strips
            int smoothPasses = Mathf.Clamp(forestCfg.forestClusterSmoothingPasses, 0, 3);
            if (smoothPasses > 0)
            {
                var nextWooded = new bool[mapWidth, mapHeight];
                for (int pass = 0; pass < smoothPasses; pass++)
                {
                    for (int row = 0; row < mapHeight; row++)
                    {
                        for (int column = 0; column < mapWidth; column++)
                        {
                            bool currentlyWooded = isWooded[column, row];
                            if (!currentlyWooded && !eligibleForForest[column, row])
                            {
                                nextWooded[column, row] = false;
                                continue;
                            }

                            List<Vector2Int> neighbors = GetNeighbors(column, row);
                            int woodedNeighbors = 0;
                            for (int n = 0; n < neighbors.Count; n++)
                            {
                                Vector2Int nb = neighbors[n];
                                if (isWooded[nb.x, nb.y])
                                    woodedNeighbors++;
                            }

                            if (currentlyWooded)
                            {
                                // Keep forest tiles with at least 1 wooded neighbor (or 2 on later passes)
                                nextWooded[column, row] = woodedNeighbors >= 1;
                            }
                            else
                            {
                                // Fill interior gaps surrounded by 4+ wooded tiles
                                HexTile tile = tiles[column, row];
                                bool canFill = tile.Feature == ProceduralHexFeature.None && woodedNeighbors >= 4;
                                nextWooded[column, row] = canFill;
                            }
                        }
                    }

                    bool[,] swap = isWooded;
                    isWooded = nextWooded;
                    nextWooded = swap;
                }
            }

            // Optional isolated-tile pruning pass to remove awkward lone 1-tile forest specks
            if (forestCfg.pruneIsolatedForestTiles)
            {
                int minNeighbors = Mathf.Clamp(forestCfg.minForestTileNeighborsToKeep, 1, 3);
                var prunedWooded = new bool[mapWidth, mapHeight];
                for (int row = 0; row < mapHeight; row++)
                {
                    for (int column = 0; column < mapWidth; column++)
                    {
                        if (!isWooded[column, row])
                            continue;

                        List<Vector2Int> neighbors = GetNeighbors(column, row);
                        int woodedNeighbors = 0;
                        for (int n = 0; n < neighbors.Count; n++)
                        {
                            Vector2Int nb = neighbors[n];
                            if (isWooded[nb.x, nb.y])
                                woodedNeighbors++;
                        }

                        prunedWooded[column, row] = woodedNeighbors >= minNeighbors;
                    }
                }
                isWooded = prunedWooded;
            }

            // Sync smoothed woodland mask back to tiles
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    HexTile tile = tiles[column, row];
                    bool wasWooded = tile.Feature == ProceduralHexFeature.Forest ||
                                     tile.Feature == ProceduralHexFeature.Jungle;
                    bool nowWooded = isWooded[column, row];

                    if (wasWooded && !nowWooded)
                    {
                        tile.Feature = ProceduralHexFeature.None;
                    }
                    else if (!wasWooded && nowWooded && tile.Feature == ProceduralHexFeature.None)
                    {
                        tile.Feature = (tile.Temperature >= jungleMinTemp && tile.Humidity >= jungleMinHum)
                            ? ProceduralHexFeature.Jungle
                            : ProceduralHexFeature.Forest;
                    }
                }
            }
        }

        private void GenerateRivers(System.Random random)
        {
            int[,] distanceToWater = CalculateDistanceToWater(true);
            if (distanceToWater[0, 0] == int.MaxValue)
                return;

            bool isContinents = mapType == ProceduralHexMapType.Continents ||
                                mapType == ProceduralHexMapType.SmallContinents;
            float minimumSourceElevation = mapType == ProceduralHexMapType.Archipelago
                ? 0.3f
                : isContinents
                    ? 0.4f
                    : 0.55f;
            int minimumSourceWaterDistance = isContinents
                ? 2
                : 0;
            var sources = new List<Vector2Int>();
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    HexTile tile = tiles[column, row];
                    if (tile.IsFullyLand && tile.Elevation > minimumSourceElevation &&
                        distanceToWater[column, row] >= minimumSourceWaterDistance &&
                        tile.Terrain != ProceduralHexTerrain.Mountain)
                    {
                        sources.Add(new Vector2Int(column, row));
                    }
                }
            }

            Shuffle(sources, random);
            int targetRiverCount = Mathf.Max(
                2,
                Mathf.CeilToInt(landTileCount / 150f * 2f));
            var selectedSources = new List<Vector2Int>(targetRiverCount);
            int[,] distanceToExistingRivers = null;
            int initialSourceSpacing = isContinents
                ? continentsInitialRiverSourceSpacing
                : initialRiverSourceSpacing;
            int minimumSourceSpacingLimit = isContinents
                ? continentsMinimumRiverSourceSpacing
                : minimumRiverSourceSpacing;
            int minimumPathSpacing = isContinents
                ? continentsMinimumRiverPathSpacing
                : minimumRiverPathSpacing;
            int minimumSourceSpacing = initialSourceSpacing;
            while (sources.Count > 0 && riverCount < targetRiverCount)
            {
                int sourceIndex = GetMostDistantRiverSource(
                    sources,
                    selectedSources,
                    out int nearestSourceDistance);
                if (selectedSources.Count > 0 &&
                    nearestSourceDistance < minimumSourceSpacing)
                {
                    if (minimumSourceSpacing > minimumSourceSpacingLimit)
                    {
                        minimumSourceSpacing--;
                        continue;
                    }

                    break;
                }

                Vector2Int current = sources[sourceIndex];
                sources.RemoveAt(sourceIndex);
                if (tiles[current.x, current.y].HasRiver)
                    continue;

                List<Vector2Int> path = FindRiverPathToWater(current, distanceToWater);
                if (path.Count < 2)
                    continue;

                if (distanceToExistingRivers != null &&
                    IsRiverPathTooClose(
                        path,
                        distanceToExistingRivers,
                        minimumPathSpacing))
                {
                    continue;
                }

                bool joinsExistingRiver = false;
                for (int pathIndex = 1; pathIndex < path.Count - 1; pathIndex++)
                {
                    Vector2Int position = path[pathIndex];
                    if (!tiles[position.x, position.y].HasRiver)
                        continue;

                    joinsExistingRiver = true;
                    break;
                }

                if (joinsExistingRiver)
                    continue;

                bool madeRiver = false;
                for (int pathIndex = 0; pathIndex < path.Count; pathIndex++)
                {
                    Vector2Int position = path[pathIndex];
                    HexTile currentTile = tiles[position.x, position.y];
                    if (currentTile.HasRiver)
                        break;

                    currentTile.HasRiver = true;
                    currentTile.HasFreshWater = true;
                    if (pathIndex > 0)
                    {
                        currentTile.HasRiverPrevious = true;
                        currentTile.RiverPrevious = path[pathIndex - 1];
                    }
                    if (pathIndex + 1 < path.Count)
                    {
                        currentTile.HasRiverNext = true;
                        currentTile.RiverNext = path[pathIndex + 1];
                    }
                    madeRiver = true;
                }

                if (madeRiver)
                {
                    riverCount++;
                    selectedSources.Add(current);
                    distanceToExistingRivers = CalculateDistanceToExistingRivers();
                }
            }

            if (enableTributaries && riverCount > 0)
                GenerateTributaries(random, distanceToWater, minimumSourceElevation);

            AccumulateRiverFlow();
        }

        private void GenerateTributaries(
            System.Random random,
            int[,] distanceToWater,
            float minimumSourceElevation)
        {
            var candidates = new List<Vector2Int>();
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    HexTile tile = tiles[column, row];
                    if (tile.IsFullyLand &&
                        !tile.HasRiver &&
                        tile.Elevation > minimumSourceElevation * 0.9f &&
                        distanceToWater[column, row] >= 2 &&
                        tile.Terrain != ProceduralHexTerrain.Mountain)
                    {
                        candidates.Add(new Vector2Int(column, row));
                    }
                }
            }

            Shuffle(candidates, random);
            int maxTributaries = Mathf.RoundToInt(riverCount * 1.8f * tributaryDensity);
            int created = 0;
            var tributaryNodes = new List<Vector2Int>();
            for (int i = 0; i < candidates.Count && created < maxTributaries; i++)
            {
                Vector2Int source = candidates[i];
                if (tiles[source.x, source.y].HasRiver)
                    continue;

                bool tooCloseToTributary = false;
                for (int t = 0; t < tributaryNodes.Count; t++)
                {
                    if (GetWrappedCellDistance(source, tributaryNodes[t]) < 3)
                    {
                        tooCloseToTributary = true;
                        break;
                    }
                }
                if (tooCloseToTributary)
                    continue;

                List<Vector2Int> path = FindRiverPathToWater(source, distanceToWater);
                int confluenceIndex = -1;
                for (int p = 1; p < path.Count; p++)
                {
                    Vector2Int pos = path[p];
                    if (tiles[pos.x, pos.y].HasRiver && tiles[pos.x, pos.y].IsLand)
                    {
                        confluenceIndex = p;
                        break;
                    }
                }

                if (confluenceIndex < 2 || confluenceIndex > 10)
                    continue;

                Vector2Int confluenceTile = path[confluenceIndex];
                if (!IsFarEnoughFromRiverSource(
                        confluenceTile,
                        minimumRiverConfluenceDistanceFromSource))
                {
                    continue;
                }

                for (int t = 0; t < tributaryNodes.Count; t++)
                {
                    if (GetWrappedCellDistance(confluenceTile, tributaryNodes[t]) < 3)
                    {
                        tooCloseToTributary = true;
                        break;
                    }
                }
                if (tooCloseToTributary)
                    continue;

                bool blocked = false;
                for (int p = 0; p < confluenceIndex; p++)
                {
                    if (tiles[path[p].x, path[p].y].HasRiver)
                    {
                        blocked = true;
                        break;
                    }
                }
                if (blocked)
                    continue;

                for (int p = 0; p < confluenceIndex; p++)
                {
                    Vector2Int pos = path[p];
                    HexTile tile = tiles[pos.x, pos.y];
                    tile.HasRiver = true;
                    tile.HasFreshWater = true;
                    if (p > 0)
                    {
                        tile.HasRiverPrevious = true;
                        tile.RiverPrevious = path[p - 1];
                    }
                    tile.HasRiverNext = true;
                    tile.RiverNext = path[p + 1];
                }

                tributaryNodes.Add(source);
                tributaryNodes.Add(confluenceTile);
                created++;
            }
        }

        private bool IsFarEnoughFromRiverSource(
            Vector2Int riverPosition,
            int minimumDistance)
        {
            Vector2Int current = riverPosition;
            int maxPathLength = mapWidth * mapHeight;
            for (int distance = 0; distance < maxPathLength; distance++)
            {
                HexTile tile = tiles[current.x, current.y];
                if (!tile.HasRiverPrevious)
                    return distance >= minimumDistance;

                Vector2Int previous = tile.RiverPrevious;
                if (!IsInsideMap(previous.x, previous.y))
                    return false;

                HexTile previousTile = tiles[previous.x, previous.y];
                if (!previousTile.HasRiver ||
                    !previousTile.HasRiverNext ||
                    previousTile.RiverNext != current)
                {
                    return false;
                }

                current = previous;
            }

            return false;
        }

        private void AccumulateRiverFlow()
        {
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    tiles[column, row].RiverFlow = tiles[column, row].HasRiver ? 1f : 0f;
                }
            }

            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    HexTile head = tiles[column, row];
                    if (!head.HasRiver || head.HasRiverPrevious)
                        continue;

                    Vector2Int current = new Vector2Int(column, row);
                    for (int step = 0; step < mapWidth * mapHeight; step++)
                    {
                        HexTile tile = tiles[current.x, current.y];
                        if (!tile.HasRiverNext)
                            break;

                        Vector2Int next = tile.RiverNext;
                        HexTile nextTile = tiles[next.x, next.y];
                        if (!nextTile.IsLand || !nextTile.HasRiver)
                            break;

                        nextTile.RiverFlow += 1f;
                        current = next;
                    }
                }
            }
        }

        private bool IsRiverPathTooClose(
            IList<Vector2Int> path,
            int[,] distanceToExistingRivers,
            int minimumRiverPathSpacing)
        {
            for (int pathIndex = 0; pathIndex < path.Count - 1; pathIndex++)
            {
                Vector2Int position = path[pathIndex];
                if (!tiles[position.x, position.y].IsLand)
                    continue;

                if (distanceToExistingRivers[position.x, position.y] <
                    minimumRiverPathSpacing)
                {
                    return true;
                }
            }

            return false;
        }

        private int[,] CalculateDistanceToExistingRivers()
        {
            var distances = new int[mapWidth, mapHeight];
            var frontier = new Queue<Vector2Int>();
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    if (tiles[column, row].IsLand && tiles[column, row].HasRiver)
                    {
                        distances[column, row] = 0;
                        frontier.Enqueue(new Vector2Int(column, row));
                    }
                    else
                    {
                        distances[column, row] = int.MaxValue;
                    }
                }
            }

            while (frontier.Count > 0)
            {
                Vector2Int current = frontier.Dequeue();
                int nextDistance = distances[current.x, current.y] + 1;
                List<Vector2Int> neighbors = GetNeighbors(current.x, current.y);
                for (int i = 0; i < neighbors.Count; i++)
                {
                    Vector2Int neighbor = neighbors[i];
                    if (!tiles[neighbor.x, neighbor.y].IsLand ||
                        distances[neighbor.x, neighbor.y] != int.MaxValue)
                    {
                        continue;
                    }

                    distances[neighbor.x, neighbor.y] = nextDistance;
                    frontier.Enqueue(neighbor);
                }
            }

            return distances;
        }

        private int GetMostDistantRiverSource(
            List<Vector2Int> sources,
            List<Vector2Int> selectedSources,
            out int nearestSourceDistance)
        {
            nearestSourceDistance = int.MaxValue;
            if (selectedSources.Count == 0)
                return 0;

            int bestIndex = 0;
            int greatestMinimumDistance = -1;
            for (int sourceIndex = 0; sourceIndex < sources.Count; sourceIndex++)
            {
                int nearestRiverSource = int.MaxValue;
                for (int selectedIndex = 0;
                     selectedIndex < selectedSources.Count;
                     selectedIndex++)
                {
                    nearestRiverSource = Mathf.Min(
                        nearestRiverSource,
                        GetWrappedCellDistance(
                            sources[sourceIndex],
                            selectedSources[selectedIndex]));
                }

                if (nearestRiverSource <= greatestMinimumDistance)
                    continue;

                greatestMinimumDistance = nearestRiverSource;
                bestIndex = sourceIndex;
            }

            nearestSourceDistance = greatestMinimumDistance;
            return bestIndex;
        }

        private static bool IsRiverWaterDestination(HexTile tile)
        {
            return tile.IsFullyWater || tile.Terrain == ProceduralHexTerrain.Lake;
        }

        private int[,] CalculateDistanceToWater(bool fullyWaterTilesOnly = false)
        {
            var distances = new int[mapWidth, mapHeight];
            var frontier = new Queue<Vector2Int>();
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    bool isWater = fullyWaterTilesOnly
                        ? IsRiverWaterDestination(tiles[column, row])
                        : !tiles[column, row].IsLand;
                    if (!isWater)
                    {
                        distances[column, row] = int.MaxValue;
                        continue;
                    }

                    distances[column, row] = 0;
                    frontier.Enqueue(new Vector2Int(column, row));
                }
            }

            while (frontier.Count > 0)
            {
                Vector2Int current = frontier.Dequeue();
                int nextDistance = distances[current.x, current.y] + 1;
                List<Vector2Int> neighbors = GetNeighbors(current.x, current.y);
                for (int i = 0; i < neighbors.Count; i++)
                {
                    Vector2Int neighbor = neighbors[i];
                    if (distances[neighbor.x, neighbor.y] != int.MaxValue)
                        continue;

                    distances[neighbor.x, neighbor.y] = nextDistance;
                    frontier.Enqueue(neighbor);
                }
            }

            return distances;
        }

        private List<Vector2Int> FindRiverPathToWater(
            Vector2Int source,
            int[,] distanceToWater)
        {
            var costs = new float[mapWidth, mapHeight];
            var previous = new Vector2Int[mapWidth, mapHeight];
            var hasPrevious = new bool[mapWidth, mapHeight];
            var closed = new bool[mapWidth, mapHeight];
            var inFrontier = new bool[mapWidth, mapHeight];
            var frontier = new List<Vector2Int>();
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                    costs[column, row] = float.PositiveInfinity;
            }

            costs[source.x, source.y] = 0f;
            frontier.Add(source);
            inFrontier[source.x, source.y] = true;
            Vector2Int destination = source;
            bool foundWater = false;

            while (frontier.Count > 0)
            {
                int bestIndex = 0;
                Vector2Int bestPosition = frontier[0];
                float bestScore = costs[bestPosition.x, bestPosition.y] +
                                  distanceToWater[bestPosition.x, bestPosition.y];
                for (int i = 1; i < frontier.Count; i++)
                {
                    Vector2Int position = frontier[i];
                    float score = costs[position.x, position.y] +
                                  distanceToWater[position.x, position.y];
                    if (score < bestScore)
                    {
                        bestIndex = i;
                        bestPosition = position;
                        bestScore = score;
                    }
                }

                frontier.RemoveAt(bestIndex);
                inFrontier[bestPosition.x, bestPosition.y] = false;
                if (closed[bestPosition.x, bestPosition.y])
                    continue;
                if (IsRiverWaterDestination(tiles[bestPosition.x, bestPosition.y]))
                {
                    destination = bestPosition;
                    foundWater = true;
                    break;
                }

                closed[bestPosition.x, bestPosition.y] = true;
                HexTile currentTile = tiles[bestPosition.x, bestPosition.y];
                List<Vector2Int> neighbors = GetNeighbors(bestPosition.x, bestPosition.y);
                for (int i = 0; i < neighbors.Count; i++)
                {
                    Vector2Int neighbor = neighbors[i];
                    if (closed[neighbor.x, neighbor.y])
                        continue;

                    HexTile candidate = tiles[neighbor.x, neighbor.y];
                    if (!currentTile.IsLand && candidate.IsLand)
                        continue;
                    float uphill = candidate.IsLand
                        ? Mathf.Max(0f, candidate.Elevation - currentTile.Elevation)
                        : 0f;
                    float nextCost = costs[bestPosition.x, bestPosition.y] +
                                     1f + uphill * 16f;
                    if (nextCost >= costs[neighbor.x, neighbor.y])
                        continue;

                    costs[neighbor.x, neighbor.y] = nextCost;
                    previous[neighbor.x, neighbor.y] = bestPosition;
                    hasPrevious[neighbor.x, neighbor.y] = true;
                    if (!inFrontier[neighbor.x, neighbor.y])
                    {
                        frontier.Add(neighbor);
                        inFrontier[neighbor.x, neighbor.y] = true;
                    }
                }
            }

            if (!foundWater)
                return new List<Vector2Int>();

            var path = new List<Vector2Int>();
            Vector2Int pathPosition = destination;
            path.Add(pathPosition);
            while (pathPosition != source)
            {
                if (!hasPrevious[pathPosition.x, pathPosition.y])
                    return new List<Vector2Int>();

                pathPosition = previous[pathPosition.x, pathPosition.y];
                path.Add(pathPosition);
            }

            path.Reverse();
            return path;
        }

        private void PlaceResources(System.Random random)
        {
            var locations = new List<Vector2Int>(mapWidth * mapHeight);
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                    locations.Add(new Vector2Int(column, row));
            }

            Shuffle(locations, random);
            for (int i = 0; i < locations.Count; i++)
            {
                Vector2Int location = locations[i];
                HexTile tile = tiles[location.x, location.y];
                if (tile.IsFullyWater &&
                    tile.Terrain != ProceduralHexTerrain.Lake)
                {
                    double marineRoll = random.NextDouble();
                    double marineChance = tile.Terrain == ProceduralHexTerrain.Coast ||
                                          tile.Terrain == ProceduralHexTerrain.Lake
                        ? 0.08
                        : 0.025;
                    if (marineRoll < marineChance)
                    {
                        tile.Resource = ProceduralHexResource.Marine;
                        marineResourceCount++;
                    }

                    continue;
                }

                if (!tile.IsFullyLand)
                    continue;

                if (tile.Terrain == ProceduralHexTerrain.Mountain ||
                    tile.Terrain == ProceduralHexTerrain.Glacier ||
                    tile.IsGlacier)
                    continue;

                double roll = random.NextDouble();
                if (roll < 0.026)
                    tile.Resource = ProceduralHexResource.Bonus;
                else if (roll < 0.043)
                    tile.Resource = ProceduralHexResource.Strategic;
                else if (roll < 0.06)
                    tile.Resource = ProceduralHexResource.Luxury;
            }
        }

        private void PlaceStartingLocations()
        {
            var candidates = new List<StartCandidate>();
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    HexTile tile = tiles[column, row];
                    if (!tile.IsLand || tile.IsGlacier ||
                        tile.Terrain == ProceduralHexTerrain.Mountain ||
                        tile.Terrain == ProceduralHexTerrain.Snow ||
                        tile.Terrain == ProceduralHexTerrain.Glacier ||
                        tile.Terrain == ProceduralHexTerrain.CoastalCliff ||
                        tile.Terrain == ProceduralHexTerrain.Shallows)
                    {
                        continue;
                    }

                    float score = tile.Terrain == ProceduralHexTerrain.Grassland ? 2.5f :
                        tile.Terrain == ProceduralHexTerrain.Plains ? 1.8f :
                        tile.Terrain == ProceduralHexTerrain.Desert ? 0.55f : 0.8f;
                    if (tile.HasFreshWater)
                        score += 1.8f;
                    if (tile.Resource == ProceduralHexResource.Bonus)
                        score += 0.8f;
                    if (HasAdjacentCoast(column, row))
                        score += 0.5f;

                    List<Vector2Int> neighbors = GetNeighbors(column, row);
                    for (int i = 0; i < neighbors.Count; i++)
                    {
                        HexTile neighbor = tiles[neighbors[i].x, neighbors[i].y];
                        if (neighbor.IsLand && neighbor.Terrain != ProceduralHexTerrain.Mountain)
                            score += 0.18f;
                        if (neighbor.Resource != ProceduralHexResource.None)
                            score += 0.12f;
                    }

                    candidates.Add(new StartCandidate(
                        new Vector2Int(column, row),
                        score));
                }
            }

            candidates.Sort((first, second) => second.Score.CompareTo(first.Score));
            int count = Mathf.Min(Mathf.Max(1, playerCount), candidates.Count);
            var selected = new List<StartCandidate>(count);
            float minimumSpacing = Mathf.Max(
                4f,
                Mathf.Sqrt(mapWidth * mapHeight / (float)Mathf.Max(1, count)) * 0.42f);

            while (selected.Count < count)
            {
                int bestIndex = -1;
                float bestScore = float.NegativeInfinity;
                for (int i = 0; i < candidates.Count; i++)
                {
                    StartCandidate candidate = candidates[i];
                    if (candidate.Selected)
                        continue;

                    float nearestDistance = float.MaxValue;
                    for (int j = 0; j < selected.Count; j++)
                    {
                        nearestDistance = Mathf.Min(nearestDistance, GetWrappedCellDistance(
                            candidate.Position,
                            selected[j].Position));
                    }

                    float spacingScore = selected.Count == 0
                        ? 0f
                        : Mathf.Min(nearestDistance, minimumSpacing) * 0.5f -
                          Mathf.Max(0f, minimumSpacing - nearestDistance) * 1.2f;
                    float totalScore = candidate.Score + spacingScore;
                    if (totalScore > bestScore)
                    {
                        bestScore = totalScore;
                        bestIndex = i;
                    }
                }

                if (bestIndex < 0)
                    break;

                StartCandidate chosen = candidates[bestIndex];
                chosen.Selected = true;
                selected.Add(chosen);
                tiles[chosen.Position.x, chosen.Position.y].IsStartingLocation = true;
            }

            startPositions = new Vector3[selected.Count];
            for (int i = 0; i < selected.Count; i++)
            {
                Vector2Int location = selected[i].Position;
                startPositions[i] = GetTileCenter(
                    location.x,
                    location.y,
                    Mathf.Max(0.06f, tiles[location.x, location.y].Elevation));
            }
        }

        private void BuildVisuals()
        {
            if (terrainMaterial == null || oceanMaterial == null)
            {
                throw new InvalidOperationException(
                    "[ProceduralHexWorld] Assign the terrain and ocean materials in the Inspector.");
            }

            generatedRoot = new GameObject("Generated Wrapped World").transform;
            generatedRoot.SetParent(transform, false);

            var riverBuilder = new HexMeshBuilder();
            var curvedRiverSegments = new List<CurvedRiverSegment>();
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    HexTile tile = tiles[column, row];
                    if (tile.HasRiver && !tile.HasRiverPrevious)
                        AddRiverGeometry(riverBuilder, column, row, curvedRiverSegments);
                }
            }

            chunkWorldSize = Mathf.Max(4f, chunkWorldSize);
            chunkCountX = Mathf.Max(1, Mathf.CeilToInt(worldWidth / chunkWorldSize));
            chunkCountZ = Mathf.Max(1, Mathf.CeilToInt(mapDepth / chunkWorldSize));
            actualChunkWidth = worldWidth / chunkCountX;
            actualChunkDepth = mapDepth / chunkCountZ;

            var layers = new List<MeshLayer>();
            Mesh terrainMesh = BuildSmoothTerrainMesh(curvedRiverSegments, out TerrainHeightGrid heightGrid);
            generatedMeshes.Add(terrainMesh);
            layers.Add(new MeshLayer("Smooth Terrain", terrainMesh, terrainMaterial, true, false));
            BuildForestVegetation(heightGrid, curvedRiverSegments);
            ApplyForestCanopyAOToTerrainMesh(terrainMesh);
            AddNavMeshAreaLayers(layers, terrainMesh, curvedRiverSegments);

            Mesh oceanMesh = BuildCoastalOceanMesh(heightGrid);
            generatedMeshes.Add(oceanMesh);
            layers.Add(new MeshLayer("Ocean", oceanMesh, CreateCoastalOceanMaterial(), false, true));

            if (showHexGridOverlay)
            {
                AddMeshLayer(
                    layers,
                    "Hex Tile Boundaries",
                    BuildHexBoundaryMesh(),
                    hexBoundaryColor,
                    CreateHexBoundaryMaterial());
            }

            var featureBuilders = new Dictionary<ProceduralHexFeature, HexMeshBuilder>();
            var resourceBuilders = new Dictionary<ProceduralHexResource, HexMeshBuilder>();
            var startBuilder = new HexMeshBuilder();

            bool renderForestPlaceholders = ShouldRenderPlaceholderForestMarkers();
            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    HexTile tile = tiles[column, row];
                    Vector3 center = GetTileCenter(column, row, 0f);
                    float top = Mathf.Max(0.06f, GetSurfaceHeight(center.x, center.z));
                    if (tile.Feature != ProceduralHexFeature.None)
                    {
                        bool isForestFeature = tile.Feature == ProceduralHexFeature.Forest ||
                                               tile.Feature == ProceduralHexFeature.Jungle;
                        if (!isForestFeature || renderForestPlaceholders)
                        {
                            HexMeshBuilder featureBuilder = GetBuilder(
                                featureBuilders,
                                tile.Feature);
                            AddFeatureGeometry(featureBuilder, tile.Feature, center, top);
                        }
                    }

                    if (tile.Resource != ProceduralHexResource.None)
                    {
                        float resourceBase = tile.Resource == ProceduralHexResource.Marine
                            ? 0f
                            : top;
                        GetBuilder(resourceBuilders, tile.Resource).AddOctahedron(
                            center + Vector3.up * (resourceBase + 0.12f),
                            tileRadius * 0.18f,
                            0.32f);
                    }

                    if (tile.IsStartingLocation)
                    {
                        startBuilder.AddCone(
                            center + Vector3.up * (top + 0.08f),
                            tileRadius * 0.18f,
                            0.9f,
                            5);
                    }
                }
            }

            foreach (KeyValuePair<ProceduralHexFeature, HexMeshBuilder> entry in featureBuilders)
                AddMeshLayer(layers, $"Features - {entry.Key}", entry.Value, GetFeatureColor(entry.Key));

            foreach (KeyValuePair<ProceduralHexResource, HexMeshBuilder> entry in resourceBuilders)
                AddMeshLayer(layers, $"Resources - {entry.Key}", entry.Value, GetResourceColor(entry.Key));

            AddMeshLayer(layers, "Rivers", riverBuilder, riverDeepColor, CreateRiverMaterial());
            if (enablePolarGlaciers && polarGlacierTileCount > 0)
            {
                AddMeshLayer(layers, "Polar Glaciers", BuildPolarGlacierIcebergMesh(), polarGlacierColor);
            }
            AddMeshLayer(layers, "Starting Locations", startBuilder, new Color(1f, 0.72f, 0.16f));

            if (targetCamera == null)
                targetCamera = Camera.main;
            chunkWorldSize = Mathf.Max(4f, chunkWorldSize);
            maxChunksPerFrame = Mathf.Max(1, maxChunksPerFrame);
            extraChunkMargin = Mathf.Max(0, extraChunkMargin);
            BuildChunkMeshData(layers);
            UpdateLoadedChunks();
        }

        private void BuildChunkMeshData(List<MeshLayer> layers)
        {
            chunkMeshData.Clear();
            chunkCountX = Mathf.Max(1, Mathf.CeilToInt(worldWidth / chunkWorldSize));
            chunkCountZ = Mathf.Max(1, Mathf.CeilToInt(mapDepth / chunkWorldSize));
            actualChunkWidth = worldWidth / chunkCountX;
            actualChunkDepth = mapDepth / chunkCountZ;

            for (int layerIndex = 0; layerIndex < layers.Count; layerIndex++)
            {
                MeshLayer layer = layers[layerIndex];
                Mesh mesh = layer.Mesh;
                var uv0 = new List<Vector4>();
                var uv1 = new List<Vector4>();
                var uv2 = new List<Vector4>();
                var uv3 = new List<Vector4>();
                mesh.GetUVs(0, uv0);
                mesh.GetUVs(1, uv1);
                mesh.GetUVs(2, uv2);
                mesh.GetUVs(3, uv3);
                Vector3[] sourceVertices = mesh.vertices;
                Vector3[] sourceNormals = mesh.normals;
                Color[] sourceColors = mesh.colors;
                int[] sourceTriangles = mesh.GetTriangles(0);
                var layerChunks = new Dictionary<Vector2Int, ChunkMeshBuilder>();

                for (int triangleIndex = 0; triangleIndex < sourceTriangles.Length; triangleIndex += 3)
                {
                    int first = sourceTriangles[triangleIndex];
                    int second = sourceTriangles[triangleIndex + 1];
                    int third = sourceTriangles[triangleIndex + 2];
                    Vector3 center = (sourceVertices[first] +
                                      sourceVertices[second] +
                                      sourceVertices[third]) / 3f;
                    float wrappedCenterX = Mathf.Repeat(
                        center.x + worldWidth * 0.5f,
                        worldWidth) - worldWidth * 0.5f;
                    float wrapOffset = wrappedCenterX - center.x;
                    int chunkX = Mathf.Clamp(
                        Mathf.FloorToInt((wrappedCenterX + worldWidth * 0.5f) / actualChunkWidth),
                        0,
                        chunkCountX - 1);
                    int chunkZ = Mathf.Clamp(
                        Mathf.FloorToInt((center.z + mapDepth * 0.5f) / actualChunkDepth),
                        0,
                        chunkCountZ - 1);
                    var key = new Vector2Int(chunkX, chunkZ);
                    if (!layerChunks.TryGetValue(key, out ChunkMeshBuilder builder))
                    {
                        builder = new ChunkMeshBuilder(layer, sourceNormals.Length > 0,
                            sourceColors.Length > 0, uv0.Count == sourceVertices.Length,
                            uv1.Count == sourceVertices.Length, uv2.Count == sourceVertices.Length,
                            uv3.Count == sourceVertices.Length);
                        layerChunks.Add(key, builder);
                    }

                    builder.AddTriangle(
                        sourceVertices[first], sourceVertices[second], sourceVertices[third],
                        GetArrayValue(sourceNormals, first), GetArrayValue(sourceNormals, second),
                        GetArrayValue(sourceNormals, third), GetArrayValue(sourceColors, first),
                        GetArrayValue(sourceColors, second), GetArrayValue(sourceColors, third),
                        GetArrayValue(uv0, first), GetArrayValue(uv0, second),
                        GetArrayValue(uv0, third), GetArrayValue(uv1, first),
                        GetArrayValue(uv1, second), GetArrayValue(uv1, third),
                        GetArrayValue(uv2, first), GetArrayValue(uv2, second),
                        GetArrayValue(uv2, third), GetArrayValue(uv3, first),
                        GetArrayValue(uv3, second), GetArrayValue(uv3, third), wrapOffset);
                }

                foreach (KeyValuePair<Vector2Int, ChunkMeshBuilder> entry in layerChunks)
                {
                    if (!chunkMeshData.TryGetValue(entry.Key, out List<ChunkLayerMeshData> chunkLayers))
                    {
                        chunkLayers = new List<ChunkLayerMeshData>();
                        chunkMeshData.Add(entry.Key, chunkLayers);
                    }
                    chunkLayers.Add(entry.Value.Build());
                }

                generatedMeshes.Remove(mesh);
                DestroyOwnedObject(mesh);
            }
        }

        private static T GetArrayValue<T>(IList<T> values, int index)
        {
            return values != null && index < values.Count ? values[index] : default;
        }

        private void UpdateLoadedChunks()
        {
            if (chunkMeshData.Count == 0)
                return;
            if (targetCamera == null)
                targetCamera = Camera.main;
            if (targetCamera == null)
                return;

            float viewDown = Mathf.Abs(Vector3.Dot(targetCamera.transform.forward, Vector3.down));
            float halfHeight = targetCamera.orthographic
                ? targetCamera.orthographicSize
                : targetCamera.transform.position.y * 0.5f;
            float halfDepth = halfHeight / Mathf.Max(0.25f, viewDown);
            float halfWidth = halfHeight * targetCamera.aspect + halfDepth *
                Mathf.Abs(targetCamera.transform.forward.x);
            Vector3 cameraPosition = targetCamera.transform.position;
            float margin = chunkWorldSize * (extraChunkMargin + 1);
            float minX = cameraPosition.x - halfWidth - margin;
            float maxX = cameraPosition.x + halfWidth + margin;
            float minZ = cameraPosition.z - halfDepth - margin;
            float maxZ = cameraPosition.z + halfDepth + margin;

            requiredChunks.Clear();
            int firstCopy = Mathf.FloorToInt((minX + worldWidth * 0.5f) / worldWidth) - 1;
            int lastCopy = Mathf.FloorToInt((maxX + worldWidth * 0.5f) / worldWidth) + 1;
            int minChunkZ = Mathf.Max(
                0,
                Mathf.FloorToInt((minZ + mapDepth * 0.5f) / actualChunkDepth));
            int maxChunkZ = Mathf.Min(
                chunkCountZ - 1,
                Mathf.FloorToInt((maxZ + mapDepth * 0.5f) / actualChunkDepth));
            for (int copy = firstCopy; copy <= lastCopy; copy++)
            {
                float localMinX = minX - copy * worldWidth;
                float localMaxX = maxX - copy * worldWidth;
                if (localMaxX < -worldWidth * 0.5f || localMinX > worldWidth * 0.5f)
                    continue;

                int minChunkX = Mathf.Max(
                    0,
                    Mathf.FloorToInt((localMinX + worldWidth * 0.5f) / actualChunkWidth));
                int maxChunkX = Mathf.Min(
                    chunkCountX - 1,
                    Mathf.FloorToInt((localMaxX + worldWidth * 0.5f) / actualChunkWidth));
                for (int chunkZ = minChunkZ; chunkZ <= maxChunkZ; chunkZ++)
                {
                    for (int chunkX = minChunkX; chunkX <= maxChunkX; chunkX++)
                    {
                        Vector2Int key = new Vector2Int(chunkX, chunkZ);
                        if (chunkMeshData.ContainsKey(key))
                            requiredChunks.Add(new Vector3Int(copy, chunkX, chunkZ));
                    }
                }
            }

            chunksToCreate.Clear();
            foreach (Vector3Int key in requiredChunks)
            {
                if (!loadedChunks.ContainsKey(key))
                    chunksToCreate.Add(key);
            }
            chunksToCreate.Sort((first, second) =>
            {
                Vector3 firstCenter = GetChunkCenter(first);
                Vector3 secondCenter = GetChunkCenter(second);
                return (firstCenter - cameraPosition).sqrMagnitude.CompareTo(
                    (secondCenter - cameraPosition).sqrMagnitude);
            });

            int createCount = Mathf.Min(maxChunksPerFrame, chunksToCreate.Count);
            for (int index = 0; index < createCount; index++)
                LoadChunk(chunksToCreate[index]);

            chunksToRemove.Clear();
            if (createCount == chunksToCreate.Count)
            {
                foreach (KeyValuePair<Vector3Int, GameObject> entry in loadedChunks)
                {
                    if (!requiredChunks.Contains(entry.Key))
                        chunksToRemove.Add(entry.Key);
                }
            }
            for (int index = 0; index < chunksToRemove.Count; index++)
                UnloadChunk(chunksToRemove[index]);
        }

        private Vector3 GetChunkCenter(Vector3Int key)
        {
            return new Vector3(
                -worldWidth * 0.5f + (key.y + 0.5f) * actualChunkWidth +
                key.x * worldWidth,
                0f,
                -mapDepth * 0.5f + (key.z + 0.5f) * actualChunkDepth);
        }

        private void LoadChunk(Vector3Int key)
        {
            var chunkObject = new GameObject($"Chunk {key.x}:{key.y}:{key.z}");
            chunkObject.transform.SetParent(generatedRoot, false);
            chunkObject.transform.localPosition = Vector3.right * (key.x * worldWidth);
            List<ChunkLayerMeshData> layers = chunkMeshData[new Vector2Int(key.y, key.z)];
            for (int i = 0; i < layers.Count; i++)
            {
                ChunkLayerMeshData data = layers[i];
                Mesh mesh = data.CreateMesh();
                generatedMeshes.Add(mesh);
                var layerObject = new GameObject(data.Layer.Name);
                layerObject.transform.SetParent(chunkObject.transform, false);
                if (data.Layer.IsNavMeshColliderOnly)
                {
                    AttachNavMeshColliderLayer(layerObject, mesh, data.Layer.NavMeshAreaIndex);
                    continue;
                }

                layerObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = layerObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = data.Layer.Material;
                renderer.shadowCastingMode = data.Layer.IsOcean
                    ? ShadowCastingMode.Off
                    : ShadowCastingMode.On;
                renderer.receiveShadows = !data.Layer.IsOcean;
                if (data.Layer.UsesPeriodicTerrainShader)
                {
                    var properties = new MaterialPropertyBlock();
                    properties.SetFloat(WorldWidthProperty, worldWidth);
                    if (overrideMaterialBlendSettings)
                    {
                        ApplyTerrainBlendProperties(properties);
                    }
                    ApplyCoastalCliffShaderProperties(properties);
                    ApplyForestFloorShaderProperties(properties);
                    renderer.SetPropertyBlock(properties);
                }
            }
            loadedChunks.Add(key, chunkObject);
            OnForestChunkLoaded(key);
            NotifyChunksChangedForNavMesh();
        }

        private void UnloadChunk(Vector3Int key)
        {
            if (!loadedChunks.TryGetValue(key, out GameObject chunkObject))
                return;
            MeshFilter[] filters = chunkObject.GetComponentsInChildren<MeshFilter>();
            for (int i = 0; i < filters.Length; i++)
            {
                Mesh mesh = filters[i].sharedMesh;
                if (mesh != null)
                {
                    generatedMeshes.Remove(mesh);
                    DestroyOwnedObject(mesh);
                }
            }
            MeshCollider[] colliders = chunkObject.GetComponentsInChildren<MeshCollider>();
            for (int i = 0; i < colliders.Length; i++)
            {
                Mesh mesh = colliders[i].sharedMesh;
                if (mesh != null)
                {
                    generatedMeshes.Remove(mesh);
                    DestroyOwnedObject(mesh);
                }
            }
            DestroyOwnedObject(chunkObject);
            loadedChunks.Remove(key);
            OnForestChunkUnloaded(key);
            NotifyChunksChangedForNavMesh();
        }

        private Mesh BuildSmoothTerrainMesh(
            List<CurvedRiverSegment> curvedRiverSegments,
            out TerrainHeightGrid heightGrid)
        {
            int segmentsX = mapWidth * renderSubdivisions;
            int segmentsZ = mapHeight * renderSubdivisions;
            int columns = segmentsX + 1;
            int rows = segmentsZ + 1;
            float stepX = worldWidth / segmentsX;
            float stepZ = mapDepth / segmentsZ;
            float startX = -worldWidth * 0.5f;
            float startZ = -mapDepth * 0.5f;
            int vertexCount = columns * rows;
            var vertices = new Vector3[vertexCount];
            var normals = new Vector3[vertexCount];
            var colors = new Color[vertexCount];
            var heights = new float[vertexCount];
            var climateData = new List<Vector4>(vertexCount);
            var biomeColors = new List<Vector4>(vertexCount);
            var surfaceData = new List<Vector4>(vertexCount);
            var uvs = new List<Vector2>(vertexCount);

            for (int row = 0; row < rows; row++)
            {
                float worldZ = startZ + row * stepZ;
                for (int column = 0; column < columns; column++)
                {
                    float worldX = startX + column * stepX;
                    int index = row * columns + column;

                    // Mirror exact seam column (column == segmentsX) from column == 0 so wrapped
                    // world copies always meet with bit-for-bit identical height and vertex attributes.
                    if (column == segmentsX)
                    {
                        int seamSource = row * columns;
                        heights[index] = heights[seamSource];
                        vertices[index] = new Vector3(worldX, heights[seamSource], worldZ);
                        colors[index] = colors[seamSource];
                        climateData.Add(climateData[seamSource]);
                        biomeColors.Add(biomeColors[seamSource]);
                        surfaceData.Add(surfaceData[seamSource]);
                        uvs.Add(new Vector2(1f, row / (float)segmentsZ));
                        continue;
                    }
                    TerrainSample sample = SampleTerrain(worldX, worldZ);
                    TerrainFeatureWeights featureWeights = SampleTerrainFeatureWeights(worldX, worldZ);
                    float riverbankBlend = SampleRiverbankBlend(worldX, worldZ, curvedRiverSegments, out float riverbedCarve);
                    float riverMouthMask = SampleRiverMouthMask(worldX, worldZ);
                    CoastalGenerationSettings coastalCfg = GetCoastalSettings();
                    float effectiveCarve = riverbedCarve * (1f - featureWeights.Ford * 0.65f);
                    float carvedHeight;
                    if (riverMouthMask > 0.01f && effectiveCarve > 0.01f)
                    {
                        // Smoothly carve the estuary channel through the shoreline so terrain never blocks or clips river mouths
                        float mouthCarve = effectiveCarve * Mathf.Lerp(
                            riverbedCarveDepth,
                            coastalCfg.riverMouthCarveDepth,
                            riverMouthMask);
                        carvedHeight = sample.Height - mouthCarve;
                        // Gently depress any thin coastal lip right along the estuary centerline below sea level
                        if (riverMouthMask > 0.35f && effectiveCarve > 0.45f && carvedHeight > -0.02f && carvedHeight < 0.09f)
                        {
                            float lipFlatten = SmoothStep01(0.35f, 0.75f, riverMouthMask) *
                                               SmoothStep01(0.45f, 0.85f, effectiveCarve);
                            carvedHeight = Mathf.Lerp(carvedHeight, -0.03f, lipFlatten);
                        }
                    }
                    else
                    {
                        carvedHeight = sample.Height > 0.04f
                            ? Mathf.Max(0.01f, sample.Height - effectiveCarve * riverbedCarveDepth)
                            : sample.Height;
                    }
                    heights[index] = carvedHeight;
                    vertices[index] = new Vector3(worldX, carvedHeight, worldZ);
                    HexBiomeInfluence neighborInfluence = SampleHexBiomeInfluence(
                        worldX,
                        worldZ,
                        sample);
                    float blendedTemperature = Mathf.Lerp(
                        sample.Temperature,
                        neighborInfluence.Temperature,
                        hexNeighborInfluence);
                    float blendedHumidity = Mathf.Lerp(
                        sample.Humidity,
                        neighborInfluence.Humidity,
                        hexNeighborInfluence);
                    float blendedRidge = Mathf.Lerp(
                        sample.Ridge,
                        neighborInfluence.Ridge,
                        hexNeighborInfluence);
                    float blendedShore = Mathf.Max(
                        sample.BeachBlend,
                        neighborInfluence.ShoreBlend * hexNeighborInfluence) *
                        (1f - featureWeights.CoastalCliff * 0.92f);
                    Color blendedBiomeColor = Color.Lerp(
                        sample.BiomeColor,
                        neighborInfluence.BiomeColor,
                        hexNeighborInfluence);
                    colors[index] = new Color(
                        riverbankBlend,
                        0f,
                        blendedShore,
                        Mathf.Clamp01(featureWeights.CoastalCliff));
                    climateData.Add(new Vector4(
                        sample.Latitude,
                        blendedTemperature,
                        blendedHumidity,
                        blendedHumidity));
                    biomeColors.Add(new Vector4(
                        blendedBiomeColor.r,
                        blendedBiomeColor.g,
                        blendedBiomeColor.b,
                        1f));
                    float wetlandProbability = Mathf.Clamp01(Mathf.Max(
                        featureWeights.Wetland,
                        Mathf.Max(
                            Mathf.InverseLerp(0.45f, 0.78f, blendedHumidity) *
                            Mathf.Max(blendedShore, riverbankBlend),
                            neighborInfluence.WetlandWeight * hexNeighborInfluence)));
                    surfaceData.Add(new Vector4(
                        blendedRidge,
                        Mathf.Max(blendedHumidity, neighborInfluence.ForestWeight * hexNeighborInfluence),
                        0f,
                        wetlandProbability));
                    uvs.Add(new Vector2(
                        column / (float)segmentsX,
                        row / (float)segmentsZ));
                }
            }

            CoastalGenerationSettings meshCoastalCfg = GetCoastalSettings();
            int cliffSmoothPasses = Mathf.Clamp(meshCoastalCfg.cliffContourSmoothingPasses, 0, 5);
            float cliffSmoothStrength = Mathf.Clamp01(meshCoastalCfg.cliffContourSmoothingStrength);
            if (meshCoastalCfg.enableCoastalCliffs && cliffSmoothPasses > 0 && cliffSmoothStrength > 0.001f)
            {
                // Contour-tangential smoothing: smooths sub-cell grid aliasing strictly ALONG the local
                // elevation contour (perpendicular to the height gradient) instead of blurring across the
                // vertical cliff drop. Preserves full cliff rim height & crispness while never pulling
                // submerged cliff-foot vertices above sea level into a flat coastal bench.
                float SampleHeightGridBilinear(float sampleCol, float sampleRow)
                {
                    float wrappedCol = Mathf.Repeat(sampleCol, segmentsX);
                    float clampedRow = Mathf.Clamp(sampleRow, 0f, segmentsZ - 0.0001f);
                    int c0 = Mathf.FloorToInt(wrappedCol) % segmentsX;
                    int c1 = (c0 + 1) % segmentsX;
                    int r0 = Mathf.Clamp(Mathf.FloorToInt(clampedRow), 0, segmentsZ - 1);
                    int r1 = r0 + 1;
                    float uc = wrappedCol - Mathf.Floor(wrappedCol);
                    float ur = clampedRow - r0;
                    float h0 = Mathf.Lerp(heights[r0 * columns + c0], heights[r0 * columns + c1], uc);
                    float h1 = Mathf.Lerp(heights[r1 * columns + c0], heights[r1 * columns + c1], uc);
                    return Mathf.Lerp(h0, h1, ur);
                }

                float tangentStepWorld = 0.85f * Mathf.Min(stepX, stepZ);
                var smoothedHeights = new float[vertexCount];
                for (int pass = 0; pass < cliffSmoothPasses; pass++)
                {
                    Array.Copy(heights, smoothedHeights, vertexCount);
                    for (int row = 1; row < rows - 1; row++)
                    {
                        int rowOffset = row * columns;
                        int prevRow = (row - 1) * columns;
                        int nextRow = (row + 1) * columns;
                        for (int column = 0; column < segmentsX; column++)
                        {
                            int idx = rowOffset + column;
                            float cliffMask = colors[idx].a;
                            if (cliffMask <= 0.05f)
                                continue;

                            int leftCol = column == 0 ? segmentsX - 1 : column - 1;
                            int rightCol = column + 1 == segmentsX ? 0 : column + 1;

                            float gx = (heights[rowOffset + rightCol] - heights[rowOffset + leftCol]) / (stepX * 2f);
                            float gz = (heights[nextRow + column] - heights[prevRow + column]) / (stepZ * 2f);
                            float gradSq = gx * gx + gz * gz;
                            if (gradSq <= 0.0004f)
                                continue;

                            float invGrad = 1f / Mathf.Sqrt(gradSq);
                            float tx = -gz * invGrad;
                            float tz = gx * invGrad;
                            float dc = (tx * tangentStepWorld) / stepX;
                            float dr = (tz * tangentStepWorld) / stepZ;

                            float hMinus = SampleHeightGridBilinear(column - dc, row - dr);
                            float hPlus = SampleHeightGridBilinear(column + dc, row + dr);
                            float contourAvg = 0.25f * hMinus + 0.5f * heights[idx] + 0.25f * hPlus;

                            float blend = cliffSmoothStrength * SmoothStep01(0.05f, 0.45f, cliffMask);
                            float nextHeight = Mathf.Lerp(heights[idx], contourAvg, blend);
                            if (heights[idx] <= 0f)
                            {
                                nextHeight = Mathf.Min(nextHeight, 0f);
                            }
                            smoothedHeights[idx] = nextHeight;
                        }
                        smoothedHeights[rowOffset + segmentsX] = smoothedHeights[rowOffset];
                    }

                    Array.Copy(smoothedHeights, heights, vertexCount);
                }

                for (int i = 0; i < vertexCount; i++)
                {
                    Vector3 v = vertices[i];
                    v.y = heights[i];
                    vertices[i] = v;
                }
            }

            for (int row = 0; row < rows; row++)
            {
                int rowOffset = row * columns;
                int lowerRow = Mathf.Max(0, row - 1);
                int upperRow = Mathf.Min(segmentsZ, row + 1);
                for (int column = 0; column < columns; column++)
                {
                    int idx = rowOffset + column;
                    if (column == segmentsX)
                    {
                        normals[idx] = normals[rowOffset];
                        continue;
                    }

                    int leftColumn = column == 0 ? segmentsX - 1 : column - 1;
                    int rightColumn = column + 1 == segmentsX ? 0 : column + 1;
                    float centerHeight = heights[idx];
                    float leftHeight = heights[rowOffset + leftColumn];
                    float rightHeight = heights[rowOffset + rightColumn];
                    float lowerHeight = heights[lowerRow * columns + column];
                    float upperHeight = heights[upperRow * columns + column];
                    float slopeX = (leftHeight - rightHeight) / (stepX * 2f);
                    float slopeZ = (lowerHeight - upperHeight) / (stepZ * 2f);

                    // At the submerged cliff-foot crease where the steep cliff wall meets the flat seabed,
                    // bias toward the cliff-side upwind slope so central-difference averaging with the flat
                    // seabed never creates a flat-lit lip right above the waterline.
                    if (colors[idx].a > 0.18f && centerHeight <= 0.04f)
                    {
                        bool hasCliffNeighbor =
                            leftHeight > 0.06f || rightHeight > 0.06f ||
                            lowerHeight > 0.06f || upperHeight > 0.06f ||
                            heights[lowerRow * columns + leftColumn] > 0.08f ||
                            heights[lowerRow * columns + rightColumn] > 0.08f ||
                            heights[upperRow * columns + leftColumn] > 0.08f ||
                            heights[upperRow * columns + rightColumn] > 0.08f;

                        if (hasCliffNeighbor)
                        {
                            float dLeft = leftHeight - centerHeight;
                            float dRight = centerHeight - rightHeight;
                            float upwindX = (Mathf.Abs(dLeft) >= Mathf.Abs(dRight) ? dLeft : dRight) / stepX;

                            float dLower = lowerHeight - centerHeight;
                            float dUpper = centerHeight - upperHeight;
                            float upwindZ = (Mathf.Abs(dLower) >= Mathf.Abs(dUpper) ? dLower : dUpper) / stepZ;

                            slopeX = Mathf.Lerp(slopeX, upwindX, 0.72f);
                            slopeZ = Mathf.Lerp(slopeZ, upwindZ, 0.72f);
                        }
                    }

                    normals[idx] = new Vector3(slopeX, 1f, slopeZ).normalized;
                }
            }

            var triangles = new int[segmentsX * segmentsZ * 6];
            int triangleIndex = 0;
            bool useAdaptiveDiag = meshCoastalCfg.adaptiveCliffTriangulation;
            for (int row = 0; row < segmentsZ; row++)
            {
                for (int column = 0; column < segmentsX; column++)
                {
                    int bottomLeft = row * columns + column;
                    int bottomRight = bottomLeft + 1;
                    int topLeft = bottomLeft + columns;
                    int topRight = topLeft + 1;

                    // Orient each quad's split diagonal along the local elevation contour (smaller
                    // height difference) so diagonal coastal cliffs and ridges never sawtooth.
                    bool splitBlToTr = useAdaptiveDiag &&
                        Mathf.Abs(heights[bottomLeft] - heights[topRight]) <
                        Mathf.Abs(heights[topLeft] - heights[bottomRight]);

                    if (splitBlToTr)
                    {
                        triangles[triangleIndex++] = bottomLeft;
                        triangles[triangleIndex++] = topLeft;
                        triangles[triangleIndex++] = topRight;
                        triangles[triangleIndex++] = bottomLeft;
                        triangles[triangleIndex++] = topRight;
                        triangles[triangleIndex++] = bottomRight;
                    }
                    else
                    {
                        triangles[triangleIndex++] = bottomLeft;
                        triangles[triangleIndex++] = topLeft;
                        triangles[triangleIndex++] = bottomRight;
                        triangles[triangleIndex++] = bottomRight;
                        triangles[triangleIndex++] = topLeft;
                        triangles[triangleIndex++] = topRight;
                    }
                }
            }

            var mesh = new Mesh
            {
                name = "Smooth Wrapped Terrain",
                indexFormat = vertexCount > 65535
                    ? IndexFormat.UInt32
                    : IndexFormat.UInt16
            };
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.colors = colors;
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, climateData);
            mesh.SetUVs(2, biomeColors);
            mesh.SetUVs(3, surfaceData);
            mesh.SetTriangles(triangles, 0, false);
            mesh.RecalculateBounds();
            heightGrid = new TerrainHeightGrid(heights, columns, rows, startX, startZ, stepX, stepZ);
            return mesh;
        }

        private float SampleRiverbankBlend(
            float worldX,
            float worldZ,
            List<CurvedRiverSegment> curvedRiverSegments,
            out float riverbedCarve)
        {
            riverbedCarve = 0f;
            if (riverCount == 0)
                return 0f;

            float wrappedWorldX =
                Mathf.Repeat(worldX + worldWidth * 0.5f, worldWidth) -
                worldWidth * 0.5f;
            float centerZ = 1.5f * tileRadius * (mapHeight - 1) * 0.5f;
            int nearestRow = Mathf.RoundToInt(
                (worldZ + centerZ) / (1.5f * tileRadius));
            float centerX = wrappedWorldX + worldWidth * 0.5f;
            float horizontalSpacing = Mathf.Sqrt(3f) * tileRadius;
            float bankWidth = tileRadius * riverbankWidthInTileRadii;
            float blend = 0f;

            for (int row = Mathf.Max(0, nearestRow - 2);
                 row <= Mathf.Min(mapHeight - 1, nearestRow + 2);
                 row++)
            {
                float columnOffset = row % 2 == 0 ? 0f : 0.5f;
                int nearestColumn = Mathf.RoundToInt(
                    centerX / horizontalSpacing - columnOffset);
                for (int columnOffsetIndex = -2;
                     columnOffsetIndex <= 2;
                     columnOffsetIndex++)
                {
                    int column = nearestColumn + columnOffsetIndex;
                    column = (column % mapWidth + mapWidth) % mapWidth;
                    HexTile tile = tiles[column, row];
                    if (tile.Terrain == ProceduralHexTerrain.Lake)
                    {
                        Vector3 lakeCenter = GetTileCenter(column, row, 0f);
                        lakeCenter.x += Mathf.Round((wrappedWorldX - lakeCenter.x) / worldWidth) *
                                        worldWidth;
                        float lakeDistance = Vector2.Distance(
                            new Vector2(wrappedWorldX, worldZ),
                            new Vector2(lakeCenter.x, lakeCenter.z));
                        float lakeShore = 1f - Mathf.SmoothStep(
                            tileRadius * 0.72f,
                            tileRadius * (0.95f + riverbankWidthInTileRadii * 0.5f),
                            lakeDistance);
                        blend = Mathf.Max(blend, lakeShore * 0.65f);
                    }
                }
            }

            if (curvedRiverSegments != null && curvedRiverSegments.Count > 0)
            {
                float maxSearchRadius = Mathf.Max(bankWidth, tileRadius * 0.45f) * 2.6f;
                for (int i = 0; i < curvedRiverSegments.Count; i++)
                {
                    CurvedRiverSegment seg = curvedRiverSegments[i];
                    if (worldZ < seg.MinZ - maxSearchRadius || worldZ > seg.MaxZ + maxSearchRadius)
                        continue;

                    float segMidX = (seg.Start.x + seg.End.x) * 0.5f;
                    float shiftX = Mathf.Round((wrappedWorldX - segMidX) / worldWidth) * worldWidth;
                    float localX = wrappedWorldX - shiftX;
                    if (localX < seg.MinX - maxSearchRadius || localX > seg.MaxX + maxSearchRadius)
                        continue;

                    float distance = DistanceToRiverSegment(
                        new Vector2(localX, worldZ),
                        seg.Start,
                        seg.End);
                    float riverMouthBoost = SampleRiverMouthMask(worldX, worldZ);
                    float carveWidthMult = Mathf.Lerp(1.6f, Mathf.Max(1.6f, GetCoastalSettings().riverMouthCarveWidthMultiplier), riverMouthBoost);
                    float carveRadius = Mathf.Max(tileRadius * 0.14f, seg.HalfWidth * carveWidthMult);
                    float candidateCarve = 1f - Mathf.SmoothStep(
                        seg.HalfWidth * 0.35f,
                        carveRadius,
                        distance);
                    riverbedCarve = Mathf.Max(riverbedCarve, candidateCarve);

                    float outerBankRadius = seg.HalfWidth * 1.08f + bankWidth * 0.15f;
                    float candidateBlend = 1f - Mathf.SmoothStep(
                        seg.HalfWidth * 0.25f,
                        Mathf.Max(seg.HalfWidth * 0.4f, outerBankRadius),
                        distance);
                    blend = Mathf.Max(blend, candidateBlend);
                }
            }

            return blend;
        }

        private static float DistanceToRiverSegment(
            Vector2 point,
            Vector2 start,
            Vector2 end)
        {
            Vector2 segment = end - start;
            float lengthSquared = segment.sqrMagnitude;
            float t = lengthSquared > 0.000001f
                ? Mathf.Clamp01(Vector2.Dot(point - start, segment) / lengthSquared)
                : 0f;
            return Vector2.Distance(point, start + segment * t);
        }

        private HexMeshBuilder BuildHexBoundaryMesh()
        {
            var builder = new HexMeshBuilder();
            int segmentsPerEdge = Mathf.Max(4, renderSubdivisions);
            float halfWidth = tileRadius * hexBoundaryLineWidth;
            float edgeDistortion = tileRadius * hexBoundaryDistortion;

            for (int row = 0; row < mapHeight; row++)
            {
                for (int column = 0; column < mapWidth; column++)
                {
                    Vector3 center = GetTileCenter(column, row, 0f);
                    for (int edge = 0; edge < 3; edge++)
                    {
                        float startAngle = Mathf.Deg2Rad * (30f + 60f * edge);
                        float endAngle = Mathf.Deg2Rad * (30f + 60f * (edge + 1));
                        Vector3 start = center + new Vector3(
                            Mathf.Cos(startAngle) * tileRadius,
                            0f,
                            Mathf.Sin(startAngle) * tileRadius);
                        Vector3 end = center + new Vector3(
                            Mathf.Cos(endAngle) * tileRadius,
                            0f,
                            Mathf.Sin(endAngle) * tileRadius);
                        Vector3 edgeDirection = (end - start).normalized;
                        Vector3 offsetDirection = new Vector3(
                            -edgeDirection.z,
                            0f,
                            edgeDirection.x);
                        if (offsetDirection.x < -0.0001f ||
                            (Mathf.Abs(offsetDirection.x) <= 0.0001f &&
                             offsetDirection.z < 0f))
                        {
                            offsetDirection = -offsetDirection;
                        }

                        for (int segment = 0; segment < segmentsPerEdge; segment++)
                        {
                            float startT = segment / (float)segmentsPerEdge;
                            float endT = (segment + 1) / (float)segmentsPerEdge;
                            Vector3 segmentStart = GetDistortedBoundaryPoint(
                                start,
                                end,
                                startT,
                                offsetDirection,
                                edgeDistortion);
                            Vector3 segmentEnd = GetDistortedBoundaryPoint(
                                start,
                                end,
                                endT,
                                offsetDirection,
                                edgeDistortion);
                            segmentStart.y = Mathf.Max(
                                0.006f,
                                SampleTerrain(segmentStart.x, segmentStart.z).Height + 0.008f);
                            segmentEnd.y = Mathf.Max(
                                0.006f,
                                SampleTerrain(segmentEnd.x, segmentEnd.z).Height + 0.008f);
                            builder.AddRibbon(segmentStart, segmentEnd, halfWidth);
                        }
                    }
                }
            }

            return builder;
        }

        private Vector3 GetDistortedBoundaryPoint(
            Vector3 start,
            Vector3 end,
            float t,
            Vector3 offsetDirection,
            float distortion)
        {
            Vector3 point = Vector3.Lerp(start, end, t);
            float noise = Noise01(boundaryNoise, point.x, point.z) - 0.5f;
            float edgeFade = Mathf.Sin(Mathf.PI * t);
            point += offsetDirection * (noise * 2f * distortion * edgeFade);
            return point;
        }

        private Mesh BuildOceanMesh()
        {
            float startX = -worldWidth * 0.5f;
            float startZ = -mapDepth * 0.5f;
            var mesh = new Mesh
            {
                name = "Wrapped Ocean Surface",
                vertices = new[]
                {
                    new Vector3(startX, 0f, startZ),
                    new Vector3(startX, 0f, startZ + mapDepth),
                    new Vector3(startX + worldWidth, 0f, startZ),
                    new Vector3(startX + worldWidth, 0f, startZ + mapDepth)
                },
                triangles = new[] { 0, 1, 2, 2, 1, 3 }
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void AddMeshLayer(
            List<MeshLayer> layers,
            string layerName,
            HexMeshBuilder builder,
            Color color,
            Material material = null)
        {
            Mesh mesh = builder.Build(layerName);
            if (mesh == null)
                return;

            generatedMeshes.Add(mesh);
            layers.Add(new MeshLayer(
                layerName,
                mesh,
                material == null ? CreateMaterial(layerName, color) : material,
                false,
                false));
        }

        private Material CreateHexBoundaryMaterial()
        {
            Material material;
            if (hexBoundaryMaterial != null)
            {
                material = new Material(hexBoundaryMaterial);
            }
            else
            {
                Shader shader = Shader.Find("TerraIncognita/HexGridOverlay");
                if (shader == null)
                    throw new InvalidOperationException(
                        "The hex grid overlay shader could not be found.");
                material = new Material(shader);
            }

            material.name = "Generated Hex Tile Boundary Overlay";
            material.hideFlags = HideFlags.DontSave;
            material.SetColor("_Color", hexBoundaryColor);
            material.SetFloat(OverlayOpacityProperty, hexBoundaryOpacity);
            material.SetFloat(OverlayFadeStartProperty, hexBoundaryFadeStart);
            material.SetFloat(OverlayFadeEndProperty, Mathf.Max(hexBoundaryFadeEnd, hexBoundaryFadeStart + 1f));
            generatedMaterials.Add(material);
            return material;
        }

        private void AddFeatureGeometry(
            HexMeshBuilder builder,
            ProceduralHexFeature feature,
            Vector3 center,
            float top)
        {
            switch (feature)
            {
                case ProceduralHexFeature.Forest:
                    builder.AddCone(
                        center + Vector3.up * (top + 0.08f),
                        tileRadius * 0.26f,
                        0.82f,
                        5);
                    builder.AddCone(
                        center + new Vector3(tileRadius * 0.22f, top + 0.08f, 0f),
                        tileRadius * 0.2f,
                        0.64f,
                        5);
                    break;
                case ProceduralHexFeature.Jungle:
                    builder.AddCone(
                        center + Vector3.up * (top + 0.08f),
                        tileRadius * 0.32f,
                        0.9f,
                        5);
                    builder.AddCone(
                        center + new Vector3(-tileRadius * 0.24f, top + 0.08f, 0f),
                        tileRadius * 0.2f,
                        0.65f,
                        5);
                    break;
                case ProceduralHexFeature.Marsh:
                    builder.AddCone(
                        center + Vector3.up * (top + 0.06f),
                        tileRadius * 0.2f,
                        0.28f,
                        5);
                    break;
                case ProceduralHexFeature.Oasis:
                    builder.AddHexPrism(
                        center,
                        tileRadius * 0.28f,
                        top + 0.03f,
                        top + 0.07f);
                    builder.AddCone(
                        center + new Vector3(tileRadius * 0.18f, top + 0.07f, 0f),
                        tileRadius * 0.12f,
                        0.42f,
                        5);
                    break;
                case ProceduralHexFeature.Ford:
                    builder.AddHexPrism(
                        center,
                        tileRadius * 0.16f,
                        top + 0.01f,
                        top + 0.04f);
                    break;
            }
        }

        private Material CreateRiverMaterial()
        {
            CoastalGenerationSettings cfg = GetCoastalSettings();
            Material material;
            if (riverMaterial != null &&
                riverMaterial.shader != null &&
                riverMaterial.shader.name == "TerraIncognita/RiverWater")
            {
                material = new Material(riverMaterial);
            }
            else
            {
                Shader shader = Shader.Find("TerraIncognita/RiverWater");
                if (shader == null)
                    return CreateMaterial("Rivers", cfg.riverDeepColor);
                material = new Material(shader);
            }

            material.name = "Generated River Water";
            material.hideFlags = HideFlags.DontSave;
            ApplyRiverMaterialProperties(material, cfg);
            activeRiverWaterMaterial = material;
            generatedMaterials.Add(material);
            return material;
        }

        private void ApplyRiverMaterialProperties(Material material, CoastalGenerationSettings cfg)
        {
            if (material == null || cfg == null)
                return;

            // Guard against zero-initialized serialized fields when upgrading an existing open scene
            bool hasValidRiverDeep = (cfg.riverDeepColor.r + cfg.riverDeepColor.g + cfg.riverDeepColor.b) > 0.001f;
            bool hasValidRiverShallow = (cfg.riverShallowColor.r + cfg.riverShallowColor.g + cfg.riverShallowColor.b) > 0.001f;
            bool hasValidRiverFoam = (cfg.riverFoamColor.r + cfg.riverFoamColor.g + cfg.riverFoamColor.b) > 0.001f;
            bool hasValidFresnel = (cfg.waterFresnelColor.r + cfg.waterFresnelColor.g + cfg.waterFresnelColor.b) > 0.001f;
            Color safeRiverDeep = hasValidRiverDeep ? cfg.riverDeepColor : new Color(0.09f, 0.41f, 0.56f, 0.92f);
            Color safeRiverShallow = hasValidRiverShallow ? cfg.riverShallowColor : new Color(0.20f, 0.72f, 0.74f, 0.72f);
            Color safeRiverFoam = hasValidRiverFoam ? cfg.riverFoamColor : new Color(0.91f, 0.96f, 0.98f, 0.48f);
            Color safeFresnel = hasValidFresnel ? cfg.waterFresnelColor : new Color(0.58f, 0.80f, 0.90f, 1f);
            float safeOpacity = cfg.riverOpacity > 0.01f ? Mathf.Clamp(cfg.riverOpacity, 0.25f, 1f) : 0.90f;
            float safeEdgeSoftness = cfg.riverEdgeSoftness > 0.01f ? Mathf.Clamp(cfg.riverEdgeSoftness, 0.05f, 0.5f) : 0.30f;
            float safeRippleScale = cfg.riverRippleScale > 0.05f ? cfg.riverRippleScale : 2.8f;
            float safeFlowSpeed = cfg.riverFlowSpeed > 0.001f ? cfg.riverFlowSpeed : riverFlowSpeed;
            float safeRippleStrength = cfg.riverRippleStrength > 0.001f ? cfg.riverRippleStrength : 0.055f;
            float safeNormalStrength = cfg.riverNormalStrength > 0.001f ? cfg.riverNormalStrength : 0.08f;
            float safeFoamWidth = cfg.riverBankFoamWidth > 0.001f ? cfg.riverBankFoamWidth : 0.065f;
            float safeFoamStrength = cfg.riverBankFoamStrength > 0.001f ? cfg.riverBankFoamStrength : 0.38f;
            float safeFoamAlpha = safeRiverFoam.a > 0.01f ? safeRiverFoam.a : 0.48f;
            float safeRiverbedVisibility = cfg.waterMaxOpacity > 0.01f ? Mathf.Clamp01(cfg.riverBedVisibility) : 0.42f;
            float safeRiverRefraction = cfg.waterMaxOpacity > 0.01f ? Mathf.Clamp(cfg.riverRefractionStrength, 0f, 0.05f) : 0.010f;
            float safeFresnelPower = cfg.waterFresnelPower > 0.1f ? cfg.waterFresnelPower : 4.0f;
            float safeFresnelStrength = cfg.waterMaxOpacity > 0.01f ? Mathf.Clamp01(cfg.waterFresnelStrength * 0.88f) : 0.28f;
            bool useRefraction = cfg.waterMaxOpacity > 0.01f ? cfg.useSceneColorRefraction : true;
            bool syncWithOcean = cfg.syncRiverWithOcean || (!hasValidRiverDeep && !hasValidRiverShallow);

            Color deep = syncWithOcean
                ? new Color(
                    Mathf.Lerp(cfg.midOceanColor.r, safeRiverDeep.r, 0.35f),
                    Mathf.Lerp(cfg.midOceanColor.g, safeRiverDeep.g, 0.35f),
                    Mathf.Lerp(cfg.midOceanColor.b, safeRiverDeep.b, 0.35f),
                    safeOpacity)
                : new Color(safeRiverDeep.r, safeRiverDeep.g, safeRiverDeep.b, safeOpacity);
            Color shallow = syncWithOcean
                ? new Color(
                    Mathf.Lerp(cfg.shallowWaterColor.r, safeRiverShallow.r, 0.35f),
                    Mathf.Lerp(cfg.shallowWaterColor.g, safeRiverShallow.g, 0.35f),
                    Mathf.Lerp(cfg.shallowWaterColor.b, safeRiverShallow.b, 0.35f),
                    safeOpacity * 0.82f)
                : new Color(safeRiverShallow.r, safeRiverShallow.g, safeRiverShallow.b, safeOpacity * 0.82f);
            Color mouth = new Color(
                cfg.shallowWaterColor.r,
                cfg.shallowWaterColor.g,
                cfg.shallowWaterColor.b,
                Mathf.Clamp(safeOpacity * 0.80f, 0.35f, 0.92f));
            Color foam = syncWithOcean
                ? new Color(cfg.shorelineFoamColor.r, cfg.shorelineFoamColor.g, cfg.shorelineFoamColor.b, safeFoamAlpha)
                : new Color(safeRiverFoam.r, safeRiverFoam.g, safeRiverFoam.b, safeFoamAlpha);
            float smoothness = syncWithOcean
                ? cfg.waterSmoothness
                : (cfg.riverSmoothness > 0.01f ? cfg.riverSmoothness : cfg.waterSmoothness);

            material.renderQueue = cfg.riverRenderQueue >= 2450 ? Mathf.Clamp(cfg.riverRenderQueue, 2450, 3500) : 2990;
            material.SetColor("_DeepColor", deep);
            material.SetColor("_ShallowColor", shallow);
            material.SetColor("_MouthColor", mouth);
            material.SetColor("_FoamColor", foam);
            material.SetColor("_FresnelColor", safeFresnel);
            material.SetFloat("_FlowSpeed", safeFlowSpeed);
            material.SetFloat("_RippleScale", safeRippleScale);
            material.SetFloat("_RippleStrength", safeRippleStrength);
            material.SetFloat("_NormalStrength", safeNormalStrength);
            material.SetFloat("_EdgeSoftness", safeEdgeSoftness);
            material.SetFloat("_FoamWidth", safeFoamWidth);
            material.SetFloat("_FoamStrength", safeFoamStrength);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_FresnelPower", safeFresnelPower);
            material.SetFloat("_FresnelStrength", safeFresnelStrength);
            material.SetFloat("_RiverbedVisibility", safeRiverbedVisibility);
            material.SetFloat("_RefractionStrength", safeRiverRefraction);
            material.SetFloat("_UseSceneColorRefraction", useRefraction ? 1f : 0f);
            material.SetFloat("_WaveSpeed", cfg.foamWaveSpeed);
            material.SetFloat("_OceanRippleScale", cfg.waterRippleScale);
            material.SetFloat("_WorldWidth", worldWidth);
        }

        private void AddRiverGeometry(
            HexMeshBuilder builder,
            int column,
            int row,
            List<CurvedRiverSegment> curvedRiverSegments)
        {
            var landPath = new List<Vector3>();
            var nodeFlows = new List<float>();
            var confluenceIndices = new List<int>();
            Vector2Int current = new Vector2Int(column, row);
            Vector3 currentCenter = GetTileCenter(column, row, 0f);
            landPath.Add(GetRiverSurfacePoint(currentCenter));
            nodeFlows.Add(Mathf.Max(1f, tiles[column, row].RiverFlow));
            Vector3 riverMouth = Vector3.zero;
            bool reachesWater = false;
            bool joinsMainstem = false;
            Vector2Int confluenceTile = default;
            for (int pathIndex = 0; pathIndex < mapWidth * mapHeight; pathIndex++)
            {
                HexTile tile = tiles[current.x, current.y];
                if (!tile.HasRiverNext)
                    break;

                Vector2Int next = tile.RiverNext;
                Vector3 nextCenter = GetWrappedTileCenter(next, currentCenter);
                if (IsRiverWaterDestination(tiles[next.x, next.y]))
                {
                    riverMouth = nextCenter;
                    riverMouth.y = riverWaterSurfaceOffset;
                    reachesWater = true;
                    break;
                }

                landPath.Add(GetRiverSurfacePoint(nextCenter));
                nodeFlows.Add(Mathf.Max(1f, tiles[next.x, next.y].RiverFlow));
                if (IsRiverConfluence(next))
                    confluenceIndices.Add(landPath.Count - 1);

                if (tiles[next.x, next.y].HasRiver &&
                    (!tiles[next.x, next.y].HasRiverPrevious || tiles[next.x, next.y].RiverPrevious != current))
                {
                    joinsMainstem = true;
                    confluenceTile = next;
                    break;
                }

                current = next;
                currentCenter = nextCenter;
            }

            if (reachesWater)
            {
                landPath.Add(riverMouth);
                nodeFlows.Add(nodeFlows[nodeFlows.Count - 1]);
            }

            if (landPath.Count >= 2)
            {
                float maxCheckWidth = tileRadius * riverMouthHalfWidth;

                float centerlineCheckWidth = Mathf.Min(maxCheckWidth, tileRadius * 0.035f);
                List<Vector3> macroArcPoints = BuildRiverArcPath(
                    landPath,
                    column,
                    row,
                    centerlineCheckWidth,
                    reachesWater,
                    confluenceIndices,
                    out List<int> curvedConfluenceIndices);
                List<Vector3> smoothedRiverPoints = SmoothRiverPath(
                    macroArcPoints,
                    centerlineCheckWidth,
                    reachesWater,
                    curvedConfluenceIndices);
                List<Vector3> riverPoints = reachesWater
                    ? ExtendRiverIntoOceanSmoothly(smoothedRiverPoints, riverMouth)
                    : smoothedRiverPoints;

                if (riverPoints.Count >= 2)
                {
                    var halfWidths = new List<float>(riverPoints.Count);
                    var cumulativeLengths = new float[riverPoints.Count];
                    float totalLength = 0f;
                    for (int i = 1; i < riverPoints.Count; i++)
                    {
                        totalLength += Vector3.Distance(riverPoints[i - 1], riverPoints[i]);
                        cumulativeLengths[i] = totalLength;
                    }

                    float shorelineDistance = totalLength;
                    if (reachesWater)
                    {
                        int lastLandIdx = riverPoints.Count - 1;
                        while (lastLandIdx > 0 &&
                               GetSurfaceHeight(riverPoints[lastLandIdx].x, riverPoints[lastLandIdx].z) <= 0f)
                        {
                            lastLandIdx--;
                        }

                        if (lastLandIdx < riverPoints.Count - 1)
                        {
                            float h0 = GetSurfaceHeight(riverPoints[lastLandIdx].x, riverPoints[lastLandIdx].z);
                            float h1 = GetSurfaceHeight(riverPoints[lastLandIdx + 1].x, riverPoints[lastLandIdx + 1].z);
                            float frac = h0 > 0f
                                ? Mathf.Clamp01(h0 / Mathf.Max(0.0001f, h0 - h1))
                                : 0f;
                            shorelineDistance = Mathf.Lerp(
                                cumulativeLengths[lastLandIdx],
                                cumulativeLengths[lastLandIdx + 1],
                                frac);
                        }
                    }

                    float minHalfWidth = tileRadius * riverHeadwaterHalfWidth;
                    float maxHalfWidth = tileRadius * riverMouthHalfWidth;
                    float confluenceWidthScale = 1f;
                    if (joinsMainstem)
                    {
                        float flowFactor = Mathf.Min(
                            1.65f,
                            Mathf.Sqrt(Mathf.Max(1f, tiles[confluenceTile.x, confluenceTile.y].RiverFlow)));
                        float mainstemHalfWidth = minHalfWidth * flowFactor;
                        if (TryGetMainstemHalfWidthAtConfluence(
                                confluenceTile,
                                out float measuredMainstemHalfWidth))
                        {
                            mainstemHalfWidth = measuredMainstemHalfWidth;
                        }

                        float tributaryHalfWidth = maxHalfWidth * flowFactor;
                        confluenceWidthScale = Mathf.Min(
                            1f,
                            mainstemHalfWidth * 0.72f / tributaryHalfWidth);
                    }

                    for (int i = 0; i < riverPoints.Count; i++)
                    {
                        float t = totalLength > 0.0001f
                            ? cumulativeLengths[i] / totalLength
                            : i / (float)(riverPoints.Count - 1);
                        float flowIndex = t * (nodeFlows.Count - 1);
                        int f0 = Mathf.Clamp(Mathf.FloorToInt(flowIndex), 0, nodeFlows.Count - 1);
                        int f1 = Mathf.Clamp(f0 + 1, 0, nodeFlows.Count - 1);
                        float flow = Mathf.Lerp(nodeFlows[f0], nodeFlows[f1], flowIndex - f0);
                        float flowFactor = Mathf.Min(1.65f, Mathf.Sqrt(flow));
                        float baseWidth = Mathf.Lerp(minHalfWidth, maxHalfWidth, Mathf.Pow(t, 0.85f));
                        CoastalGenerationSettings coastalCfg = GetCoastalSettings();
                        float flareStart = Mathf.Clamp(coastalCfg.riverMouthFlareStart, 0.5f, 0.95f);
                        if (reachesWater && t > flareStart)
                        {
                            float estuary = SmoothStep01(flareStart, 1f, t);
                            float targetMouthScale = Mathf.Max(riverMouthWidthScale, coastalCfg.riverMouthFlareMultiplier);
                            baseWidth *= Mathf.Lerp(1f, targetMouthScale, estuary * estuary);
                        }
                        float joinTaper = joinsMainstem
                            ? Mathf.Lerp(1f, confluenceWidthScale, Mathf.SmoothStep(0.65f, 1f, t))
                            : 1f;
                        halfWidths.Add(baseWidth * flowFactor * joinTaper);
                    }

                    float fadeStartDistance = -1f;
                    float mouthBlendStartDistance = -1f;
                    float mouthBlendEndDistance = -1f;
                    if (reachesWater)
                    {
                        CoastalGenerationSettings coastalCfg = GetCoastalSettings();
                        fadeStartDistance = shorelineDistance;
                        float blendUpstream = Mathf.Max(0.2f, coastalCfg.riverMouthBlendDistanceInTileRadii) * tileRadius;
                        mouthBlendStartDistance = Mathf.Max(0f, shorelineDistance - blendUpstream);
                        mouthBlendEndDistance = Mathf.Min(totalLength, shorelineDistance + tileRadius * 0.25f);
                    }
                    else if (joinsMainstem)
                    {
                        fadeStartDistance = Mathf.Max(0f, totalLength - tileRadius * 0.35f);
                    }

                    builder.AddVariableWidthRibbon(
                        riverPoints,
                        halfWidths,
                        fadeStartDistance,
                        GetRiverSurfaceHeightAt,
                        mouthBlendStartDistance,
                        mouthBlendEndDistance);
                    if (curvedRiverSegments != null)
                    {
                        for (int i = 0; i < riverPoints.Count - 1; i++)
                        {
                            Vector2 p0 = new Vector2(riverPoints[i].x, riverPoints[i].z);
                            Vector2 p1 = new Vector2(riverPoints[i + 1].x, riverPoints[i + 1].z);
                            curvedRiverSegments.Add(new CurvedRiverSegment(
                                p0,
                                p1,
                                (halfWidths[i] + halfWidths[i + 1]) * 0.5f));
                        }
                    }
                }
            }
        }

        private bool TryGetMainstemHalfWidthAtConfluence(
            Vector2Int confluence,
            out float halfWidth)
        {
            halfWidth = 0f;
            Vector2Int head = confluence;
            int maxPathLength = mapWidth * mapHeight;
            for (int step = 0; step < maxPathLength; step++)
            {
                HexTile tile = tiles[head.x, head.y];
                if (!tile.HasRiverPrevious)
                    break;

                Vector2Int previous = tile.RiverPrevious;
                if (!IsInsideMap(previous.x, previous.y))
                    return false;

                HexTile previousTile = tiles[previous.x, previous.y];
                if (!previousTile.HasRiverNext || previousTile.RiverNext != head)
                    return false;

                head = previous;
                if (step == maxPathLength - 1)
                    return false;
            }

            int nodeCount = 0;
            int confluenceIndex = -1;
            bool reachesWater = false;
            bool reachedEnd = false;
            Vector2Int current = head;
            for (int step = 0; step < maxPathLength; step++)
            {
                HexTile tile = tiles[current.x, current.y];
                if (!tile.HasRiver)
                    return false;

                if (current == confluence)
                    confluenceIndex = nodeCount;
                nodeCount++;

                if (!tile.HasRiverNext)
                {
                    reachedEnd = true;
                    break;
                }

                Vector2Int next = tile.RiverNext;
                if (!IsInsideMap(next.x, next.y))
                    return false;

                HexTile nextTile = tiles[next.x, next.y];
                if (IsRiverWaterDestination(nextTile))
                {
                    reachesWater = true;
                    reachedEnd = true;
                    break;
                }

                if (!nextTile.HasRiver)
                    return false;

                current = next;
            }

            if (!reachedEnd || confluenceIndex < 0)
                return false;

            int pointCount = nodeCount + (reachesWater ? 1 : 0);
            float t = confluenceIndex / (float)Mathf.Max(1, pointCount - 1);
            float baseWidth = Mathf.Lerp(
                tileRadius * riverHeadwaterHalfWidth,
                tileRadius * riverMouthHalfWidth,
                Mathf.Pow(t, 0.85f));
            if (reachesWater && t > 0.8f)
            {
                float estuary = Mathf.SmoothStep(0.8f, 1f, t);
                baseWidth *= Mathf.Lerp(1f, riverMouthWidthScale, estuary);
            }

            float flow = Mathf.Max(1f, tiles[confluence.x, confluence.y].RiverFlow);
            halfWidth = baseWidth * Mathf.Min(1.65f, Mathf.Sqrt(flow));
            return true;
        }

        private bool IsRiverConfluence(Vector2Int position)
        {
            int incomingRiverCount = 0;
            List<Vector2Int> neighbors = GetNeighbors(position.x, position.y);
            for (int i = 0; i < neighbors.Count; i++)
            {
                HexTile neighbor = tiles[neighbors[i].x, neighbors[i].y];
                if (!neighbor.HasRiverNext || neighbor.RiverNext != position)
                    continue;

                incomingRiverCount++;
                if (incomingRiverCount > 1)
                    return true;
            }

            return false;
        }

        private readonly struct CurvedRiverSegment
        {
            public readonly Vector2 Start;
            public readonly Vector2 End;
            public readonly float HalfWidth;
            public readonly float MinX;
            public readonly float MaxX;
            public readonly float MinZ;
            public readonly float MaxZ;

            public CurvedRiverSegment(Vector2 start, Vector2 end, float halfWidth)
            {
                Start = start;
                End = end;
                HalfWidth = halfWidth;
                MinX = Mathf.Min(start.x, end.x);
                MaxX = Mathf.Max(start.x, end.x);
                MinZ = Mathf.Min(start.y, end.y);
                MaxZ = Mathf.Max(start.y, end.y);
            }
        }

        private List<Vector3> BuildRiverArcPath(
            List<Vector3> landPath,
            int riverColumn,
            int riverRow,
            float riverHalfWidth,
            bool reachesWater,
            IList<int> confluenceIndices,
            out List<int> curvedConfluenceIndices)
        {
            curvedConfluenceIndices = new List<int>();
            if (landPath.Count < 2)
                return new List<Vector3>(landPath);

            int randomSeed;
            unchecked
            {
                randomSeed = seed * 397 ^ riverColumn * 7919 ^ riverRow * 104729;
            }
            var random = new System.Random(randomSeed);
            var curvedPath = new List<Vector3>();
            int currentIndex = 0;
            int alternatingSide = random.Next(0, 2) == 0 ? -1 : 1;
            curvedPath.Add(landPath[0]);

            while (currentIndex < landPath.Count - 1)
            {
                float frequency = Mathf.InverseLerp(0.4f, 3f, riverMeanderFrequency);
                int preferredSpan = Mathf.RoundToInt(Mathf.Lerp(
                    riverArcMaximumTileSpan,
                    riverArcMinimumTileSpan,
                    frequency));
                int intervalLength = Mathf.Clamp(
                    preferredSpan + random.Next(-1, 2),
                    riverArcMinimumTileSpan,
                    riverArcMaximumTileSpan);
                int lastIndex = landPath.Count - 1;
                int nextIndex = Mathf.Min(
                    lastIndex,
                    currentIndex + intervalLength);
                if (reachesWater && lastIndex - currentIndex > 1)
                    nextIndex = Mathf.Min(nextIndex, lastIndex - 1);
                for (int i = 0; i < confluenceIndices.Count; i++)
                {
                    int confluenceIndex = confluenceIndices[i];
                    if (confluenceIndex <= currentIndex)
                        continue;
                    if (confluenceIndex <= nextIndex)
                        nextIndex = confluenceIndex;
                    break;
                }
                if (nextIndex <= currentIndex)
                    nextIndex = currentIndex + 1;

                float meanderStrength = Mathf.Clamp01(riverMeanderAmplitude / 0.28f);
                float targetAngle = Mathf.Lerp(
                    riverMinimumBendAngle * meanderStrength,
                    riverMaximumBendAngle,
                    (0.35f + (float)random.NextDouble() * 0.65f) * meanderStrength);
                int preferredSide = alternatingSide;
                alternatingSide = -alternatingSide;
                List<Vector3> bestArc = null;
                float bestScore = float.MaxValue;
                float minimumAngle = reachesWater &&
                                     nextIndex == landPath.Count - 1
                    ? Mathf.Max(6f, riverMinimumBendAngle * 0.25f * meanderStrength)
                    : Mathf.Max(8f, riverMinimumBendAngle * 0.45f * meanderStrength);
                for (int angleStep = 0; angleStep < riverArcSearchAttempts; angleStep++)
                {
                    float angle = Mathf.Max(
                        minimumAngle,
                        targetAngle - angleStep * riverBendSearchStepDegrees);
                    bool finalArc = reachesWater &&
                                    nextIndex == landPath.Count - 1;
                    for (int sideAttempt = 0; sideAttempt < 2; sideAttempt++)
                    {
                        int bendSide = sideAttempt == 0 ? preferredSide : -preferredSide;
                        List<Vector3> arc = CreateRiverArc(
                            landPath[currentIndex],
                            landPath[nextIndex],
                            angle,
                            bendSide);
                        if (!IsRiverPathOnLand(arc, riverHalfWidth, finalArc))
                            continue;

                        float score = Mathf.Abs(targetAngle - angle) * 0.2f +
                                      (bendSide == preferredSide ? 0f : 1f);
                        if (curvedPath.Count > 1)
                        {
                            Vector3 incoming = curvedPath[curvedPath.Count - 1] -
                                               curvedPath[curvedPath.Count - 2];
                            Vector3 outgoing = arc[1] - arc[0];
                            incoming.y = 0f;
                            outgoing.y = 0f;
                            if (incoming.sqrMagnitude > 0.0001f &&
                                outgoing.sqrMagnitude > 0.0001f)
                            {
                                score += Vector3.Angle(incoming, outgoing);
                            }
                        }

                        if (score < bestScore)
                        {
                            bestScore = score;
                            bestArc = arc;
                        }
                    }

                    if (bestArc != null)
                        break;
                    if (angle <= minimumAngle)
                        break;
                }

                if (bestArc != null)
                {
                    for (int i = 1; i < bestArc.Count; i++)
                        curvedPath.Add(bestArc[i]);
                }
                else
                {
                    for (int i = currentIndex + 1; i <= nextIndex; i++)
                        curvedPath.Add(landPath[i]);
                }

                for (int i = 0; i < confluenceIndices.Count; i++)
                {
                    if (confluenceIndices[i] == nextIndex)
                    {
                        curvedConfluenceIndices.Add(curvedPath.Count - 1);
                        break;
                    }
                }

                currentIndex = nextIndex;
            }

            return curvedPath;
        }

        private List<Vector3> SmoothRiverPath(
            List<Vector3> points,
            float riverHalfWidth,
            bool reachesWater,
            IList<int> pinnedPointIndices)
        {
            if (pinnedPointIndices == null || pinnedPointIndices.Count == 0)
                return SmoothRiverPathSegment(points, riverHalfWidth, reachesWater);

            var smoothedPoints = new List<Vector3>();
            int segmentStart = 0;
            for (int i = 0; i < pinnedPointIndices.Count; i++)
            {
                int pinnedIndex = pinnedPointIndices[i];
                if (pinnedIndex <= segmentStart || pinnedIndex >= points.Count)
                    continue;

                var segment = new List<Vector3>(pinnedIndex - segmentStart + 1);
                for (int pointIndex = segmentStart; pointIndex <= pinnedIndex; pointIndex++)
                    segment.Add(points[pointIndex]);

                List<Vector3> smoothedSegment = SmoothRiverPathSegment(
                    segment,
                    riverHalfWidth,
                    false);
                int firstPoint = smoothedPoints.Count == 0 ? 0 : 1;
                for (int pointIndex = firstPoint; pointIndex < smoothedSegment.Count; pointIndex++)
                    smoothedPoints.Add(smoothedSegment[pointIndex]);

                segmentStart = pinnedIndex;
            }

            if (segmentStart < points.Count - 1)
            {
                var segment = new List<Vector3>(points.Count - segmentStart);
                for (int pointIndex = segmentStart; pointIndex < points.Count; pointIndex++)
                    segment.Add(points[pointIndex]);

                List<Vector3> smoothedSegment = SmoothRiverPathSegment(
                    segment,
                    riverHalfWidth,
                    reachesWater);
                int firstPoint = smoothedPoints.Count == 0 ? 0 : 1;
                for (int pointIndex = firstPoint; pointIndex < smoothedSegment.Count; pointIndex++)
                    smoothedPoints.Add(smoothedSegment[pointIndex]);
            }

            return smoothedPoints.Count > 1
                ? smoothedPoints
                : SmoothRiverPathSegment(points, riverHalfWidth, reachesWater);
        }

        private List<Vector3> ExtendRiverIntoOceanSmoothly(
            List<Vector3> points,
            Vector3 waterTarget)
        {
            if (points == null || points.Count < 2)
                return points;

            int lastLandIndex = points.Count - 1;
            while (lastLandIndex > 0 &&
                   GetSurfaceHeight(points[lastLandIndex].x, points[lastLandIndex].z) <= 0f)
            {
                lastLandIndex--;
            }

            var extended = new List<Vector3>(lastLandIndex + 12);
            for (int i = 0; i <= lastLandIndex; i++)
                extended.Add(points[i]);

            Vector3 anchor = extended[extended.Count - 1];
            CoastalGenerationSettings coastalCfg = GetCoastalSettings();
            float desiredExtension = Mathf.Max(
                tileRadius * 0.45f,
                tileRadius * Mathf.Max(riverMouthExtensionInTileRadii, coastalCfg.riverMouthFadeLengthInTileRadii));

            Vector3 mouthTarget = waterTarget;
            mouthTarget.y = riverWaterSurfaceOffset;
            if (lastLandIndex < points.Count - 1)
            {
                float walked = 0f;
                Vector3 prev = anchor;
                for (int i = lastLandIndex + 1; i < points.Count; i++)
                {
                    Vector3 candidate = points[i];
                    Vector3 delta = candidate - prev;
                    delta.y = 0f;
                    float segLen = delta.magnitude;
                    if (walked + segLen >= desiredExtension && segLen > 0.0001f)
                    {
                        float frac = Mathf.Clamp01((desiredExtension - walked) / segLen);
                        Vector3 interp = Vector3.Lerp(prev, candidate, frac);
                        if (GetSurfaceHeight(interp.x, interp.z) <= -0.01f)
                        {
                            mouthTarget = interp;
                            mouthTarget.y = riverWaterSurfaceOffset;
                            break;
                        }
                    }

                    walked += segLen;
                    prev = candidate;
                }
            }

            Vector3 toTarget = mouthTarget - anchor;
            toTarget.y = 0f;
            float chordDist = toTarget.magnitude;
            if (chordDist < 0.0001f)
            {
                toTarget = waterTarget - anchor;
                toTarget.y = 0f;
                chordDist = toTarget.magnitude;
                if (chordDist < 0.0001f)
                    return points;
                mouthTarget = waterTarget;
                mouthTarget.y = riverWaterSurfaceOffset;
            }

            Vector3 toTargetDir = toTarget / chordDist;
            Vector3 mouthDir = toTargetDir;
            float gradEps = Mathf.Max(0.05f, tileRadius * 0.12f);
            float gradX = GetSurfaceHeight(anchor.x + gradEps, anchor.z) -
                          GetSurfaceHeight(anchor.x - gradEps, anchor.z);
            float gradZ = GetSurfaceHeight(anchor.x, anchor.z + gradEps) -
                          GetSurfaceHeight(anchor.x, anchor.z - gradEps);
            Vector3 coastInwardDir = new Vector3(-gradX, 0f, -gradZ);
            if (coastInwardDir.sqrMagnitude > 0.000001f)
            {
                coastInwardDir.Normalize();
                if (Vector3.Dot(coastInwardDir, toTargetDir) > 0.15f)
                {
                    mouthDir = Vector3.Lerp(toTargetDir, coastInwardDir, 0.7f);
                    mouthDir.y = 0f;
                    mouthDir = mouthDir.sqrMagnitude > 0.0001f
                        ? mouthDir.normalized
                        : toTargetDir;
                }
            }

            float targetExtendDist = Mathf.Max(chordDist, desiredExtension);
            Vector3 alignedTarget = anchor + mouthDir * targetExtendDist;
            if (GetSurfaceHeight(alignedTarget.x, alignedTarget.z) <= 0f)
            {
                mouthTarget = alignedTarget;
                mouthTarget.y = riverWaterSurfaceOffset;
                chordDist = targetExtendDist;
                toTargetDir = mouthDir;
            }

            Vector3 startDir = toTargetDir;
            if (lastLandIndex > 0)
            {
                int tangentRefIndex = Mathf.Max(0, lastLandIndex - 2);
                Vector3 incoming = anchor - points[tangentRefIndex];
                incoming.y = 0f;
                if (incoming.sqrMagnitude < 0.0001f)
                {
                    incoming = anchor - points[lastLandIndex - 1];
                    incoming.y = 0f;
                }

                if (incoming.sqrMagnitude > 0.0001f)
                {
                    incoming.Normalize();
                    float alignment = Vector3.Dot(incoming, toTargetDir);
                    if (alignment < 0.45f)
                    {
                        float blend = Mathf.InverseLerp(-1f, 0.45f, alignment);
                        startDir = Vector3.Lerp(toTargetDir, incoming, blend * 0.55f);
                        startDir.y = 0f;
                        startDir = startDir.sqrMagnitude > 0.0001f
                            ? startDir.normalized
                            : toTargetDir;
                    }
                    else
                    {
                        startDir = incoming;
                    }
                }
            }

            float tangentScale = chordDist * 0.55f;
            Vector3 tangent0 = startDir * tangentScale;
            Vector3 tangent1 = mouthDir * tangentScale;
            int steps = Mathf.Max(6, Mathf.CeilToInt(chordDist / Mathf.Max(0.04f, tileRadius * 0.06f)));
            for (int step = 1; step <= steps; step++)
            {
                float t = step / (float)steps;
                float t2 = t * t;
                float t3 = t2 * t;
                float h00 = 2f * t3 - 3f * t2 + 1f;
                float h10 = t3 - 2f * t2 + t;
                float h01 = -2f * t3 + 3f * t2;
                float h11 = t3 - t2;
                Vector3 nextPoint = h00 * anchor +
                                    h10 * tangent0 +
                                    h01 * mouthTarget +
                                    h11 * tangent1;
                float targetWaterY = Mathf.Lerp(
                    anchor.y,
                    riverWaterSurfaceOffset,
                    Mathf.SmoothStep(0f, 1f, t));
                nextPoint.y = Mathf.Max(
                    GetRiverSurfaceHeightAt(nextPoint.x, nextPoint.z),
                    targetWaterY);
                extended.Add(nextPoint);
            }

            float extraStretch = Mathf.Max(
                tileRadius * 0.25f,
                desiredExtension - chordDist);
            int extraSteps = Mathf.Max(3, Mathf.CeilToInt(extraStretch / Mathf.Max(0.05f, tileRadius * 0.08f)));
            for (int step = 1; step <= extraSteps; step++)
            {
                float frac = step / (float)extraSteps;
                Vector3 candidate = mouthTarget + mouthDir * (extraStretch * frac);
                if (GetSurfaceHeight(candidate.x, candidate.z) > 0f)
                    break;

                candidate.y = riverWaterSurfaceOffset;
                extended.Add(candidate);
            }

            return extended;
        }

        private List<Vector3> SmoothRiverPathSegment(
            List<Vector3> points,
            float riverHalfWidth,
            bool reachesWater)
        {
            if (points.Count < 3)
                return points;

            List<Vector3> workingPoints = new List<Vector3>(points);
            for (int pass = 0; pass < riverCornerSmoothingPasses; pass++)
            {
                var nextPass = new List<Vector3>(workingPoints.Count) { workingPoints[0] };
                for (int i = 1; i < workingPoints.Count - 1; i++)
                {
                    Vector3 smoothed = workingPoints[i - 1] * 0.22f +
                                       workingPoints[i] * 0.56f +
                                       workingPoints[i + 1] * 0.22f;
                    nextPass.Add(GetRiverSurfacePoint(smoothed));
                }
                nextPass.Add(workingPoints[workingPoints.Count - 1]);
                workingPoints = nextPass;
            }

            List<Vector3> controlPoints = ResampleRiverPath(
                workingPoints,
                Mathf.Max(tileRadius * riverSplineSampleSpacingInTileRadii, 0.05f));
            float[] tangentScales =
            {
                riverSplineTangentScaleStrong,
                riverSplineTangentScaleMedium,
                riverSplineTangentScaleSoft
            };
            for (int i = 0; i < tangentScales.Length; i++)
            {
                List<Vector3> splinePoints = InterpolateRiverSpline(
                    controlPoints,
                    tangentScales[i]);
                if (IsRiverPathOnLand(splinePoints, riverHalfWidth, reachesWater))
                    return splinePoints;
            }

            return points;
        }


        private List<Vector3> ResampleRiverPath(
            IList<Vector3> points,
            float spacing)
        {
            var resampledPoints = new List<Vector3>(points.Count)
            {
                points[0]
            };
            float nextSampleDistance = spacing;
            float distanceAlongPath = 0f;

            for (int i = 0; i < points.Count - 1; i++)
            {
                Vector3 segment = points[i + 1] - points[i];
                segment.y = 0f;
                float segmentLength = segment.magnitude;
                if (segmentLength < 0.0001f)
                    continue;

                while (nextSampleDistance < distanceAlongPath + segmentLength)
                {
                    float t = (nextSampleDistance - distanceAlongPath) / segmentLength;
                    resampledPoints.Add(Vector3.Lerp(points[i], points[i + 1], t));
                    nextSampleDistance += spacing;
                }

                distanceAlongPath += segmentLength;
            }

            resampledPoints.Add(points[points.Count - 1]);
            return resampledPoints;
        }

        private List<Vector3> InterpolateRiverSpline(
            IList<Vector3> controlPoints,
            float tangentScale)
        {
            int subdivisionsPerSegment = riverSplineSubdivisions;
            var splinePoints = new List<Vector3>(
                (controlPoints.Count - 1) * subdivisionsPerSegment + 1)
            {
                GetRiverSurfacePoint(controlPoints[0])
            };

            for (int i = 0; i < controlPoints.Count - 1; i++)
            {
                Vector3 p0 = controlPoints[Mathf.Max(0, i - 1)];
                Vector3 p1 = controlPoints[i];
                Vector3 p2 = controlPoints[i + 1];
                Vector3 p3 = controlPoints[Mathf.Min(controlPoints.Count - 1, i + 2)];
                Vector3 tangent1 = (p2 - p0) * tangentScale;
                Vector3 tangent2 = (p3 - p1) * tangentScale;

                for (int step = 1; step <= subdivisionsPerSegment; step++)
                {
                    float t = step / (float)subdivisionsPerSegment;
                    float t2 = t * t;
                    float t3 = t2 * t;
                    float h00 = 2f * t3 - 3f * t2 + 1f;
                    float h10 = t3 - 2f * t2 + t;
                    float h01 = -2f * t3 + 3f * t2;
                    float h11 = t3 - t2;
                    Vector3 point = h00 * p1 +
                                    h10 * tangent1 +
                                    h01 * p2 +
                                    h11 * tangent2;
                    splinePoints.Add(GetRiverSurfacePoint(point));
                }
            }

            return splinePoints;
        }

        private List<Vector3> CreateRiverArc(
            Vector3 start,
            Vector3 end,
            float centralAngleDegrees,
            int bendSide)
        {
            Vector3 chord = end - start;
            chord.y = 0f;
            float chordLength = chord.magnitude;
            if (chordLength < 0.0001f)
                return new List<Vector3> { GetRiverSurfacePoint(start) };

            float centralAngle = centralAngleDegrees * Mathf.Deg2Rad;
            float halfAngle = centralAngle * 0.5f;
            float radius = chordLength / (2f * Mathf.Sin(halfAngle));
            Vector3 direction = chord / chordLength;
            Vector3 normal = new Vector3(-direction.z, 0f, direction.x);
            Vector3 midpoint = (start + end) * 0.5f;
            midpoint.y = 0f;
            Vector3 circleCenter = midpoint -
                                   normal * (bendSide * radius * Mathf.Cos(halfAngle));
            Vector3 startRadius = start - circleCenter;
            float startAngle = Mathf.Atan2(startRadius.z, startRadius.x);
            float sweepAngle = -bendSide * centralAngle;
            int segmentCount = Mathf.Max(
                4,
                Mathf.CeilToInt(
                    chordLength / (tileRadius * riverArcSampleSpacingInTileRadii)));
            var arcPoints = new List<Vector3>(segmentCount + 1);

            for (int i = 0; i <= segmentCount; i++)
            {
                float t = i / (float)segmentCount;
                float angle = startAngle + sweepAngle * t;
                Vector3 point = new Vector3(
                    circleCenter.x + Mathf.Cos(angle) * radius,
                    Mathf.Lerp(start.y, end.y, t),
                    circleCenter.z + Mathf.Sin(angle) * radius);
                if (i == 0)
                    point = start;
                else if (i == segmentCount)
                    point = end;
                arcPoints.Add(GetRiverSurfacePoint(point));
            }

            return arcPoints;
        }

        private bool IsRiverPathOnLand(
            IList<Vector3> points,
            float halfWidth,
            bool allowWaterAtEnd)
        {
            float sampleHalfWidth = halfWidth + tileRadius * 0.015f;
            bool reachedWater = false;
            for (int i = 0; i < points.Count; i++)
            {
                if (!IsFullyLandAtWorldPosition(points[i]))
                {
                    if (!allowWaterAtEnd)
                        return false;
                    reachedWater = true;
                    continue;
                }

                if (reachedWater)
                    return false;

                int previousIndex = Mathf.Max(0, i - 1);
                int nextIndex = Mathf.Min(points.Count - 1, i + 1);
                Vector3 direction = points[nextIndex] - points[previousIndex];
                direction.y = 0f;
                if (direction.sqrMagnitude < 0.0001f)
                    direction = Vector3.right;
                else
                    direction.Normalize();

                Vector3 side = new Vector3(-direction.z, 0f, direction.x);
                if (!IsFullyLandAtWorldPosition(points[i] + side * sampleHalfWidth) ||
                    !IsFullyLandAtWorldPosition(points[i] - side * sampleHalfWidth))
                {
                    return false;
                }
            }

            return !allowWaterAtEnd || reachedWater;
        }

        private bool IsFullyLandAtWorldPosition(Vector3 position)
        {
            if (tileRadius <= 0f || worldWidth <= 0f)
                return false;

            float wrappedX = Mathf.Repeat(position.x + worldWidth * 0.5f, worldWidth) -
                             worldWidth * 0.5f;
            int approximateRow = Mathf.RoundToInt(
                (position.z + mapDepth * 0.5f - tileRadius) /
                (tileRadius * 1.5f));
            float closestDistanceSquared = float.MaxValue;
            Vector2Int closestTile = new Vector2Int(-1, -1);
            float horizontalSpacing = Mathf.Sqrt(3f) * tileRadius;

            for (int row = approximateRow - 1; row <= approximateRow + 1; row++)
            {
                if (row < 0 || row >= mapHeight)
                    continue;

                float rowOffset = row % 2 == 0 ? 0f : 0.5f;
                int approximateColumn = Mathf.RoundToInt(
                    (wrappedX + worldWidth * 0.5f) / horizontalSpacing - rowOffset);
                for (int column = approximateColumn - 1;
                     column <= approximateColumn + 1;
                     column++)
                {
                    int wrappedColumn = (column % mapWidth + mapWidth) % mapWidth;
                    Vector3 center = GetTileCenter(wrappedColumn, row, 0f);
                    float deltaX = center.x - wrappedX;
                    if (deltaX > worldWidth * 0.5f)
                        center.x -= worldWidth;
                    else if (deltaX < -worldWidth * 0.5f)
                        center.x += worldWidth;

                    float x = center.x - wrappedX;
                    float z = center.z - position.z;
                    float distanceSquared = x * x + z * z;
                    if (distanceSquared < closestDistanceSquared)
                    {
                        closestDistanceSquared = distanceSquared;
                        closestTile = new Vector2Int(wrappedColumn, row);
                    }
                }
            }

            return closestTile.x >= 0 &&
                   tiles[closestTile.x, closestTile.y].IsFullyLand;
        }

        private Vector3 GetWrappedTileCenter(Vector2Int position, Vector3 reference)
        {
            Vector3 center = GetTileCenter(position.x, position.y, 0f);
            float deltaX = center.x - reference.x;
            if (deltaX > worldWidth * 0.5f)
                center.x -= worldWidth;
            else if (deltaX < -worldWidth * 0.5f)
                center.x += worldWidth;
            return center;
        }

        private float SampleTerrainMeshHeight(float worldX, float worldZ)
        {
            int segmentsX = mapWidth * renderSubdivisions;
            int segmentsZ = mapHeight * renderSubdivisions;
            if (segmentsX <= 0 || segmentsZ <= 0 || worldWidth <= 0f || mapDepth <= 0f)
                return GetSurfaceHeight(worldX, worldZ);

            float stepX = worldWidth / segmentsX;
            float stepZ = mapDepth / segmentsZ;
            float startX = -worldWidth * 0.5f;
            float startZ = -mapDepth * 0.5f;
            float wrappedX = Mathf.Repeat(worldX - startX, worldWidth);
            float fx = wrappedX / stepX;
            float fz = Mathf.Clamp((worldZ - startZ) / stepZ, 0f, segmentsZ - 0.0001f);
            int col = Mathf.Clamp(Mathf.FloorToInt(fx), 0, segmentsX - 1);
            int row = Mathf.Clamp(Mathf.FloorToInt(fz), 0, segmentsZ - 1);
            float u = Mathf.Clamp01(fx - col);
            float v = Mathf.Clamp01(fz - row);

            float x0 = startX + col * stepX;
            float x1 = x0 + stepX;
            float z0 = startZ + row * stepZ;
            float z1 = z0 + stepZ;

            float hTL = GetSurfaceHeight(x0, z1);
            float hBR = GetSurfaceHeight(x1, z0);
            if (u + v <= 1f)
            {
                float hBL = GetSurfaceHeight(x0, z0);
                return hBL + u * (hBR - hBL) + v * (hTL - hBL);
            }

            float hTR = GetSurfaceHeight(x1, z1);
            return hTR + (1f - u) * (hTL - hTR) + (1f - v) * (hBR - hTR);
        }

        private float GetRiverSurfaceHeightAt(float worldX, float worldZ)
        {
            CoastalGenerationSettings cfg = GetCoastalSettings();
            float landOffset = Mathf.Max(
                riverLandSurfaceOffset,
                cfg.riverSurfaceHeightOffset > 0.001f ? cfg.riverSurfaceHeightOffset : 0.045f);
            float waterOffset = Mathf.Max(
                riverWaterSurfaceOffset,
                cfg.riverOceanSurfaceHeightOffset > 0.001f ? cfg.riverOceanSurfaceHeightOffset : 0.022f);

            float surfaceHeight = Mathf.Max(
                GetSurfaceHeight(worldX, worldZ),
                SampleTerrainMeshHeight(worldX, worldZ));
            if (surfaceHeight <= 0f)
                return waterOffset;

            float landBlend = SmoothStep01(0f, 0.08f, surfaceHeight);
            float offset = Mathf.Lerp(waterOffset, landOffset, landBlend);
            return Mathf.Max(waterOffset, surfaceHeight + offset);
        }

        private Vector3 GetRiverSurfacePoint(Vector3 point)
        {
            point.y = GetRiverSurfaceHeightAt(point.x, point.z);
            return point;
        }

        private void CreateMeshObject(string objectName, HexMeshBuilder builder, Color color)
        {
            Mesh mesh = builder.Build(objectName);
            if (mesh == null)
                return;

            generatedMeshes.Add(mesh);
            var meshObject = new GameObject(objectName);
            meshObject.transform.SetParent(generatedRoot, false);
            meshObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            meshObject.AddComponent<MeshRenderer>().sharedMaterial =
                CreateMaterial(objectName, color);
        }

        private Material CreateMaterial(string materialName, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");
            if (shader == null)
                throw new InvalidOperationException("No supported lit shader is available.");

            var material = new Material(shader)
            {
                name = $"Generated {materialName}",
                hideFlags = HideFlags.DontSave
            };
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", color);
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", 0.12f);
            generatedMaterials.Add(material);
            return material;
        }

        private void ClearGeneratedWorld()
        {
            if (generatedRoot != null)
            {
                if (Application.isPlaying)
                    Destroy(generatedRoot.gameObject);
                else
                    DestroyImmediate(generatedRoot.gameObject);
            }

            for (int i = 0; i < generatedMeshes.Count; i++)
                DestroyOwnedObject(generatedMeshes[i]);
            for (int i = 0; i < generatedMaterials.Count; i++)
                DestroyOwnedObject(generatedMaterials[i]);

            generatedMeshes.Clear();
            generatedMaterials.Clear();
            activeCoastalOceanMaterial = null;
            activeRiverWaterMaterial = null;
            chunkMeshData.Clear();
            loadedChunks.Clear();
            requiredChunks.Clear();
            chunksToCreate.Clear();
            chunksToRemove.Clear();
            generatedRoot = null;
            ClearForestVegetation();
            ClearNavMeshState();
        }

        private static void DestroyOwnedObject(UnityEngine.Object target)
        {
            if (target == null)
                return;
            if (Application.isPlaying)
                Destroy(target);
            else
                DestroyImmediate(target);
        }

        private bool HasAdjacentLand(int column, int row)
        {
            List<Vector2Int> neighbors = GetNeighbors(column, row);
            for (int i = 0; i < neighbors.Count; i++)
            {
                if (tiles[neighbors[i].x, neighbors[i].y].IsLand)
                    return true;
            }

            return false;
        }

        private bool HasAdjacentCoast(int column, int row)
        {
            List<Vector2Int> neighbors = GetNeighbors(column, row);
            for (int i = 0; i < neighbors.Count; i++)
            {
                if (!tiles[neighbors[i].x, neighbors[i].y].IsLand)
                    return true;
            }

            return false;
        }

        private List<Vector2Int> GetNeighbors(int column, int row)
        {
            int[,] offsets = row % 2 == 0
                ? new[,]
                {
                    { -1, 0 }, { 1, 0 }, { -1, -1 },
                    { 0, -1 }, { -1, 1 }, { 0, 1 }
                }
                : new[,]
                {
                    { -1, 0 }, { 1, 0 }, { 0, -1 },
                    { 1, -1 }, { 0, 1 }, { 1, 1 }
                };
            var neighbors = new List<Vector2Int>(6);
            for (int i = 0; i < 6; i++)
            {
                int x = (column + offsets[i, 0]) % mapWidth;
                if (x < 0)
                    x += mapWidth;
                int y = row + offsets[i, 1];
                if (y < 0 || y >= mapHeight)
                    continue;

                var neighbor = new Vector2Int(x, y);
                if (!neighbors.Contains(neighbor))
                    neighbors.Add(neighbor);
            }

            return neighbors;
        }

        private int GetWrappedCellDistance(Vector2Int first, Vector2Int second)
        {
            int firstQ = first.x - (first.y - (first.y & 1)) / 2;
            int secondQ = second.x - (second.y - (second.y & 1)) / 2;
            int deltaQ = firstQ - secondQ;
            int deltaR = first.y - second.y;
            int minimumDistance = int.MaxValue;
            for (int wrapOffset = -1; wrapOffset <= 1; wrapOffset++)
            {
                int wrappedDeltaQ = deltaQ + wrapOffset * mapWidth;
                int distance = Mathf.Max(
                    Mathf.Max(Mathf.Abs(wrappedDeltaQ), Mathf.Abs(deltaR)),
                    Mathf.Abs(wrappedDeltaQ + deltaR));
                minimumDistance = Mathf.Min(minimumDistance, distance);
            }

            return minimumDistance;
        }

        private bool IsInsideMap(int column, int row)
        {
            return column >= 0 && column < mapWidth &&
                   row >= 0 && row < mapHeight;
        }

        private Vector3 GetTileCenter(int column, int row, float elevation)
        {
            float x = Mathf.Sqrt(3f) * tileRadius *
                      (column + (row % 2 == 0 ? 0f : 0.5f));
            float z = 1.5f * tileRadius * row;
            float mapCenterX = worldWidth * 0.5f;
            float mapCenterZ = 1.5f * tileRadius * (mapHeight - 1) * 0.5f;
            return new Vector3(x - mapCenterX, elevation, z - mapCenterZ);
        }

        private float CalculateWorldWidth()
        {
            GetDimensions(out int width, out _);
            return width * Mathf.Sqrt(3f) * tileRadius;
        }

        private void GetDimensions(out int width, out int height)
        {
            switch (mapSize)
            {
                case ProceduralHexMapSize.Tiny:
                    width = 30;
                    height = 20;
                    break;
                case ProceduralHexMapSize.Small:
                    width = 42;
                    height = 28;
                    break;
                case ProceduralHexMapSize.Large:
                    width = 70;
                    height = 46;
                    break;
                case ProceduralHexMapSize.Huge:
                    width = 84;
                    height = 54;
                    break;
                default:
                    width = 56;
                    height = 36;
                    break;
            }
        }

        private static HexMeshBuilder GetBuilder<T>(
            Dictionary<T, HexMeshBuilder> builders,
            T key)
        {
            if (!builders.TryGetValue(key, out HexMeshBuilder builder))
            {
                builder = new HexMeshBuilder();
                builders.Add(key, builder);
            }

            return builder;
        }

        private static void Shuffle<T>(IList<T> items, System.Random random)
        {
            for (int i = items.Count - 1; i > 0; i--)
            {
                int swapIndex = random.Next(i + 1);
                T item = items[i];
                items[i] = items[swapIndex];
                items[swapIndex] = item;
            }
        }

        private static Color GetTerrainColor(ProceduralHexTerrain terrain)
        {
            switch (terrain)
            {
                case ProceduralHexTerrain.DeepOcean: return new Color(0.035f, 0.19f, 0.34f);
                case ProceduralHexTerrain.Coast: return new Color(0.08f, 0.42f, 0.58f);
                case ProceduralHexTerrain.Grassland: return new Color(0.43f, 0.65f, 0.31f);
                case ProceduralHexTerrain.Plains: return new Color(0.72f, 0.65f, 0.36f);
                case ProceduralHexTerrain.Desert: return new Color(0.82f, 0.66f, 0.38f);
                case ProceduralHexTerrain.Tundra: return new Color(0.48f, 0.58f, 0.52f);
                case ProceduralHexTerrain.Snow: return new Color(0.86f, 0.9f, 0.91f);
                case ProceduralHexTerrain.Hills: return new Color(0.39f, 0.48f, 0.29f);
                case ProceduralHexTerrain.Mountain: return new Color(0.38f, 0.39f, 0.4f);
                case ProceduralHexTerrain.Lake: return new Color(0.1f, 0.46f, 0.62f);
                case ProceduralHexTerrain.Glacier: return new Color(0.76f, 0.9f, 0.98f);
                case ProceduralHexTerrain.Plateau: return new Color(0.62f, 0.56f, 0.38f);
                case ProceduralHexTerrain.Basin: return new Color(0.36f, 0.58f, 0.32f);
                case ProceduralHexTerrain.CanyonPass: return new Color(0.54f, 0.49f, 0.41f);
                case ProceduralHexTerrain.CoastalCliff: return new Color(0.42f, 0.41f, 0.39f);
                case ProceduralHexTerrain.Shallows: return new Color(0.24f, 0.62f, 0.72f);
                default: return Color.magenta;
            }
        }

        private static Color GetFeatureColor(ProceduralHexFeature feature)
        {
            switch (feature)
            {
                case ProceduralHexFeature.Forest: return new Color(0.12f, 0.37f, 0.18f);
                case ProceduralHexFeature.Jungle: return new Color(0.08f, 0.29f, 0.13f);
                case ProceduralHexFeature.Marsh: return new Color(0.37f, 0.49f, 0.25f);
                case ProceduralHexFeature.Oasis: return new Color(0.16f, 0.66f, 0.49f);
                case ProceduralHexFeature.Ford: return new Color(0.76f, 0.71f, 0.52f);
                default: return Color.white;
            }
        }

        private static Color GetResourceColor(ProceduralHexResource resource)
        {
            switch (resource)
            {
                case ProceduralHexResource.Bonus: return new Color(0.32f, 0.92f, 0.47f);
                case ProceduralHexResource.Strategic: return new Color(0.92f, 0.24f, 0.18f);
                case ProceduralHexResource.Luxury: return new Color(1f, 0.78f, 0.18f);
                case ProceduralHexResource.Marine: return new Color(0.12f, 0.82f, 0.94f);
                default: return Color.white;
            }
        }

        private void OnValidate()
        {
            playerCount = Mathf.Max(1, playerCount);
            tileRadius = Mathf.Max(0.25f, tileRadius);
            renderSubdivisions = Mathf.Clamp(renderSubdivisions, 2, 10);
            biomeDomainWarpStrength = Mathf.Max(0f, biomeDomainWarpStrength);
            hexNeighborInfluence = Mathf.Clamp01(hexNeighborInfluence);
            hexBlendRadiusInTileRadii = Mathf.Clamp(hexBlendRadiusInTileRadii, 0.6f, 2f);
            riverbankWidthInTileRadii = Mathf.Clamp(riverbankWidthInTileRadii, 0.005f, 0.2f);
            hexBoundaryFadeEnd = Mathf.Max(hexBoundaryFadeEnd, hexBoundaryFadeStart + 1f);
            if (Application.isPlaying && loadedChunks.Count > 0)
            {
                RefreshChunkMaterialProperties();
                ApplyWaterMaterialSettings();
            }
        }

        private void ApplyTerrainBlendProperties(MaterialPropertyBlock properties)
        {
            properties.SetFloat(BiomeBlendWidthProperty, biomeBlendWidth);
            properties.SetFloat(ClimateBiomeBlendWidthProperty, climateBiomeBlendWidth);
            properties.SetFloat(BiomeBoundaryNoiseScaleProperty, biomeBoundaryNoiseScale);
            properties.SetFloat(BiomeBoundaryNoiseStrengthProperty, biomeBoundaryNoiseStrength);
            properties.SetFloat(SlopeStartProperty, slopeStart);
            properties.SetFloat(SlopeEndProperty, slopeEnd);
            properties.SetFloat(RockHeightStartProperty, rockHeightStart);
            properties.SetFloat(RockHeightBlendProperty, rockHeightBlend);
            properties.SetFloat(AlpineHeightStartProperty, alpineHeightStart);
            properties.SetFloat(AlpineHeightBlendProperty, alpineHeightBlend);
            properties.SetFloat(MountainRidgeStartProperty, mountainRidgeStart);
            properties.SetFloat(HillRidgeStartProperty, hillRidgeStart);
            properties.SetFloat(SnowHeightProperty, snowHeight);
            properties.SetFloat(SnowHeightFadeProperty, snowHeightFade);
            properties.SetFloat(SnowTempStartProperty, snowTempStart);
            properties.SetFloat(SnowTempEndProperty, Mathf.Max(snowTempEnd, snowTempStart + 0.02f));
            properties.SetFloat(CoastalSnowSuppressionProperty, coastalSnowSuppression);
            properties.SetFloat(RiverbankBlendStrengthProperty, riverbankBlendStrength);
            properties.SetFloat(ShoreBlendProperty, shoreBlend);
        }

        private void ApplyCoastalCliffShaderProperties(MaterialPropertyBlock properties)
        {
            CoastalGenerationSettings cfg = GetCoastalSettings();
            properties.SetColor(CoastalCliffBaseColorProperty, cfg.cliffRockBaseColor);
            properties.SetColor(CoastalCliffHighlightColorProperty, cfg.cliffRockHighlightColor);
            properties.SetColor(CoastalCliffCreviceColorProperty, cfg.cliffRockCreviceColor);
            properties.SetFloat(CoastalCliffSlopeStartProperty, cfg.cliffFaceSlopeStart);
            properties.SetFloat(CoastalCliffSlopeEndProperty, Mathf.Max(cfg.cliffFaceSlopeEnd, cfg.cliffFaceSlopeStart + 0.04f));
            properties.SetFloat(CoastalCliffStrataScaleProperty, cfg.cliffStrataScale);
            properties.SetFloat(CoastalCliffWetHeightProperty, cfg.cliffWetBandHeight);
        }

        private void ApplyForestFloorShaderProperties(MaterialPropertyBlock properties)
        {
            ForestVegetationSettings cfg = GetForestSettings();
            if (!cfg.enableForestFloorAO)
            {
                properties.SetFloat(ForestFloorAODarkeningProperty, 0f);
                properties.SetFloat(ForestFloorAOStrengthProperty, 0f);
                properties.SetColor(ForestFloorTintProperty, Color.white);
                return;
            }

            properties.SetFloat(ForestFloorAODarkeningProperty, Mathf.Clamp(cfg.forestFloorAODarkening, 0f, 0.65f));
            properties.SetFloat(ForestFloorAOStrengthProperty, Mathf.Clamp01(cfg.forestFloorAOStrength));
            properties.SetColor(ForestFloorTintProperty, cfg.forestFloorTint);
        }

        private void RefreshChunkMaterialProperties()
        {
            var terrainProperties = new MaterialPropertyBlock();
            terrainProperties.SetFloat(WorldWidthProperty, worldWidth);
            if (overrideMaterialBlendSettings)
            {
                ApplyTerrainBlendProperties(terrainProperties);
            }
            ApplyCoastalCliffShaderProperties(terrainProperties);
            ApplyForestFloorShaderProperties(terrainProperties);

            foreach (GameObject chunkObject in loadedChunks.Values)
            {
                MeshRenderer[] renderers = chunkObject.GetComponentsInChildren<MeshRenderer>();
                for (int i = 0; i < renderers.Length; i++)
                {
                    MeshRenderer renderer = renderers[i];
                    if (renderer.gameObject.name == "Smooth Terrain")
                    {
                        renderer.SetPropertyBlock(terrainProperties);
                    }
                    else if (renderer.gameObject.name == "Hex Tile Boundaries")
                    {
                        renderer.enabled = showHexGridOverlay;
                        Material mat = renderer.sharedMaterial;
                        if (mat != null)
                        {
                            mat.SetColor("_Color", hexBoundaryColor);
                            mat.SetFloat(OverlayOpacityProperty, hexBoundaryOpacity);
                            mat.SetFloat(OverlayFadeStartProperty, hexBoundaryFadeStart);
                            mat.SetFloat(OverlayFadeEndProperty, Mathf.Max(hexBoundaryFadeEnd, hexBoundaryFadeStart + 1f));
                        }
                    }
                }
            }
        }

        private HexBiomeInfluence SampleHexBiomeInfluence(
            float worldX,
            float worldZ,
            TerrainSample fallback)
        {
            if (tiles == null || mapWidth <= 0 || mapHeight <= 0)
            {
                return new HexBiomeInfluence(
                    fallback.Temperature,
                    fallback.Humidity,
                    fallback.Ridge,
                    fallback.BeachBlend,
                    0f,
                    0f,
                    fallback.BiomeColor);
            }

            float wrappedWorldX =
                Mathf.Repeat(worldX + worldWidth * 0.5f, worldWidth) -
                worldWidth * 0.5f;
            float centerZ = 1.5f * tileRadius * (mapHeight - 1) * 0.5f;
            int nearestRow = Mathf.RoundToInt(
                (worldZ + centerZ) / (1.5f * tileRadius));
            float centerX = wrappedWorldX + worldWidth * 0.5f;
            float horizontalSpacing = Mathf.Sqrt(3f) * tileRadius;
            float influenceRadius = Mathf.Max(0.6f, hexBlendRadiusInTileRadii) * tileRadius;

            float totalWeight = 0f;
            float tempSum = 0f;
            float humidSum = 0f;
            float ridgeSum = 0f;
            float shoreSum = 0f;
            float wetlandSum = 0f;
            float forestSum = 0f;
            Color colorSum = Color.black;

            for (int row = Mathf.Max(0, nearestRow - 2);
                 row <= Mathf.Min(mapHeight - 1, nearestRow + 2);
                 row++)
            {
                float columnOffset = row % 2 == 0 ? 0f : 0.5f;
                int nearestColumn = Mathf.RoundToInt(
                    centerX / horizontalSpacing - columnOffset);
                for (int columnOffsetIndex = -2;
                     columnOffsetIndex <= 2;
                     columnOffsetIndex++)
                {
                    int column = (nearestColumn + columnOffsetIndex % mapWidth + mapWidth) % mapWidth;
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

                    HexTile tile = tiles[column, row];
                    totalWeight += weight;
                    tempSum += tile.Temperature * weight;
                    humidSum += tile.Humidity * weight;
                    ridgeSum += GetTileRidgeHint(tile.Terrain) * weight;
                    shoreSum += (tile.Terrain == ProceduralHexTerrain.Coast ||
                                 tile.Terrain == ProceduralHexTerrain.Lake ? 1f : 0f) * weight;
                    wetlandSum += (tile.Feature == ProceduralHexFeature.Marsh ||
                                   tile.Terrain == ProceduralHexTerrain.Lake ? 1f : 0f) * weight;
                    forestSum += (tile.Feature == ProceduralHexFeature.Forest ||
                                  tile.Feature == ProceduralHexFeature.Jungle ? 1f : 0f) * weight;
                    colorSum += GetTerrainColor(tile.Terrain) * weight;
                }
            }

            if (totalWeight <= 0.0001f)
            {
                return new HexBiomeInfluence(
                    fallback.Temperature,
                    fallback.Humidity,
                    fallback.Ridge,
                    fallback.BeachBlend,
                    0f,
                    0f,
                    fallback.BiomeColor);
            }

            float invWeight = 1f / totalWeight;
            return new HexBiomeInfluence(
                tempSum * invWeight,
                humidSum * invWeight,
                ridgeSum * invWeight,
                shoreSum * invWeight,
                wetlandSum * invWeight,
                forestSum * invWeight,
                colorSum * invWeight);
        }

        private static float GetTileRidgeHint(ProceduralHexTerrain terrain)
        {
            switch (terrain)
            {
                case ProceduralHexTerrain.Mountain: return 0.92f;
                case ProceduralHexTerrain.Hills: return 0.75f;
                case ProceduralHexTerrain.CoastalCliff: return 0.12f;
                case ProceduralHexTerrain.Plateau: return 0.45f;
                case ProceduralHexTerrain.CanyonPass: return 0.35f;
                default: return 0.25f;
            }
        }

        private readonly struct HexBiomeInfluence
        {
            public readonly float Temperature;
            public readonly float Humidity;
            public readonly float Ridge;
            public readonly float ShoreBlend;
            public readonly float WetlandWeight;
            public readonly float ForestWeight;
            public readonly Color BiomeColor;

            public HexBiomeInfluence(
                float temperature,
                float humidity,
                float ridge,
                float shoreBlend,
                float wetlandWeight,
                float forestWeight,
                Color biomeColor)
            {
                Temperature = temperature;
                Humidity = humidity;
                Ridge = ridge;
                ShoreBlend = shoreBlend;
                WetlandWeight = wetlandWeight;
                ForestWeight = forestWeight;
                BiomeColor = biomeColor;
            }
        }

        private readonly struct PangaeaLobe
        {
            public readonly float CenterX;
            public readonly float CenterY;
            public readonly float RadiusX;
            public readonly float RadiusY;
            public readonly float CosAngle;
            public readonly float SinAngle;
            public readonly float Weight;

            public PangaeaLobe(
                float centerX,
                float centerY,
                float radiusX,
                float radiusY,
                float angleRadians,
                float weight)
            {
                CenterX = centerX;
                CenterY = centerY;
                RadiusX = Mathf.Max(0.02f, radiusX);
                RadiusY = Mathf.Max(0.02f, radiusY);
                CosAngle = Mathf.Cos(angleRadians);
                SinAngle = Mathf.Sin(angleRadians);
                Weight = weight;
            }
        }

        private readonly struct TerrainSample
        {
            public readonly float Height;
            public readonly float Temperature;
            public readonly float Humidity;
            public readonly float Latitude;
            public readonly float Ridge;
            public readonly bool IsLand;
            public readonly float BeachBlend;
            public readonly Color BiomeColor;

            public TerrainSample(
                float height,
                float temperature,
                float humidity,
                float latitude,
                float ridge,
                bool isLand,
                float beachBlend,
                Color biomeColor)
            {
                Height = height;
                Temperature = temperature;
                Humidity = humidity;
                Latitude = latitude;
                Ridge = ridge;
                IsLand = isLand;
                BeachBlend = beachBlend;
                BiomeColor = biomeColor;
            }
        }

        private sealed class MeshLayer
        {
            public readonly string Name;
            public readonly Mesh Mesh;
            public readonly Material Material;
            public readonly bool UsesPeriodicTerrainShader;
            public readonly bool IsOcean;
            public readonly bool IsNavMeshColliderOnly;
            public readonly int NavMeshAreaIndex;

            public MeshLayer(
                string name,
                Mesh mesh,
                Material material,
                bool usesPeriodicTerrainShader,
                bool isOcean,
                bool isNavMeshColliderOnly = false,
                int navMeshAreaIndex = 0)
            {
                Name = name;
                Mesh = mesh;
                Material = material;
                UsesPeriodicTerrainShader = usesPeriodicTerrainShader;
                IsOcean = isOcean;
                IsNavMeshColliderOnly = isNavMeshColliderOnly;
                NavMeshAreaIndex = navMeshAreaIndex;
            }
        }

        private sealed class ChunkLayerMeshData
        {
            public readonly MeshLayer Layer;
            private readonly Vector3[] vertices;
            private readonly Vector3[] normals;
            private readonly Color[] colors;
            private readonly Vector4[] uv0;
            private readonly Vector4[] uv1;
            private readonly Vector4[] uv2;
            private readonly Vector4[] uv3;
            private readonly int[] triangles;

            public ChunkLayerMeshData(
                MeshLayer layer,
                Vector3[] vertices,
                Vector3[] normals,
                Color[] colors,
                Vector4[] uv0,
                Vector4[] uv1,
                Vector4[] uv2,
                Vector4[] uv3,
                int[] triangles)
            {
                Layer = layer;
                this.vertices = vertices;
                this.normals = normals;
                this.colors = colors;
                this.uv0 = uv0;
                this.uv1 = uv1;
                this.uv2 = uv2;
                this.uv3 = uv3;
                this.triangles = triangles;
            }

            public Mesh CreateMesh()
            {
                var mesh = new Mesh
                {
                    name = $"{Layer.Name} Chunk",
                    indexFormat = vertices.Length > 65535
                        ? IndexFormat.UInt32
                        : IndexFormat.UInt16
                };
                mesh.MarkDynamic();
                mesh.vertices = vertices;
                if (normals.Length > 0)
                    mesh.normals = normals;
                else
                    mesh.RecalculateNormals();
                if (colors.Length > 0)
                    mesh.colors = colors;
                if (uv0.Length > 0)
                    mesh.SetUVs(0, new List<Vector4>(uv0));
                if (uv1.Length > 0)
                    mesh.SetUVs(1, new List<Vector4>(uv1));
                if (uv2.Length > 0)
                    mesh.SetUVs(2, new List<Vector4>(uv2));
                if (uv3.Length > 0)
                    mesh.SetUVs(3, new List<Vector4>(uv3));
                mesh.SetTriangles(triangles, 0, false);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        private sealed class ChunkMeshBuilder
        {
            private readonly MeshLayer layer;
            private readonly bool hasNormals;
            private readonly bool hasColors;
            private readonly bool hasUv0;
            private readonly bool hasUv1;
            private readonly bool hasUv2;
            private readonly bool hasUv3;
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Vector3> normals = new List<Vector3>();
            private readonly List<Color> colors = new List<Color>();
            private readonly List<Vector4> uv0 = new List<Vector4>();
            private readonly List<Vector4> uv1 = new List<Vector4>();
            private readonly List<Vector4> uv2 = new List<Vector4>();
            private readonly List<Vector4> uv3 = new List<Vector4>();
            private readonly List<int> triangles = new List<int>();

            public ChunkMeshBuilder(
                MeshLayer layer,
                bool hasNormals,
                bool hasColors,
                bool hasUv0,
                bool hasUv1,
                bool hasUv2,
                bool hasUv3)
            {
                this.layer = layer;
                this.hasNormals = hasNormals;
                this.hasColors = hasColors;
                this.hasUv0 = hasUv0;
                this.hasUv1 = hasUv1;
                this.hasUv2 = hasUv2;
                this.hasUv3 = hasUv3;
            }

            public void AddTriangle(
                Vector3 firstVertex,
                Vector3 secondVertex,
                Vector3 thirdVertex,
                Vector3 firstNormal,
                Vector3 secondNormal,
                Vector3 thirdNormal,
                Color firstColor,
                Color secondColor,
                Color thirdColor,
                Vector4 firstUv0,
                Vector4 secondUv0,
                Vector4 thirdUv0,
                Vector4 firstUv1,
                Vector4 secondUv1,
                Vector4 thirdUv1,
                Vector4 firstUv2,
                Vector4 secondUv2,
                Vector4 thirdUv2,
                Vector4 firstUv3,
                Vector4 secondUv3,
                Vector4 thirdUv3,
                float wrapOffset)
            {
                int firstIndex = vertices.Count;
                AddVertex(firstVertex, firstNormal, firstColor, firstUv0, firstUv1, firstUv2, firstUv3, wrapOffset);
                AddVertex(secondVertex, secondNormal, secondColor, secondUv0, secondUv1, secondUv2, secondUv3, wrapOffset);
                AddVertex(thirdVertex, thirdNormal, thirdColor, thirdUv0, thirdUv1, thirdUv2, thirdUv3, wrapOffset);
                triangles.Add(firstIndex);
                triangles.Add(firstIndex + 1);
                triangles.Add(firstIndex + 2);
            }

            public ChunkLayerMeshData Build()
            {
                return new ChunkLayerMeshData(
                    layer,
                    vertices.ToArray(),
                    hasNormals ? normals.ToArray() : Array.Empty<Vector3>(),
                    hasColors ? colors.ToArray() : Array.Empty<Color>(),
                    hasUv0 ? uv0.ToArray() : Array.Empty<Vector4>(),
                    hasUv1 ? uv1.ToArray() : Array.Empty<Vector4>(),
                    hasUv2 ? uv2.ToArray() : Array.Empty<Vector4>(),
                    hasUv3 ? uv3.ToArray() : Array.Empty<Vector4>(),
                    triangles.ToArray());
            }

            private void AddVertex(
                Vector3 vertex,
                Vector3 normal,
                Color color,
                Vector4 firstUv,
                Vector4 secondUv,
                Vector4 thirdUv,
                Vector4 fourthUv,
                float wrapOffset)
            {
                vertex.x += wrapOffset;
                vertices.Add(vertex);
                if (hasNormals) normals.Add(normal);
                if (hasColors) colors.Add(color);
                if (hasUv0) uv0.Add(firstUv);
                if (hasUv1) uv1.Add(secondUv);
                if (hasUv2) uv2.Add(thirdUv);
                if (hasUv3) uv3.Add(fourthUv);
            }
        }

        private sealed class HexTile
        {
            public bool IsLand;
            public bool IsFullyLand;
            public bool IsFullyWater;
            public float LandCoverage;
            public float Elevation;
            public float Temperature;
            public float Humidity;
            public bool HasRiver;
            public bool HasRiverPrevious;
            public bool HasRiverNext;
            public float RiverFlow;
            public bool HasFreshWater;
            public bool IsStartingLocation;
            public bool IsGlacier;
            public bool IsFord;
            public Vector2Int RiverPrevious;
            public Vector2Int RiverNext;
            public ProceduralHexTerrain Terrain;
            public ProceduralHexFeature Feature;
            public ProceduralHexResource Resource;
        }

        private sealed class StartCandidate
        {
            public readonly Vector2Int Position;
            public readonly float Score;
            public bool Selected;

            public StartCandidate(Vector2Int position, float score)
            {
                Position = position;
                Score = score;
            }
        }

        private sealed class HexMeshBuilder
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Color> colors = new List<Color>();
            private readonly List<Vector2> uvs = new List<Vector2>();
            private readonly List<int> triangles = new List<int>();

            public void AddHexPrism(Vector3 center, float radius, float bottom, float top)
            {
                int topCenter = vertices.Count;
                vertices.Add(new Vector3(center.x, top, center.z));
                int ringStart = vertices.Count;
                for (int i = 0; i < 6; i++)
                {
                    float angle = Mathf.Deg2Rad * (30f + 60f * i);
                    vertices.Add(new Vector3(
                        center.x + Mathf.Cos(angle) * radius,
                        top,
                        center.z + Mathf.Sin(angle) * radius));
                }

                for (int i = 0; i < 6; i++)
                {
                    int next = (i + 1) % 6;
                    triangles.Add(topCenter);
                    triangles.Add(ringStart + next);
                    triangles.Add(ringStart + i);

                    int bottomFirst = vertices.Count;
                    vertices.Add(new Vector3(vertices[ringStart + i].x, bottom, vertices[ringStart + i].z));
                    vertices.Add(new Vector3(vertices[ringStart + next].x, bottom, vertices[ringStart + next].z));
                    triangles.Add(ringStart + i);
                    triangles.Add(ringStart + next);
                    triangles.Add(bottomFirst);
                    triangles.Add(ringStart + next);
                    triangles.Add(bottomFirst + 1);
                    triangles.Add(bottomFirst);
                }
            }

            public void AddCone(Vector3 baseCenter, float radius, float height, int sides)
            {
                int baseIndex = vertices.Count;
                vertices.Add(baseCenter);
                int ringStart = vertices.Count;
                for (int i = 0; i < sides; i++)
                {
                    float angle = Mathf.PI * 2f * i / sides;
                    vertices.Add(baseCenter + new Vector3(
                        Mathf.Cos(angle) * radius,
                        0f,
                        Mathf.Sin(angle) * radius));
                }

                int tipIndex = vertices.Count;
                vertices.Add(baseCenter + Vector3.up * height);
                for (int i = 0; i < sides; i++)
                {
                    int next = (i + 1) % sides;
                    triangles.Add(ringStart + i);
                    triangles.Add(tipIndex);
                    triangles.Add(ringStart + next);
                    triangles.Add(baseIndex);
                    triangles.Add(ringStart + next);
                    triangles.Add(ringStart + i);
                }
            }

            public void AddOctahedron(Vector3 center, float radius, float height)
            {
                int first = vertices.Count;
                vertices.Add(center + Vector3.up * (height * 0.5f));
                vertices.Add(center + Vector3.down * (height * 0.5f));
                vertices.Add(center + Vector3.right * radius);
                vertices.Add(center + Vector3.left * radius);
                vertices.Add(center + Vector3.forward * radius);
                vertices.Add(center + Vector3.back * radius);
                int[,] faces =
                {
                    { 0, 2, 4 }, { 0, 4, 3 }, { 0, 3, 5 }, { 0, 5, 2 },
                    { 1, 4, 2 }, { 1, 3, 4 }, { 1, 5, 3 }, { 1, 2, 5 }
                };
                for (int i = 0; i < faces.GetLength(0); i++)
                {
                    triangles.Add(first + faces[i, 0]);
                    triangles.Add(first + faces[i, 1]);
                    triangles.Add(first + faces[i, 2]);
                }
            }

            public void AddFacetedIceberg(
                Vector3 center,
                float baseRadius,
                float shelfRadius,
                float baseY,
                float shelfHeight,
                float peakHeight,
                float yawRadians,
                int sides,
                System.Random rng)
            {
                int safeSides = Mathf.Max(5, sides);
                var bottomRing = new Vector3[safeSides];
                var shelfRing = new Vector3[safeSides];

                for (int i = 0; i < safeSides; i++)
                {
                    float angle = yawRadians + (i / (float)safeSides) * Mathf.PI * 2f +
                                  ((float)rng.NextDouble() - 0.5f) * 0.25f;
                    float cos = Mathf.Cos(angle);
                    float sin = Mathf.Sin(angle);
                    float bRad = baseRadius * Mathf.Lerp(0.76f, 1.18f, (float)rng.NextDouble());
                    float sRad = shelfRadius * Mathf.Lerp(0.72f, 1.15f, (float)rng.NextDouble());
                    float sY = shelfHeight * Mathf.Lerp(0.72f, 1.22f, (float)rng.NextDouble());

                    bottomRing[i] = new Vector3(center.x + cos * bRad, baseY, center.z + sin * bRad);
                    shelfRing[i] = new Vector3(center.x + cos * sRad, sY, center.z + sin * sRad);
                }

                float peakOffsetRadius = shelfRadius * 0.28f * (float)rng.NextDouble();
                float peakOffsetAngle = (float)(rng.NextDouble() * Math.PI * 2.0);
                Vector3 peak = new Vector3(
                    center.x + Mathf.Cos(peakOffsetAngle) * peakOffsetRadius,
                    peakHeight,
                    center.z + Mathf.Sin(peakOffsetAngle) * peakOffsetRadius);

                for (int i = 0; i < safeSides; i++)
                {
                    int next = (i + 1) % safeSides;

                    // Side cliff facet (quad split into 2 flat-shaded triangles)
                    AddFlatTriangle(bottomRing[i], shelfRing[i], shelfRing[next]);
                    AddFlatTriangle(bottomRing[i], shelfRing[next], bottomRing[next]);

                    // Upper crystalline ice ridge facet
                    AddFlatTriangle(shelfRing[i], peak, shelfRing[next]);
                }
            }

            private void AddFlatTriangle(Vector3 a, Vector3 b, Vector3 c)
            {
                int start = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                triangles.Add(start);
                triangles.Add(start + 1);
                triangles.Add(start + 2);
            }

            public void AddColoredFlatTriangle(Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc)
            {
                int start = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                colors.Add(ca);
                colors.Add(cb);
                colors.Add(cc);
                triangles.Add(start);
                triangles.Add(start + 1);
                triangles.Add(start + 2);
            }

            public void AddRibbon(Vector3 start, Vector3 end, float halfWidth)
            {
                Vector3 direction = end - start;
                direction.y = 0f;
                if (direction.sqrMagnitude < 0.0001f)
                    return;

                Vector3 side = Vector3.Cross(direction.normalized, Vector3.up) * halfWidth;
                int first = vertices.Count;
                vertices.Add(start - side);
                vertices.Add(start + side);
                vertices.Add(end - side);
                vertices.Add(end + side);
                triangles.Add(first);
                triangles.Add(first + 1);
                triangles.Add(first + 2);
                triangles.Add(first + 2);
                triangles.Add(first + 1);
                triangles.Add(first + 3);
            }

            public void AddVariableWidthRibbon(
                IList<Vector3> points,
                IList<float> halfWidths,
                float fadeStartDistance = -1f,
                Func<float, float, float> getMinimumHeight = null,
                float mouthBlendStartDistance = -1f,
                float mouthBlendEndDistance = -1f)
            {
                if (points.Count < 2 || halfWidths == null || halfWidths.Count != points.Count)
                    return;

                float totalLength = 0f;
                for (int i = 1; i < points.Count; i++)
                    totalLength += Vector3.Distance(points[i - 1], points[i]);

                var leftVerts = new Vector3[points.Count];
                var centerVerts = new Vector3[points.Count];
                var rightVerts = new Vector3[points.Count];
                var alphas = new float[points.Count];
                var mouthBlends = new float[points.Count];
                var lengths = new float[points.Count];
                float cumulativeLength = 0f;
                for (int i = 0; i < points.Count; i++)
                {
                    if (i > 0)
                        cumulativeLength += Vector3.Distance(points[i - 1], points[i]);
                    lengths[i] = cumulativeLength;

                    int previousIndex = Mathf.Max(0, i - 1);
                    int nextIndex = Mathf.Min(points.Count - 1, i + 1);
                    Vector3 direction = points[nextIndex] - points[previousIndex];
                    direction.y = 0f;
                    if (direction.sqrMagnitude < 0.0001f)
                    {
                        direction = i + 1 < points.Count
                            ? points[i + 1] - points[i]
                            : points[i] - points[i - 1];
                        direction.y = 0f;
                    }

                    alphas[i] = fadeStartDistance >= 0f && totalLength > fadeStartDistance + 0.0001f
                        ? 1f - SmoothStep01(fadeStartDistance, totalLength, cumulativeLength)
                        : 1f;
                    mouthBlends[i] = mouthBlendStartDistance >= 0f && mouthBlendEndDistance > mouthBlendStartDistance + 0.0001f
                        ? SmoothStep01(mouthBlendStartDistance, mouthBlendEndDistance, cumulativeLength)
                        : 0f;
                    Vector3 side = Vector3.Cross(direction.normalized, Vector3.up) *
                                   halfWidths[i];
                    Vector3 left = points[i] - side;
                    Vector3 center = points[i];
                    Vector3 right = points[i] + side;
                    if (getMinimumHeight != null)
                    {
                        left.y = Mathf.Max(left.y, getMinimumHeight(left.x, left.z));
                        center.y = Mathf.Max(center.y, getMinimumHeight(center.x, center.z));
                        right.y = Mathf.Max(right.y, getMinimumHeight(right.x, right.z));
                    }

                    leftVerts[i] = left;
                    centerVerts[i] = center;
                    rightVerts[i] = right;
                }

                if (getMinimumHeight != null)
                {
                    for (int i = 0; i < points.Count - 1; i++)
                    {
                        Vector3 midLeft = (leftVerts[i] + leftVerts[i + 1]) * 0.5f;
                        float leftDeficit = getMinimumHeight(midLeft.x, midLeft.z) - midLeft.y;
                        if (leftDeficit > 0f)
                        {
                            leftVerts[i].y += leftDeficit;
                            leftVerts[i + 1].y += leftDeficit;
                        }

                        Vector3 midCenter = (centerVerts[i] + centerVerts[i + 1]) * 0.5f;
                        float centerDeficit = getMinimumHeight(midCenter.x, midCenter.z) - midCenter.y;
                        if (centerDeficit > 0f)
                        {
                            centerVerts[i].y += centerDeficit;
                            centerVerts[i + 1].y += centerDeficit;
                        }

                        Vector3 midRight = (rightVerts[i] + rightVerts[i + 1]) * 0.5f;
                        float rightDeficit = getMinimumHeight(midRight.x, midRight.z) - midRight.y;
                        if (rightDeficit > 0f)
                        {
                            rightVerts[i].y += rightDeficit;
                            rightVerts[i + 1].y += rightDeficit;
                        }
                    }
                }

                int firstVertex = vertices.Count;
                for (int i = 0; i < points.Count; i++)
                {
                    Color c = new Color(mouthBlends[i], 1f, 1f, alphas[i]);
                    vertices.Add(leftVerts[i]);
                    vertices.Add(centerVerts[i]);
                    vertices.Add(rightVerts[i]);
                    colors.Add(c);
                    colors.Add(c);
                    colors.Add(c);
                    uvs.Add(new Vector2(0f, lengths[i]));
                    uvs.Add(new Vector2(0.5f, lengths[i]));
                    uvs.Add(new Vector2(1f, lengths[i]));
                }

                for (int i = 0; i < points.Count - 1; i++)
                {
                    int first = firstVertex + i * 3;
                    // Left half quad
                    triangles.Add(first);
                    triangles.Add(first + 1);
                    triangles.Add(first + 3);
                    triangles.Add(first + 3);
                    triangles.Add(first + 1);
                    triangles.Add(first + 4);
                    // Right half quad
                    triangles.Add(first + 1);
                    triangles.Add(first + 2);
                    triangles.Add(first + 4);
                    triangles.Add(first + 4);
                    triangles.Add(first + 2);
                    triangles.Add(first + 5);
                }
            }

            public void AddPolylineRibbon(IList<Vector3> points, float halfWidth)
            {
                if (points.Count < 2)
                    return;

                int firstVertex = vertices.Count;
                for (int i = 0; i < points.Count; i++)
                {
                    int previousIndex = Mathf.Max(0, i - 1);
                    int nextIndex = Mathf.Min(points.Count - 1, i + 1);
                    Vector3 direction = points[nextIndex] - points[previousIndex];
                    direction.y = 0f;
                    if (direction.sqrMagnitude < 0.0001f)
                    {
                        direction = i + 1 < points.Count
                            ? points[i + 1] - points[i]
                            : points[i] - points[i - 1];
                        direction.y = 0f;
                    }

                    Vector3 side = Vector3.Cross(direction.normalized, Vector3.up) *
                                   halfWidth;
                    vertices.Add(points[i] - side);
                    vertices.Add(points[i] + side);
                }

                for (int i = 0; i < points.Count - 1; i++)
                {
                    int first = firstVertex + i * 2;
                    triangles.Add(first);
                    triangles.Add(first + 1);
                    triangles.Add(first + 2);
                    triangles.Add(first + 2);
                    triangles.Add(first + 1);
                    triangles.Add(first + 3);
                }
            }

            public Mesh Build(string meshName)
            {
                if (vertices.Count == 0)
                    return null;

                var mesh = new Mesh
                {
                    name = meshName,
                    indexFormat = vertices.Count > 65535
                        ? IndexFormat.UInt32
                        : IndexFormat.UInt16
                };
                mesh.SetVertices(vertices);
                if (colors.Count == vertices.Count)
                    mesh.SetColors(colors);
                if (uvs.Count == vertices.Count)
                    mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}

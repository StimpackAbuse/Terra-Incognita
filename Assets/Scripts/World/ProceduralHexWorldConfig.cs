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
    }
}

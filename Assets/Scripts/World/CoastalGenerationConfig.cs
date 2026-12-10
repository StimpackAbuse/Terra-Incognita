using System;
using UnityEngine;

namespace TerraIncognita.World
{
    [Serializable]
    public sealed class CoastalGenerationSettings
    {
        [Header("Open Ocean & Lake Exclusion")]
        [Tooltip("Minimum connected water tiles required for a water body to qualify as open ocean (smaller enclosed bodies never receive coastal cliffs).")]
        [Min(4)] public int minOpenOceanTileCount = 24;

        [Tooltip("Minimum fraction of all water tiles required for a water body to qualify as open ocean rather than an enclosed/landlocked sea.")]
        [Range(0f, 0.5f)] public float minOpenOceanWaterShare = 0.08f;

        [Header("Selective Coastal Cliff Placement")]
        [Tooltip("Master toggle for procedural coastal cliffs along open-ocean shorelines.")]
        public bool enableCoastalCliffs = true;

        [Tooltip("Target fraction of eligible open-ocean shoreline tiles selected for coastal cliffs (partial, selective coverage).")]
        [Range(0f, 1f)] public float cliffTargetCoverage = 0.48f;

        [Tooltip("Periodic noise frequency controlling cohesive coastal cliff stretches.")]
        [Range(2, 16)] public int cliffClusterNoiseCycles = 4;

        [Tooltip("Bias favoring headlands, capes, and peninsulas (tiles exposed to multiple open-ocean neighbors) over recessed bays.")]
        [Range(0f, 1f)] public float headlandAffinity = 0.65f;

        [Tooltip("Minimum adjacent open-ocean tiles for a shoreline tile to receive the headland affinity bonus.")]
        [Range(1, 5)] public int minAdjacentOpenOceanForHeadland = 2;

        [Tooltip("Probability that a candidate coastal cliff stretch actually spawns cliffs, leaving other stretches as gentle beaches or grassy shores.")]
        [Range(0f, 1f)] public float cliffStretchProbability = 0.88f;

        [Tooltip("Minimum contiguous shoreline tiles for a cliff stretch (prevents isolated 1-tile cliff speckles).")]
        [Range(1, 12)] public int minCliffStretchLengthTiles = 2;

        [Tooltip("Maximum contiguous shoreline tiles in a single unbroken cliff stretch so beaches remain interspersed.")]
        [Range(2, 24)] public int maxCliffStretchLengthTiles = 14;

        [Tooltip("Guarantees every landmass/island retains walkable non-cliff shoreline so units are never sealed off.")]
        public bool ensureIslandBeachAccess = true;

        [Tooltip("Minimum fraction of each landmass's coastline kept cliff-free when Ensure Island Beach Access is enabled.")]
        [Range(0.05f, 0.8f)] public float minWalkableCoastFraction = 0.22f;

        [Tooltip("Keep coastal cliffs away from river mouths so estuaries widen smoothly into the sea.")]
        public bool excludeNearRiverMouths = true;

        [Tooltip("Exclusion radius around river mouths in tile radii.")]
        [Range(0.5f, 4f)] public float riverMouthExclusionRadiusTiles = 1.2f;

        [Tooltip("Keep coastal cliffs away from fords and shallow coastal crossings.")]
        public bool excludeNearFords = true;

        [Tooltip("Exclusion radius around fords/shallows in tile radii.")]
        [Range(0.5f, 3f)] public float fordExclusionRadiusTiles = 0.95f;

        [Tooltip("Keep coastal cliffs separate from standard mountain ranges so mountain and cliff rules never overlap.")]
        public bool excludeHighMountains = true;

        [Header("Coastal Cliff Elevation Drop & Step")]
        [Tooltip("Additional elevation height of the coastal headland shelf above sea level.")]
        [Range(0.25f, 2.2f)] public float cliffShelfHeight = 0.88f;

        [Tooltip("Minimum rim elevation at the top of a coastal cliff before it drops down to the water.")]
        [Range(0.3f, 2.0f)] public float cliffMinRimHeight = 0.78f;

        [Tooltip("Steepness of the terrain elevation drop from the cliff rim down to sea level (higher = sharper vertical cliff wall).")]
        [Range(2f, 12f)] public float cliffDropSteepness = 7.5f;

        [Tooltip("Subtle natural rock-face relief variation along the cliff drop (0 = smooth step, higher = slightly sculpted strata).")]
        [Range(0f, 0.25f)] public float cliffFaceReliefStrength = 0.08f;

        [Tooltip("How deeply the seabed drops right below the cliff base (y < 0) so the cliff plunges cleanly into water.")]
        [Range(0.1f, 0.6f)] public float cliffBaseWaterDepth = 0.26f;

        [Header("Coastal Cliff Face Shading (Separate from Mountains)")]
        [Tooltip("Terrain slope (1 - normal.y) where coastal cliff rock shading begins on cliff faces.")]
        [Range(0.05f, 0.6f)] public float cliffFaceSlopeStart = 0.10f;

        [Tooltip("Terrain slope (1 - normal.y) where coastal cliff rock shading reaches full opacity on cliff faces.")]
        [Range(0.15f, 0.85f)] public float cliffFaceSlopeEnd = 0.30f;

        [Tooltip("Primary warm weathered rock color of coastal cliff faces (distinct from grey alpine mountain rock).")]
        public Color cliffRockBaseColor = new Color(0.38f, 0.31f, 0.25f, 1f);

        [Tooltip("Sunlit upper rock facet highlight color on coastal cliff faces.")]
        public Color cliffRockHighlightColor = new Color(0.58f, 0.50f, 0.41f, 1f);

        [Tooltip("Deep shadowed vertical crevice/strata color on coastal cliff faces.")]
        public Color cliffRockCreviceColor = new Color(0.20f, 0.16f, 0.13f, 1f);

        [Tooltip("World-space scale of horizontal sedimentary strata and vertical rock fissures on cliff faces.")]
        [Range(1f, 16f)] public float cliffStrataScale = 6.5f;

        [Tooltip("Height above sea level (y = 0) of the darkened wet rock band at the base of coastal cliffs.")]
        [Range(0.02f, 0.35f)] public float cliffWetBandHeight = 0.12f;

        [Header("Shoreline & Coastal Water Transition")]
        [Tooltip("Use the depth-gradient coastal ocean shader with animated shoreline foam.")]
        public bool useCoastalOceanShader = true;

        [Tooltip("Subdivisions per hex tile for the coastal ocean mesh depth & foam sampling.")]
        [Range(1, 6)] public int oceanMeshSubdivisions = 3;

        [Tooltip("Deep open-ocean water color.")]
        public Color deepOceanColor = new Color(0.07f, 0.24f, 0.38f, 1f);

        [Tooltip("Mid-depth coastal sea color.")]
        public Color midOceanColor = new Color(0.13f, 0.38f, 0.50f, 1f);

        [Tooltip("Shallow coastal water color near beaches and headlands.")]
        public Color shallowWaterColor = new Color(0.27f, 0.58f, 0.62f, 1f);

        [Tooltip("Inland lake water color.")]
        public Color lakeWaterColor = new Color(0.15f, 0.44f, 0.56f, 1f);

        [Tooltip("Shoreline surf & foam tint where water meets land and cliffs.")]
        public Color shorelineFoamColor = new Color(0.88f, 0.94f, 0.96f, 0.85f);

        [Tooltip("Seabed depth at which shallow coastal water finishes blending into mid-depth sea.")]
        [Range(0.04f, 0.5f)] public float shallowWaterDepth = 0.16f;

        [Tooltip("Seabed depth at which mid-depth sea finishes blending into deep ocean.")]
        [Range(0.12f, 1.0f)] public float deepWaterDepth = 0.28f;

        [Tooltip("Width of the shoreline foam band in normalized depth units.")]
        [Range(0.01f, 0.45f)] public float shorelineFoamWidth = 0.16f;

        [Tooltip("Extra surf/whitewater intensity where waves meet coastal cliff bases.")]
        [Range(0f, 1f)] public float cliffFoamBoost = 0.45f;

        [Tooltip("Animation speed of lapping shoreline foam and ripples.")]
        [Range(0f, 3f)] public float foamWaveSpeed = 0.85f;

        [Tooltip("World-space noise scale for organic foam breakup.")]
        [Range(0.5f, 12f)] public float foamNoiseScale = 3.2f;

        [Tooltip("World-space scale of surface water ripples.")]
        [Range(0.5f, 12f)] public float waterRippleScale = 2.6f;

        [Tooltip("Visual strength of water surface ripples.")]
        [Range(0f, 0.3f)] public float waterRippleStrength = 0.08f;

        [Tooltip("Specular smoothness of the ocean water surface.")]
        [Range(0f, 1f)] public float waterSmoothness = 0.72f;

        [Header("River Mouth Estuary Transition")]
        [Tooltip("Normalized river length position where smooth estuary mouth widening begins.")]
        [Range(0.5f, 0.95f)] public float riverMouthFlareStart = 0.72f;

        [Tooltip("Width multiplier at the river mouth as it merges into the sea.")]
        [Range(1f, 3.5f)] public float riverMouthFlareMultiplier = 1.85f;

        [Tooltip("Gentle riverbed channel carve depth at the shoreline so terrain never blocks the river mouth.")]
        [Range(0.02f, 0.25f)] public float riverMouthCarveDepth = 0.11f;

        [Tooltip("Width multiplier for the terrain estuary channel carve at the river mouth.")]
        [Range(1f, 3f)] public float riverMouthCarveWidthMultiplier = 1.75f;

        [Tooltip("Distance in tile radii past the shoreline over which the river fades smoothly into coastal water.")]
        [Range(0.2f, 1.5f)] public float riverMouthFadeLengthInTileRadii = 0.65f;

        [Header("NavMesh Cliff Traversal Rules")]
        [Tooltip("Minimum coastal cliff mask value required before a steep cliff face blocks NavMesh traversal.")]
        [Range(0.1f, 0.9f)] public float cliffNavBlockThreshold = 0.30f;

        [Tooltip("Minimum terrain slope (degrees) on a coastal cliff face to mark it impassable, keeping flat headland tops walkable.")]
        [Range(15f, 75f)] public float cliffNavBlockMinSlope = 36f;

        [Tooltip("Maximum height above sea level where coastal cliff face blocking applies (prevents blocking flat inland plateaus).")]
        [Range(0.2f, 3.0f)] public float cliffNavFaceBandMaxHeight = 1.85f;

        public CoastalGenerationSettings Clone()
        {
            return (CoastalGenerationSettings)MemberwiseClone();
        }
    }

    [CreateAssetMenu(
        fileName = "CoastalGenerationConfig",
        menuName = "Terra Incognita/Coastal Generation Config")]
    public sealed class CoastalGenerationConfig : ScriptableObject
    {
        public CoastalGenerationSettings settings = new CoastalGenerationSettings();
    }
}

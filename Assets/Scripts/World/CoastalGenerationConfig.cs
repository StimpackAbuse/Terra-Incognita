using System;
using UnityEngine;

namespace TerraIncognita.World
{
    public enum WaterDepthSourceMode
    {
        Auto = 0,
        SceneDepthOnly = 1,
        VertexFallbackOnly = 2,
        Hybrid = 3
    }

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

        [Tooltip("Minimum contiguous shoreline tiles for a cliff stretch (prevents isolated 1-3 tile cliff warts/pimples).")]
        [Range(3, 12)] public int minCliffStretchLengthTiles = 4;

        [Tooltip("Maximum contiguous shoreline tiles in a single unbroken cliff stretch so beaches remain interspersed.")]
        [Range(2, 24)] public int maxCliffStretchLengthTiles = 14;

        [Tooltip("Guarantees every landmass/island retains walkable non-cliff shoreline so units are never sealed off.")]
        public bool ensureIslandBeachAccess = true;

        [Tooltip("Minimum fraction of each landmass's coastline kept cliff-free when Ensure Island Beach Access is enabled.")]
        [Range(0.05f, 0.8f)] public float minWalkableCoastFraction = 0.22f;

        [Tooltip("Minimum total land tiles required on a landmass/island before coastal cliffs are allowed to spawn on it (prevents small cliff-ringed islands).")]
        [Range(1, 60)] public int minLandmassTilesForCliffs = 14;

        [Tooltip("Minimum non-coastal interior land tiles required on an island before coastal cliffs can spawn (prevents thin islands from turning into cliff pillars).")]
        [Range(0, 15)] public int minInteriorTilesForCliffs = 2;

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
        [Range(0.05f, 2.2f)] public float cliffShelfHeight = 0.88f;

        [Tooltip("Minimum rim elevation at the top of a coastal cliff before it drops down to the water.")]
        [Range(0.10f, 2.0f)] public float cliffMinRimHeight = 0.78f;

        [Tooltip("Optional maximum elevation cap for coastal cliff rims and coastal highlands (0 = no extra cap, uses Cliff Shelf Height & Cliff Min Rim Height).")]
        [Range(0f, 2.5f)] public float cliffMaxHeight = 0f;

        [Tooltip("Steepness of the terrain elevation drop from the cliff rim down to sea level (higher = sharper vertical cliff wall).")]
        [Range(2f, 12f)] public float cliffDropSteepness = 7.5f;

        [Tooltip("Subtle natural rock-face relief variation along the cliff drop (0 = smooth step, higher = slightly sculpted strata).")]
        [Range(0f, 0.25f)] public float cliffFaceReliefStrength = 0.08f;

        [Tooltip("How deeply the seabed drops right below the cliff base (y < 0) so the cliff plunges cleanly into water.")]
        [Range(0.1f, 0.6f)] public float cliffBaseWaterDepth = 0.26f;

        [Header("Coastal Cliff Inland Highland Shelf")]
        [Tooltip("How many hex tiles inland the elevated coastal highland extends behind a cliff rim before tapering down into the interior.")]
        [Range(2, 10)] public int cliffInlandExtentTiles = 5;

        [Tooltip("How many hex tiles inland stay near full cliff rim elevation as a broad headland tableland before the gentle inland downslope begins.")]
        [Range(0f, 5f)] public float cliffInlandPlateauTiles = 0.9f;

        [Tooltip("Organic noise variation in how far the coastal highland stretches inland so boundaries undulate naturally.")]
        [Range(0f, 0.7f)] public float cliffInlandNoiseVariation = 0.30f;

        [Tooltip("Shape of the gentle inland back-slope from the headland plateau down to interior plains (higher = broader plateau with softer toe).")]
        [Range(0.5f, 2.5f)] public float cliffInlandSlopeExponent = 1.15f;

        [Tooltip("Number of smoothing passes applied to the inland coastal highland mask for broad, rolling transitions.")]
        [Range(0, 5)] public int cliffInlandSmoothingPasses = 3;

        [Header("Coastal Cliff Contour Smoothing")]
        [Tooltip("Automatically orient terrain quad diagonals along the local elevation contour to eliminate diagonal sawtooth/stair-step edges.")]
        public bool adaptiveCliffTriangulation = true;

        [Tooltip("Minimum horizontal width of the cliff drop in terrain mesh grid steps so diagonal cliff edges curve smoothly without grid aliasing.")]
        [Range(0.8f, 3.5f)] public float cliffMinRunWidthInGridSteps = 1.65f;

        [Tooltip("Number of Gaussian smoothing passes applied along coastal cliff bands to round out sub-cell stepping while preserving the height drop.")]
        [Range(0, 5)] public int cliffContourSmoothingPasses = 2;

        [Tooltip("Blend strength per smoothing pass along coastal cliff bands.")]
        [Range(0f, 1f)] public float cliffContourSmoothingStrength = 0.55f;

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
        [Tooltip("Use the depth-gradient coastal ocean shader with shallow seabed visibility and animated shoreline foam.")]
        public bool useCoastalOceanShader = true;

        [Tooltip("Subdivisions per hex tile for the coastal ocean mesh depth & foam sampling.")]
        [Range(1, 6)] public int oceanMeshSubdivisions = 3;

        [Tooltip("Depth calculation source: Auto uses URP Scene Depth with vertex-depth fallback; VertexFallbackOnly works even without depth textures.")]
        public WaterDepthSourceMode waterDepthSourceMode = WaterDepthSourceMode.Auto;

        [Tooltip("Use URP _CameraOpaqueTexture for underwater seabed refraction and caustics (disable for pure alpha-blend fallback).")]
        public bool useSceneColorRefraction = true;

        [Tooltip("Shallow coastal shelf seabed depth below sea level (y = 0) near beaches.")]
        [Range(0.06f, 0.45f)] public float coastalShelfDepth = 0.16f;

        [Tooltip("Deep open-ocean seabed depth below sea level (y = 0) far offshore for smooth depth absorption.")]
        [Range(0.20f, 1.50f)] public float deepOceanSeabedDepth = 0.55f;

        [Tooltip("Deep open-ocean water color.")]
        public Color deepOceanColor = new Color(0.045f, 0.145f, 0.285f, 1f);

        [Tooltip("Mid-depth coastal sea color.")]
        public Color midOceanColor = new Color(0.08f, 0.34f, 0.50f, 1f);

        [Tooltip("Shallow coastal water color near beaches and headlands (bright turquoise-aqua).")]
        public Color shallowWaterColor = new Color(0.18f, 0.68f, 0.72f, 1f);

        [Tooltip("Shallow bank color for inland lakes and landlocked seas.")]
        public Color lakeShallowColor = new Color(0.14f, 0.48f, 0.58f, 1f);

        [Tooltip("Deep surface color for inland lakes and landlocked seas.")]
        public Color lakeWaterColor = new Color(0.08f, 0.34f, 0.49f, 1f);

        [Tooltip("Surface-focused opacity for lakes and landlocked seas so they remain clearly visible even when shallow.")]
        [Range(0.4f, 1f)] public float lakeSurfaceOpacity = 0.88f;

        [Tooltip("Subtle bank/seabed visibility hint near lake shores (kept low so lakes stay surface-focused).")]
        [Range(0f, 1f)] public float lakeSeabedVisibility = 0.15f;

        [Tooltip("Calm glassy surface smoothness for lakes and landlocked seas.")]
        [Range(0f, 1f)] public float lakeSmoothness = 0.90f;

        [Tooltip("Gentle sheltered ripple normal strength for lakes and landlocked seas.")]
        [Range(0f, 0.4f)] public float lakeNormalStrength = 0.10f;

        [Tooltip("Sky reflection Fresnel strength on calm lake and landlocked sea surfaces.")]
        [Range(0f, 1f)] public float lakeFresnelStrength = 0.42f;

        [Tooltip("Sky reflection tint applied at grazing Fresnel viewing angles.")]
        public Color waterFresnelColor = new Color(0.45f, 0.70f, 0.86f, 1f);

        [Tooltip("Shoreline surf & foam tint where water meets land, cliffs, or submerged obstacles.")]
        public Color shorelineFoamColor = new Color(0.91f, 0.96f, 0.98f, 0.62f);

        [Tooltip("Seabed depth (world units) for the clearest shallow coastal zone.")]
        [Range(0.02f, 2.0f)] public float shallowWaterDepth = 0.14f;

        [Tooltip("Seabed depth (world units) where shallow turquoise finishes blending into mid-depth teal.")]
        [Range(0.05f, 5.0f)] public float midWaterDepth = 0.30f;

        [Tooltip("Seabed depth (world units) where mid-depth sea finishes blending into deep ocean.")]
        [Range(0.10f, 12.0f)] public float deepWaterDepth = 0.55f;

        [Tooltip("Exponential depth absorption strength (higher = faster transition to opaque deep water).")]
        [Range(0.2f, 8.0f)] public float waterAbsorptionStrength = 2.6f;

        [Tooltip("How clearly the underwater seabed remains visible in shallow coastal water.")]
        [Range(0f, 1f)] public float shallowSeabedVisibility = 0.88f;

        [Tooltip("Minimum water opacity right at the shoreline edge.")]
        [Range(0f, 1f)] public float waterMinOpacity = 0.04f;

        [Tooltip("Maximum water opacity in deep open ocean.")]
        [Range(0.5f, 1f)] public float waterMaxOpacity = 0.97f;

        [Tooltip("Subtle organic noise breaking up depth contours to prevent harsh depth bands.")]
        [Range(0f, 0.35f)] public float waterDepthNoiseStrength = 0.08f;

        [Tooltip("Screen-space underwater refraction distortion over visible seabed features.")]
        [Range(0f, 0.06f)] public float waterRefractionStrength = 0.014f;

        [Tooltip("Subtle animated caustic light shimmer projected onto visible shallow seabed.")]
        [Range(0f, 0.6f)] public float waterCausticsStrength = 0.16f;

        [Tooltip("World-space scale of underwater caustics.")]
        [Range(0.5f, 16f)] public float waterCausticsScale = 4.2f;

        [Tooltip("Animation speed of shallow underwater caustics.")]
        [Range(0f, 3f)] public float waterCausticsSpeed = 0.65f;

        [Tooltip("Width of the shoreline foam band in world depth units.")]
        [Range(0.005f, 0.6f)] public float shorelineFoamWidth = 0.065f;

        [Tooltip("Edge softness of shoreline foam breakup.")]
        [Range(0.05f, 1f)] public float shorelineFoamSoftness = 0.45f;

        [Tooltip("Extra surf/whitewater intensity where waves meet coastal cliff bases.")]
        [Range(0f, 1.5f)] public float cliffFoamBoost = 0.55f;

        [Tooltip("Animation speed of lapping shoreline foam and ripples.")]
        [Range(0f, 3f)] public float foamWaveSpeed = 0.72f;

        [Tooltip("World-space noise scale for organic foam breakup.")]
        [Range(0.5f, 16f)] public float foamNoiseScale = 4.5f;

        [Tooltip("World-space scale of surface water ripples.")]
        [Range(0.5f, 16f)] public float waterRippleScale = 3.2f;

        [Tooltip("Visual albedo modulation strength of subtle wave crests/troughs.")]
        [Range(0f, 0.25f)] public float waterRippleStrength = 0.025f;

        [Tooltip("Surface normal perturbation strength for ocean swells and wind wavelets.")]
        [Range(0f, 0.6f)] public float waterNormalStrength = 0.24f;

        [Tooltip("Fine high-frequency wind chop / capillary wave detail across the ocean.")]
        [Range(0f, 1.5f)] public float waterWaveChoppiness = 0.72f;

        [Tooltip("Crisp sunlit specular glint boost on ocean wave crests.")]
        [Range(0f, 1.5f)] public float waterSpecularSparkle = 0.42f;

        [Tooltip("Specular smoothness of the ocean water surface.")]
        [Range(0f, 1f)] public float waterSmoothness = 0.86f;

        [Tooltip("Fresnel falloff power for grazing-angle sky reflections.")]
        [Range(1f, 8f)] public float waterFresnelPower = 4.2f;

        [Tooltip("Strength of grazing-angle Fresnel reflection on the water surface.")]
        [Range(0f, 1f)] public float waterFresnelStrength = 0.34f;

        [Tooltip("Render queue for the transparent coastal ocean surface (default 2980 = Transparent-20, after opaque seabed and before rivers & hex grid).")]
        [Range(2450, 3500)] public int oceanRenderQueue = 2980;

        [Header("River Water & Ocean Continuity")]
        [Tooltip("Automatically harmonize river mouth, foam, and smoothness with the coastal ocean settings so rivers and ocean read as one water system.")]
        public bool syncRiverWithOcean = true;

        [Tooltip("Deep mid-channel river water color (used directly when Sync River With Ocean is off, or blended with ocean mid-tone when on).")]
        public Color riverDeepColor = new Color(0.11f, 0.36f, 0.49f, 0.96f);

        [Tooltip("Shallow riverbank water color.")]
        public Color riverShallowColor = new Color(0.24f, 0.55f, 0.60f, 0.88f);

        [Tooltip("Riverbank edge foam tint.")]
        public Color riverFoamColor = new Color(0.88f, 0.94f, 0.96f, 0.55f);

        [Tooltip("Downstream animation speed of river current ripples.")]
        [Range(0f, 3f)] public float riverFlowSpeed = 0.85f;

        [Tooltip("Scale of flowing river current ripples.")]
        [Range(0.5f, 12f)] public float riverRippleScale = 2.8f;

        [Tooltip("Visual strength of river surface ripples.")]
        [Range(0f, 0.3f)] public float riverRippleStrength = 0.085f;

        [Tooltip("Normal perturbation strength for river water specular highlights.")]
        [Range(0f, 0.2f)] public float riverNormalStrength = 0.055f;

        [Tooltip("Softness of the transparent riverbank alpha feathering.")]
        [Range(0.05f, 0.5f)] public float riverEdgeSoftness = 0.30f;

        [Tooltip("Width of subtle shoreline foam along riverbanks.")]
        [Range(0f, 0.35f)] public float riverBankFoamWidth = 0.065f;

        [Tooltip("Intensity of riverbank foam (automatically fades out at the river mouth).")]
        [Range(0f, 1f)] public float riverBankFoamStrength = 0.45f;

        [Tooltip("Specular smoothness of river water (matched to ocean smoothness when synced).")]
        [Range(0f, 1f)] public float riverSmoothness = 0.72f;

        [Tooltip("Master opacity for river water (prevents transparent/invisible rivers and lets you tune translucency).")]
        [Range(0.25f, 1f)] public float riverOpacity = 0.90f;

        [Tooltip("How clearly the carved riverbed remains visible through shallow river edges.")]
        [Range(0f, 1f)] public float riverBedVisibility = 0.42f;

        [Tooltip("Subtle underwater refraction strength inside rivers.")]
        [Range(0f, 0.05f)] public float riverRefractionStrength = 0.010f;

        [Tooltip("Height offset lifting river water above the land terrain mesh to prevent terrain clipping/occlusion.")]
        [Range(0.01f, 0.25f)] public float riverSurfaceHeightOffset = 0.045f;

        [Tooltip("Height offset lifting the river mouth above sea level (y = 0) so it blends cleanly over the ocean surface.")]
        [Range(0.005f, 0.15f)] public float riverOceanSurfaceHeightOffset = 0.022f;

        [Tooltip("Render queue for the river water material (default 2990 = Transparent-10, above opaque terrain/ocean and below hex grid).")]
        [Range(2450, 3500)] public int riverRenderQueue = 2990;

        [Tooltip("Distance upstream from the shoreline (in tile radii) where river water begins blending into coastal shallow ocean color and ripples.")]
        [Range(0.2f, 2.5f)] public float riverMouthBlendDistanceInTileRadii = 1.15f;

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

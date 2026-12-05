using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerraIncognita.World
{
    public enum ClimateZone
    {
        Tropical,
        Subtropical,
        Temperate,
        Subpolar,
        Polar
    }

    public enum BiomeType
    {
        Ocean,
        Wetland,
        TropicalRainforest,
        Savanna,
        Desert,
        TemperateForest,
        Grassland,
        BorealForest,
        Tundra,
        Alpine
    }

    public enum BiomeDebugView
    {
        Natural,
        Latitude,
        Temperature,
        Humidity,
        Biome
    }

    [Serializable]
    public sealed class BiomeProfile
    {
        [SerializeField] private BiomeType type;
        [SerializeField] private string displayName;
        [SerializeField] private Color displayColor = Color.white;
        [SerializeField, Range(0f, 1f)] private float minimumTemperature;
        [SerializeField, Range(0f, 1f)] private float maximumTemperature = 1f;
        [SerializeField, Range(0f, 1f)] private float minimumHumidity;
        [SerializeField, Range(0f, 1f)] private float maximumHumidity = 1f;
        [SerializeField, Range(0f, 1f)] private float minimumPrecipitation;
        [SerializeField, Range(0f, 1f)] private float maximumPrecipitation = 1f;
        [SerializeField] private float minimumElevation;
        [SerializeField] private float maximumElevation = 100f;

        public BiomeProfile()
        {
        }

        public BiomeType Type => type;
        public string DisplayName => displayName;
        public Color DisplayColor => displayColor;

        public BiomeProfile(
            BiomeType type,
            string displayName,
            Color displayColor,
            float minimumTemperature,
            float maximumTemperature,
            float minimumHumidity,
            float maximumHumidity,
            float minimumPrecipitation,
            float maximumPrecipitation,
            float minimumElevation,
            float maximumElevation)
        {
            this.type = type;
            this.displayName = displayName;
            this.displayColor = displayColor;
            this.minimumTemperature = minimumTemperature;
            this.maximumTemperature = maximumTemperature;
            this.minimumHumidity = minimumHumidity;
            this.maximumHumidity = maximumHumidity;
            this.minimumPrecipitation = minimumPrecipitation;
            this.maximumPrecipitation = maximumPrecipitation;
            this.minimumElevation = minimumElevation;
            this.maximumElevation = maximumElevation;
        }

        public float GetSuitability(TerrainClimateData climate, float elevation)
        {
            return RangePenalty(
                       climate.Temperature,
                       minimumTemperature,
                       maximumTemperature,
                       1f) +
                   RangeFitPenalty(
                       climate.Temperature,
                       minimumTemperature,
                       maximumTemperature) * 0.25f +
                   RangePenalty(
                       climate.Humidity,
                       minimumHumidity,
                       maximumHumidity,
                       1f) +
                   RangeFitPenalty(
                       climate.Humidity,
                       minimumHumidity,
                       maximumHumidity) * 0.25f +
                   RangePenalty(
                       climate.Precipitation,
                       minimumPrecipitation,
                       maximumPrecipitation,
                       1f) +
                   RangeFitPenalty(
                       climate.Precipitation,
                       minimumPrecipitation,
                       maximumPrecipitation) * 0.25f +
                   RangePenalty(
                       elevation,
                       minimumElevation,
                       maximumElevation,
                       20f);
        }

        private static float RangeFitPenalty(float value, float minimum, float maximum)
        {
            if (minimum > maximum)
            {
                float swap = minimum;
                minimum = maximum;
                maximum = swap;
            }

            float midpoint = (minimum + maximum) * 0.5f;
            float halfRange = Mathf.Max((maximum - minimum) * 0.5f, 0.05f);
            float normalizedDistance = (value - midpoint) / halfRange;
            return normalizedDistance * normalizedDistance;
        }

        private static float RangePenalty(float value, float minimum, float maximum, float scale)
        {
            if (minimum > maximum)
            {
                float swap = minimum;
                minimum = maximum;
                maximum = swap;
            }

            float distance = value < minimum
                ? minimum - value
                : value > maximum
                    ? value - maximum
                    : 0f;
            distance /= scale;
            return distance * distance;
        }

        public static BiomeProfile[] CreateDefaultProfiles()
        {
            return new[]
            {
                new BiomeProfile(
                    BiomeType.Wetland,
                    "Wetland",
                    new Color(0.16f, 0.43f, 0.32f),
                    0.18f, 0.95f, 0.62f, 1f, 0.42f, 1f, 0f, 18f),
                new BiomeProfile(
                    BiomeType.TropicalRainforest,
                    "Tropical Rainforest",
                    new Color(0.12f, 0.48f, 0.22f),
                    0.68f, 1f, 0.58f, 1f, 0.48f, 1f, 0f, 36f),
                new BiomeProfile(
                    BiomeType.Savanna,
                    "Savanna",
                    new Color(0.68f, 0.63f, 0.26f),
                    0.60f, 1f, 0.22f, 0.66f, 0.18f, 0.66f, 0f, 48f),
                new BiomeProfile(
                    BiomeType.Desert,
                    "Desert",
                    new Color(0.82f, 0.62f, 0.34f),
                    0.35f, 1f, 0f, 0.26f, 0f, 0.20f, 0f, 100f),
                new BiomeProfile(
                    BiomeType.TemperateForest,
                    "Temperate Forest",
                    new Color(0.18f, 0.42f, 0.28f),
                    0.36f, 0.76f, 0.45f, 0.88f, 0.36f, 0.88f, 0f, 55f),
                new BiomeProfile(
                    BiomeType.Grassland,
                    "Grassland",
                    new Color(0.55f, 0.62f, 0.29f),
                    0.28f, 0.82f, 0.18f, 0.62f, 0.14f, 0.62f, 0f, 70f),
                new BiomeProfile(
                    BiomeType.BorealForest,
                    "Boreal Forest",
                    new Color(0.20f, 0.38f, 0.36f),
                    0.12f, 0.50f, 0.40f, 0.90f, 0.28f, 0.82f, 0f, 64f),
                new BiomeProfile(
                    BiomeType.Tundra,
                    "Tundra",
                    new Color(0.58f, 0.65f, 0.60f),
                    0f, 0.31f, 0.16f, 0.76f, 0.08f, 0.56f, 0f, 90f),
                new BiomeProfile(
                    BiomeType.Alpine,
                    "Alpine",
                    new Color(0.72f, 0.71f, 0.66f),
                    0f, 0.55f, 0.12f, 0.90f, 0.08f, 0.90f, 16f, 1000f)
            };
        }
    }

    public readonly struct TerrainClimateData
    {
        public float Latitude { get; }
        public ClimateZone ClimateZone { get; }
        public float Temperature { get; }
        public float Humidity { get; }
        public float Precipitation { get; }
        public BiomeType Biome { get; }
        public Color BiomeColor { get; }
        public bool IsOcean { get; }
        public float MountainRidge { get; }
        public float ForestDensity { get; }
        public float PrairieDensity { get; }
        public float WetlandProbability { get; }
        public float LakeProbability { get; }
        public float RiverStrength { get; }
        public bool IsLake => LakeProbability >= 0.68f;
        public bool IsRiver => RiverStrength >= 0.72f;
        public bool IsWetland => WetlandProbability >= 0.58f;
        public bool IsForest => ForestDensity >= 0.52f;
        public bool IsPrairie => PrairieDensity >= 0.52f;

        public TerrainClimateData(
            float latitude,
            ClimateZone climateZone,
            float temperature,
            float humidity,
            float precipitation,
            BiomeType biome,
            Color biomeColor,
            bool isOcean,
            float mountainRidge = 0f,
            float forestDensity = 0f,
            float prairieDensity = 0f,
            float wetlandProbability = 0f,
            float lakeProbability = 0f,
            float riverStrength = 0f)
        {
            Latitude = latitude;
            ClimateZone = climateZone;
            Temperature = temperature;
            Humidity = humidity;
            Precipitation = precipitation;
            Biome = biome;
            BiomeColor = biomeColor;
            IsOcean = isOcean;
            MountainRidge = Mathf.Clamp01(mountainRidge);
            ForestDensity = Mathf.Clamp01(forestDensity);
            PrairieDensity = Mathf.Clamp01(prairieDensity);
            WetlandProbability = Mathf.Clamp01(wetlandProbability);
            LakeProbability = Mathf.Clamp01(lakeProbability);
            RiverStrength = Mathf.Clamp01(riverStrength);
        }

        public Vector4 ToClimateVector()
        {
            return new Vector4(
                Mathf.Abs(Latitude),
                Temperature,
                Humidity,
                Precipitation);
        }

        public Vector4 ToSurfaceVector()
        {
            return new Vector4(
                MountainRidge,
                ForestDensity,
                PrairieDensity,
                WetlandProbability);
        }

        public Vector4 ToBiomeColorVector()
        {
            return new Vector4(
                BiomeColor.r,
                BiomeColor.g,
                BiomeColor.b,
                1f);
        }
    }

    public sealed class PeriodicTerrainClimate
    {
        private const float OceanTemperatureModifier = 0.035f;
        private const float AlpineElevationPreferenceStart = 14f;
        private const float AlpineElevationPreferenceEnd = 24f;
        private const float AlpineElevationSuitabilityBonus = 1.5f;

        private readonly PeriodicTerrainNoise temperatureNoise;
        private readonly PeriodicTerrainNoise humidityNoise;
        private readonly PeriodicTerrainNoise precipitationNoise;
        private readonly BiomeProfile[] profiles;
        private readonly float coastalInfluenceDistance;
        private readonly float northSouthSpan;
        private readonly float temperatureNoiseStrength;
        private readonly float humidityNoiseStrength;
        private readonly float precipitationNoiseStrength;
        private readonly float altitudeCoolingPerMeter;
        private readonly float coastalHumidityBoost;
        private readonly float orographicPrecipitationStrength;
        private readonly float seaLevel;
        private readonly Color oceanColor;

        public float HumidityNoiseStrength => humidityNoiseStrength;
        public float OrographicPrecipitationStrength => orographicPrecipitationStrength;

        public PeriodicTerrainClimate(
            int seed,
            float worldWidth,
            float coastalInfluenceDistance,
            float northSouthSpan,
            int temperatureNoiseCycles,
            int humidityNoiseCycles,
            int precipitationNoiseCycles,
            float temperatureNoiseStrength,
            float humidityNoiseStrength,
            float precipitationNoiseStrength,
            float altitudeCoolingPerMeter,
            float coastalHumidityBoost,
            float orographicPrecipitationStrength,
            float seaLevel,
            Color oceanColor,
            BiomeProfile[] profiles)
        {
            this.coastalInfluenceDistance = Mathf.Max(0.01f, coastalInfluenceDistance);
            this.northSouthSpan = Mathf.Max(1f, northSouthSpan);
            this.temperatureNoiseStrength = Mathf.Max(0f, temperatureNoiseStrength);
            this.humidityNoiseStrength = Mathf.Max(0f, humidityNoiseStrength);
            this.precipitationNoiseStrength = Mathf.Max(0f, precipitationNoiseStrength);
            this.altitudeCoolingPerMeter = Mathf.Max(0f, altitudeCoolingPerMeter);
            this.coastalHumidityBoost = Mathf.Clamp01(coastalHumidityBoost);
            this.orographicPrecipitationStrength =
                Mathf.Clamp01(orographicPrecipitationStrength);
            this.seaLevel = seaLevel;
            this.oceanColor = oceanColor;
            this.profiles = profiles ?? Array.Empty<BiomeProfile>();
            temperatureNoise = CreateNoise(
                seed ^ 0x2A6B4C31,
                worldWidth,
                temperatureNoiseCycles);
            humidityNoise = CreateNoise(
                seed ^ 0x61C88647,
                worldWidth,
                humidityNoiseCycles);
            precipitationNoise = CreateNoise(
                seed ^ 0x4CF5AD43,
                worldWidth,
                precipitationNoiseCycles);
        }

        public TerrainClimateData Sample(
            float worldX,
            float worldZ,
            float terrainHeight,
            float baseHeight,
            float localRelief)
        {
            return Sample(
                worldX,
                worldZ,
                terrainHeight,
                baseHeight,
                localRelief,
                out _);
        }

        public TerrainClimateData Sample(
            float worldX,
            float worldZ,
            float terrainHeight,
            float baseHeight,
            float localRelief,
            out Vector4 humidityDiagnostic)
        {
            float latitude = Mathf.Clamp(worldZ / (northSouthSpan * 0.5f), -1f, 1f);
            float absoluteLatitude = Mathf.Abs(latitude);
            ClimateZone climateZone = GetClimateZone(absoluteLatitude);
            bool isOcean = baseHeight <= seaLevel;

            float temperature = 1f - absoluteLatitude * 0.82f;
            temperature += temperatureNoise.GetHeight(worldX, worldZ) *
                           temperatureNoiseStrength;
            temperature -= Mathf.Max(0f, terrainHeight - seaLevel) *
                           altitudeCoolingPerMeter;
            if (isOcean)
                temperature += OceanTemperatureModifier;
            temperature = Mathf.Clamp01(temperature);

            float coastDistance = Mathf.Max(0f, baseHeight - seaLevel);
            float coastInfluence = isOcean
                ? 0f
                : 1f - Mathf.SmoothStep(
                    0f,
                    1f,
                    coastDistance / coastalInfluenceDistance);
            float orographicInfluence = Mathf.Clamp01(localRelief / 12f) *
                                        orographicPrecipitationStrength;
            float humidityNoiseValue = humidityNoise.GetHeight(worldX, worldZ);
            float unboundedHumidity = 0.5f +
                             humidityNoiseValue *
                             humidityNoiseStrength +
                             coastInfluence * coastalHumidityBoost -
                             orographicInfluence * 0.25f;
            humidityDiagnostic = new Vector4(
                humidityNoiseValue,
                coastInfluence,
                orographicInfluence,
                unboundedHumidity);
            float humidity = Mathf.Clamp01(unboundedHumidity);

            float precipitation = humidity * 0.68f +
                                 precipitationNoise.GetHeight(worldX, worldZ) *
                                 precipitationNoiseStrength +
                                 orographicInfluence;
            precipitation = Mathf.Clamp01(precipitation);

            float elevationAboveSea = Mathf.Max(0f, terrainHeight - seaLevel);
            float wetlandInfluence = Mathf.Clamp01(
                Mathf.InverseLerp(0.45f, 1f, humidity) *
                Mathf.InverseLerp(0.35f, 1f, precipitation) *
                Mathf.InverseLerp(10f, 0f, elevationAboveSea) *
                Mathf.Lerp(0.25f, 1f, coastInfluence));

            float drainageSlope = Mathf.Clamp01(1f - Mathf.InverseLerp(0f, 18f, localRelief));
            float riverNoise = Mathf.PerlinNoise(
                (worldX + 91.7f) * 0.05f,
                (worldZ + 63.2f) * 0.05f);
            float riverStrength = Mathf.Clamp01(
                (precipitation - 0.5f) * 1.8f +
                drainageSlope * 0.55f +
                (riverNoise - 0.5f) * 0.6f +
                Mathf.Clamp01(1f - Mathf.InverseLerp(0f, 22f, elevationAboveSea)) * 0.35f);
            float lakeProbability = Mathf.Clamp01(
                Mathf.InverseLerp(0.2f, 1f, humidity) *
                Mathf.InverseLerp(0.4f, 1f, precipitation) *
                Mathf.InverseLerp(0f, 18f, elevationAboveSea) *
                (1f - Mathf.Clamp01(localRelief / 10f)) *
                (1f - Mathf.Clamp01(riverStrength)));

            float mountainNoise = Mathf.PerlinNoise(
                (worldX + 134.5f) * 0.022f,
                (worldZ + 89.1f) * 0.022f);
            float mountainRidge = Mathf.Clamp01(
                (mountainNoise * 0.75f +
                 Mathf.Clamp01((terrainHeight - seaLevel) / 25f) * 0.6f +
                 Mathf.Clamp01((localRelief - 1.5f) / 16f) * 0.8f) *
                (1f - absoluteLatitude * 0.5f));

            float forestDensity = Mathf.Clamp01(
                humidity * 0.5f +
                precipitation * 0.4f +
                (1f - Mathf.Clamp01(Mathf.Abs(temperature - 0.6f) / 0.65f)) * 0.2f -
                Mathf.Clamp01((terrainHeight - seaLevel) / 22f) * 0.25f);
            float prairieDensity = Mathf.Clamp01(
                1f - forestDensity +
                Mathf.Clamp01((temperature - 0.35f) / 0.5f) * 0.2f -
                wetlandInfluence * 0.3f);
            float wetlandProbability = Mathf.Clamp01(wetlandInfluence * 1.2f +
                Mathf.InverseLerp(0.1f, 0.9f, humidity) * 0.2f);

            if (isOcean)
            {
                return new TerrainClimateData(
                    latitude,
                    climateZone,
                    temperature,
                    humidity,
                    precipitation,
                    BiomeType.Ocean,
                    oceanColor,
                    true,
                    mountainRidge,
                    forestDensity,
                    prairieDensity,
                    wetlandProbability,
                    lakeProbability,
                    riverStrength);
            }

            BiomeProfile bestProfile = null;
            float bestSuitability = float.PositiveInfinity;
            var climate = new TerrainClimateData(
                latitude,
                climateZone,
                temperature,
                humidity,
                precipitation,
                BiomeType.Grassland,
                Color.white,
                false,
                mountainRidge,
                forestDensity,
                prairieDensity,
                wetlandProbability,
                lakeProbability,
                riverStrength);
            foreach (BiomeProfile profile in profiles)
            {
                if (profile == null)
                    continue;

                float suitability = profile.GetSuitability(climate, elevationAboveSea);
                if (profile.Type == BiomeType.Alpine)
                {
                    float highlandInfluence = Mathf.InverseLerp(
                        AlpineElevationPreferenceStart,
                        AlpineElevationPreferenceEnd,
                        elevationAboveSea);
                    suitability -= highlandInfluence * AlpineElevationSuitabilityBonus;
                }

                if (suitability < bestSuitability)
                {
                    bestSuitability = suitability;
                    bestProfile = profile;
                }
            }

            if (wetlandProbability > 0.62f)
            {
                BiomeProfile wetlandProfile = Array.Find(
                    profiles,
                    profile => profile != null && profile.Type == BiomeType.Wetland);
                if (wetlandProfile != null)
                {
                    bestProfile = wetlandProfile;
                    bestSuitability = wetlandProfile.GetSuitability(
                        climate,
                        elevationAboveSea);
                }
            }

            BiomeType biome = bestProfile != null
                ? bestProfile.Type
                : BiomeType.Grassland;
            Color biomeColor = bestProfile != null
                ? bestProfile.DisplayColor
                : Color.magenta;
            return new TerrainClimateData(
                latitude,
                climateZone,
                temperature,
                humidity,
                precipitation,
                biome,
                biomeColor,
                false,
                mountainRidge,
                forestDensity,
                prairieDensity,
                wetlandProbability,
                lakeProbability,
                riverStrength);
        }

        private static PeriodicTerrainNoise CreateNoise(
            int seed,
            float worldWidth,
            int cycles)
        {
            return new PeriodicTerrainNoise(
                seed,
                worldWidth,
                Mathf.Max(1, cycles),
                1,
                0f,
                0f,
                1f,
                0f);
        }

        private static ClimateZone GetClimateZone(float absoluteLatitude)
        {
            if (absoluteLatitude < 0.2f)
                return ClimateZone.Tropical;
            if (absoluteLatitude < 0.4f)
                return ClimateZone.Subtropical;
            if (absoluteLatitude < 0.65f)
                return ClimateZone.Temperate;
            if (absoluteLatitude < 0.84f)
                return ClimateZone.Subpolar;
            return ClimateZone.Polar;
        }
    }
}

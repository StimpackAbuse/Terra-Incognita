using UnityEngine;

namespace TerraIncognita.World
{
    public sealed class PeriodicTerrainNoise
    {
        private static readonly Vector2[] Gradients =
        {
            new Vector2(1f, 0f),
            new Vector2(-1f, 0f),
            new Vector2(0f, 1f),
            new Vector2(0f, -1f),
            new Vector2(0.70710678f, 0.70710678f),
            new Vector2(-0.70710678f, 0.70710678f),
            new Vector2(0.70710678f, -0.70710678f),
            new Vector2(-0.70710678f, -0.70710678f)
        };

        private readonly int[] permutation = new int[512];
        private readonly float worldWidth;
        private readonly int baseCycles;
        private readonly int octaveCount;
        private readonly float persistence;
        private readonly float heightOffset;
        private readonly float heightAmplitude;
        private readonly float seaLevel;
        private readonly float mountainStrength;
        private readonly float canyonDepth;
        private readonly float riverDepth;
        private readonly PeriodicTerrainNoise mountainNoise;
        private readonly PeriodicTerrainNoise canyonNoise;
        private readonly PeriodicTerrainNoise riverNoise;

        public PeriodicTerrainNoise(
            int seed,
            float worldWidth,
            int baseCycles,
            int octaveCount,
            float persistence,
            float heightOffset,
            float heightAmplitude,
            float seaLevel,
            float mountainStrength = 0f,
            float canyonDepth = 0f,
            float riverDepth = 0f)
        {
            this.worldWidth = Mathf.Max(1f, worldWidth);
            this.baseCycles = Mathf.Max(1, baseCycles);
            this.octaveCount = Mathf.Clamp(octaveCount, 1, 8);
            this.persistence = Mathf.Clamp01(persistence);
            this.heightOffset = heightOffset;
            this.heightAmplitude = Mathf.Max(0f, heightAmplitude);
            this.seaLevel = seaLevel;
            this.mountainStrength = Mathf.Max(0f, mountainStrength);
            this.canyonDepth = Mathf.Max(0f, canyonDepth);
            this.riverDepth = Mathf.Max(0f, riverDepth);

            InitializePermutation(seed);
            if (this.mountainStrength > 0f)
            {
                mountainNoise = new PeriodicTerrainNoise(
                    seed ^ 0x3C6EF372,
                    worldWidth,
                    Mathf.Max(1, this.baseCycles / 2),
                    2,
                    0.5f,
                    0f,
                    1f,
                    seaLevel);
            }

            if (this.canyonDepth > 0f)
            {
                canyonNoise = new PeriodicTerrainNoise(
                    seed ^ 0x1BF5A9D7,
                    worldWidth,
                    Mathf.Max(1, this.baseCycles / 2),
                    2,
                    0.5f,
                    0f,
                    1f,
                    seaLevel);
            }

            if (this.riverDepth > 0f)
            {
                riverNoise = new PeriodicTerrainNoise(
                    seed ^ 0x5EED1234,
                    worldWidth,
                    Mathf.Max(1, this.baseCycles),
                    2,
                    0.5f,
                    0f,
                    1f,
                    seaLevel);
            }
        }

        public float GetHeight(float worldX, float worldZ)
        {
            float height = heightOffset + SampleNormalizedNoise(worldX, worldZ) * heightAmplitude;

            if (mountainNoise != null)
            {
                float ridge = 1f - Mathf.Abs(
                    mountainNoise.SampleNormalizedNoise(worldX, worldZ));
                float ridgeMask = Mathf.SmoothStep(
                    0f,
                    1f,
                    Mathf.InverseLerp(0.48f, 0.88f, ridge));
                height += ridgeMask *
                          mountainStrength;
            }

            if (canyonNoise != null)
            {
                float valleyDistance = Mathf.Abs(
                    canyonNoise.SampleNormalizedNoise(worldX, worldZ));
                float valley = 1f - Mathf.SmoothStep(
                    0f,
                    1f,
                    Mathf.InverseLerp(0.035f, 0.19f, valleyDistance));
                height -= valley * canyonDepth;
            }

            if (riverNoise != null)
                height -= GetRiverStrength(worldX, worldZ) * riverDepth;

            return height;
        }

        public float GetRiverStrength(float worldX, float worldZ)
        {
            if (riverNoise == null)
                return 0f;

            float riverField = riverNoise.SampleNormalizedNoise(worldX, worldZ);
            float riverDistance = Mathf.Abs(riverField);
            return 1f - Mathf.SmoothStep(
                0f,
                1f,
                Mathf.InverseLerp(0.025f, 0.09f, riverDistance));
        }

        private float SampleNormalizedNoise(float worldX, float worldZ)
        {
            float periodicX = Mathf.Repeat(
                worldX + worldWidth * 0.5f,
                worldWidth);
            float accumulatedNoise = 0f;
            float amplitude = 1f;
            float totalAmplitude = 0f;

            for (int octave = 0; octave < octaveCount; octave++)
            {
                int cycles = baseCycles * (1 << octave);
                float x = periodicX / worldWidth * cycles;
                float z = worldZ / worldWidth * cycles;

                accumulatedNoise += SamplePeriodicPerlin(x, z, cycles) * amplitude;
                totalAmplitude += amplitude;
                amplitude *= persistence;
            }

            float normalizedNoise = totalAmplitude > 0f
                ? accumulatedNoise / totalAmplitude
                : 0f;

            return normalizedNoise;
        }

        private void InitializePermutation(int seed)
        {
            int[] values = new int[256];
            for (int i = 0; i < values.Length; i++)
                values[i] = i;

            uint state = unchecked((uint)seed);
            if (state == 0)
                state = 0x6D2B79F5u;

            for (int i = values.Length - 1; i > 0; i--)
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;

                int swapIndex = (int)(state % (uint)(i + 1));
                int value = values[i];
                values[i] = values[swapIndex];
                values[swapIndex] = value;
            }

            for (int i = 0; i < permutation.Length; i++)
                permutation[i] = values[i & 255];
        }

        private float SamplePeriodicPerlin(float x, float z, int periodX)
        {
            int x0 = Mathf.FloorToInt(x);
            int z0 = Mathf.FloorToInt(z);
            int x1 = x0 + 1;
            int z1 = z0 + 1;

            float localX = x - x0;
            float localZ = z - z0;
            float fadeX = Fade(localX);
            float fadeZ = Fade(localZ);

            float bottom = Mathf.Lerp(
                GradientDot(x0, z0, localX, localZ, periodX),
                GradientDot(x1, z0, localX - 1f, localZ, periodX),
                fadeX);
            float top = Mathf.Lerp(
                GradientDot(x0, z1, localX, localZ - 1f, periodX),
                GradientDot(x1, z1, localX - 1f, localZ - 1f, periodX),
                fadeX);

            return Mathf.Clamp(Mathf.Lerp(bottom, top, fadeZ) * 1.41421356f, -1f, 1f);
        }

        private float GradientDot(int x, int z, float offsetX, float offsetZ, int periodX)
        {
            int wrappedX = Modulo(x, periodX);
            int hash = permutation[(permutation[wrappedX] + z) & 255];
            Vector2 gradient = Gradients[hash & 7];
            return gradient.x * offsetX + gradient.y * offsetZ;
        }

        private static float Fade(float value)
        {
            return value * value * value *
                   (value * (value * 6f - 15f) + 10f);
        }

        private static int Modulo(int value, int divisor)
        {
            int result = value % divisor;
            return result < 0 ? result + divisor : result;
        }
    }
}

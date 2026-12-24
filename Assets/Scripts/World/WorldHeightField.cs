using UnityEngine;

namespace InkRoads
{
    /// <summary>
    /// 确定性程序化高度场：纯函数、固定种子、无外部资源。
    /// 同时提供坡度、水面、安全地面查询，以及把任意期望坐标吸附到最近安全点的解析器。
    /// 单位：米；Y 向上；世界中心 (0,0,0)。
    /// </summary>
    public sealed class WorldHeightField
    {
        /// <summary>地图边长（米），约 1 km²。</summary>
        public const float WorldSize = 1000f;
        public const float Half = WorldSize * 0.5f;
        /// <summary>水面高程。</summary>
        public const float WaterLevel = 0f;
        /// <summary>可放置对象的最大坡度（度），道路与任务点均不得超过此值。</summary>
        public const float SafeSlopeDeg = 16f;
        /// <summary>离地图边缘的安全边距。</summary>
        public const float BoundsMargin = 24f;

        // 湖（南侧水岸）参数
        private const float LakeCenterX = 0f;
        private const float LakeCenterZ = 360f;
        private const float LakeRadius = 150f;

        // 河道（东侧蜿蜒入湖）参数
        private const float RiverBaseX = 260f;
        private const float RiverHalfWidth = 22f;

        private const int SeedA = 7;
        private const int SeedB = 13;
        private const int SeedC = 21;

        /// <summary>采样地形高程（不含道路铺装抬高）。</summary>
        public float SampleHeight(float x, float z)
        {
            float n = Noise(x * 0.008f, z * 0.008f, SeedA) * 0.7f
                    + Noise(x * 0.021f, z * 0.021f, SeedB) * 0.3f;

            float d = Mathf.Sqrt(x * x + z * z);
            // 中央谷地放缓，保证村落与道路可驾驶。
            float valley = Mathf.Clamp01(1f - d / 150f);
            float baseH = 2.5f + n * 3.5f;

            // 外围山势：300m 之外逐渐抬升，作为远景山体，不参与可玩区。
            float mt = Mathf.Clamp01((d - 300f) / (470f - 300f));
            float m = mt * mt * (3f - 2f * mt);
            float ridge = Noise(x * 0.006f + 10f, z * 0.006f - 5f, SeedC);
            float mountain = m * (30f + 35f * (ridge * 0.5f + 0.5f));

            float h = baseH * (1f - valley * 0.55f) + mountain;

            // 中央台地兜底抬高，村落/出生/环路不落入水面。
            if (d < 140f) h = Mathf.Max(h, 1.6f);

            // 湖盆下挖。
            float dl = Mathf.Sqrt((x - LakeCenterX) * (x - LakeCenterX)
                                + (z - LakeCenterZ) * (z - LakeCenterZ));
            if (dl < LakeRadius)
            {
                float k = Mathf.Clamp01((LakeRadius - dl) / LakeRadius);
                h = Mathf.Min(h, -2.5f * k - 0.3f * (1f - k));
            }

            // 河道下挖，蜿蜒自北东缘汇入湖中。
            float riverCenter = RiverBaseX + 28f * Mathf.Sin(z * 0.012f);
            if (Mathf.Abs(x - riverCenter) < RiverHalfWidth && z > -Half && z < 300f)
            {
                h = Mathf.Min(h, -1.8f);
            }

            return h;
        }

        /// <summary>有限差分估算坡度（度）。</summary>
        public float SampleSlopeDeg(float x, float z)
        {
            const float e = 4f;
            float hL = SampleHeight(x - e, z);
            float hR = SampleHeight(x + e, z);
            float hD = SampleHeight(x, z - e);
            float hU = SampleHeight(x, z + e);
            float gx = (hR - hL) / (2f * e);
            float gz = (hU - hD) / (2f * e);
            return Mathf.Atan(Mathf.Sqrt(gx * gx + gz * gz)) * Mathf.Rad2Deg;
        }

        /// <summary>是否位于水体（湖盆/河道/低于水面的低洼处）。</summary>
        public bool IsWater(float x, float z)
        {
            return SampleHeight(x, z) < WaterLevel - 0.05f;
        }

        /// <summary>是否在可玩边界之内（含边距）。</summary>
        public bool IsInsideBounds(float x, float z, float margin)
        {
            return x >= -Half + margin && x <= Half - margin
                && z >= -Half + margin && z <= Half - margin;
        }

        /// <summary>是否为可放置任务点/出生点/道具的安全地面。</summary>
        public bool IsSafe(float x, float z, float maxSlopeDeg)
        {
            if (!IsInsideBounds(x, z, BoundsMargin)) return false;
            if (IsWater(x, z)) return false;
            if (SampleSlopeDeg(x, z) > maxSlopeDeg) return false;
            return SampleHeight(x, z) >= WaterLevel + 0.35f;
        }

        /// <summary>取某点贴地坐标（抬高 lift，用于站立/挂载）。</summary>
        public Vector3 GroundPoint(float x, float z, float lift)
        {
            return new Vector3(x, SampleHeight(x, z) + lift, z);
        }

        /// <summary>
        /// 把期望坐标在 searchRadius 内螺旋吸附到最近的安全点。
        /// 找不到安全点时退化为返回最近边界内的贴地点，并通过 found 报告状态。
        /// </summary>
        public Vector3 ResolveSafe(Vector3 desired, float searchRadius, float maxSlopeDeg, out bool found)
        {
            if (IsSafe(desired.x, desired.z, maxSlopeDeg))
            {
                found = true;
                return GroundPoint(desired.x, desired.z, 0.3f);
            }

            const int rings = 8;
            const int sectors = 16;
            float bestX = desired.x;
            float bestZ = desired.z;
            float bestDist = float.MaxValue;
            found = false;

            for (int r = 1; r <= rings; r++)
            {
                float radius = searchRadius * r / rings;
                for (int s = 0; s < sectors; s++)
                {
                    float angle = (s / (float)sectors) * Mathf.PI * 2f;
                    float x = desired.x + Mathf.Cos(angle) * radius;
                    float z = desired.z + Mathf.Sin(angle) * radius;
                    if (!IsSafe(x, z, maxSlopeDeg)) continue;
                    float dx = x - desired.x;
                    float dz = z - desired.z;
                    float dist = dx * dx + dz * dz;
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        bestX = x;
                        bestZ = z;
                        found = true;
                    }
                }
                if (found) break;
            }

            if (!found)
            {
                bestX = Mathf.Clamp(bestX, -Half + BoundsMargin, Half - BoundsMargin);
                bestZ = Mathf.Clamp(bestZ, -Half + BoundsMargin, Half - BoundsMargin);
            }
            return GroundPoint(bestX, bestZ, 0.3f);
        }

        // ---- 确定性值噪声 ----

        private static float Hash(int ix, int iz, int seed)
        {
            uint h = (uint)(ix * 374761393 + iz * 668265263 + seed * 1442695040);
            h = (h ^ (h >> 13)) * 1274126177;
            h = h ^ (h >> 16);
            return (h & 1023u) / 1023f * 2f - 1f;
        }

        private static float Noise(float x, float z, int seed)
        {
            int ix = Mathf.FloorToInt(x);
            int iz = Mathf.FloorToInt(z);
            float fx = x - ix;
            float fz = z - iz;
            float ux = fx * fx * (3f - 2f * fx);
            float uz = fz * fz * (3f - 2f * fz);

            float a = Hash(ix, iz, seed);
            float b = Hash(ix + 1, iz, seed);
            float c = Hash(ix, iz + 1, seed);
            float d = Hash(ix + 1, iz + 1, seed);

            float ab = Mathf.Lerp(a, b, ux);
            float cd = Mathf.Lerp(c, d, ux);
            return Mathf.Lerp(ab, cd, uz);
        }
    }
}

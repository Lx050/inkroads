using System.Collections.Generic;
using UnityEngine;

namespace InkRoads
{
    /// <summary>
    /// 道路网络：一条闭合主环路 + 四条支路（山门/竹林/茶亭/水岸）。
    /// 道路为贴地带状铺装网格，路面高程取自高度场；道路本身不另设碰撞体，
    /// 可驾驶连续性由地形 MeshCollider 保证。
    /// </summary>
    public sealed class WorldRoadBuilder
    {
        private const float MainWidth = 8f;
        private const float BranchWidth = 5f;
        private const int LoopSamples = 28;

        public List<Vector3> LoopWaypoints { get; private set; }
        public Vector2 GateRoadEnd { get; private set; }
        public Vector2 BambooRoadEnd { get; private set; }
        public Vector2 PavilionRoadEnd { get; private set; }
        public Vector2 LakefrontRoadEnd { get; private set; }
        public int RoadTriangles { get; private set; }

        private readonly List<Vector2> _loop = new List<Vector2>();

        public GameObject Build(WorldHeightField hf, WorldMaterialFactory mats, Transform parent)
        {
            GameObject root = new GameObject("World_Roads");
            root.transform.SetParent(parent, false);
            RoadTriangles = 0;

            ConfigureLoop();
            LoopWaypoints = SampleLoop(hf, 14);
            BuildRibbon(hf, mats, root.transform, _loop, MainWidth, true, "Road_Loop");

            // 支路。
            List<Vector2> north = new List<Vector2>
            {
                new Vector2(0f, 20f), new Vector2(0f, -90f), new Vector2(0f, -172f)
            };
            GateRoadEnd = north[north.Count - 1];
            BuildRibbon(hf, mats, root.transform, north, BranchWidth, false, "Road_North");

            List<Vector2> east = new List<Vector2>
            {
                new Vector2(190f, 20f), new Vector2(220f, 40f), new Vector2(240f, 80f)
            };
            BambooRoadEnd = east[east.Count - 1];
            BuildRibbon(hf, mats, root.transform, east, BranchWidth, false, "Road_East");

            List<Vector2> west = new List<Vector2>
            {
                new Vector2(-190f, 20f), new Vector2(-240f, 30f), new Vector2(-278f, 40f)
            };
            PavilionRoadEnd = west[west.Count - 1];
            BuildRibbon(hf, mats, root.transform, west, BranchWidth, false, "Road_West");

            List<Vector2> south = new List<Vector2>
            {
                new Vector2(0f, 180f), new Vector2(0f, 195f), new Vector2(0f, 200f)
            };
            LakefrontRoadEnd = south[south.Count - 1];
            BuildRibbon(hf, mats, root.transform, south, BranchWidth, false, "Road_South");

            return root;
        }

        /// <summary>只构建环路数学采样，不创建场景对象，供编辑器验证复用。</summary>
        public void ConfigureLoop()
        {
            _loop.Clear();
            for (int i = 0; i < LoopSamples; i++)
            {
                float a = (i / (float)LoopSamples) * Mathf.PI * 2f;
                _loop.Add(new Vector2(Mathf.Cos(a) * 200f, 20f + Mathf.Sin(a) * 160f));
            }
        }

        /// <summary>沿闭合环路等弧长采样 count 个世界坐标（贴地抬高 0.3m）。</summary>
        public List<Vector3> SampleLoop(WorldHeightField hf, int count)
        {
            List<Vector3> result = new List<Vector3>(count);
            if (_loop.Count < 2) return result;

            float total = LoopLength();
            for (int i = 0; i < count; i++)
            {
                float target = total * i / count;
                Vector2 p = PointAtDistance(target);
                result.Add(hf.GroundPoint(p.x, p.y, 0.3f));
            }
            return result;
        }

        private void BuildRibbon(WorldHeightField hf, WorldMaterialFactory mats, Transform parent,
            List<Vector2> polyline, float width, bool closed, string name)
        {
            WorldMeshBatch batch = new WorldMeshBatch(WorldMatIds.Road);
            int segCount = closed ? polyline.Count : polyline.Count - 1;

            for (int i = 0; i < segCount; i++)
            {
                Vector2 p = polyline[i];
                Vector2 q = polyline[(i + 1) % polyline.Count];
                Vector2 dir = q - p;
                float len = dir.magnitude;
                if (len < 0.01f) continue;
                dir /= len;
                Vector2 perp = new Vector2(-dir.y, dir.x) * width * 0.5f;

                Vector3 pL = hf.GroundPoint(p.x - perp.x, p.y - perp.y, 0.07f);
                Vector3 pR = hf.GroundPoint(p.x + perp.x, p.y + perp.y, 0.07f);
                Vector3 qL = hf.GroundPoint(q.x - perp.x, q.y - perp.y, 0.07f);
                Vector3 qR = hf.GroundPoint(q.x + perp.x, q.y + perp.y, 0.07f);
                batch.AddQuad(pL, pR, qR, qL, WorldMaterialFactory.Road);
            }

            GameObject go = batch.Build(parent, mats.Get("road", WorldMaterialFactory.Road), name, false);
            if (go != null) RoadTriangles += batch.TriangleCount;
        }

        private float LoopLength()
        {
            float total = 0f;
            for (int i = 0; i < _loop.Count; i++)
            {
                Vector2 p = _loop[i];
                Vector2 q = _loop[(i + 1) % _loop.Count];
                total += (q - p).magnitude;
            }
            return total;
        }

        private Vector2 PointAtDistance(float target)
        {
            float accum = 0f;
            for (int i = 0; i < _loop.Count; i++)
            {
                Vector2 p = _loop[i];
                Vector2 q = _loop[(i + 1) % _loop.Count];
                float len = (q - p).magnitude;
                if (accum + len >= target)
                {
                    float t = len < 0.01f ? 0f : (target - accum) / len;
                    return Vector2.Lerp(p, q, t);
                }
                accum += len;
            }
            return _loop[0];
        }
    }
}

using UnityEngine;

namespace InkRoads
{
    /// <summary>机关车车轮引用集合：前两轮随转向偏转，四个轮网随车速滚动。</summary>
    public struct VehicleWheelSet
    {
        /// <summary>前轮转向枢轴（绕 Y 旋转），长度 2：左、右。</summary>
        public Transform[] steerPivots;
        /// <summary>滚动轮网（绕本地 X 旋转），长度 4：前左、前右、后左、后右。</summary>
        public Transform[] spinNodes;
        /// <summary>轮胎半径（米），用于按线速度折算滚动角。</summary>
        public float tireRadius;
    }

    /// <summary>
    /// 程序化水墨机关车视觉：低多边形箱体 + 内置管线纯色材质，
    /// 不加载外部模型/贴图。碰撞体仅保留车体主盒体，车轮为纯视觉节点。
    /// </summary>
    internal static class VehicleVisualBuilder
    {
        private const float TireRadius = 0.42f;
        private const float TireWidth = 0.28f;

        private static Material _inkMat;
        private static Material _paperMat;
        private static Material _cinnabarMat;
        private static Material _jadeMat;
        private static Material _tireMat;

        /// <summary>在 root 下生成整车外观，并输出车轮动画引用。</summary>
        public static void Build(GameObject root, out VehicleWheelSet wheels)
        {
            Transform t = root.transform;

            // 车体主盒体（含碰撞），位于底盘上方。
            BoxCollider bodyCollider = root.GetComponent<BoxCollider>();
            if (bodyCollider == null)
            {
                bodyCollider = root.AddComponent<BoxCollider>();
            }
            bodyCollider.size = new Vector3(1.8f, 0.9f, 3.4f);
            bodyCollider.center = new Vector3(0f, 0.35f, 0f);

            // 底盘（墨色）。
            CreateBox(new Vector3(1.7f, 0.42f, 3.3f), InkMat(), t, new Vector3(0f, 0.28f, 0f), "Chassis");
            // 座舱（宣纸色），偏后布置。
            CreateBox(new Vector3(1.4f, 0.62f, 1.55f), PaperMat(), t, new Vector3(0f, 0.82f, -0.35f), "Cabin");
            // 前部机括盖。
            CreateBox(new Vector3(1.55f, 0.34f, 0.95f), InkMat(), t, new Vector3(0f, 0.62f, 1.1f), "Hood");
            // 朱红饰条（横贯车身）。
            CreateBox(new Vector3(1.74f, 0.10f, 0.20f), CinnabarMat(), t, new Vector3(0f, 0.52f, 0.2f), "Stripe");
            // 两侧灯笼（青玉点缀）。
            CreateBox(new Vector3(0.16f, 0.22f, 0.16f), JadeMat(), t, new Vector3(-0.92f, 0.72f, 0.95f), "LanternL");
            CreateBox(new Vector3(0.16f, 0.22f, 0.16f), JadeMat(), t, new Vector3(0.92f, 0.72f, 0.95f), "LanternR");

            wheels = BuildWheels(t);
        }

        private static VehicleWheelSet BuildWheels(Transform parent)
        {
            VehicleWheelSet set = new VehicleWheelSet();
            set.tireRadius = TireRadius;
            set.steerPivots = new Transform[2];
            set.spinNodes = new Transform[4];

            // 前左、前右、后左、后右：x, z, 是否转向轮。
            float[] xs = { -0.95f, 0.95f, -0.95f, 0.95f };
            float[] zs = { 1.15f, 1.15f, -1.15f, -1.15f };
            bool[] front = { true, true, false, false };

            for (int i = 0; i < 4; i++)
            {
                GameObject pivot = new GameObject(front[i] ? "SteerPivot" : "WheelPivot");
                pivot.transform.SetParent(parent, false);
                pivot.transform.localPosition = new Vector3(xs[i], TireRadius, zs[i]);

                GameObject spin = new GameObject("SpinNode");
                spin.transform.SetParent(pivot.transform, false);
                spin.transform.localPosition = Vector3.zero;

                GameObject tire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                tire.name = "Tire";
                Object.Destroy(tire.GetComponent<Collider>());
                tire.transform.SetParent(spin.transform, false);
                // 圆柱默认轴向为 Y，绕 Z 转 90° 使轴向对齐 X。
                tire.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                tire.transform.localScale = new Vector3(TireWidth, TireRadius * 2f, TireRadius * 2f);
                MeshRenderer renderer = tire.GetComponent<MeshRenderer>();
                if (renderer != null)
                {
                    renderer.sharedMaterial = TireMat();
                }

                set.spinNodes[i] = spin.transform;
                if (front[i])
                {
                    int side = xs[i] < 0f ? 0 : 1;
                    set.steerPivots[side] = pivot.transform;
                }
            }

            return set;
        }

        private static GameObject CreateBox(Vector3 size, Material mat, Transform parent, Vector3 localPos, string name)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            Object.Destroy(box.GetComponent<Collider>());
            box.transform.SetParent(parent, false);
            box.transform.localScale = size;
            box.transform.localPosition = localPos;
            MeshRenderer renderer = box.GetComponent<MeshRenderer>();
            if (renderer != null && mat != null)
            {
                renderer.sharedMaterial = mat;
            }
            return box;
        }

        private static Material PickShaderMaterial(Color color)
        {
            return ShaderFallback.CreateMaterial(color, "VehicleMat");
        }

        private static Material InkMat()
        {
            if (_inkMat == null) _inkMat = PickShaderMaterial(new Color(0.15f, 0.15f, 0.17f));
            return _inkMat;
        }

        private static Material PaperMat()
        {
            if (_paperMat == null) _paperMat = PickShaderMaterial(new Color(0.94f, 0.90f, 0.82f));
            return _paperMat;
        }

        private static Material CinnabarMat()
        {
            if (_cinnabarMat == null) _cinnabarMat = PickShaderMaterial(new Color(0.66f, 0.22f, 0.17f));
            return _cinnabarMat;
        }

        private static Material JadeMat()
        {
            if (_jadeMat == null) _jadeMat = PickShaderMaterial(new Color(0.30f, 0.48f, 0.42f));
            return _jadeMat;
        }

        private static Material TireMat()
        {
            if (_tireMat == null) _tireMat = PickShaderMaterial(new Color(0.10f, 0.10f, 0.11f));
            return _tireMat;
        }
    }
}

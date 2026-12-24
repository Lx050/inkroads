using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace InkRoads
{
    /// <summary>
    /// 程序化低多边形国风旅人：长袍、腰带、头巾、斗笠、杖杆与灯笼。
    /// 全部由基础网格与代码材质拼装，不加载外部模型 / 贴图；碰撞体由
    /// <see cref="CharacterController"/> 统一承担，原始图元碰撞体一律移除。
    /// </summary>
    internal static class TravelerVisual
    {
        /// <summary>
        /// 在 <paramref name="parent"/> 下构建视觉节点。
        /// </summary>
        /// <param name="parent">控制器挂载节点。</param>
        /// <param name="renderers">角色身上全部渲染器，供显隐切换使用。</param>
        /// <param name="lantern">灯笼节点，用于待机 / 行走时的摆动动画。</param>
        /// <returns>视觉根节点。</returns>
        public static Transform Build(Transform parent, out Renderer[] renderers, out Transform lantern)
        {
            List<Renderer> list = new List<Renderer>();

            GameObject root = new GameObject("TravelerVisual");
            root.transform.SetParent(parent, false);

            Color robe = new Color(0.22f, 0.34f, 0.30f, 1f);
            Color paper = new Color(0.953f, 0.914f, 0.824f, 1f);
            Color cinnabar = new Color(0.651f, 0.227f, 0.173f, 1f);
            Color hat = new Color(0.165f, 0.153f, 0.137f, 1f);
            Color lanternPaper = new Color(0.96f, 0.87f, 0.62f, 1f);

            // 长袍
            GameObject robeObj = AddPrimitive(PrimitiveType.Capsule, root.transform, robe, false);
            robeObj.transform.localPosition = new Vector3(0f, 0.60f, 0f);
            robeObj.transform.localScale = new Vector3(0.36f, 0.52f, 0.32f);
            list.Add(robeObj.GetComponent<Renderer>());

            // 朱砂腰带
            GameObject belt = AddPrimitive(PrimitiveType.Cylinder, root.transform, cinnabar, false);
            belt.transform.localPosition = new Vector3(0f, 0.74f, 0f);
            belt.transform.localScale = new Vector3(0.20f, 0.05f, 0.20f);
            list.Add(belt.GetComponent<Renderer>());

            // 头部
            GameObject head = AddPrimitive(PrimitiveType.Sphere, root.transform, paper, false);
            head.transform.localPosition = new Vector3(0f, 1.13f, 0f);
            head.transform.localScale = Vector3.one * 0.16f;
            list.Add(head.GetComponent<Renderer>());

            // 斗笠（程序化锥台网格，双面渲染防止背面剔除）
            Mesh hatMesh = MakeBambooHatMesh(10, 0.30f, 0.10f);
            GameObject hatObj = new GameObject("DouLi");
            hatObj.transform.SetParent(root.transform, false);
            hatObj.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            MeshFilter hatFilter = hatObj.AddComponent<MeshFilter>();
            hatFilter.sharedMesh = hatMesh;
            MeshRenderer hatRenderer = hatObj.AddComponent<MeshRenderer>();
            Material hatMaterial = MakeMaterial(hat, Color.black);
            if (hatMaterial.HasProperty("_Cull"))
            {
                hatMaterial.SetInt("_Cull", (int)CullMode.Off);
            }
            hatRenderer.sharedMaterial = hatMaterial;
            hatRenderer.shadowCastingMode = ShadowCastingMode.On;
            list.Add(hatRenderer);

            // 杖杆
            GameObject staff = AddPrimitive(PrimitiveType.Cylinder, root.transform, hat, false);
            staff.transform.localPosition = new Vector3(0.27f, 0.60f, 0.04f);
            staff.transform.localScale = new Vector3(0.025f, 0.55f, 0.025f);
            list.Add(staff.GetComponent<Renderer>());

            // 灯笼（挂在杖侧）
            GameObject lanternObject = new GameObject("Lantern");
            lantern = lanternObject.transform;
            lantern.transform.SetParent(root.transform, false);
            lantern.transform.localPosition = new Vector3(0.27f, 0.88f, 0.04f);

            GameObject lamp = AddPrimitive(PrimitiveType.Cube, lantern.transform, lanternPaper, true);
            lamp.transform.localScale = new Vector3(0.12f, 0.15f, 0.12f);
            list.Add(lamp.GetComponent<Renderer>());

            GameObject tassel = AddPrimitive(PrimitiveType.Cube, lantern.transform, cinnabar, false);
            tassel.transform.localPosition = new Vector3(0f, -0.13f, 0f);
            tassel.transform.localScale = new Vector3(0.03f, 0.07f, 0.03f);
            list.Add(tassel.GetComponent<Renderer>());

            renderers = list.ToArray();
            return root.transform;
        }

        private static GameObject AddPrimitive(PrimitiveType type, Transform parent, Color color, bool emissive)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = type.ToString();
            go.transform.SetParent(parent, false);

            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                Object.Destroy(col);
            }

            Renderer r = go.GetComponent<Renderer>();
            Material built = MakeMaterial(color, emissive ? color : Color.black);
            if (built != null)
            {
                r.sharedMaterial = built;
            }
            r.shadowCastingMode = ShadowCastingMode.On;
            return go;
        }

        private static Material MakeMaterial(Color color, Color emission)
        {
            // Player 构建里 Shader.Find 可能返回 null；走统一降级链，绝不抛异常。
            Material mat = ShaderFallback.CreateMaterial(color, "TravelerMat");
            if (mat == null)
            {
                return null;
            }
            if (emission != Color.black && mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor", emission * 0.55f);
            }
            return mat;
        }

        /// <summary>生成上窄下宽的斗笠锥台网格（环形两圈顶点）。</summary>
        private static Mesh MakeBambooHatMesh(int segments, float brimRadius, float height)
        {
            Mesh mesh = new Mesh();
            List<Vector3> verts = new List<Vector3>(segments * 2 + 2);
            List<int> tris = new List<int>(segments * 6);
            float topRadius = 0.035f;

            for (int i = 0; i <= segments; i++)
            {
                float angle = (i / (float)segments) * Mathf.PI * 2f;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);
                verts.Add(new Vector3(cos * topRadius, height * 0.5f, sin * topRadius));
                verts.Add(new Vector3(cos * brimRadius, -height * 0.5f, sin * brimRadius));
            }

            for (int i = 0; i < segments; i++)
            {
                int t0 = i * 2;
                int b0 = t0 + 1;
                int t1 = t0 + 2;
                int b1 = t0 + 3;
                tris.Add(t0);
                tris.Add(b0);
                tris.Add(t1);
                tris.Add(t1);
                tris.Add(b0);
                tris.Add(b1);
            }

            mesh.vertices = verts.ToArray();
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}

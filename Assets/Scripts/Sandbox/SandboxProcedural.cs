using UnityEngine;

namespace InkRoads
{
    /// <summary>
    /// Sandbox 模块自用的程序化建模辅助：全部由代码生成低多边形箱体与材质，
    /// 不加载外部模型/贴图，不保留无用碰撞体，移动端友好。
    /// </summary>
    internal static class SandboxProcedural
    {
        /// <summary>用内置管线着色器创建纯色材质；找不到时逐级回退。</summary>
        public static Material CreateMaterial(Color color)
        {
            return ShaderFallback.CreateMaterial(color, "SandboxMat");
        }

        private static Shader PickShader()
        {
            return ShaderFallback.ResolveColorizable();
        }

        /// <summary>创建一个按给定尺寸缩放的立方体，可挂到 parent 下；默认不带碰撞体。</summary>
        public static GameObject CreateBox(Vector3 size, Material material, Transform parent, bool keepCollider = false)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "SandboxBox";
            box.transform.localScale = size;
            if (parent != null)
            {
                box.transform.SetParent(parent, false);
            }

            Collider collider = box.GetComponent<Collider>();
            if (collider != null && !keepCollider)
            {
                Object.Destroy(collider);
            }

            MeshRenderer renderer = box.GetComponent<MeshRenderer>();
            if (renderer != null && material != null)
            {
                renderer.sharedMaterial = material;
            }
            return box;
        }

        /// <summary>在 parent 下生成一个简易小车车身（车体+座舱）。</summary>
        public static GameObject CreateVehicleBody(bool caravan, Material bodyMat, Material loadMat)
        {
            GameObject root = new GameObject(caravan ? "SandboxCaravan" : "SandboxVehicle");
            Transform t = root.transform;

            if (caravan)
            {
                // 商队：长车体 + 两箱货载
                GameObject body = CreateBox(new Vector3(1.6f, 1.1f, 3.4f), bodyMat, t);
                body.transform.localPosition = new Vector3(0f, 0.75f, 0f);

                GameObject loadA = CreateBox(new Vector3(1.3f, 0.7f, 1.1f), loadMat, t);
                loadA.transform.localPosition = new Vector3(0f, 1.65f, -0.8f);

                GameObject loadB = CreateBox(new Vector3(1.3f, 0.6f, 0.9f), loadMat, t);
                loadB.transform.localPosition = new Vector3(0f, 1.55f, 0.7f);
            }
            else
            {
                // 普通 AI 车：低矮车体 + 座舱
                GameObject body = CreateBox(new Vector3(1.5f, 0.6f, 2.6f), bodyMat, t);
                body.transform.localPosition = new Vector3(0f, 0.55f, 0f);

                GameObject cabin = CreateBox(new Vector3(1.2f, 0.55f, 1.3f), bodyMat, t);
                cabin.transform.localPosition = new Vector3(0f, 1.05f, -0.15f);
            }

            return root;
        }
    }
}

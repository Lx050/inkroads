using UnityEngine;

namespace InkRoads
{
    /// <summary>
    /// Player 构建下的着色器兜底解析：Shader.Find 在打包后可能返回 null
    /// （着色器未被任何场景材质引用 → 未进包或被裁剪），因此统一走一条
    /// 由「本项目墨色着色器 → 内置管线 → URP → 旧版 → 内部兜底」组成的降级链，
    /// 并且永不抛异常，保证程序化材质一定能建出来。
    /// </summary>
    public static class ShaderFallback
    {
        /// <summary>降级链，顺序即优先级。</summary>
        private static readonly string[] Chain =
        {
            "InkRoads/InkLambert",
            "Standard",
            "Universal Render Pipeline/Lit",
            "Universal Render Pipeline/Unlit",
            "Legacy Shaders/Diffuse",
            "Diffuse",
            "Legacy Shaders/VertexLit",
            "Unlit/Color",
            "Sprites/Default",
            "Hidden/Internal-Colored"
        };

        /// <summary>按降级链取第一个可用着色器；全部不可用返回 null（调用方需容错）。</summary>
        public static Shader Resolve()
        {
            for (int i = 0; i < Chain.Length; i++)
            {
                Shader shader = Shader.Find(Chain[i]);
                if (shader != null)
                {
                    return shader;
                }
            }

            // 兜底二：本项目的墨色着色器放在 Assets/Resources/InkShaders 下，
            // 由 Resources 保证一定进包；Shader.Find 因剥离或未被引用而返回 null 时直接从这里取。
            for (int i = 0; i < Chain.Length; i++)
            {
                const string prefix = "InkRoads/";
                if (!Chain[i].StartsWith(prefix))
                {
                    continue;
                }

                Shader shader = Resources.Load<Shader>("InkShaders/" + Chain[i].Substring(prefix.Length));
                if (shader != null)
                {
                    return shader;
                }
            }
            return null;
        }

        /// <summary>取第一个可用的、带 _Color 属性的着色器（程序化纯色材质用）。</summary>
        public static Shader ResolveColorizable()
        {
            // 降级链里每一项都带 _Color 属性（InkLambert / Standard / Diffuse / Unlit/Color ...），
            // Shader 本身没有 HasProperty 接口，这里直接复用 Resolve 的结果即可。
            return Resolve();
        }

        /// <summary>创建纯色材质；找不到任何着色器时返回 null，不抛异常。</summary>
        public static Material CreateMaterial(Color color, string name)
        {
            Shader shader = ResolveColorizable();
            if (shader == null)
            {
                return null;
            }

            Material mat = new Material(shader);
            mat.color = color;
            if (!string.IsNullOrEmpty(name))
            {
                mat.name = name;
            }
            return mat;
        }

        /// <summary>打包需要的着色器名单（构建前写入 Always Included Shaders）。</summary>
        public static readonly string[] AlwaysIncluded =
        {
            "InkRoads/InkLambert",
            "InkRoads/InkWashTerrain",
            "InkRoads/InkParticle",
            "Unlit/Color",
            "Sprites/Default",
            "Hidden/Internal-Colored"
        };
    }
}

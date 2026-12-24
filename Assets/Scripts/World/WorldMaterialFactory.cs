using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace InkRoads
{
    /// <summary>
    /// 世界模块材质工厂：优先复用 Art 模块的 InkArt API（反射调用，避免编译期硬依赖），
    /// InkArt 尚未接入时回退到 Built-in 管线内置着色器，保证 World 模块可独立编译。
    /// 全部材质为共享实例，配合合批网格使用；不加载任何外部材质/纹理资源。
    /// </summary>
    public sealed class WorldMaterialFactory
    {
        private readonly Dictionary<string, Material> _cache = new Dictionary<string, Material>();
        private int _materialCreated;

        public int MaterialCount { get { return _materialCreated; } }

        private readonly Type _inkArtType;
        private readonly MethodInfo _createInk;
        private readonly MethodInfo _createTerrain;
        private readonly MethodInfo _applyInk;
        private Material _terrainFallback;

        // 墨色纸本配色（与 InkPalette 基调一致）。
        public static readonly Color Paper = Hex("#F2EAD8");
        public static readonly Color Ink = Hex("#2B2B2E");
        public static readonly Color Jade = Hex("#6E8B6A");
        public static readonly Color Cinnabar = Hex("#B23A2E");
        public static readonly Color Mist = Hex("#B9C4C6");
        public static readonly Color Earth = Hex("#8A7A5E");
        public static readonly Color Wood = Hex("#5E4632");
        public static readonly Color Bamboo = Hex("#7C9A5A");
        public static readonly Color Rock = Hex("#7A7D80");
        public static readonly Color Water = Hex("#9FBCC4");
        public static readonly Color Road = Hex("#9A8F78");
        public static readonly Color Roof = Hex("#3C3F42");

        public WorldMaterialFactory()
        {
            _inkArtType = FindInkArtType();
            if (_inkArtType != null)
            {
                _createInk = _inkArtType.GetMethod("CreateInkMaterial",
                    BindingFlags.Public | BindingFlags.Static);
                _createTerrain = _inkArtType.GetMethod("CreateTerrainMaterial",
                    BindingFlags.Public | BindingFlags.Static);
                _applyInk = _inkArtType.GetMethod("Apply",
                    BindingFlags.Public | BindingFlags.Static);
            }
        }

        /// <summary>按配色键取共享材质。</summary>
        public Material Get(string key, Color color)
        {
            Material cached;
            if (_cache.TryGetValue(key, out cached) && cached != null)
                return cached;

            Material mat = null;
            if (_createInk != null)
            {
                try { mat = (Material)_createInk.Invoke(null, new object[] { color }); }
                catch { mat = null; }
            }
            if (mat == null)
            {
                mat = CreateFallback(color, false);
            }
            _materialCreated += 1;
            _cache[key] = mat;
            return mat;
        }

        /// <summary>地形材质（顶点色）。</summary>
        public Material TerrainMaterial()
        {
            if (_terrainFallback != null) return _terrainFallback;

            Material mat = null;
            if (_createTerrain != null)
            {
                try { mat = (Material)_createTerrain.Invoke(null, null); }
                catch { mat = null; }
            }
            if (mat == null)
            {
                mat = CreateFallback(Paper, true);
            }
            _materialCreated += 1;
            _terrainFallback = mat;
            return mat;
        }

        /// <summary>若 InkArt 存在则对世界根节点执行一次墨色处理（描边/雾等），否则跳过。</summary>
        public void ApplyInkArt(GameObject root)
        {
            if (_applyInk == null || root == null) return;
            try { _applyInk.Invoke(null, new object[] { root }); }
            catch { /* 静默回退，不阻断世界生成 */ }
        }

        private Material CreateFallback(Color color, bool vertexColor)
        {
            Material mat = ShaderFallback.CreateMaterial(color, "WorldFallback");
            if (mat == null)
            {
                return null;
            }
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.1f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            if (vertexColor)
            {
                mat.EnableKeyword("_COLOR");
            }
            mat.name = "WorldFallback_" + color.ToString();
            return mat;
        }

        private static Type FindInkArtType()
        {
            Type t = Type.GetType("InkRoads.InkArt, Assembly-CSharp");
            if (t != null) return t;
            t = Type.GetType("InkArt, Assembly-CSharp");
            if (t != null) return t;
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                t = asm.GetType("InkRoads.InkArt");
                if (t != null) return t;
                t = asm.GetType("InkArt");
                if (t != null) return t;
            }
            return null;
        }

        private static Color Hex(string hex)
        {
            Color c;
            ColorUtility.TryParseHtmlString(hex, out c);
            return c;
        }
    }
}

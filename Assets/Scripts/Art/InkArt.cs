using System.Collections.Generic;
using UnityEngine;

namespace InkRoads
{
    /// <summary>
    /// 水墨视觉入口：调色板、缓存材质工厂、场景渲染器批量应用、相机/雾/质量配置。
    /// 仅依赖 Built-in 管线与内置 ShaderLab；无 URP、无后处理包、无外部资源。
    /// 材质一律创建后缓存，禁止每帧 new Material。
    /// </summary>
    public static class InkArt
    {
        private const string LambertShaderName   = "InkRoads/InkLambert";
        private const string TerrainShaderName  = "InkRoads/InkWashTerrain";
        private const string FallbackShaderName  = "Diffuse";

        private const float FogStartDefault = 18f;
        private const float FogEndDefault   = 120f;

        private static InkPalette _defaultTemplate;
        private static Shader _lambertShader;
        private static Shader _terrainShader;
        private static Shader _fallbackShader;
        private static Material _terrainMaterial;

        // 按颜色缓存的水墨材质：键为量化颜色哈希，值为共享材质。
        private static readonly Dictionary<int, Material> InkMaterialCache =
            new Dictionary<int, Material>();

        /// <summary>默认水墨调色板（暖色纸底、墨色、玉石青、朱砂、雾色）。</summary>
        public static InkPalette DefaultPalette()
        {
            if (_defaultTemplate == null)
            {
                _defaultTemplate = new InkPalette
                {
                    Paper    = Hex(0xF3E9D2),
                    Ink      = Hex(0x2A2723),
                    Jade     = Hex(0x5E8C7A),
                    Cinnabar = Hex(0xA63A2C),
                    Mist     = Hex(0xD9CFB8)
                };
            }

            // 返回克隆，避免调用方改坏静态模板。
            return new InkPalette
            {
                Paper    = _defaultTemplate.Paper,
                Ink      = _defaultTemplate.Ink,
                Jade     = _defaultTemplate.Jade,
                Cinnabar = _defaultTemplate.Cinnabar,
                Mist     = _defaultTemplate.Mist
            };
        }

        /// <summary>
        /// 创建（或取缓存）一个指定色调的水墨材质。同色重复调用返回同一实例，不新建材质。
        /// </summary>
        public static Material CreateInkMaterial(Color color)
        {
            int key = ColorKey(color);
            Material cached;
            if (InkMaterialCache.TryGetValue(key, out cached) && cached != null)
            {
                return cached;
            }

            Shader lambert = ResolveShader(ref _lambertShader, LambertShaderName);
            if (lambert == null)
            {
                return null; // 连兜底着色器都不可用：交给调用方降级，不抛异常
            }
            Material material = new Material(lambert);
            InkPalette palette = DefaultPalette();
            ConfigureInkMaterial(material, color, palette);
            InkMaterialCache[key] = material;
            return material;
        }

        /// <summary>创建（或取缓存）地形洗染材质，全局单例。</summary>
        public static Material CreateTerrainMaterial()
        {
            if (_terrainMaterial != null)
            {
                return _terrainMaterial;
            }

            InkPalette palette = DefaultPalette();
            Shader terrain = ResolveShader(ref _terrainShader, TerrainShaderName);
            if (terrain == null)
            {
                return null;
            }
            _terrainMaterial = new Material(terrain);

            SetColorIfPresent(_terrainMaterial, "_LowColor", palette.Jade);
            SetColorIfPresent(_terrainMaterial, "_HighColor", palette.Paper);
            SetColorIfPresent(_terrainMaterial, "_FogColor", palette.Mist);
            SetFloatIfPresent(_terrainMaterial, "_FogStart", FogStartDefault);
            SetFloatIfPresent(_terrainMaterial, "_FogEnd", FogEndDefault);

            return _terrainMaterial;
        }

        /// <summary>
        /// 遍历根节点下全部渲染器，替换为水墨材质。
        /// 安全处理 MeshRenderer / SkinnedMeshRenderer；ParticleSystemRenderer 保留缺省材质，不强制替换。
        /// 重复调用、空引用、激活/非激活子物体均不会抛异常。
        /// </summary>
        public static void Apply(GameObject root)
        {
            if (root == null)
            {
                return;
            }

            InkPalette palette = DefaultPalette();

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null)
                {
                    continue;
                }

                // 粒子缺省：保留其自带材质，避免污染粒子特效配色。
                if (renderer is ParticleSystemRenderer)
                {
                    continue;
                }

                // 网格地形已使用高度洗染材质，不被通用单槽替换覆盖。
                if (renderer.sharedMaterial != null && renderer.sharedMaterial.shader != null
                    && renderer.sharedMaterial.shader.name == TerrainShaderName)
                {
                    continue;
                }

                Color tint = ResolveTint(renderer, palette);
                renderer.sharedMaterial = CreateInkMaterial(tint);
            }

            // Unity 原生 Terrain：挂上缓存的地形洗染材质模板。
            Terrain[] terrains = root.GetComponentsInChildren<Terrain>(true);
            for (int j = 0; j < terrains.Length; j++)
            {
                Terrain terrain = terrains[j];
                if (terrain != null)
                {
                    terrain.materialTemplate = CreateTerrainMaterial();
                }
            }
        }

        /// <summary>
        /// 配置相机背景、场景雾与低开销质量设置。空引用安全。
        /// </summary>
        public static void ConfigureCamera(Camera camera)
        {
            if (camera == null)
            {
                return;
            }

            InkPalette palette = DefaultPalette();

            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = palette.Mist;
            camera.allowHDR = false;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = palette.Mist;
            RenderSettings.fogStartDistance = FogStartDefault;
            RenderSettings.fogEndDistance = FogEndDefault;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = palette.Paper;

            // 低开销质量：关闭逐像素额外光，压缩阴影距离与级联。
            QualitySettings.pixelLightCount = 1;
            QualitySettings.shadowDistance = 24f;
            QualitySettings.shadowCascades = 1;
        }

        private static void ConfigureInkMaterial(Material material, Color color, InkPalette palette)
        {
            SetColorIfPresent(material, "_Color", color);
            SetColorIfPresent(material, "_InkColor", palette.Ink);
            SetColorIfPresent(material, "_PaperColor", palette.Paper);
            SetColorIfPresent(material, "_OutlineColor", palette.Ink);
            SetColorIfPresent(material, "_FogColor", palette.Mist);
            SetFloatIfPresent(material, "_BandCount", 3f);
            SetFloatIfPresent(material, "_OutlineOn", 0f);
            SetFloatIfPresent(material, "_OutlineWidth", 0.012f);
            SetFloatIfPresent(material, "_FogStart", FogStartDefault);
            SetFloatIfPresent(material, "_FogEnd", FogEndDefault);
        }

        private static Color ResolveTint(Renderer renderer, InkPalette palette)
        {
            Material shared = renderer.sharedMaterial;
            if (shared != null && shared.HasProperty("_Color"))
            {
                return shared.GetColor("_Color");
            }
            // 无既有色调时回退纸白，墨色层次由 shader 光照档位给出。
            return palette.Paper;
        }

        private static Shader ResolveShader(ref Shader cache, string shaderName)
        {
            if (cache != null)
            {
                return cache;
            }

            cache = Shader.Find(shaderName);
            if (cache == null)
            {
                // 降级：内置 Diffuse，保证材质可渲染、颜色与雾仍生效。
                cache = ResolveFallbackShader();
            }
            return cache;
        }

        private static Shader ResolveFallbackShader()
        {
            if (_fallbackShader == null)
            {
                _fallbackShader = ShaderFallback.Resolve();
            }
            return _fallbackShader;
        }

        private static int ColorKey(Color color)
        {
            Color32 c = color;
            return (c.r << 24) | (c.g << 16) | (c.b << 8) | c.a;
        }

        private static Color Hex(int rgb)
        {
            float r = ((rgb >> 16) & 0xFF) / 255f;
            float g = ((rgb >> 8) & 0xFF) / 255f;
            float b = (rgb & 0xFF) / 255f;
            return new Color(r, g, b, 1f);
        }

        private static void SetColorIfPresent(Material material, string property, Color value)
        {
            if (material != null && material.HasProperty(property))
            {
                material.SetColor(property, value);
            }
        }

        private static void SetFloatIfPresent(Material material, string property, float value)
        {
            if (material != null && material.HasProperty(property))
            {
                material.SetFloat(property, value);
            }
        }
    }
}

using UnityEngine;

namespace InkRoads
{
    /// <summary>
    /// 水墨调色板：纸底、墨色、玉石青、朱砂、雾色。
    /// 字段名与 INTEGRATION_CONTRACT.md「水墨表现（Art）」一节严格对齐。
    /// </summary>
    public sealed class InkPalette
    {
        public Color Paper;
        public Color Ink;
        public Color Jade;
        public Color Cinnabar;
        public Color Mist;
    }
}

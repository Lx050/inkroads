// 《墨行山河》Built-in 管线轻量水墨着色器 —— 主网格（静态 / 蒙皮通用）
// 兼容：Unity 2022.3 LTS，Android OpenGL ES 3，Built-in Render Pipeline，无后处理依赖。
// 表现：暖色纸底 + 墨色三档分阶半兰伯特光照，顶点色参与着色，线性距离雾，可选反向壳描边。
Shader "InkRoads/InkLambert"
{
    Properties
    {
        _Color            ("Base Tint",      Color)  = (1,1,1,1)
        _InkColor         ("Deep Ink",       Color)  = (0.165,0.153,0.137,1)
        _PaperColor       ("Paper Highlight",Color)  = (0.953,0.914,0.824,1)
        _BandCount        ("Ink Band Count", Range(2,4)) = 3
        _OutlineOn        ("Outline On",    Float)  = 0
        _OutlineWidth     ("Outline Width", Range(0.0,0.05)) = 0.012
        _OutlineColor     ("Outline Color", Color)  = (0.13,0.115,0.10,1)
        _FogColor         ("Mist Color",    Color)  = (0.851,0.812,0.722,1)
        _FogStart         ("Fog Start",     Float)  = 18
        _FogEnd           ("Fog End",       Float) = 120
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 150

        // 可选描边：反向壳扩张，正面剔除；_OutlineOn 为 0 时片元丢弃。
        Pass
        {
            Name "Outline"
            Cull Front
            ZWrite On

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half  _OutlineOn;
            half  _OutlineWidth;
            half4 _OutlineColor;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
            };

            v2f vert(appdata v)
            {
                v.vertex.xyz += normalize(v.normal) * _OutlineWidth;
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                if (_OutlineOn < 0.5) discard;
                return _OutlineColor;
            }
            ENDCG
        }

        // 主不透明 Pass
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="ForwardBase" }
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            half4 _Color;
            half4 _InkColor;
            half4 _PaperColor;
            half  _BandCount;
            half4 _FogColor;
            half  _FogStart;
            half  _FogEnd;

            struct appdata
            {
                float4 vertex      : POSITION;
                float3 normal      : NORMAL;
                float4 color       : COLOR;
            };

            struct v2f
            {
                float4 pos          : SV_POSITION;
                float3 worldNormal  : TEXCOORD0;
                float4 color        : COLOR;
                float  viewDist     : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = normalize(mul((float3x3)unity_ObjectToWorld, v.normal));
                o.color = v.color;
                o.viewDist = length(_WorldSpaceCameraPos - worldPos);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.worldNormal);
                float3 l = normalize(_WorldSpaceLightPos0.xyz);

                // 半兰伯特后按档位量化，形成墨色浓淡层次（低开销 toon 感）。
                half ndotl = saturate(dot(n, l) * 0.5 + 0.5);
                half band = floor(ndotl * _BandCount + 0.001) / _BandCount;
                band = saturate(band);

                half3 albedo = i.color.rgb * _Color.rgb;
                half3 shade  = lerp(_InkColor.rgb, _PaperColor.rgb, band);
                half3 col = albedo * shade * (0.45 + 0.65 * _LightColor0.rgb);

                // 手动线性距离雾，与 RenderSettings 雾参数保持一致。
                half fog = saturate((i.viewDist - _FogStart) / max(_FogEnd - _FogStart, 0.001));
                col = lerp(col, _FogColor.rgb, fog);

                return half4(col, 1);
            }
            ENDCG
        }
    }

    FallBack "Diffuse"
}

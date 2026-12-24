// 《墨行山河》山水地形着色器 —— 高度渐变水墨洗染
// 兼容：Unity 2022.3 LTS，Android OpenGL ES 3，Built-in Render Pipeline。
// 表现：低处玉石青墨色，高处暖纸白，顶点色微调，线性距离雾；无纹理采样。
Shader "InkRoads/InkWashTerrain"
{
    Properties
    {
        _Color      ("Base Tint",     Color)  = (1,1,1,1)
        _LowColor   ("Low / Jade Ink",Color)  = (0.23,0.36,0.31,1)
        _HighColor  ("High / Paper",  Color)  = (0.93,0.89,0.78,1)
        _HeightMin  ("Height Min",    Float)  = 0
        _HeightMax  ("Height Max",    Float)  = 40
        _FogColor   ("Mist Color",    Color)  = (0.851,0.812,0.722,1)
        _FogStart   ("Fog Start",     Float)  = 18
        _FogEnd     ("Fog End",       Float) = 120
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 150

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
            half4 _LowColor;
            half4 _HighColor;
            half  _HeightMin;
            half  _HeightMax;
            half4 _FogColor;
            half  _FogStart;
            half  _FogEnd;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 color  : COLOR;
            };

            struct v2f
            {
                float4 pos      : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float4 color    : COLOR;
                float  viewDist : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldPos = worldPos;
                o.color = v.color;
                o.viewDist = length(_WorldSpaceCameraPos - worldPos);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half h = saturate((i.worldPos.y - _HeightMin) / max(_HeightMax - _HeightMin, 0.001));
                half3 shade = lerp(_LowColor.rgb, _HighColor.rgb, h);

                half3 albedo = i.color.rgb * _Color.rgb;
                half3 col = albedo * shade * (0.45 + 0.65 * _LightColor0.rgb);

                half fog = saturate((i.viewDist - _FogStart) / max(_FogEnd - _FogStart, 0.001));
                col = lerp(col, _FogColor.rgb, fog);

                return half4(col, 1);
            }
            ENDCG
        }
    }

    FallBack "Diffuse"
}

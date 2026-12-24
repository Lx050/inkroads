// 《墨行山河》水墨粒子着色器（可选）—— 柔边圆斑，顶点色染色
// 兼容：Unity 2022.3 LTS，Android OpenGL ES 3，Built-in Render Pipeline。
// 注意：InkArt.Apply 不会强制替换粒子材质，粒子缺省保留其原材质；
//       本 shader 供其他模块按需 Shader.Find("InkRoads/InkParticle") 后手动使用。
Shader "InkRoads/InkParticle"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Name "Forward"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half4 _Color;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv     : TEXCOORD0;
                float4 color  : COLOR;
            };

            struct v2f
            {
                float4 pos   : SV_POSITION;
                float2 uv    : TEXCOORD0;
                float4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float2 p = i.uv - 0.5;
                float d = length(p);
                half alpha = smoothstep(0.5, 0.12, d);
                half3 col = _Color.rgb * i.color.rgb;
                return half4(col, alpha * _Color.a * i.color.a);
            }
            ENDCG
        }
    }

    FallBack "Particles/Alpha Blended"
}

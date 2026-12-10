Shader "Custom/HSVPicker"
{
    Properties
    {
        _MainTex ("Main Texture", 2D) = "white" {}
        _Hue ("Hue", Range(0,1)) = 0
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255

        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags
        {
            "RenderType"="Opaque" "Queue"="Transparent"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        ColorMask [_ColorMask]

        Blend SrcAlpha OneMinusSrcAlpha // 支持透明度（如果要用 Alpha）
        LOD 100

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct a2v
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct v2f
            {
                float2 uv : TEXCOORD0;
                float4 vertex : SV_POSITION;
                float4 color : COLOR;
            };

            float _Hue;

            // HSV 转 RGB（与 Unity 内置一致）
            float3 HSVToRGB(float h, float s, float v)
            {
                float3 rgb = clamp(abs(fmod(h * 6.0 + float3(0.0, 4.0, 2.0), 6) - 3.0) - 1.0, 0, 1);
                rgb = rgb * rgb * (3.0 - 2.0 * rgb);
                return v * lerp(float3(1, 1, 1), rgb, s);
            }

            v2f vert(a2v v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // UV.x: 饱和度 (0~1), UV.y: 明度 (0~1), 但注意纹理坐标 y 向下，通常 UI 的 UV 是左下角 (0,0)
                float s = i.uv.x;
                float v = i.uv.y; // 因为我们希望上方明度更高
                float3 rgb = HSVToRGB(_Hue, s, v);
                return fixed4(rgb, i.color.a);
            }
            ENDCG
        }
    }
}
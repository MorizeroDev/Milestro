Shader "Custom/HueSlider"
{
    Properties
    {
        _MainTex ("Main Texture", 2D) = "white" {}
        [Toggle] _AlignAlongY ("Align hue along Y-axis", Float) = 0
        [Toggle] _Reverse ("Align in reverse", Float) = 0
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

        Blend SrcAlpha OneMinusSrcAlpha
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
                float4 color: COLOR;
            };

            struct v2f
            {
                float2 uv : TEXCOORD0;
                float4 vertex : SV_POSITION;
                float4 color: COLOR;
            };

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

            float _AlignAlongY;
            float _Reverse;

            fixed4 frag(v2f i) : SV_Target
            {
                float t;
                if (_AlignAlongY)
                {
                    t = i.uv.y;
                }
                else
                {
                    t = i.uv.x;
                }
                if (_Reverse)
                {
                    t = 1.0 - t;
                }
                float3 rgb = HSVToRGB(t, 1.0, 1.0);
                return fixed4(rgb, i.color.a);
            }
            ENDCG
        }
    }
}
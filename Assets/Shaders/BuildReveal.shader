// Недостроенная постройка: готовая часть проявляется целыми пикселями снизу вверх, с рваным краем
Shader "TakeRoot/BuildReveal"
{
    Properties
    {
        [HideInInspector] _MainTex("Diffuse", 2D) = "white" {}
        [HideInInspector] _MaskTex("Mask", 2D) = "white" {}
        [HideInInspector] _NormalMap("Normal Map", 2D) = "bump" {}
        [HideInInspector] _SpriteRect("Sprite Rect In Texels", Vector) = (0,0,1,1)
        [HideInInspector] _Reveal("Reveal", Float) = 0
        _Scatter("Edge Scatter (pixels)", Float) = 8
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex RevealVertex
            #pragma fragment RevealFragment

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"

            #pragma multi_compile_instancing

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_TexelSize;
                float4 _SpriteRect;
                float _Reveal;
                float _Scatter;
            CBUFFER_END

            Varyings RevealVertex(Attributes input)
            {
                SetUpSpriteInstanceProperties();
                Varyings o = CommonLitVertex(input);
                o.color = input.color * unity_SpriteColor;
                return o;
            }

            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            half4 RevealFragment(Varyings input) : SV_Target
            {
                float2 pixel = floor(input.uv * _MainTex_TexelSize.zw - _SpriteRect.xy);
                float order = (pixel.y + Hash(pixel) * _Scatter) / (_SpriteRect.w + _Scatter);
                clip(_Reveal - order - 0.0001);
                return CommonLitFragment(input, input.color);
            }
            ENDHLSL
        }
    }
}

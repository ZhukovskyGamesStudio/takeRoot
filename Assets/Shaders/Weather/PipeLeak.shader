// Лужа под лопнувшей трубой: растёт, рябит, над ней бьют струйки
Shader "TakeRoot/PipeLeak"
{
    Properties
    {
        [HideInInspector] _MainTex("Diffuse", 2D) = "white" {}
        [HideInInspector] _MaskTex("Mask", 2D) = "white" {}
        [HideInInspector] _NormalMap("Normal Map", 2D) = "bump" {}
        _Radius("Radius in cells", Float) = 2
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

            #pragma vertex LeakVertex
            #pragma fragment LeakFragment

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
                float2 world : TEXCOORD4;
                float2 center : TEXCOORD5;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"
            #include "WeatherCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Radius;
            CBUFFER_END

            Varyings LeakVertex(Attributes input)
            {
                SetUpSpriteInstanceProperties();
                Varyings o = CommonLitVertex(input);
                o.world = TransformObjectToWorld(input.positionOS).xy;
                o.center = TransformObjectToWorld(float3(0, 0, 0)).xy;
                return o;
            }

            half4 LeakFragment(Varyings input) : SV_Target
            {
                float2 p = SnapToPixel(input.world), offset = p - input.center;
                float edge = length(offset * float2(1, 1.45)) + (Noise(p * 1.4) - 0.5) * 0.9 + (Noise(p * 4.3) - 0.5) * 0.25;
                half4 color = 0;
                if (edge < _Radius)
                {
                    bool isRim = edge > _Radius - 0.07;
                    float ring = frac(length(offset * float2(1, 1.45)) * 1.3 - _WeatherTime * 0.9);
                    color = half4(isRim ? half3(0.2, 0.28, 0.36) : ring < 0.09 ? half3(0.62, 0.75, 0.84) : half3(0.33, 0.45, 0.56), isRim ? 0.55 : 0.62);
                }

                // Три струйки дугой, по пикселю
                for (int i = -1; i <= 1; i++)
                {
                    float drop = frac(_WeatherTime * 1.7 + i * 0.31);
                    float2 at = float2(i * drop * 0.75 + i * 0.05, drop * (1.35 - drop) * 2.6);
                    float2 away = abs(floor((offset - at) * PIXELS + 0.5));
                    color = away.x < 1.5 && away.y < 2 ? half4(0.78, 0.89, 0.96, 0.95) : color;
                }

                clip(color.a - 0.01);
                SurfaceData2D surfaceData;
                InputData2D inputData;
                InitializeSurfaceData(color.rgb, color.a, half4(1, 1, 1, 1), half3(0, 0, 1), surfaceData);
                InitializeInputData(input.uv, input.lightingUV, inputData);
                return CombinedShapeLightShared(surfaceData, inputData);
            }
            ENDHLSL
        }
    }
}

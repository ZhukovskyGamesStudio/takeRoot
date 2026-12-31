// Провод над улицей. Как обычный освещённый спрайт, но пропадает над комнатами, с которых снята крыша
Shader "TakeRoot/StreetWire"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}
        _MaskTex("Mask", 2D) = "white" {}
        _NormalMap("Normal Map", 2D) = "bump" {}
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

            #pragma vertex WireVertex
            #pragma fragment WireFragment

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                half4 color : COLOR;
                float2 world : TEXCOORD4;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"
            #include "WeatherCommon.hlsl"

            Varyings WireVertex(Attributes input)
            {
                Varyings o = CommonLitVertex(input);
                o.color = input.color;
                o.world = TransformObjectToWorld(input.positionOS).xy;
                return o;
            }

            half4 WireFragment(Varyings input) : SV_Target
            {
                // Свес крыши шире дома, и провод уходит под него, а не кончается посреди ската
                float2 p = SnapToPixel(input.world), eaves = float2(0.57, 0);
                clip(max(SampleWeatherMask(p).r, max(SampleWeatherMask(p - eaves).r, SampleWeatherMask(p + eaves).r)) - 0.5);
                return CommonLitFragment(input, input.color);
            }
            ENDHLSL
        }
    }
}

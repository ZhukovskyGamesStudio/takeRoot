// Вторая тень при второй луне: тот же силуэт, положенный на землю в другую сторону
Shader "TakeRoot/MoonShadow"
{
    Properties
    {
        [HideInInspector] _MainTex("Diffuse", 2D) = "white" {}
        _IsFlat("Rectangle on the ground", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        // Тени не темнеют там, где легли друг на друга
        Stencil
        {
            Ref 128
            ReadMask 128
            WriteMask 128
            Comp NotEqual
            Pass Replace
        }

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include "WeatherCommon.hlsl"

            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment

            struct ShadowAttributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 world : TEXCOORD1;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float _IsFlat;
            CBUFFER_END

            // Куда уходит верхушка на клетку высоты
            static const float2 Lean = float2(-0.62, 0.34);

            ShadowVaryings ShadowVertex(ShadowAttributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = _IsFlat > 1.5 ? input.positionOS : UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                // В масштабе по z записано, где у рисунка низ
                float bottom = TransformObjectToWorld(float3(0, 0, 1)).z - TransformObjectToWorld(float3(0, 0, 0)).z;
                float height = input.positionOS.y - bottom;
                float3 world = TransformObjectToWorld(float3(input.positionOS.x + Lean.x * height, bottom + Lean.y * height, 0));
                world = _IsFlat > 0.5 ? TransformObjectToWorld(input.positionOS) : world;
                ShadowVaryings o;
                o.positionCS = TransformWorldToHClip(world);
                o.uv = input.uv;
                o.world = world.xy;
                return o;
            }

            half4 ShadowFragment(ShadowVaryings input) : SV_Target
            {
                float2 size;
                _MainTex.GetDimensions(size.x, size.y);
                float2 shift = SnapToPixel(input.world) - input.world;
                float up = shift.y / Lean.y, aside = shift.x - Lean.x * up;
                float2 uv = input.uv + float2(aside * (ddx(input.uv.x) < 0 ? -1 : 1), up) * PIXELS / size;
                clip(_IsFlat > 0.5 ? 1 : SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).a - 0.5);
                return half4(0.03, 0.09, 0.13, 0.3 * _MoonShadow * SampleWeatherMask(input.world).r);
            }
            ENDHLSL
        }
    }
}

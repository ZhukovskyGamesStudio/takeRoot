// Туман войны: край и толща облака колышутся по кадрам, пиксель того же размера, что у спрайтов
Shader "TakeRoot/FogOfWar"
{
    Properties
    {
        [HideInInspector] _MainTex("Diffuse", 2D) = "white" {}
        [HideInInspector] _MaskTex("Mask", 2D) = "white" {}
        [HideInInspector] _NormalMap("Normal Map", 2D) = "bump" {}
        [HideInInspector] _FogMask("Fog Mask", 2D) = "white" {}
        [HideInInspector] _PreviousFogMask("Previous Fog Mask", 2D) = "white" {}
        [HideInInspector] _FogMaskRect("Fog Mask Rect", Vector) = (0,0,1,1)
        [HideInInspector] _FogBlend("Fog Blend", Float) = 1
        [HideInInspector] _FogTime("Fog Time", Float) = 0

        _FogColor("Fog", Color) = (0.157,0.173,0.176,1)
        _PuffColor("Puffs", Color) = (0.188,0.204,0.208,1)
        _EdgeColor("Edge", Color) = (0.216,0.22,0.22,1)
        _PixelsPerUnit("Pixels Per Unit", Float) = 32
        _FrameRate("Frames Per Second", Float) = 6
        _Wobble("Edge Wobble (units)", Float) = 0.3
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

            #pragma vertex FogVertex
            #pragma fragment FogFragment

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
                float2 world : TEXCOORD4;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"

            TEXTURE2D(_FogMask);
            TEXTURE2D(_PreviousFogMask);
            SAMPLER(sampler_FogMask);

            // Туман не темнеет вместе с домом под собой, только вместе со всем небом
            half4 _DaylightColor;

            // Те же, что у погоды: снег и где видно небо
            float _SnowCover;
            float4 _WeatherRect;
            TEXTURE2D(_WeatherMask);
            SAMPLER(sampler_WeatherMask);

            CBUFFER_START(UnityPerMaterial)
                half4 _FogColor;
                half4 _PuffColor;
                half4 _EdgeColor;
                float4 _FogMaskRect;
                float _FogBlend;
                float _FogTime;
                float _PixelsPerUnit;
                float _FrameRate;
                float _Wobble;
            CBUFFER_END

            Varyings FogVertex(Attributes input)
            {
                SetUpSpriteInstanceProperties();
                Varyings o = CommonLitVertex(input);
                o.color = input.color * unity_SpriteColor;
                o.world = TransformObjectToWorld(input.positionOS).xy;
                return o;
            }

            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), f.x), f.y);
            }

            float SampleMask(float2 world)
            {
                float2 uv = (world - _FogMaskRect.xy) / _FogMaskRect.zw;
                return lerp(SAMPLE_TEXTURE2D_LOD(_PreviousFogMask, sampler_FogMask, uv, 0).r,
                    SAMPLE_TEXTURE2D_LOD(_FogMask, sampler_FogMask, uv, 0).r, _FogBlend);
            }

            // Размытие скругляет ступеньки клеток
            float SampleSoftMask(float2 world)
            {
                const float r = 0.25;
                return (SampleMask(world + float2(r, r)) + SampleMask(world + float2(-r, r)) +
                    SampleMask(world + float2(r, -r)) + SampleMask(world + float2(-r, -r))) * 0.25;
            }

            half4 FogFragment(Varyings input) : SV_Target
            {
                float2 p = (floor(input.world * _PixelsPerUnit) + 0.5) / _PixelsPerUnit;
                float t = floor(_FogTime * _FrameRate) / _FrameRate;

                float2 wobble = float2(
                    Noise(p * 1.7 + float2(t * 0.35, -t * 0.2)) + 0.5 * Noise(p * 4.1 - float2(t * 0.5, t * 0.3)),
                    Noise(p * 1.7 + float2(47.3 - t * 0.25, 11.9 + t * 0.3)) + 0.5 * Noise(p * 4.1 + float2(81.7, t * 0.45))) - 0.75;
                float density = SampleSoftMask(p + wobble * _Wobble);

                float puffs = Noise(p * 0.55 + float2(t * 0.12, t * 0.05)) * 0.65 + Noise(p * 1.6 - float2(t * 0.2, -t * 0.08)) * 0.35;

                half4 fog = _FogColor;
                fog.rgb = lerp(fog.rgb, _PuffColor.rgb, puffs > 0.62 ? 1 : puffs > 0.52 ? 0.5 : 0);
                if (density < 0.56)
                {
                    fog = 0;
                }
                else if (density < 0.65)
                {
                    fog = half4(_EdgeColor.rgb, 0.45);
                }
                else if (density < 0.75)
                {
                    fog = half4(_EdgeColor.rgb, 0.8);
                }

                clip(fog.a - 0.01);
                fog.rgb *= _DaylightColor.rgb;
                // Под серым туманом снег был бы цвета асфальта: на заснеженной улице дымка тоньше
                if (_SnowCover > 0.001 && input.color.a < 0.95)
                {
                    float2 uv = (p - _WeatherRect.xy) / _WeatherRect.zw;
                    float open = all(uv > 0) && all(uv < 1) ? step(0.5, SAMPLE_TEXTURE2D_LOD(_WeatherMask, sampler_WeatherMask, uv, 0).r) : 0;
                    fog.a *= 1 - 0.75 * saturate(_SnowCover * 1.6) * open;
                }

                return fog * input.color;
            }
            ENDHLSL
        }
    }
}

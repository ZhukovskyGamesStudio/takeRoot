// Дрожащий воздух над жаркой и рябь зыби: сдвигает уже нарисованную картинку на целые пиксели рисунка.
// Картинку даёт настройка рендерера Camera Sorting Layers Texture, поэтому слой у этого рисунка следующий
Shader "TakeRoot/AnomalyWarp"
{
    Properties
    {
        [HideInInspector] _Kind("Kind", Float) = 0
        [HideInInspector] _Shape("Radius, Seed", Vector) = (2,0,0,0)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend Off
        Cull Off
        ZWrite Off

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #pragma vertex WarpVertex
            #pragma fragment WarpFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AnomalyCommon.hlsl"

            TEXTURE2D(_CameraSortingLayerTexture);
            SAMPLER(sampler_CameraSortingLayerTexture);

            CBUFFER_START(UnityPerMaterial)
                float _Kind;
                float4 _Shape;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 offset : TEXCOORD0;
                float2 screen : TEXCOORD1;
            };

            Varyings WarpVertex(float3 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.offset = positionOS.xy;
                // Камера без перспективы, поэтому место на экране можно считать по вершинам
                o.screen = ComputeScreenPos(o.positionCS).xy;
                return o;
            }

            half4 WarpFragment(Varyings input) : SV_Target
            {
                float2 p = SnapToPixel(input.offset);
                float time = floor(_Time.y * FRAMES) / FRAMES, r = _Shape.x, seed = _Shape.y;
                float2 shift = 0;
                half light = 1;
                if (_Kind < 0.5)
                {
                    // Столб горячего воздуха: ходит вбок, кверху слабеет
                    float power = saturate((1 - abs(p.x) / (r * 0.95)) * 2.5) * saturate((p.y + r * 0.6) * 3) * saturate((r * 1.9 - p.y) / r);
                    shift.x = floor(sin(p.y * 7.5 - time * 6 + Noise(float2(p.x * 1.6, p.y * 0.8 - time * 1.2)) * 7) * 2.6 * power + 0.5);
                }
                else
                {
                    // Картинка колышется, как отражение в воде, волны идут к середине
                    float d = Flat(p - float2(0, 0.35));
                    float power = saturate((1 - d / (r * 1.12)) * 3);
                    float wave = sin(d * 5.2 + time * 1.1 + Noise(p * 0.9 + seed) * 3.5);
                    shift = floor(normalize(p + 0.001) * wave * 3.6 * power + 0.5);
                    light = wave * power > 0.72 ? 1.1 : wave * power < -0.78 ? 0.9 : 1;
                }

                clip(any(shift != 0) || light != 1 ? 1 : -1);
                float2 uv = input.screen;
                float2 perCell = float2(ddx(uv.x) / ddx(input.offset.x), ddy(uv.y) / ddy(input.offset.y));
                return half4(SAMPLE_TEXTURE2D_LOD(_CameraSortingLayerTexture, sampler_CameraSortingLayerTexture, uv + shift / PIXELS * perCell, 0).rgb * light, 1);
            }
            ENDHLSL
        }
    }
}

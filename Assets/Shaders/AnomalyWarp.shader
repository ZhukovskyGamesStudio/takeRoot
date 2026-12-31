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
            #include "AnomalyRipple.hlsl"

            TEXTURE2D(_CameraSortingLayerTexture);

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
                if (_Kind < 0.5)
                {
                    // Столб горячего воздуха: строка едет вбок целиком, кверху слабее
                    float width = r * (0.8 + 0.14 * Noise(float2(p.y * 2.3, seed)));
                    float power = step(abs(p.x), width) * saturate((p.y + r * 0.2) * 3) * saturate((r * 1.9 - p.y) / r);
                    shift.x = floor(sin(p.y * 7.5 - time * 6 + Noise(float2(seed, p.y * 0.8 - time * 1.2)) * 7) * 2.4 * power + 0.5);
                }
                else
                {
                    // Земля медленно плывёт, волны идут к середине. Сдвиг в пиксель: от большего рвутся травинки
                    float d = Flat(p - float2(0, 0.35));
                    float power = saturate((1 - d / (r * 1.12)) * 3);
                    float wave = sin(d * 3 + time * 0.4 + Noise(p * 0.5 + seed) * 4);
                    shift = floor(normalize(p + 0.001) * wave * 1.45 * power + 0.5);
                }

                clip(any(shift != 0) ? 1 : -1);
                // Что застыло в воздухе, не колышется и за соседними пикселями не тянется
                clip(_Kind > 0.5 && (IsStill(p, r, seed) || IsStill(p + shift / PIXELS, r, seed)) ? -1 : 1);
                float2 perCell = float2(ddx(input.screen.x) / ddx(input.offset.x), ddy(input.screen.y) / ddy(input.offset.y));
                // Из середины пикселя рисунка, иначе по краям лезут полутона
                float2 uv = input.screen + (p + shift / PIXELS - input.offset) * perCell;
                return half4(SAMPLE_TEXTURE2D_LOD(_CameraSortingLayerTexture, sampler_PointClamp, uv, 0).rgb, 1);
            }
            ENDHLSL
        }
    }
}

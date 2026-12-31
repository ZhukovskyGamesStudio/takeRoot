using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Survival {
    // Дуги электры: вспыхивают между опалинами и освещают всё рядом
    public class ElectraArcs {
        // Как ANCHORS и ARCS в Anomaly.shader
        private const int Anchors = 6, Arcs = 4;
        private const float FrameTime = 0.1f, FullCharge = 0.98f;
        private const int LifeInFrames = 3, MaxDarkFrames = 5;

        private static readonly int AnchorsId = Shader.PropertyToID("_Anchors"), ArcsId = Shader.PropertyToID("_Arcs"), DaylightId = Shader.PropertyToID("_DaylightColor");
        private static readonly Color Glow = new(0.45f, 0.68f, 1f);

        private readonly Vector4[] _anchors = new Vector4[Anchors], _arcs = new Vector4[Arcs];
        private readonly int[] _framesLeft = new int[Arcs];
        private readonly Light2D[] _lights = new Light2D[Arcs];
        private float _nextFrame;
        private int _darkFrames;

        public ElectraArcs(Transform parent, float radius) {
            float turn = Random.value;
            for (int i = 0; i < Anchors; i++) {
                float way = (i + turn + 0.6f * Random.value) * 2f * Mathf.PI / Anchors, far = radius * (i % 2 == 0 ? Random.Range(0.7f, 0.95f) : Random.Range(0.3f, 0.65f));
                _anchors[i] = new Vector2(Mathf.Cos(way), Mathf.Sin(way) / Anomaly.Flatness) * far;
            }

            for (int i = 0; i < Arcs; i++) {
                _lights[i] = CreateLight(parent);
            }
        }

        // Своя лампа, а не LightSource: тот на каждую вспышку пересчитал бы свет всего района
        private static Light2D CreateLight(Transform parent) {
            Light2D light = new GameObject("ArcLight").AddComponent<Light2D>();
            light.transform.SetParent(parent, false);
            light.lightType = Light2D.LightType.Point;
            light.targetSortingLayers = new[] { SortingLayer.NameToID("Default") };
            light.color = Glow;
            light.enabled = false;
            return light;
        }

        public void Update(float charge, MaterialPropertyBlock block) {
            if (Time.time >= _nextFrame) {
                _nextFrame = Time.time + FrameTime;
                for (int i = 0; i < Arcs; i++) {
                    Step(i, charge);
                }

                _darkFrames = _framesLeft.Any(f => f > 0) ? 0 : _darkFrames + 1;
            }

            block.SetVectorArray(AnchorsId, _anchors);
            block.SetVectorArray(ArcsId, _arcs);
        }

        private void Step(int i, float charge) {
            bool isDischarge = charge > FullCharge;
            if (_framesLeft[i] > 0) {
                _framesLeft[i]--;
            } else if (isDischarge || Random.value < 0.03f + 0.05f * charge || i == 0 && _darkFrames >= MaxDarkFrames) {
                // Без дуг опалины похожи на старые кострища, поэтому долгих пауз нет
                Strike(i, isDischarge);
            }

            _arcs[i].w = _framesLeft[i] > 0 ? 1f : 0f;
            _lights[i].enabled = _framesLeft[i] > 0;
            // Днём вспышка едва заметна, а в полную силу выбелила бы траву
            float brightness = Mathf.Lerp(0.6f, 0.18f, Shader.GetGlobalColor(DaylightId).maxColorComponent);
            _lights[i].intensity = brightness * _framesLeft[i] / LifeInFrames;
        }

        private void Strike(int i, bool isDischarge) {
            int from = isDischarge ? i : Random.Range(0, Anchors), to = (from + (isDischarge ? 2 : Random.Range(1, 4))) % Anchors;
            _framesLeft[i] = LifeInFrames;
            _arcs[i] = new Vector4(from, to, Random.Range(0.2f, 0.8f), 1f);
            _lights[i].transform.localPosition = (_anchors[from] + _anchors[to]) / 2f;
            _lights[i].pointLightOuterRadius = Vector2.Distance(_anchors[from], _anchors[to]) / 2f + (isDischarge ? 3.5f : 2f);
        }
    }
}

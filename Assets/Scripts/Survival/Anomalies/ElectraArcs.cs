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

        // Живые дуги держатся поодаль: ближе их изломы и отростки сходятся в лесенку
        private const float Clearance = 0.75f, BowHeight = 4f, ShortArc = 1.5f, AnchorSize = 0.3f;
        private const int Samples = 12, Tries = 6;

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
            int from = isDischarge ? i * 2 % Anchors : Random.Range(0, Anchors), to = (from + (isDischarge ? 1 : Random.Range(1, 4))) % Anchors;
            float bow = GetBow(from, to);
            for (int attempt = 0; !IsApart(from, to, bow) || IsOverAnchor(from, to, bow); attempt++) {
                if (attempt >= Tries) {
                    return;
                }

                // Сначала гнём в другую сторону, потом ищем другую пару опалин
                bow = -bow;
                if (bow > 0f) {
                    from = Random.Range(0, Anchors);
                    to = (from + Random.Range(1, 4)) % Anchors;
                    bow = GetBow(from, to);
                }
            }

            _framesLeft[i] = LifeInFrames;
            _arcs[i] = new Vector4(from, to, bow, 1f);
            _lights[i].transform.localPosition = (_anchors[from] + _anchors[to]) / 2f;
            _lights[i].pointLightOuterRadius = Vector2.Distance(_anchors[from], _anchors[to]) / 2f + (isDischarge ? 3.5f : 2f);
        }

        // Короткая дуга почти прямая, иначе она складывается в букву, а крутая от сильного изгиба завязалась бы узлом
        private float GetBow(int from, int to) {
            Vector2 way = _anchors[to] - _anchors[from];
            float length = way.magnitude, share = Mathf.Abs(way.y) > Mathf.Abs(way.x) ? 0.1f : length < ShortArc ? 0.14f : 0.22f;
            return Mathf.Min(Random.Range(0.2f, 0.8f), share * length);
        }

        // Над чужой опалиной дуга прошла бы, не ударив в неё
        private bool IsOverAnchor(int from, int to, float bow) {
            for (int i = 0; i < Anchors; i++) {
                for (int k = 0; i != from && i != to && k <= Samples; k++) {
                    if (Vector2.Distance(GetPoint(from, to, bow, k), _anchors[i]) < AnchorSize) {
                        return true;
                    }
                }
            }

            return false;
        }

        // Из одной опалины бьёт одна дуга, а друг к другу дуги не подходят
        private bool IsApart(int from, int to, float bow) {
            for (int i = 0; i < Arcs; i++) {
                if (_framesLeft[i] <= 0) {
                    continue;
                }

                Vector4 other = _arcs[i];
                int otherFrom = (int)other.x, otherTo = (int)other.y;
                if (from == otherFrom || from == otherTo || to == otherFrom || to == otherTo) {
                    return false;
                }

                for (int k = 0; k <= Samples; k++) {
                    for (int n = 0; n <= Samples; n++) {
                        if (Vector2.Distance(GetPoint(from, to, bow, k), GetPoint(otherFrom, otherTo, other.z, n)) < Clearance) {
                            return false;
                        }
                    }
                }
            }

            return true;
        }

        // Как гнёт дугу Anomaly.shader, только без изломов
        private Vector2 GetPoint(int from, int to, float bow, int sample) {
            Vector2 a = _anchors[from], b = _anchors[to];
            float part = sample / (float)Samples;
            return Vector2.Lerp(a, b, part) + Vector2.up * (bow * BowHeight * Mathf.Abs((b - a).normalized.x) * part * (1f - part));
        }
    }
}

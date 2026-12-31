using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Вид медведя: кадры по состоянию, разворот и храп
    public class BearBody : MonoBehaviour {
        // На кадр ходьбы лапы проходят четверть клетки, иначе они скользят по земле
        private const float PixelSize = 1f / 32f, StepPerFrame = 0.25f, RunPerFrame = 0.3125f;

        // Взмах когтей висит у поселенца, пока лапа не опустилась
        private const float ClawTime = 0.16f, ClawHeight = 0.7f;

        // Заминка короче этой бег не прерывает: иначе он на кадр вставал столбом
        private const float RunPause = 0.3f;

        // Начало буквы над ухом спящего. Опора у рисунка храпа слева внизу
        private const float EarX = 1.5625f, SnoreY = 1.28125f, LetterX = 0.5625f;

        private DenConfig _config;
        private SpriteRenderer _view, _snore;
        private Sprite[] _frames;
        private float _time, _frameTime = 0.35f;
        private SpriteRenderer _claw;
        private Vector3 _last;
        private Vector2 _victim;
        private float _hitTime = float.MaxValue, _runTime = float.MinValue;

        public static BearBody Create(DenConfig config, Vector2 position) {
            GameObject body = new("Bear");
            body.transform.position = position;
            BearBody bear = body.AddComponent<BearBody>();
            bear._config = config;
            bear._view = bear.AddRenderer("View", 0);
            bear._snore = bear.AddRenderer("Snore", 1);
            bear._claw = bear.AddRenderer("Claw", 2);
            bear._claw.sprite = config.Claw;
            bear._claw.enabled = false;
            return bear;
        }

        private SpriteRenderer AddRenderer(string partName, int order) {
            GameObject part = new(partName);
            part.transform.SetParent(transform, false);
            SpriteRenderer sprite = part.AddComponent<SpriteRenderer>();
            sprite.sharedMaterial = _config.Material;
            sprite.spriteSortPoint = SpriteSortPoint.Pivot;
            sprite.sortingOrder = order;
            return sprite;
        }

        public void Show(BearState state, bool isMoving, bool isLookingRight) {
            if (state == BearState.Chasing && isMoving) {
                _runTime = Time.time;
            }

            bool isRunning = state == BearState.Chasing && Time.time - _runTime < RunPause;
            Sprite[] frames = state switch {
                BearState.Sleeping or BearState.Hibernating when !isMoving => _config.Sleep,
                BearState.Eating or BearState.Baited when !isMoving => _config.Sit,
                BearState.Sniffing => _config.Sniff,
                // Отстал, но ещё тянет носом в ту сторону, куда убежала добыча
                BearState.CalmingDown when !isMoving => _config.Sniff,
                BearState.Striking => _config.Swipe,
                BearState.Chasing when isRunning => _config.Run,
                BearState.Roaring or BearState.Trapped => _config.Roar,
                _ => isMoving ? _config.Walk : _config.Idle
            };
            _frameTime = frames == _config.Walk ? StepPerFrame : frames == _config.Run ? RunPerFrame : frames == _config.Sleep ? 0.9f : 0.35f;
            if (frames != _frames) {
                _frames = frames;
                _time = 0f;
                _hitTime = float.MaxValue;
            }

            _view.flipX = !isLookingRight;
            _snore.enabled = frames == _config.Sleep;
            _snore.transform.localPosition = new Vector3((isLookingRight ? EarX : -EarX) - LetterX, SnoreY);
        }

        // Лапа дошла: взмах и след когтей на поселенце
        public void Hit(Vector2 victim) {
            _victim = victim;
            _hitTime = _time;
        }

        private void LateUpdate() {
            Vector3 position = transform.position;
            bool isStriking = _frames == _config.Swipe;
            _time += _frames == _config.Walk || _frames == _config.Run ? Vector2.Distance(position, _last) : Time.deltaTime;
            _last = position;
            if (isStriking) {
                float sinceHit = _time - _hitTime;
                _view.sprite = _frames[sinceHit < 0f ? 0 : sinceHit < ClawTime * 1.5f ? 1 : 2];
                _claw.enabled = sinceHit >= 0f && sinceHit < ClawTime;
                _claw.flipX = _view.flipX;
                _claw.transform.position = new Vector3(Snap(_victim.x), Snap(_victim.y + ClawHeight));
            } else {
                Play(_view, _frames, _frameTime);
                _claw.enabled = false;
            }

            if (_snore.enabled) {
                Play(_snore, _config.Snore, 0.4f);
            }

            // Рисунок стоит по целым пикселям, а шаг плавный
            _view.transform.localPosition = new Vector3(Snap(position.x) - position.x, Snap(position.y) - position.y);
        }

        private void Play(SpriteRenderer target, IReadOnlyList<Sprite> frames, float frameTime) {
            if (frames is { Count: > 0 }) {
                target.sprite = frames[Mathf.FloorToInt(_time / frameTime) % frames.Count];
            }
        }

        private static float Snap(float value) => Mathf.Round(value / PixelSize) * PixelSize;
    }
}

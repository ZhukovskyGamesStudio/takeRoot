using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Вид медведя: кадры по состоянию, разворот и храп
    public class BearBody : MonoBehaviour {
        // На кадр ходьбы лапы проходят четверть клетки, иначе они скользят по земле
        private const float PixelSize = 1f / 32f, StepPerFrame = 0.25f, RunPerFrame = 0.3125f;

        // Взмах когтей висит у поселенца, пока лапа не опустилась
        private const float ClawTime = 0.16f, ClawHeight = 0.7f;

        // Начало буквы над ухом спящего. Опора у рисунка храпа слева внизу
        private const float EarX = 1.5625f, SnoreY = 1.28125f, LetterX = 0.5625f;

        private DenConfig _config;
        private SpriteRenderer _view, _snore;
        private Sprite[] _frames;
        private float _time, _frameTime = 0.35f, _lunge;
        private SpriteRenderer _claw;
        private Vector3 _last;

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
            Sprite[] frames = state switch {
                BearState.Sleeping or BearState.Hibernating when !isMoving => _config.Sleep,
                BearState.Eating or BearState.Baited when !isMoving => _config.Sit,
                BearState.Sniffing => _config.Sniff,
                BearState.Striking => _config.Swipe,
                BearState.Chasing when isMoving => _config.Run,
                BearState.Roaring or BearState.Trapped => _config.Roar,
                _ => isMoving ? _config.Walk : _config.Idle
            };
            _frameTime = frames == _config.Walk ? StepPerFrame : frames == _config.Run ? RunPerFrame : frames == _config.Sleep ? 0.9f : 0.35f;
            if (frames != _frames) {
                _frames = frames;
                _time = 0f;
            }

            _view.flipX = !isLookingRight;
            _snore.enabled = frames == _config.Sleep;
            _snore.transform.localPosition = new Vector3((isLookingRight ? EarX : -EarX) - LetterX, SnoreY);
        }

        // Бросок вперёд, чтобы лапа дошла до поселенца, и след когтей на нём
        public void Lunge(float distance, Vector2 victim) {
            _lunge = distance;
            _claw.flipX = _view.flipX;
            _claw.transform.position = new Vector3(Snap(victim.x), Snap(victim.y + ClawHeight));
        }

        private void LateUpdate() {
            Vector3 position = transform.position;
            float lunge = 0f;
            bool isStriking = _frames == _config.Swipe;
            _time += _frames == _config.Walk || _frames == _config.Run ? Vector2.Distance(position, _last) : Time.deltaTime;
            _last = position;
            if (isStriking) {
                _view.sprite = _frames[_time < _config.SwingSeconds ? 0 : _time < _config.SwingSeconds + ClawTime * 1.5f ? 1 : 2];
                _claw.enabled = _time >= _config.SwingSeconds && _time < _config.SwingSeconds + ClawTime;
                // Бросок короткий: дотянулся и отступил назад
                float back = Mathf.InverseLerp(_config.StrikeSeconds, _config.SwingSeconds + ClawTime * 1.5f, _time);
                lunge = _time < _config.SwingSeconds ? 0f : _lunge * back;
            } else {
                Play(_view, _frames, _frameTime);
                _claw.enabled = false;
            }

            if (_snore.enabled) {
                Play(_snore, _config.Snore, 0.4f);
            }

            // Рисунок стоит по целым пикселям, а шаг плавный
            _view.transform.localPosition = new Vector3(Snap(position.x + lunge) - position.x, Snap(position.y) - position.y);
        }

        private void Play(SpriteRenderer target, IReadOnlyList<Sprite> frames, float frameTime) {
            if (frames is { Count: > 0 }) {
                target.sprite = frames[Mathf.FloorToInt(_time / frameTime) % frames.Count];
            }
        }

        private static float Snap(float value) => Mathf.Round(value / PixelSize) * PixelSize;
    }
}

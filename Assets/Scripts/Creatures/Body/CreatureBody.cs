using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Тело любого существа: кадры по занятию, разворот, полёт и храп
    public class CreatureBody : AttackTarget {
        private const float PixelSize = 1f / 32f, PhaseShift = 0.173f, LimpStep = 0.45f;

        // Взмах когтей висит у поселенца, пока лапа не опустилась
        private const float ClawTime = 0.16f, ClawHeight = 0.7f;

        // Заминка короче этой бег не прерывает: иначе он на кадр вставал столбом
        private const float RunPause = 0.3f;

        // Начало буквы в рисунке храпа. Опора у него слева внизу
        private const float LetterX = 0.5625f, SnoreTime = 0.4f;

        // Летит выше крыш
        private const float FlightHeight = 3f, ClimbSpeed = 5f;
        private const int FlightOrder = 950;

        private Creature _creature;
        private CreatureConfig _config;
        private CreatureCoat _coat;
        private SpriteRenderer _view, _snore, _claw, _shadow;
        private CreatureAnimation _animation;
        private float _time, _walked, _height, _hitTime = float.MaxValue, _runTime = float.MinValue;
        private bool _isLimping;
        private Vector3 _last;
        private Vector2 _victim;

        public Creature Creature => _creature;

        public static CreatureBody Create(Creature creature, Vector2 position) {
            CreatureConfig config = creature.Config;
            GameObject root = new(config.Kind.ToString());
            root.transform.position = position;
            CreatureBody body = root.AddComponent<CreatureBody>();
            body._creature = creature;
            body._config = config;
            body._coat = config.GetCoat(creature.Number);
            body._last = position;
            body._view = body.AddRenderer("View", 0);
            if (config.Snore is { Length: > 0 }) {
                body._snore = body.AddRenderer("Snore", 1);
            }

            if (config.Claw != null) {
                body._claw = body.AddRenderer("Claw", 2);
                body._claw.sprite = config.Claw;
                body._claw.enabled = false;
            }

            if (config.Shadow != null) {
                body._shadow = body.AddRenderer("Shadow", -1);
                body._shadow.sprite = config.Shadow;
                body._shadow.enabled = !config.IsFlying;
            }

            BoxCollider2D click = root.AddComponent<BoxCollider2D>();
            click.isTrigger = true;
            click.offset = config.ClickArea.center;
            click.size = config.ClickArea.size;
            root.AddComponent<CreatureSelectable>();
            ActiveObjects<Creature>.Add(creature);
            return body;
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

        private void OnDestroy() {
            ActiveObjects<Creature>.Remove(_creature);
        }

        public override void TakeDamage(int damage, AI.Settler attacker) => _creature.Mind?.TakeDamage(damage, attacker);

        public void Show(CreatureState state, bool isMoving, bool isLookingRight) {
            if (state is CreatureState.Chasing or CreatureState.Fleeing && isMoving) {
                _runTime = Time.time;
            }

            CreatureAnimation animation = Find(GetAnim(state, isMoving));
            if (animation != _animation) {
                _animation = animation;
                // Соседи шагают и машут крыльями вразнобой, а не строем
                _time = _creature.Number * PhaseShift;
                _hitTime = float.MaxValue;
            }

            // Ходьба не нарисована: пусть хотя бы покачивается
            _isLimping = isMoving && animation is { Anim: CreatureAnim.Idle };
            _view.flipX = isLookingRight == _config.IsDrawnLookingLeft;
            if (_shadow != null) {
                _shadow.flipX = _view.flipX;
            }

            if (_snore != null) {
                _snore.enabled = state is CreatureState.Sleeping or CreatureState.Hibernating;
                _snore.transform.localPosition = new Vector3((isLookingRight ? _config.Ear.x : -_config.Ear.x) - LetterX, _config.Ear.y);
            }
        }

        private CreatureAnim GetAnim(CreatureState state, bool isMoving) => state switch {
            CreatureState.Sleeping or CreatureState.Hibernating => CreatureAnim.Sleep,
            CreatureState.Eating or CreatureState.EatingBait => CreatureAnim.Eat,
            CreatureState.Alert or CreatureState.Calming => CreatureAnim.Sniff,
            CreatureState.Striking => CreatureAnim.Strike,
            CreatureState.Warning or CreatureState.Trapped => CreatureAnim.Roar,
            CreatureState.Flying or CreatureState.Landing => CreatureAnim.Fly,
            CreatureState.Chasing or CreatureState.Fleeing when Time.time - _runTime < RunPause => CreatureAnim.Run,
            _ => isMoving ? CreatureAnim.Walk : CreatureAnim.Idle
        };

        // Нет своего рисунка — берёт похожий
        private CreatureAnimation Find(CreatureAnim anim) {
            if (_coat == null) {
                return null;
            }

            foreach (CreatureAnimation animation in _coat.Animations) {
                if (animation.Anim == anim && animation.Frames.Length > 0) {
                    return animation;
                }
            }

            return anim switch {
                CreatureAnim.Idle => null,
                CreatureAnim.Run => Find(CreatureAnim.Walk),
                CreatureAnim.Fly => Find(CreatureAnim.Run),
                _ => Find(CreatureAnim.Idle)
            };
        }

        // Удар дошёл
        public void Hit(Vector2 victim) {
            _victim = victim;
            _hitTime = _time;
        }

        private void LateUpdate() {
            Vector3 position = transform.position;
            float step = Vector2.Distance(position, _last);
            _last = position;
            _walked += step;
            UpdateHeight();
            if (_animation != null) {
                _time += _animation.IsByDistance ? step : Time.deltaTime;
                float sinceHit = _time - _hitTime;
                _view.sprite = _animation.Anim == CreatureAnim.Strike ? _animation.Frames[Mathf.Min(_animation.Frames.Length - 1, sinceHit < 0f ? 0 : sinceHit < ClawTime * 1.5f ? 1 : 2)]
                    : _animation.Frames[Mathf.FloorToInt(_time / _animation.FrameStep) % _animation.Frames.Length];
                ShowClaw(sinceHit);
            }

            if (_snore != null && _snore.enabled) {
                _snore.sprite = _config.Snore[Mathf.FloorToInt(_time / SnoreTime) % _config.Snore.Length];
            }

            // Рисунок стоит по целым пикселям, а шаг плавный
            _view.transform.localPosition = new Vector3(Snap(position.x) - position.x, Snap(position.y + _height) - position.y + GetLimp());
        }

        private void UpdateHeight() {
            if (!_config.IsFlying) {
                return;
            }

            _height = Mathf.MoveTowards(_height, _creature.State == CreatureState.Flying ? FlightHeight : 0f, ClimbSpeed * Time.deltaTime);
            _view.sortingOrder = _height > 0f ? FlightOrder : 0;
            if (_shadow != null) {
                _shadow.enabled = _height > 0f;
            }
        }

        private float GetLimp() => _isLimping && Mathf.FloorToInt(_walked / LimpStep + _creature.Number * PhaseShift) % 2 == 0 ? PixelSize : 0f;

        private void ShowClaw(float sinceHit) {
            if (_claw == null) {
                return;
            }

            _claw.enabled = sinceHit >= 0f && sinceHit < ClawTime;
            _claw.flipX = _view.flipX;
            _claw.transform.position = new Vector3(Snap(_victim.x), Snap(_victim.y + ClawHeight));
        }

        private static float Snap(float value) => Mathf.Round(value / PixelSize) * PixelSize;
    }
}

using UnityEngine;

namespace Survival {
    // Обезумевший взрослый. Идёт по привычке, сворачивает на свет, шум и движение, а того, кто тихо сидит в темноте, не замечает.
    // Живёт только на хосте. Где идёт тело, второму игроку передаёт GiantBodies
    public class MadHuman : IGiantBrain, IThreat {
        private enum Mood {
            Walking,
            Curious,
            Lingering,
            Chasing,
            Trapped
        }

        private const float SenseInterval = 0.4f, NearDoor = 3.5f, PixelsPerStep = 0.35f, TrapSeconds = 60f, StunSeconds = 5f;
        private const int PathLimit = 6000;

        private readonly CrowdConfig _config;
        private readonly CrowdSenses _senses;
        private readonly AI.Zombie _body;
        private readonly ZombieAnimator _animator;
        private readonly GiantWalker _walker;
        private readonly IHabit _habit;

        private Mood _mood;
        private float _moodTime, _nextSense, _ignoreUntil, _stunnedUntil;
        private int _lastFrame;
        private bool _isAnimatedWalk;
        private Vector2 _lastPosition;
        private Trap _trap;

        public Vector2Int Cell => _walker.Cell;
        public Vector2 Position => _walker.Position;
        public AI.Settler Prey { get; private set; }
        public float FearRadius => _mood == Mood.Trapped ? 0f : _config.FearRadius;
        public float SpeedFactor { get; set; } = 1f;
        public bool IsAlive => _body != null;
        public bool IsDone => _habit.IsDone;

        public MadHuman(CrowdConfig config, CrowdSenses senses, GiantMap map, AI.Zombie body, IHabit habit) {
            _config = config;
            _senses = senses;
            _body = body;
            _habit = habit;
            _animator = body.GetComponentInChildren<ZombieAnimator>();
            _walker = new GiantWalker(map, body.transform);
            // Чувства проверяют по очереди, а не вся толпа в одном кадре
            _nextSense = Time.time + Random.value * SenseInterval;
            _body.Brain = this;
        }

        public void Update() {
            // Зомби обновляет и Unity, и общий список обновлений
            if (_body == null || _lastFrame == Time.frameCount) {
                return;
            }

            _lastFrame = Time.frameCount;
            _moodTime += Time.deltaTime;
            _lastPosition = Position;
            if (_mood != Mood.Trapped && Trap.FindSet(Cell) is { } trap) {
                FallInto(trap);
            }

            if (Time.time >= _stunnedUntil) {
                Act();
            }

            Animate();
        }

        private void Act() {
            if (_mood != Mood.Trapped && Time.time >= _nextSense) {
                _nextSense = Time.time + SenseInterval;
                Sense();
            }

            switch (_mood) {
                case Mood.Walking:
                    _habit.Walk(_walker, _config.WalkSpeed * SpeedFactor);
                    break;
                case Mood.Curious:
                    _walker.Tick(_config.WalkSpeed * 1.2f * SpeedFactor);
                    if (!_walker.IsMoving) {
                        Enter(Mood.Lingering);
                    }

                    break;
                case Mood.Lingering when _moodTime > _config.LingerSeconds:
                    KnockAndLeave();
                    break;
                case Mood.Chasing:
                    Chase();
                    break;
                case Mood.Trapped when _moodTime > TrapSeconds:
                    _trap.Break();
                    LoseInterest();
                    break;
            }
        }

        private void Enter(Mood mood) {
            _mood = mood;
            _moodTime = 0f;
        }

        private void Sense() {
            if (_mood == Mood.Chasing || Time.time < _ignoreUntil) {
                return;
            }

            if (_senses.FindVisible(Cell) is { } settler) {
                Prey = settler;
                Enter(Mood.Chasing);
                return;
            }

            if (_mood == Mood.Walking && _senses.FindLure(Position) is { } lure && _walker.GoTo(lure, false, PathLimit)) {
                Enter(Mood.Curious);
            }
        }

        private void Chase() {
            if (Prey == null || Prey.Data.Dead || _senses.IsSpared(Prey) || _moodTime > _config.ChaseSeconds || Storeys.GetStorey(Prey.PosOnGrid.y) != 0 ||
                !_walker.GoTo(Prey.PosOnGrid, true, PathLimit)) {
                LoseInterest();
                return;
            }

            _walker.Tick(_config.ChaseSpeed * SpeedFactor);
            if (Vector2.Distance(Prey.transform.position, Position) < _config.HitRadius) {
                _animator.PlayAttack();
                _isAnimatedWalk = false;
                AI.Settler victim = Prey;
                LoseInterest(_config.SatedSeconds);
                _senses.Hurt(victim, _config.HitWound);
            }
        }

        // Постоял у чужого окна. Хлипкую дверь может и вынести
        private void KnockAndLeave() {
            _senses.Knock(Position, NearDoor, _config.DoorBreakChance);
            LoseInterest();
        }

        private void LoseInterest() => LoseInterest(_config.IgnoreSeconds);

        private void LoseInterest(float ignoreSeconds) {
            Prey = null;
            _ignoreUntil = Time.time + ignoreSeconds;
            _walker.Stop();
            _habit.Return(_walker);
            Enter(Mood.Walking);
        }

        private void FallInto(Trap trap) {
            _trap = trap;
            trap.Spring();
            _walker.Stop();
            _walker.Step(trap.Middle, float.MaxValue);
            Prey = null;
            Enter(Mood.Trapped);
        }

        public void Stun() {
            _stunnedUntil = Time.time + StunSeconds;
        }

        // Рисунок зомби смотрит влево
        private void Animate() {
            Vector2 step = Position - _lastPosition;
            bool isWalking = step.magnitude > Time.deltaTime * PixelsPerStep;
            if (isWalking != _isAnimatedWalk) {
                _isAnimatedWalk = isWalking;
                if (isWalking) {
                    _animator.PlayMove();
                } else {
                    _animator.ResetToIdle();
                }
            }

            if (Mathf.Abs(step.x) > 0.0001f) {
                Vector3 scale = _body.transform.localScale;
                _body.transform.localScale = new Vector3(Mathf.Abs(scale.x) * (step.x > 0f ? -1f : 1f), scale.y, scale.z);
            }
        }

        public void Leave() {
            if (_body != null && _body.NetworkObject.IsSpawned) {
                _body.Dispose();
                _body.NetworkObject.Despawn();
            }
        }
    }
}

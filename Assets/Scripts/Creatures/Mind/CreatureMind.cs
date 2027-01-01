using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Survival {
    // Голова существа, только у хоста: что замечено, на что злится, где дом. Что с этим делать, решает дерево BTRoot_Creature
    public class CreatureMind {
        // Вдали от поселенцев думает реже
        private const float FarAway = 45f, FarThinking = 0.3f, StunSeconds = 5f, WatchEvery = 20f, HealPerHour = 8f;

        private readonly BTRoot_Creature _root;
        private readonly FilthFeet _feet = new();
        private float _nextThought, _nextSense, _nextWatch, _speed;
        private bool _isNear = true;

        public Creature Creature { get; }
        public CreatureWorld World { get; }
        public GiantWalker Walker { get; }
        public Flock Flock { get; }
        public CreatureConfig Config => Creature.Config;
        public Vector2 Position => Creature.Position;
        public Vector2Int Cell => Creature.Cell;

        // null — ночует, где придётся
        public CreatureHome Home { get; private set; }

        // Дорога толпы: пройдёт её и исчезнет
        public CrowdRoad Road { get; set; }

        // Замеченное, пока никто на него не ответил
        public Vector2? Danger { get; set; }
        public AI.Settler Suspect { get; set; }
        public Vector2Int? Lure { get; set; }
        public Vector2? Watched { get; set; }

        public AI.Settler Prey {
            get => Creature.Prey;
            set => Creature.Prey = value;
        }

        public float StunnedUntil { get; private set; }
        public float CalmUntil { get; private set; }
        public float IgnoreUntil { get; private set; }
        public float NextNap { get; set; }
        public float Health { get; private set; }
        public bool IsLeaving { get; set; }
        public bool IsGone { get; set; }

        public bool IsWinter => World.Weather.Season.Value == Season.Winter;

        // Весной, после спячки
        public bool IsHungry => Config.HungryRoamRadius > 0f && World.Weather.Season.Value == Season.Spring;
        public bool IsTimid => Config.FearRadius > 0f;

        public bool IsAnyHouse => Config.EntersHouses switch {
            HouseVisits.Always or HouseVisits.Chasing => true,
            HouseVisits.ChasingHungry => IsHungry,
            _ => false
        };

        public CreatureMind(Creature creature, CreatureWorld world, Flock flock) {
            Creature = creature;
            World = world;
            Flock = flock;
            Health = creature.Config.Health;
            Walker = new GiantWalker(world.Map, creature.Body.transform) { Avoided = Config.IsBig ? world.Ground.GetAvoided(null) : null };
            NextNap = Time.time + Random.value * 60f;
            // Чувства проверяют по очереди, а не вся толпа в одном кадре
            _nextSense = Time.time + Random.value * Config.SenseInterval;
            _root = new BTRoot_Creature(this);
            flock.Add(this);
        }

        public void Settle(CreatureHome home) {
            Home = home;
            Walker.Home = home.House;
            Walker.Avoided = World.Ground.GetAvoided(home.House);
            Flock.Anchor = home.House.Area.center;
        }

        // Дома больше нет, и уходить некуда, кроме как с карты
        public void Abandon() {
            Home = null;
            IsLeaving = true;
        }

        public void Update() {
            if (Time.time >= _nextSense) {
                _nextSense = Time.time + Config.SenseInterval * (_isNear ? 1f : 2f);
                Sense();
            }

            if (_isNear || Creature.IsAngry || Time.time >= _nextThought) {
                _nextThought = Time.time + FarThinking;
                _root.Evaluate();
            }

            if (_speed > 0f) {
                Walker.Tick(_speed * Creature.SpeedFactor);
            }

            Creature.IsMoving = Walker.IsMoving && _speed > 0f;
            Creature.IsLookingRight = Walker.IsLookingRight;
            Creature.Show();
            World.Tracks.Follow(Creature);
            if (!Creature.IsInAir) {
                World.Filth.Walk(_feet, Cell, Config.Filth, Config.Untidiness);
            }
        }

        public void Enter(CreatureState state) {
            Creature.State = state;
        }

        public bool GoTo(Vector2Int target, float speed, bool isAnyHouse = false, int limit = int.MaxValue) {
            _speed = speed;
            return Walker.GoTo(target, isAnyHouse || Config.EntersHouses == HouseVisits.Always, limit);
        }

        public void Fly(Vector2Int target, float speed) {
            _speed = speed;
            Walker.Fly(target);
        }

        public void Follow(List<Vector2> road, float speed) {
            _speed = speed;
            Walker.Follow(road);
        }

        public void Stop() {
            _speed = 0f;
            Walker.Stop();
        }

        private void Sense() {
            _isNear = Residents.All.Any(s => Vector2.Distance(s.transform.position, Position) < FarAway);
            if (Creature.State is CreatureState.Trapped or CreatureState.Stunned || Creature.IsInAir || IsLeaving) {
                return;
            }

            if (_isNear && Time.time >= IgnoreUntil && Prey == null) {
                NoticeSettlers();
            }

            if (!Creature.IsAsleep && !Creature.IsAngry) {
                NoticeOthers();
                // Поселенцы, что только что отвлекли, надоели ему вместе со своими лампами
                if (Config.LampRadius > 0f && Lure == null && Time.time >= IgnoreUntil && World.Senses.FindLamp(Position, Config.LampRadius) is { } lamp) {
                    Lure = lamp;
                }
            }
        }

        private void NoticeSettlers() {
            if (IsTimid) {
                // Спящего можно обойти поближе
                float fear = Config.FearRadius * (Creature.IsAsleep ? 0.5f : 1f);
                if (World.Senses.FindVisible(Cell, Config, fear) is { } intruder) {
                    Flock.Alarm(intruder.transform.position);
                } else if (Config.WatchesSettlers && !Creature.IsAsleep && Time.time >= _nextWatch && World.Senses.FindVisible(Cell, Config, fear * 2f) is { } stranger) {
                    Watch(stranger.transform.position);
                }
            } else if (Config.Attack.IsFirst && !Creature.IsAsleep && Suspect == null) {
                Suspect = World.Senses.FindVisible(Cell, Config);
            }
        }

        private void NoticeOthers() {
            foreach (Creature other in ActiveObjects<Creature>.All) {
                CreatureKind kind = other.Config.Kind;
                bool isFeared = Config.Fears.Contains(kind);
                if (!isFeared && (Time.time < _nextWatch || !Config.Watches.Contains(kind)) || other.IsHelpless || other.IsInAir) {
                    continue;
                }

                if (Vector2.Distance(other.Position, Position) > Config.FearOfKinds || !World.Map.CanSee(Cell, other.Cell)) {
                    continue;
                }

                if (isFeared) {
                    Flock.Alarm(other.Position);
                    return;
                }

                Watch(other.Position);
            }
        }

        private void Watch(Vector2 place) {
            Watched = place;
            _nextWatch = Time.time + WatchEvery;
        }

        public void Scare(Vector2 danger) {
            if (!IsLeaving && !Creature.IsInAir && Creature.State is not (CreatureState.Trapped or CreatureState.Stunned or CreatureState.Fleeing) && Prey == null) {
                Danger = danger;
            }
        }

        public void Hear(Noise noise) {
            float heard = noise.Loudness * (Creature.State == CreatureState.Hibernating ? Config.HearingAsleep / 2f : Creature.IsAsleep ? Config.HearingAsleep : Config.Hearing);
            if (Vector2.Distance(noise.Cell, Position) > heard) {
                return;
            }

            if (IsTimid) {
                Flock.Alarm(noise.Cell);
                return;
            }

            if (Creature.IsAsleep) {
                Home?.Disturb(Config.Home.UnrestOfNoise);
                // Разбуженный смотрит на всех заново
                IgnoreUntil = 0f;
            } else if (Creature.State is not (CreatureState.Roaming or CreatureState.Following or CreatureState.Resting or CreatureState.Eating or CreatureState.Alert) || Time.time < IgnoreUntil) {
                return;
            }

            Lure = World.Places.FindOutside(noise.Cell, Walker.Avoided);
        }

        // Удар электры
        public void Stun() {
            if (Creature.State != CreatureState.Trapped && !IsLeaving) {
                StunnedUntil = Time.time + StunSeconds;
            }
        }

        // Добыча ушла или уже бита
        public void GiveUp(float ignoreSeconds) {
            Prey = null;
            CalmUntil = Time.time + Config.Attack.CalmSeconds;
            Ignore(ignoreSeconds);
        }

        // Какое-то время ничем не интересуется
        public void Ignore(float seconds) {
            Suspect = null;
            Lure = null;
            IgnoreUntil = Time.time + seconds;
        }

        public void Hurt(AI.Settler settler) {
            World.Senses.Spare(settler, Config.Attack.SpareSeconds);
            World.Wounds.Wound(settler, Config.Attack.Wound, Config.Attack.WoundCause);
        }

        public void TakeDamage(int damage, AI.Settler attacker) {
            Health -= damage;
            if (Health <= 0f) {
                IsLeaving = true;
            } else if (Config.Attack.IsFirst || Config.Attack.FightsBack) {
                IgnoreUntil = 0f;
                CalmUntil = 0f;
                Prey = attacker;
            } else {
                Flock.Alarm(attacker != null ? attacker.transform.position : Position);
            }
        }

        // Раз в секунду
        public void UpdateSlow(float hours) {
            Health = Mathf.Min(Config.Health, Health + HealPerHour * hours);
            if (Home == null) {
                return;
            }

            Home.Calm(Config.Home.CalmPerDay * hours / 24f);
            if (Creature.IsAsleep) {
                Home.Disturb(GetDiscomfort() * Config.Home.UnrestPerHour * hours);
            }
        }

        // Зимой холод нипочём, а чужой свет мешает всегда
        private int GetDiscomfort() {
            int reasons = 0;
            foreach (IClimateSource source in ActiveObjects<IClimateSource>.All) {
                if (Home.Room.Cells.Contains(source.Cell)) {
                    reasons += (source.Heat < 0f && Creature.State != CreatureState.Hibernating ? 1 : 0) + (source.Light > 0.2f ? 1 : 0);
                }
            }

            return reasons;
        }
    }
}

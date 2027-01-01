using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Один удар, и отстаёт
    public class Creature_Strike : CreatureAction {
        // Прыгая, сначала встаёт вровень с поселенцем и только потом сближается: иначе морда прошла бы сквозь него
        private const float LevelingPart = 0.6f;

        private AI.Settler _victim;
        private Vector2 _from;
        private bool _hasHit, _isRunningUp;

        public Creature_Strike(CreatureMind mind) : base(mind) { }

        private AttackConfig Attack => Config.Attack;
        private bool IsLeaping => Attack.StrikeDistance > 0f;

        // Достанет ли, не проходя сквозь поселенца. Через стену и забор не бьёт
        protected override bool CanStart() {
            if (Mind.Prey == null || Mind.Prey.Data.Dead) {
                return false;
            }

            Vector2 away = (Vector2)Mind.Prey.transform.position - Mind.Position;
            if (Mathf.Abs(away.x) > Attack.Reach || away.y < Attack.ReachHeight.x || away.y > Attack.ReachHeight.y || !World.Map.CanSee(Mind.Cell, Mind.Prey.PosOnGrid)) {
                return false;
            }

            return !IsLeaping || !World.Ground.IsFenced(Mind.Cell, Mind.Prey.PosOnGrid) && CanStand(GetPlace(Mind.Prey));
        }

        protected override void Begin() {
            _victim = Mind.Prey;
            _hasHit = false;
            _isRunningUp = Attack.RunsUp && CanStand(GetPlace(_victim));
            if (_isRunningUp) {
                Mind.Enter(CreatureState.Chasing);
                Mind.Follow(new List<Vector2> { GetPlace(_victim) }, Config.RunSpeed);
            } else {
                Swing();
            }
        }

        private void Swing() {
            _from = Mind.Position;
            Restart();
            Mind.Stop();
            Mind.Enter(CreatureState.Striking);
            Mind.Walker.LookAt(_victim.transform.position);
            if (IsLeaping) {
                Vector2 place = GetPlace(_victim);
                World.Sharing.TellLeap(Mind.Creature, CanStand(place) ? place : Mind.Position);
            }
        }

        protected override bool Tick() {
            if (_isRunningUp) {
                if (Mind.Walker.IsMoving) {
                    return true;
                }

                if (_victim == null) {
                    return false;
                }

                _isRunningUp = false;
                Swing();
            }

            if (!_hasHit) {
                _hasHit = Elapsed >= Attack.SwingSeconds;
                Leap(_hasHit ? 1f : Elapsed / Attack.SwingSeconds);
                if (_hasHit) {
                    Hit();
                }
            }

            return Elapsed < Attack.StrikeSeconds;
        }

        private void Hit() {
            if (_victim == null || _victim.Data.Dead) {
                return;
            }

            Vector2 place = _victim.transform.position;
            Mind.Creature.Body.Hit(place);
            World.Sharing.TellHit(Mind.Creature, place);
            if (Attack.KnockDistance > 0) {
                KnockBack.Play(_victim, new Vector2Int(Mind.Walker.IsLookingRight ? 1 : -1, 0), Attack.KnockDistance);
            }

            Mind.Hurt(_victim);
        }

        private bool CanStand(Vector2 place) => Mind.Walker.CanStand(Vector2Int.RoundToInt(place));

        private Vector2 GetPlace(AI.Settler settler) {
            Vector2 victim = settler.transform.position;
            return victim + Vector2.right * (Mind.Position.x < victim.x ? -Attack.StrikeDistance : Attack.StrikeDistance);
        }

        // Последний рывок к добыче. Туда, где не встать, не прыгает
        private void Leap(float part) {
            if (!IsLeaping || _victim == null) {
                return;
            }

            Vector2 place = GetPlace(_victim);
            if (CanStand(place)) {
                Mind.Walker.Step(new Vector2(Mathf.Lerp(_from.x, place.x, part * part), Mathf.Lerp(_from.y, place.y, part / LevelingPart)), float.MaxValue);
                Mind.Walker.LookAt(_victim.transform.position);
            }
        }

        protected override void End() {
            Mind.GiveUp(Attack.SatedSeconds);
        }
    }
}

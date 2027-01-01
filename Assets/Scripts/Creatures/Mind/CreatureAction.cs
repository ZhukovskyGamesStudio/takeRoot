using AI.Node;
using UnityEngine;

namespace Survival {
    // Одно занятие существа. Более важное может прервать его на любом шаге, поэтому прибирает за собой End.
    // Ходьбу End не трогает: новое занятие к этому времени уже могло выбрать свою дорогу
    public abstract class CreatureAction : BTNode {
        private bool _isActive;
        private float _startTime;

        protected CreatureMind Mind { get; }
        protected CreatureConfig Config => Mind.Config;
        protected CreatureWorld World => Mind.World;
        protected float Elapsed => Time.time - _startTime;

        protected CreatureAction(CreatureMind mind) {
            Mind = mind;
        }

        public override BTNodeState Evaluate() {
            if (!_isActive) {
                if (!CanStart()) {
                    return BTNodeState.Failure;
                }

                _isActive = true;
                _startTime = Time.time;
                Begin();
            }

            if (Tick()) {
                return BTNodeState.Running;
            }

            Reset();
            return BTNodeState.Success;
        }

        public override void Reset() {
            if (_isActive) {
                _isActive = false;
                End();
            }
        }

        protected void Restart() {
            _startTime = Time.time;
        }

        protected abstract bool CanStart();
        protected virtual void Begin() { }

        // Возвращает, продолжать ли
        protected abstract bool Tick();
        protected virtual void End() { }
    }
}

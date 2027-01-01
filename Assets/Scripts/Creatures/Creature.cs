using UnityEngine;

namespace Survival {
    // Любое существо города: человек, медведь, голубь. Виды отличаются только настройками.
    // У хоста им управляет CreatureMind, у второго игрока CreatureEcho повторяет присланное
    public class Creature : IThreat {
        public int Number { get; }
        public CreatureConfig Config { get; }
        public CreatureBody Body { get; }

        // Только у хоста
        public CreatureMind Mind { get; set; }

        // Только у второго игрока
        public CreatureEcho Echo { get; set; }

        public CreatureState State { get; set; }
        public bool IsMoving { get; set; }
        public bool IsLookingRight { get; set; } = true;

        // Замедление зыби и студня
        public float SpeedFactor { get; set; } = 1f;
        public AI.Settler Prey { get; set; }

        public Vector2 Position => Body.transform.position;
        public Vector2Int Cell => Vector2Int.RoundToInt(Body.transform.position);
        public bool IsAsleep => State is CreatureState.Sleeping or CreatureState.Hibernating;
        public bool IsAngry => State is CreatureState.Warning or CreatureState.Chasing or CreatureState.Striking;
        public bool IsInAir => State is CreatureState.Flying or CreatureState.Landing;
        public bool IsHelpless => IsAsleep || State is CreatureState.Trapped or CreatureState.Stunned;
        public float FearRadius => IsHelpless ? 0f : IsAngry ? Config.Attack.AngryMenace : Config.Attack.Menace;

        public Creature(int number, CreatureConfig config, Vector2 position) {
            Number = number;
            Config = config;
            Body = CreatureBody.Create(this, position);
        }

        public void Show() => Body.Show(State, IsMoving, IsLookingRight);

        public void Remove() {
            if (Body != null) {
                Object.Destroy(Body.gameObject);
            }
        }
    }
}

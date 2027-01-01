using UnityEngine;

namespace Survival {
    public class Creature_Chase : CreatureAction {
        private const int PathLimit = 6000, SearchRadius = 7;
        private const float LookInterval = 0.25f;

        // Откуда удобно ударить большому: сбоку, на длине морды и лапы
        private static readonly Vector2Int[] StrikePlaces = { new(4, 0), new(4, -1), new(5, 0), new(4, 1) };

        private float _nextLook;

        public Creature_Chase(CreatureMind mind) : base(mind) { }

        protected override bool CanStart() => Mind.Prey != null;

        protected override void Begin() {
            Mind.Enter(CreatureState.Chasing);
            Mind.Stop();
            _nextLook = 0f;
        }

        protected override bool Tick() {
            AI.Settler prey = Mind.Prey;
            if (prey == null || !World.Senses.IsNoticeable(prey) || Elapsed > Config.Attack.ChaseSeconds || Vector2.Distance(prey.PosOnGrid, Mind.Position) > Config.Attack.LoseRadius) {
                Mind.GiveUp(Config.IgnoreSeconds);
                return false;
            }

            // Добежал, куда целился, а она уже дальше: стоять до следующего взгляда не станет
            if (Time.time < _nextLook && Mind.Walker.IsMoving) {
                return true;
            }

            _nextLook = Time.time + LookInterval;
            bool canApproach = Config.Attack.StrikeDistance > 0f ? ApproachAside(prey.PosOnGrid) : GoTo(prey.PosOnGrid);
            if (!canApproach) {
                Mind.GiveUp(Config.IgnoreSeconds);
            }

            return canApproach;
        }

        private bool GoTo(Vector2Int cell) => Mind.GoTo(cell, Config.RunSpeed, Mind.IsAnyHouse, PathLimit);

        // Заходит сбоку, со своей стороны. Возвращает false, когда ближе уже не подойти
        private bool ApproachAside(Vector2Int prey) {
            int side = Mind.Position.x < prey.x ? -1 : 1;
            foreach (Vector2Int place in StrikePlaces) {
                Vector2Int cell = prey + new Vector2Int(place.x * side, place.y);
                if (Mind.Walker.CanStand(cell) && World.Map.CanSee(cell, prey) && !World.Ground.IsFenced(cell, prey) && GoTo(cell)) {
                    return true;
                }
            }

            // Добыча на крыльце или в доме: подойдёт, докуда можно, и там отстанет
            return FindNearest(prey) is { } nearest && nearest != Mind.Cell && GoTo(nearest);
        }

        private Vector2Int? FindNearest(Vector2Int prey) {
            Vector2Int? best = null;
            int bestDistance = int.MaxValue;
            for (int x = -SearchRadius; x <= SearchRadius; x++) {
                for (int y = -SearchRadius; y <= SearchRadius; y++) {
                    Vector2Int cell = prey + new Vector2Int(x, y);
                    // Вплотную не подходит: морда легла бы на поселенца
                    int distance = x * x + y * y;
                    if (Mathf.Abs(x) >= StrikePlaces[0].x && distance < bestDistance && Mind.Walker.CanStand(cell) && (Mind.IsAnyHouse ? World.Map.IsReachable(cell) : World.Map.IsOutdoors(cell))) {
                        best = cell;
                        bestDistance = distance;
                    }
                }
            }

            return best;
        }
    }
}

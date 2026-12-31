using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Повадки медведя. Не злодей, а большой зверь: предупреждает, прежде чем напасть, бьёт один раз и отстаёт.
    // Решает хост; рисунок клиенту понадобится, когда ему начнут передавать район
    public class Bear : IThreat {
        private const float SenseInterval = 0.25f, RepickInterval = 1f, ReachedDistance = 1.6f, StunSeconds = 5f;
        private const int ChasePathLimit = 5000, KnockDistance = 2, SearchRadius = 7;

        // Отсюда вытянутая лапа ложится на поселенца, а морда остаётся над ним
        private const float StrikeDistance = 2.65f;

        // Прыгая, сначала встаёт вровень с поселенцем и только потом сближается: иначе морда прошла бы сквозь него
        private const float LevelingPart = 0.6f;

        // Откуда удобно ударить: сбоку, на длине морды и лапы
        private static readonly Vector2Int[] StrikePlaces = { new(4, 0), new(4, -1), new(5, 0), new(4, 1) };

        private readonly DenConfig _config;
        private readonly DangerClock _clock;
        private readonly GiantMap _map;
        private readonly IWeatherService _weather;
        private readonly IWoundService _wounds;
        private readonly DangerNews _news;
        private readonly DenHeart _heart;
        private readonly BearBody _body;
        private readonly BearTracks _tracks;
        private readonly GiantWalker _walker;
        private readonly BearRoute _route;
        private readonly BearGround _ground;
        private readonly Vector2Int _bed;

        private float _stateTime, _nextSense, _nextPick, _ignoreUntil;
        private BearState _afterStun;
        private AI.Settler _victim;
        private Vector2 _strikeFrom;
        private bool _hasHit;
        private Bait _bait;
        private Trap _trap;

        public BearState State { get; private set; }
        public bool IsGone { get; private set; }
        public AI.Settler Prey { get; private set; }
        public Vector2Int Cell => _walker.Cell;
        public Vector2 Position => _walker.Position;

        // Замедление зыби и студня
        public float SpeedFactor { get; set; } = 1f;

        public bool IsAsleep => State is BearState.Sleeping or BearState.Hibernating && Vector2.Distance(Position, _bed) <= ReachedDistance;

        private bool IsWinter => _weather.Season.Value == Season.Winter;
        private bool IsHungry => _weather.Season.Value == Season.Spring;
        private bool IsNight => _clock.Hour >= _config.SleepHour || _clock.Hour < _config.WakeHour;

        public float FearRadius => State switch {
            BearState.Trapped or BearState.Stunned => 0f,
            BearState.Sniffing => _config.NoticeRadius,
            BearState.Roaring or BearState.Chasing or BearState.Striking => _config.LoseRadius,
            _ => IsAsleep ? 0f : _config.RoarRadius
        };

        public string StateText => State switch {
            BearState.Sleeping => IsAsleep ? "Спит" : "Идёт спать",
            BearState.Hibernating => "Спячка",
            BearState.Roaming => "Бродит",
            BearState.Eating => "Ест",
            BearState.Investigating => "Идёт на шум",
            BearState.Sniffing => "Принюхивается",
            BearState.Roaring => "Злится",
            BearState.Chasing => "Гонится",
            BearState.Striking => "Бьёт лапой",
            BearState.CalmingDown => "Успокаивается",
            BearState.Baited => "Учуял приманку",
            BearState.Trapped => "В ловушке",
            BearState.Stunned => "Оглушён",
            _ => "Уходит"
        };

        public Bear(DenConfig config, DangerClock clock, GiantMap map, IWeatherService weather, IWoundService wounds, DangerNews news, DenHeart heart, BearRoute route, BearGround ground,
            PlacedHouse house, Vector2Int bed) {
            _config = config;
            _clock = clock;
            _map = map;
            _weather = weather;
            _wounds = wounds;
            _news = news;
            _heart = heart;
            _route = route;
            _ground = ground;
            _bed = bed;
            _body = BearBody.Create(config, bed);
            _tracks = new BearTracks(config, ground);
            _walker = new GiantWalker(map, _body.transform) { Home = house, Avoided = ground.Avoided };
            State = BearState.Sleeping;
        }

        public void Update() {
            _stateTime += Time.deltaTime;
            if (State is not (BearState.Trapped or BearState.Stunned or BearState.Leaving or BearState.Striking) && Trap.FindSet(Cell) is { } trap) {
                FallInto(trap);
            }

            Act();
            if (IsGone) {
                return;
            }

            _tracks.Follow(Position);
            _body.Show(State, _walker.IsMoving, _walker.IsLookingRight);
        }

        private void Act() {
            switch (State) {
                case BearState.Sleeping or BearState.Hibernating:
                    Sleep();
                    break;
                case BearState.Roaming:
                    Roam();
                    break;
                case BearState.Eating:
                    if (!Notice() && _clock.ToHours(_stateTime) > _config.MealHours) {
                        Enter(BearState.Roaming);
                    }

                    break;
                case BearState.Investigating:
                    Investigate();
                    break;
                case BearState.Sniffing:
                    Sniff();
                    break;
                case BearState.Roaring:
                    Roar();
                    break;
                case BearState.Chasing:
                    Chase();
                    break;
                case BearState.Striking:
                    Strike();
                    break;
                case BearState.CalmingDown when _stateTime > _config.CalmSeconds:
                    Enter(BearState.Roaming);
                    break;
                case BearState.Baited:
                    FollowBait();
                    break;
                case BearState.Trapped when _clock.ToHours(_stateTime) > _config.TrapHours:
                    BreakFree();
                    break;
                case BearState.Stunned when _stateTime > StunSeconds:
                    Enter(_afterStun);
                    break;
                case BearState.Leaving:
                    Leave();
                    break;
            }
        }

        private void Enter(BearState state) {
            Prey = null;
            State = state;
            _stateTime = 0f;
            _walker.Stop();
        }

        private void Walk(float speed) {
            _walker.Tick(speed * SpeedFactor);
        }

        // Домой идёт уже сонный: дойдёт — уляжется
        private void Sleep() {
            if (!IsAsleep) {
                if (_walker.IsMoving || _walker.GoTo(_bed)) {
                    Walk(_config.WalkSpeed);
                }

                return;
            }

            _walker.Stop();
            State = IsWinter ? BearState.Hibernating : BearState.Sleeping;
            if (!IsWinter && !IsNight) {
                Enter(BearState.Roaming);
                _news.TellAt(Position, "Отложите дела на улице или приготовьте приманку", NotificationType.Info, IsHungry ? "Медведь проснулся голодным и ищет еду по всей округе" : "Медведь вышел из берлоги");
            }
        }

        private void Roam() {
            if (IsWinter || IsNight) {
                Enter(BearState.Sleeping);
                return;
            }

            // Стоящий на месте ищет дорогу не каждый кадр: за забор её может и не быть
            bool canPick = _walker.IsMoving || Time.time >= _nextPick;
            if (Notice() || canPick && TrySmellBait()) {
                return;
            }

            if (_walker.IsMoving) {
                Walk(_config.WalkSpeed);
                if (!_walker.IsMoving) {
                    Enter(BearState.Eating);
                }
            } else if (canPick) {
                _nextPick = Time.time + RepickInterval;
                if (_route.Pick(IsHungry, _clock.Day) is { } point) {
                    _walker.GoTo(point);
                }
            }
        }

        private void Investigate() {
            if (Notice()) {
                return;
            }

            Walk(_config.WalkSpeed);
            if (!_walker.IsMoving) {
                Enter(BearState.CalmingDown);
            }
        }

        // Возвращает, заметил ли кого-то
        private bool Notice() {
            if (Time.time < _nextSense) {
                return false;
            }

            _nextSense = Time.time + SenseInterval;
            if (Time.time < _ignoreUntil || FindSettler(_config.NoticeRadius) is not { } settler) {
                return false;
            }

            Enter(BearState.Sniffing);
            _walker.LookAt(settler.transform.position);
            return true;
        }

        // Затаившегося в доме не видит, а неподвижного замечает только вблизи
        private AI.Settler FindSettler(float radius) {
            AI.Settler nearest = null;
            foreach (AI.Settler settler in ActiveObjects<AI.Settler>.All) {
                if (settler.Mover == null || settler.Data.Dead || Storeys.GetStorey(settler.PosOnGrid.y) != 0) {
                    continue;
                }

                float distance = Vector2.Distance(settler.PosOnGrid, Position) * (settler.Mover.IsMoving ? 1f : 1.6f);
                if (distance < radius && _map.CanSee(Cell, settler.PosOnGrid)) {
                    radius = distance;
                    nearest = settler;
                }
            }

            return nearest;
        }

        private void Sniff() {
            if (_stateTime < _config.SniffSeconds) {
                return;
            }

            if (FindSettler(_config.NoticeRadius) is not { } settler) {
                Enter(BearState.Roaming);
                return;
            }

            Enter(BearState.Roaring);
            _walker.LookAt(settler.transform.position);
            _news.TellAt(Position, "Отойдите за дверь или на другой этаж: туда он не полезет", NotificationType.Alarm, "Медведь рычит: уходите, пока он только предупреждает");
        }

        private void Roar() {
            if (_stateTime < _config.RoarSeconds) {
                return;
            }

            if (FindSettler(_config.ChaseRadius) is not { } settler) {
                GiveUp(_config.IgnoreSeconds / 4f);
                return;
            }

            Enter(BearState.Chasing);
            Prey = settler;
        }

        private void Chase() {
            bool isLost = Prey == null || Prey.Data.Dead || Storeys.GetStorey(Prey.PosOnGrid.y) != 0 || Vector2.Distance(Prey.PosOnGrid, Position) > _config.LoseRadius;
            if (isLost || _stateTime > _config.ChaseSeconds) {
                LosePrey();
                return;
            }

            if (CanReach(Prey)) {
                _victim = Prey;
                _hasHit = false;
                _strikeFrom = Position;
                Enter(BearState.Striking);
                _walker.LookAt(_victim.transform.position);
                return;
            }

            // Добежал, куда целился, а она уже дальше: стоять до следующего взгляда не станет
            if (Time.time >= _nextSense || !_walker.IsMoving) {
                _nextSense = Time.time + SenseInterval;
                // Добыча скрылась там, куда не пролезть. В чужие дома суётся только голодный
                if (!Approach(Prey.PosOnGrid)) {
                    LosePrey();
                    return;
                }
            }

            Walk(_config.ChaseSpeed);
        }

        // Достанет ли лапой, не проходя сквозь поселенца. Через стену не бьёт
        private bool CanReach(AI.Settler settler) {
            Vector2 away = (Vector2)settler.transform.position - Position;
            return Mathf.Abs(away.x) < _config.HitRadius && away.y > _config.HitHeight.x && away.y < _config.HitHeight.y && _map.CanSee(Cell, settler.PosOnGrid) && !_ground.IsFenced(Cell, settler.PosOnGrid)
                && _walker.CanStand(Vector2Int.RoundToInt(GetStrikePlace(settler)));
        }

        // Заходит сбоку, со своей стороны. Возвращает false, когда ближе уже не подойти
        private bool Approach(Vector2Int prey) {
            int side = Position.x < prey.x ? -1 : 1;
            foreach (Vector2Int place in StrikePlaces) {
                Vector2Int cell = prey + new Vector2Int(place.x * side, place.y);
                if (_walker.CanStand(cell) && _map.CanSee(cell, prey) && !_ground.IsFenced(cell, prey) && _walker.GoTo(cell, IsHungry, ChasePathLimit)) {
                    return true;
                }
            }

            // Добыча на крыльце или в доме: подойдёт, докуда можно, и там отстанет
            return FindNearest(prey) is { } nearest && nearest != Cell && _walker.GoTo(nearest, IsHungry, ChasePathLimit);
        }

        private Vector2Int? FindNearest(Vector2Int prey) {
            Vector2Int? best = null;
            int bestDistance = int.MaxValue;
            for (int x = -SearchRadius; x <= SearchRadius; x++) {
                for (int y = -SearchRadius; y <= SearchRadius; y++) {
                    Vector2Int cell = prey + new Vector2Int(x, y);
                    // Вплотную не подходит: морда легла бы на поселенца
                    int distance = x * x + y * y;
                    if (Mathf.Abs(x) >= StrikePlaces[0].x && distance < bestDistance && _walker.CanStand(cell) && _map.IsOutdoors(cell)) {
                        best = cell;
                        bestDistance = distance;
                    }
                }
            }

            return best;
        }

        private void Strike() {
            if (!_hasHit && _stateTime >= _config.SwingSeconds) {
                _hasHit = true;
                Leap(1f);
                Hit();
            } else if (!_hasHit) {
                Leap(_stateTime / _config.SwingSeconds);
            }

            if (_stateTime > _config.StrikeSeconds) {
                GiveUp(_config.IgnoreSeconds);
            }
        }

        private void Hit() {
            if (_victim == null || _victim.Data.Dead) {
                return;
            }

            Vector2 place = _victim.transform.position;
            int side = _walker.IsLookingRight ? 1 : -1;
            _body.Hit(place);
            KnockBack.Play(_victim, new Vector2Int(side, 0), KnockDistance);
            _wounds.Wound(_victim, _config.HitWound, "задел медведь");
        }

        private Vector2 GetStrikePlace(AI.Settler settler) {
            Vector2 victim = settler.transform.position;
            return victim + Vector2.right * (Position.x < victim.x ? -StrikeDistance : StrikeDistance);
        }

        // Последний рывок к добыче. Туда, где не встать, не прыгает
        private void Leap(float part) {
            if (_victim == null) {
                return;
            }

            Vector2 place = GetStrikePlace(_victim);
            if (_walker.CanStand(Vector2Int.RoundToInt(place))) {
                _walker.Step(new Vector2(Mathf.Lerp(_strikeFrom.x, place.x, part * part), Mathf.Lerp(_strikeFrom.y, place.y, part / LevelingPart)), float.MaxValue);
                _walker.LookAt(_victim.transform.position);
            }
        }

        private void LosePrey() {
            GiveUp(_config.IgnoreSeconds);
            _news.TellAt(Position, "Обходите его стороной", NotificationType.Info, "Медведь отстал");
        }

        private void GiveUp(float ignoreSeconds) {
            _ignoreUntil = Time.time + ignoreSeconds;
            Enter(BearState.CalmingDown);
        }

        private bool TrySmellBait() {
            Bait nearest = ActiveObjects<Bait>.All.Where(b => Vector2.Distance(b.transform.position, Position) < _config.BaitRadius)
                .OrderBy(b => Vector2.Distance(b.transform.position, Position)).FirstOrDefault();
            if (nearest == null) {
                return false;
            }

            // Приманка в доме или за забором: чует, но не доберётся
            if (_walker.IsMoving && _bait == nearest || !_walker.GoTo(nearest.Cell)) {
                _bait = nearest;
                return false;
            }

            Enter(BearState.Baited);
            _bait = nearest;
            _news.TellAt(nearest.Cell, "Пока он ест, берлога пустая", NotificationType.Info, "Медведь учуял приманку");
            return true;
        }

        private void FollowBait() {
            if (_bait == null) {
                Enter(BearState.Roaming);
                return;
            }

            if (Vector2.Distance(Position, _bait.transform.position) > ReachedDistance) {
                _stateTime = 0f;
                if (!_walker.IsMoving && !_walker.GoTo(_bait.Cell)) {
                    Enter(BearState.Roaming);
                    return;
                }

                Walk(_config.WalkSpeed * 1.2f);
                return;
            }

            _walker.Stop();
            if (_clock.ToHours(_stateTime) < _config.BaitMealHours) {
                return;
            }

            if (Vector2.Distance(_bed, Position) >= _config.FarBaitDistance) {
                _heart.Weaken(_config.FarBait, "сытнее вдали от неё");
            }

            _bait.Eat();
            _bait = null;
            Enter(BearState.Roaming);
        }

        private void FallInto(Trap trap) {
            Enter(BearState.Trapped);
            _trap = trap;
            trap.Spring();
            _walker.Step(trap.Middle, float.MaxValue);
            foreach (Bait bait in ActiveObjects<Bait>.All.Where(b => trap.Contains(b.Cell)).ToList()) {
                bait.Eat();
            }

            _news.TellAt(Position, "Не подходите к нему. Пока он в ловушке, берлога пустая", NotificationType.Info, "Медведь попался в ловушку! Вырвется — уйдёт из этих мест");
        }

        private void BreakFree() {
            if (_trap != null) {
                _trap.Break();
            }

            _heart.Weaken(float.MaxValue, "здесь ловушки");
            Enter(BearState.Leaving);
        }

        public void GoAway() {
            if (State is not (BearState.Leaving or BearState.Trapped)) {
                Enter(BearState.Leaving);
            }
        }

        private void Leave() {
            if (_walker.IsMoving) {
                Walk(_config.WalkSpeed * 1.3f);
                return;
            }

            // Дошёл до края карты или дороги к нему нет
            if (_walker.Cell == _route.PickExit(Cell) || !_walker.GoTo(_route.PickExit(Cell))) {
                IsGone = true;
                Object.Destroy(_body.gameObject);
            }
        }

        // Удар электры
        public void Stun() {
            if (State is BearState.Trapped or BearState.Stunned or BearState.Leaving) {
                return;
            }

            _afterStun = State is BearState.Sleeping or BearState.Hibernating ? State : BearState.CalmingDown;
            Enter(BearState.Stunned);
        }

        public void Hear(Noise noise) {
            float distance = Vector2.Distance(noise.Cell, Position);
            if (IsAsleep) {
                float heard = noise.Loudness / _config.SleepDeafness / (State == BearState.Hibernating ? 2f : 1f);
                if (distance > heard) {
                    return;
                }

                _heart.Weaken(_config.NoiseAtNight, "шумят и не дают спать");
                _news.TellAt(Position, "Уходите тихо, он пойдёт проверить, кто шумел", NotificationType.Alarm, "Шум разбудил медведя");
            } else if (State is not (BearState.Roaming or BearState.Eating) || distance > noise.Loudness) {
                return;
            }

            Enter(BearState.Investigating);
            _ignoreUntil = 0f;
            _walker.GoTo(_route.FindNear(noise.Cell));
        }
    }
}

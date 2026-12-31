using System;
using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Survival {
    public class DenService : IDenService, IUpdatable {
        // Перед самым входом тоже не прячутся
        private const int Porch = 2;
        private const float WarnDistance = 14f, SlowInterval = 1f;

        // Сцена и сеть поднимаются не сразу
        private const float StartDelay = 1.5f;

        private readonly DenConfig _config;
        private readonly DistrictPlan _plan;
        private readonly IUpdateService _update;
        private readonly IRoomService _rooms;
        private readonly ILootService _loot;
        private readonly INoiseService _noise;
        private readonly IThreatService _threats;
        private readonly GiantMap _map;
        private readonly DangerClock _clock;
        private readonly DangerNews _news;
        private readonly DoorBreaker _doors;
        private readonly DenHeart _heart;
        private readonly List<PointSource> _cold = new();
        private readonly Func<DenHeart, Vector2Int, Bear> _createBear;

        private readonly IFogOfWarService _fog;
        private DenMark _mark;
        private float _startTime, _nextSlow;
        private bool _isWarned;

        public Room Den { get; }
        public bool IsCleared { get; private set; }
        public Bear Bear { get; private set; }
        public Vector2 MarkPosition { get; }
        public float Attachment => IsCleared ? 0f : _heart.Attachment;
        public string StateText => Bear?.StateText ?? string.Empty;
        public Vector2 BearPosition => Bear?.Position ?? MarkPosition;
        public event Action Cleared;

        public DenService(DenConfig config, DistrictPlan plan, IUpdateService update, INetworkService network, IRoomService rooms, IWeatherService weather, ILootService loot,
            INoiseService noise, IThreatService threats, IWoundService wounds, IGridService grid, GiantMap map, DangerClock clock, DangerNews news, IFogOfWarService fog) {
            _fog = fog;
            _config = config;
            _plan = plan;
            _update = update;
            _rooms = rooms;
            _loot = loot;
            _noise = noise;
            _threats = threats;
            _map = map;
            _clock = clock;
            _news = news;
            _doors = new DoorBreaker(grid);
            _heart = new DenHeart(config, news, () => MarkPosition);
            Den = plan == null ? null : new DenPicker(plan, rooms).Pick();
            if (Den == null || !network.IsHost) {
                return;
            }

            MarkPosition = GetEntrance();
            BearGround ground = new(plan, map, Den.House);
            _createBear = (heart, bed) => new Bear(config, clock, map, weather, wounds, news, heart, new BearRoute(config, map, ground, plan, Den.House), ground, Den.House, bed);
            _startTime = Time.time + StartDelay;
            _update.Register(this);
        }

        private Vector2 GetEntrance() {
            PassagePlan entrance = Den.House.Plan.Passages.FirstOrDefault(p => p.IsEntrance) ?? Den.House.Plan.Passages.First();
            return Den.House.Position + entrance.Area.center - Vector2.one / 2f;
        }

        public void Update() {
            if (Bear == null) {
                if (!IsCleared && Time.time >= _startTime) {
                    Settle();
                }

                return;
            }

            Bear.Update();
            if (_heart.Attachment <= 0f && !IsCleared) {
                Clear();
            }

            if (Bear.IsGone) {
                Bear = null;
                return;
            }

            if (Time.time >= _nextSlow) {
                _nextSlow = Time.time + SlowInterval;
                UpdateSlow(_clock.ToHours(SlowInterval));
            }
        }

        private void Settle() {
            // Вход медведь выломал, а кладовая так и осталась за дверью
            _doors.BreakAll(Den.House.Plan.Passages.Where(p => p.IsEntrance).SelectMany(p => p.Area.GetCells()).Select(c => c + Den.House.Position).ToHashSet());
            Bear = _createBear(_heart, FindBed());
            _threats.Add(Bear);
            _noise.Made += OnNoise;
            foreach (DenLoot loot in _config.Loot) {
                _loot.Enrich(Den, loot.Type, loot.Amount);
            }

            ChillStoreroom();
            PathHazards.Set(this, new RectInt(Den.House.Area.position + Vector2Int.down * Porch, Den.House.Area.size + Vector2Int.up * Porch).GetCells());
            Sprite mark = _config.Mark != null ? _config.Mark : _config.Track;
            _mark = DenMark.Create(mark, _config.MarkMaterial, MarkPosition);
            _news.TellAt(MarkPosition, "Его можно увести приманкой, поймать в ловушку, выстудить или высветить берлогу ночью", NotificationType.Warning, "Рядом берлога медведя. Там много добра, но пока туда лучше не ходить");
        }

        // Самое просторное место зала
        private Vector2Int FindBed() {
            return Den.Cells.Where(c => _map.IsFree(c) && _map.IsReachable(c)).OrderByDescending(GetFreeSpace).ThenBy(c => (c - (Vector2)Den.House.Area.center).sqrMagnitude)
                .DefaultIfEmpty(Den.Cells.First()).First();
        }

        private int GetFreeSpace(Vector2Int cell) {
            // Прилавок в трёх клетках ближе к камере ещё закрывал бы спящего
            const int half = 3, below = 4, above = 1;
            int free = 0;
            for (int x = -half; x <= half; x++) {
                for (int y = -below; y <= above; y++) {
                    Vector2Int near = cell + new Vector2Int(x, y);
                    free += Den.Cells.Contains(near) && _map.IsFree(near) ? 1 : 0;
                }
            }

            return free;
        }

        private void ChillStoreroom() {
            foreach (Room room in _rooms.Rooms.Where(r => r.House == Den.House && r.Storey == 0 && r.Type == RoomType.Storeroom)) {
                PointSource source = new() { Cell = room.Cells.First(), Heat = _config.StoreroomCold };
                source.Enable();
                _cold.Add(source);
            }
        }

        private void UpdateSlow(float hours) {
            if (IsCleared) {
                return;
            }

            _heart.Recover(hours);
            if (Bear.IsAsleep) {
                DisturbSleep(hours);
            }

            WarnNearby();
            _mark.SetVisible(_fog.OpaqueRoofs.Any(r => r.Contains(Den.House.Area.center)));
        }

        // Зимой холод ему нипочём, а чужой свет мешает всегда
        private void DisturbSleep(float hours) {
            foreach (IClimateSource source in ActiveObjects<IClimateSource>.All) {
                if (!Den.Cells.Contains(source.Cell)) {
                    continue;
                }

                if (source.Heat < 0f && Bear.State != BearState.Hibernating) {
                    _heart.Weaken(_config.ColdPerHour * hours, "там стало холодно");
                }

                if (source.Light > 0.2f) {
                    _heart.Weaken(_config.LightPerHour * hours, "там светло даже ночью");
                }
            }
        }

        private void WarnNearby() {
            bool isNear = ActiveObjects<AI.Settler>.All.Any(s => s.Mover != null && Vector2.Distance(s.PosOnGrid, MarkPosition) < WarnDistance);
            if (isNear && !_isWarned) {
                _news.TellAt(MarkPosition, "Обыскивайте берлогу, когда хозяина нет", NotificationType.Warning, Bear.IsAsleep ? "Берлога рядом. Медведь спит: не шумите" : "Берлога рядом. Хозяин где-то поблизости");
            }

            _isWarned = isNear;
        }

        private void Clear() {
            IsCleared = true;
            _noise.Made -= OnNoise;
            _threats.Remove(Bear);
            PathHazards.Remove(this);
            Object.Destroy(_mark.gameObject);
            Bear.GoAway();
            _news.TellAt(MarkPosition, "Обыщите её: внутри запасы и холодная кладовая", NotificationType.Info, "Медведь ушёл насовсем. Берлога ваша!");
            Cleared?.Invoke();
        }

        private void OnNoise(Noise noise) {
            Bear?.Hear(noise);
        }

        public void Dispose() {
            _noise.Made -= OnNoise;
            foreach (PointSource source in _cold) {
                source.Disable();
            }

            _update.Unregister(this);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Survival {
    public class DenService : IDenService, IUpdatable {
        private const string DenKey = "den", LeapKey = "bear leap", HitKey = "bear hit", TrapsKey = "traps";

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
        private readonly ISharingService _sharing;
        private readonly bool _isHost;
        private RemoteBear _remoteBear;
        private DenMark _mark;
        private float _startTime, _nextSlow, _remoteAttachment;
        private bool _isWarned, _isShown;

        public Room Den { get; }
        public bool IsCleared { get; private set; }
        public Bear Bear { get; private set; }
        public Vector2 MarkPosition { get; }
        public float Attachment => IsCleared ? 0f : _isHost ? _heart.Attachment : _remoteAttachment;
        public string StateText => Bear?.StateText ?? _remoteBear?.StateText ?? string.Empty;
        public Vector2 BearPosition => Bear?.Position ?? _remoteBear?.Position ?? MarkPosition;
        public event Action Cleared;

        public DenService(DenConfig config, DistrictPlan plan, IUpdateService update, INetworkService network, IRoomService rooms, IWeatherService weather, ILootService loot,
            INoiseService noise, IThreatService threats, IWoundService wounds, IGridService grid, GiantMap map, DangerClock clock, DangerNews news, IFogOfWarService fog, ISharingService sharing) {
            _sharing = sharing;
            _isHost = network.IsHost;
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
            // Ловушки ставят и там, где берлоги нет: в них падают и обезумевшие
            _sharing.ShareEach(TrapsKey, () => ActiveObjects<Trap>.All, (w, t) => w.WriteReference(t), (w, t) => w.Write(t.IsSet), r => r.ReadReference<Trap>(), ReadTrap, RemoteWalk.Interval);
            if (Den == null) {
                return;
            }

            MarkPosition = GetEntrance();
            BearGround ground = new(plan, map, Den.House);
            BearTracks tracks = new(config, ground, sharing);
            _createBear = (heart, bed) => new Bear(config, clock, map, weather, wounds, news, heart, new BearRoute(config, map, ground, plan, Den.House), ground, tracks, Den.House, bed);
            _startTime = Time.time + StartDelay;
            _sharing.Share(DenKey, WriteDen, ReadDen, RemoteWalk.Interval);
            _sharing.Listen(LeapKey, r => _remoteBear?.Leap(r.ReadPosition(), _config.SwingSeconds));
            _sharing.Listen(HitKey, r => _remoteBear?.Hit(r.ReadPosition(), r.ReadPosition()));
            _update.Register(this);
        }

        private static void ReadTrap(SharedReader reader, Trap trap) {
            if (!reader.ReadBoolean() && trap.IsSet) {
                trap.Spring();
            }
        }

        private void WriteDen(SharedWriter writer) {
            writer.Write(_isShown);
            writer.Write(IsCleared);
            writer.WriteRounded(Attachment, 1f);
            writer.Write(Bear != null);
            if (Bear != null) {
                RemoteBear.Write(writer, Bear);
            }
        }

        private void ReadDen(SharedReader reader) {
            if (reader.ReadBoolean() && !_isShown) {
                ShowDen();
            }

            bool isCleared = reader.ReadBoolean();
            _remoteAttachment = reader.ReadRounded(1f);
            if (reader.ReadBoolean()) {
                _remoteBear = RemoteBear.Read(reader, _remoteBear, _config);
            } else {
                _remoteBear?.Remove();
                _remoteBear = null;
            }

            if (isCleared && !IsCleared) {
                FreeDen();
                Cleared?.Invoke();
            }
        }

        private Vector2 GetEntrance() {
            PassagePlan entrance = Den.House.Plan.Passages.FirstOrDefault(p => p.IsEntrance) ?? Den.House.Plan.Passages.First();
            return Den.House.Position + entrance.Area.center - Vector2.one / 2f;
        }

        public void Update() {
            if (!_isHost) {
                UpdateRemote();
                return;
            }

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

        private void UpdateRemote() {
            _remoteBear?.Update();
            if (_isShown && !IsCleared && Time.time >= _nextSlow) {
                _nextSlow = Time.time + SlowInterval;
                ShowMark();
            }
        }

        private void Settle() {
            // Вход медведь выломал, а кладовая так и осталась за дверью
            _doors.BreakAll(Den.House.Plan.Passages.Where(p => p.IsEntrance).SelectMany(p => p.Area.GetCells()).Select(c => c + Den.House.Position).ToHashSet());
            Bear = _createBear(_heart, FindBed());
            Bear.Changed += () => _sharing.Tell(DenKey, WriteDen);
            Bear.Leaped += place => _sharing.Tell(LeapKey, w => w.Write(place));
            Bear.Struck += victim => _sharing.Tell(HitKey, w => {
                w.Write(Bear.Position);
                w.Write(victim);
            });
            _threats.Add(Bear);
            _noise.Made += OnNoise;
            foreach (DenLoot loot in _config.Loot) {
                _loot.Enrich(Den, loot.Type, loot.Amount);
            }

            ShowDen();
            _news.TellAt(MarkPosition, "Его можно увести приманкой, поймать в ловушку, выстудить или высветить берлогу ночью", NotificationType.Warning, "Рядом берлога медведя. Там много добра, но пока туда лучше не ходить");
        }

        // Одинаково у обоих игроков
        private void ShowDen() {
            _isShown = true;
            ChillStoreroom();
            PathHazards.Set(this, new RectInt(Den.House.Area.position + Vector2Int.down * Porch, Den.House.Area.size + Vector2Int.up * Porch).GetCells());
            Sprite mark = _config.Mark != null ? _config.Mark : _config.Track;
            _mark = DenMark.Create(mark, _config.MarkMaterial, MarkPosition);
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
            ShowMark();
        }

        private void ShowMark() => _mark.SetVisible(_fog.OpaqueRoofs.Any(r => r.Contains(Den.House.Area.center)));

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
            _noise.Made -= OnNoise;
            _threats.Remove(Bear);
            FreeDen();
            Bear.GoAway();
            _news.TellAt(MarkPosition, "Обыщите её: внутри запасы и холодная кладовая", NotificationType.Info, "Медведь ушёл насовсем. Берлога ваша!");
            Cleared?.Invoke();
        }

        private void FreeDen() {
            IsCleared = true;
            PathHazards.Remove(this);
            Object.Destroy(_mark.gameObject);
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

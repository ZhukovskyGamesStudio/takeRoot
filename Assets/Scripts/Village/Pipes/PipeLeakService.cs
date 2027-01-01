using System;
using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Survival {
    // Мороз рвёт трубы только в обжитых домах: про чужие игрок не узнает, а чинить их некому.
    // Всё решает хост, второй игрок видит те же течи и предупреждения
    public class PipeLeakService : IPipeLeakService, IUpdatable {
        private const float CheckHours = 0.25f, HoursToSettleIn = 1f, RetryHours = 0.5f, FarthestStanding = 2.5f, ReachCheckHours = 2f;

        // Путь ищется долго, поэтому за раз проверяется несколько комнат
        private const int ReachChecks = 3;

        private readonly ClimateConfig _config;
        private readonly IClimateService _climate;
        private readonly IRoomService _rooms;
        private readonly IWeatherService _weather;
        private readonly INetworkService _network;
        private readonly ISettlersService _settlers;
        private readonly IHouseSwitchService _switches;
        private readonly IUpdateService _updateService;
        private readonly DistrictUtilities _utilities;
        private readonly StickyNotification _warning, _alarm;
        private readonly Dictionary<PlacedHouse, List<PipeRoom>> _pipes = new();
        private readonly Dictionary<PlacedHouse, float> _livedIn = new();
        private readonly List<PipeLeak> _leaks = new();

        // На эти игрок уже отдал приказ сам или отменил его
        private readonly HashSet<PipeLeak> _ordered = new();
        private readonly PipeLeakViews _views;
        private float _left, _retry;
        private int _lastId;

        // Самая холодная из комнат с водой, когда трубы вот-вот замёрзнут
        private Room _coldest;

        public IReadOnlyList<PipeLeak> Leaks => _leaks;
        public event Action<PipeLeak> Appeared;
        public event Action<PipeLeak> Repaired;

        public PipeLeakService(ClimateConfig config, IClimateService climate, IRoomService rooms, IWeatherService weather, INetworkService network, ISettlersService settlers,
            IHouseSwitchService switches, INotificationsService notifications, IUpdateService updateService, DistrictUtilities utilities, ISharingService sharing) {
            _config = config;
            _climate = climate;
            _rooms = rooms;
            _weather = weather;
            _network = network;
            _settlers = settlers;
            _switches = switches;
            _updateService = updateService;
            _utilities = utilities;
            _warning = new StickyNotification(notifications, NotificationType.Warning);
            _alarm = new StickyNotification(notifications, NotificationType.Alarm);
            _views = new PipeLeakViews();
            sharing.Share("pipe leaks", Write, Read);
            _updateService.Register(this);
        }

        public void Update() {
            _left += _weather.HoursPassed;
            if (_left < CheckHours || _utilities == null) {
                return;
            }

            if (!_network.IsHost) {
                _left = 0f;
                ShowNews();
                return;
            }

            FindLivedIn(_left);
            _coldest = null;
            foreach ((PlacedHouse house, float hours) in _livedIn) {
                if (hours >= HoursToSettleIn && _utilities.Watch(house, NetworkKind.ColdWater).Value) {
                    Freeze(house, _left, ref _coldest);
                }
            }

            ShowNews();
            OrderRepairs(_left);
            _left = 0f;
        }

        public void Burst(Room room) {
            PipeRoom pipes = GetPipes(room.House).Find(p => p.Room == room);
            Add(CreateLeak(room, pipes != null ? pipes.Pipes[Random.Range(0, pipes.Pipes.Count)] : room.Cells.First(), ++_lastId));
        }

        private void Add(PipeLeak leak) {
            _leaks.Add(leak);
            ActiveObjects<IClimateSource>.Add(leak);
            _utilities.SetBroken(leak.Room.House, NetworkKind.ColdWater, true);
            _views.Add(leak);
            Appeared?.Invoke(leak);
        }

        public void Dispose() {
            _updateService.Unregister(this);
            foreach (PipeLeak leak in _leaks) {
                ActiveObjects<IClimateSource>.Remove(leak);
            }
        }

        private void ShowNews() {
            _warning.Show(_coldest == null ? null : Localization.Get("Трубы замерзают: {0} гр. Согрейте комнаты с водой", Mathf.RoundToInt(_climate.GetTemperature(_coldest))),
                "Растопите рядом печку или занавесьте проёмы: в мороз трубы лопаются и дом остаётся без воды", _coldest?.Cells.First());
            _alarm.Show(_leaks.Count == 0 ? null : Localization.Get("Лопнула труба: в доме нет воды. Течей: {0}", _leaks.Count),
                "Починка уже поручена. Освободите проход к трубе и проверьте приоритет «Вода и ток»", _leaks.Count == 0 ? null : _leaks[0].Cell);
        }

        private void Write(SharedWriter writer) {
            writer.Write((short)(_coldest?.Id ?? 0));
            writer.Write((byte)_leaks.Count);
            foreach (PipeLeak leak in _leaks) {
                writer.Write(leak.Id);
                writer.Write((short)leak.Room.Id);
                writer.Write(leak.Place);
                writer.Write((byte)leak.StepsDone);
            }
        }

        private void Read(SharedReader reader) {
            int coldest = reader.ReadInt16();
            _coldest = coldest == 0 ? null : _rooms.Rooms[coldest - 1];
            List<PipeLeak> gone = new(_leaks);
            for (int count = reader.ReadByte(); count > 0; count--) {
                int id = reader.ReadInt32();
                Room room = _rooms.Rooms[reader.ReadInt16() - 1];
                Vector2Int place = reader.ReadCell();
                int steps = reader.ReadByte();
                PipeLeak leak = gone.Find(l => l.Id == id);
                if (leak == null) {
                    Add(leak = CreateLeak(room, place, id));
                }

                leak.ShowSteps(steps);
                gone.Remove(leak);
            }

            foreach (PipeLeak leak in gone) {
                leak.ShowSteps(_config.RepairSteps);
                Remove(leak);
            }

            ShowNews();
        }

        private PipeLeak CreateLeak(Room room, Vector2Int place, int id = 0) {
            List<Vector2Int> standing = room.Cells.Where(c => (c - place).magnitude <= FarthestStanding).OrderBy(c => (c - place).sqrMagnitude).ToList();
            return new PipeLeak(id, room, place, standing, _config.LeakMoisture, _config.RepairSteps, OnRepairStep);
        }

        private bool IsReachable(PipeRoom pipes) {
            PipeLeak leak = CreateLeak(pipes.Room, pipes.Pipes[0]);
            return _switches.CanReach(leak, Race.Robots) || _switches.CanReach(leak, Race.Plants);
        }

        private void FindLivedIn(float hours) {
            foreach (PlacedHouse house in _settlers.AllSettlers().Where(s => s != null && !s.Data.Dead).Select(s => _rooms.Get(s.PosOnGrid).House).Where(h => h != null).Distinct()) {
                _livedIn[house] = _livedIn.GetValueOrDefault(house) + hours;
            }
        }

        private void Freeze(PlacedHouse house, float hours, ref Room coldest) {
            int checks = ReachChecks;
            foreach (PipeRoom pipes in GetPipes(house)) {
                float temperature = _climate.GetTemperature(pipes.Room);
                pipes.HoursToCheck -= hours;
                if (temperature < _config.PipeWarningTemperature && pipes.HoursToCheck <= 0f && checks-- > 0) {
                    pipes.HoursToCheck = ReachCheckHours;
                    pipes.IsReachable = IsReachable(pipes);
                }

                if (!pipes.IsReachable) {
                    continue;
                }

                if (temperature < _config.PipeWarningTemperature && (coldest == null || temperature < _climate.GetTemperature(coldest))) {
                    coldest = pipes.Room;
                }

                pipes.FrozenHours = temperature < _config.PipeFreezeTemperature ? pipes.FrozenHours + hours : 0f;
                if (pipes.FrozenHours > _config.HoursBeforeBurst && Random.value < _config.BurstChancePerHour * hours && _leaks.Count(l => l.Room.House == house) < _config.MaxLeaksPerHouse) {
                    pipes.FrozenHours = 0f;
                    Burst(pipes.Room);
                    // Пока воды в доме нет, рваться больше нечему
                    return;
                }
            }
        }

        private void OrderRepairs(float hours) {
            _retry -= hours;
            if (_retry > 0f) {
                return;
            }

            _retry = RetryHours;
            foreach (PipeLeak leak in _leaks) {
                // Роботы в холоде и с железом ладят лучше
                if (!_ordered.Contains(leak) && (_switches.TryOrder(leak, Race.Robots) || _switches.TryOrder(leak, Race.Plants))) {
                    _ordered.Add(leak);
                }
            }
        }

        private void OnRepairStep(PipeLeak leak) {
            if (!leak.IsRepaired) {
                // Тот же поселенец продолжает, пока не закончит
                if (!_switches.TryOrder(leak, Race.Robots) && !_switches.TryOrder(leak, Race.Plants)) {
                    _ordered.Remove(leak);
                }

                return;
            }

            _ordered.Remove(leak);
            Remove(leak);
        }

        private void Remove(PipeLeak leak) {
            _leaks.Remove(leak);
            ActiveObjects<IClimateSource>.Remove(leak);
            _views.Remove(leak);
            if (_leaks.All(l => l.Room.House != leak.Room.House)) {
                _utilities.SetBroken(leak.Room.House, NetworkKind.ColdWater, false);
            }

            Repaired?.Invoke(leak);
        }

        private List<PipeRoom> GetPipes(PlacedHouse house) {
            if (!_pipes.TryGetValue(house, out List<PipeRoom> pipes)) {
                _pipes[house] = pipes = new List<PipeRoom>();
                int storey = 0;
                foreach (HousePlan plan in house.Plan.AllStoreys) {
                    AddPipes(pipes, house, plan, storey++);
                }
            }

            return pipes;
        }

        private void AddPipes(List<PipeRoom> pipes, PlacedHouse house, HousePlan plan, int storey) {
            Vector2Int shift = house.Position + Vector2Int.up * (storey * Storeys.MapOffset);
            foreach (PipePoint point in plan.Plumbing?.Points.Where(p => p.Type == PipePointType.Tap && p.Device != null) ?? Enumerable.Empty<PipePoint>()) {
                Room room = _rooms.Get(point.Device.Footprint.position + shift);
                if (room.IsOutdoors) {
                    continue;
                }

                PipeRoom known = pipes.Find(p => p.Room == room);
                if (known == null) {
                    pipes.Add(known = new PipeRoom { Room = room });
                }

                // Перед прибором, где лужу видно
                Vector2Int front = point.Device.Footprint.position + new Vector2Int(point.Device.Footprint.width / 2, -1) + shift;
                known.Pipes.Add(room.Cells.Contains(front) ? front : point.Device.Footprint.position + shift);
            }
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using CodeBase.Services;
using UnityEngine;
using UnityEngine.Rendering;

namespace Survival {
    // Чинит найденных роботов и собирает простейшего с нуля. Сначала детали, потом работа, потом заряд от ближайшего источника тока.
    // Считает только хост, второй игрок получает итог
    [RequireComponent(typeof(CraftingStation), typeof(GridObject), typeof(Progress))]
    public class RepairStand : MonoBehaviour, IStationProject {
        // Ступни на середине плиты, считая от опоры рисунка
        [SerializeField]
        private Vector3 _lyingOffset = new(0f, 0.9f);

        private CraftingStation _station;
        private GridObject _grid;
        private ProgressData _progress;
        private PopulationConfig _config;
        private IPopulationService _population;
        private ISleeperService _sleepers;
        private OrderSwitch[] _switches;
        private Transform _view;
        private Sleeper _sleeper;
        private Stage _stage;
        private bool _isAssembling, _isHost;
        private int _points;
        private float _charge;

        public IReadOnlyList<IHouseSwitch> Switches => _switches;
        public bool IsFree => _stage == Stage.Free;
        public bool CanWork => _stage == Stage.Parts && _station.HasRequired || _stage == Stage.Work;

        private int NeededPoints => _isAssembling ? _config.AssemblePoints : _config.RepairPoints;

        public static RepairStand FindFree(Vector3 near) => ActiveObjects<RepairStand>.All.Where(s => s.IsFree).OrderBy(s => (s.transform.position - near).sqrMagnitude).FirstOrDefault();

        public Vector3? GetPlaceNear(IMovable mover) => _grid.GetNeighborFreeTile(p => mover.HasPath(p));

        // Обещан этот робот: стенд ждёт, пока его принесут
        public void Take(Sleeper sleeper) {
            _sleeper = sleeper;
            _isAssembling = false;
            sleeper.Target = this;
            _stage = Stage.Wait;
        }

        public void Put(Sleeper sleeper) {
            Lay(sleeper);
            Begin(_config.RepairCost);
        }

        public void Lay(Sleeper sleeper) => sleeper.LieOn(_view, _lyingOffset);

        public void Write(SharedWriter writer) {
            writer.Write((byte)_stage);
            writer.Write(_isAssembling);
            writer.Write((ushort)_points);
            writer.WriteRounded(_charge, 1f);
        }

        public void Read(SharedReader reader) {
            _stage = (Stage)reader.ReadByte();
            _isAssembling = reader.ReadBoolean();
            _points = reader.ReadUInt16();
            _charge = reader.ReadRounded(1f);
        }

        public void Work() {
            if (_stage == Stage.Parts) {
                _station.ConsumeRequired();
                _stage = Stage.Work;
                _points = 0;
            }

            _points++;
            if (_points >= NeededPoints) {
                _stage = Stage.Charge;
                _charge = 0f;
            }
        }

        private void Awake() {
            _view = transform.Find("View");
            // Стенд и робот на нём стоят в глубине как одна вещь: поселенец перед стендом закрывает обоих
            _view.gameObject.AddComponent<SortingGroup>().sortingOrder = _view.GetComponent<SpriteRenderer>().sortingOrder;
            _station = GetComponent<CraftingStation>();
            _grid = GetComponent<GridObject>();
            _progress = GetComponent<Progress>().ProgressData;
            _config = ServiceLocator.Container.Single<IConfigsProvider>().Get<PopulationConfig>();
            _population = ServiceLocator.Container.Single<IPopulationService>();
            _sleepers = ServiceLocator.Container.Single<ISleeperService>();
            _isHost = ServiceLocator.Container.Single<INetworkService>().IsHost;
            _switches = new[] {
                new OrderSwitch("починить найденного", GetArea, GetRepairState, () => _stage == Stage.Wait || IsFree && FindKnown() != null && _population.HasRoomFor(Race.Robots), OrderRepair, () => !IsFree && !_isAssembling, () => !IsFree && !_isAssembling || IsFree && FindKnown() != null, () => GetCost(false, _config.RepairCost)),
                new OrderSwitch("собрать тостер", GetArea, GetAssembleState, () => _isAssembling && _stage == Stage.Parts || IsFree && _population.HasRoomFor(Race.Robots), OrderAssembling, () => !IsFree && _isAssembling, getCost: () => GetCost(true, _config.AssembleCost))
            };
        }

        private void OnEnable() {
            ActiveObjects<RepairStand>.Add(this);
            foreach (OrderSwitch order in _switches) {
                ActiveObjects<IHouseSwitch>.Add(order);
            }
        }

        private void OnDisable() {
            ActiveObjects<RepairStand>.Remove(this);
            foreach (OrderSwitch order in _switches) {
                ActiveObjects<IHouseSwitch>.Remove(order);
            }

            // У второго игрока _sleeper всегда пуст: спящего снимет со стенда хост
            if (_sleeper != null) {
                _sleeper.Target = null;
                if (_sleeper.IsOnStand) {
                    _sleepers.Add(_sleeper.Subrace, _sleeper.Cell);
                    _sleepers.Remove(_sleeper);
                }
            }
        }

        private void Update() {
            if (_isHost && _stage == Stage.Charge) {
                Charge();
            }

            ShowProgress();
        }

        // Повторный приказ отменяет ещё не начатое
        private void OrderRepair() {
            if (IsFree) {
                Take(FindKnown());
                return;
            }

            _sleeper.Target = null;
            _sleeper = null;
            _stage = Stage.Free;
        }

        private void OrderAssembling() {
            if (!IsFree) {
                _station.SetRequired(System.Array.Empty<ResourceData>());
                _isAssembling = false;
                _stage = Stage.Free;
                return;
            }

            _isAssembling = true;
            _sleeper = null;
            Begin(_config.AssembleCost);
        }

        private void Begin(IEnumerable<ResourceData> cost) {
            _station.SetRequired(cost);
            _stage = Stage.Parts;
        }

        private void Charge() {
            IChargingPlace source = FindSource();
            if (source == null) {
                return;
            }

            float amount = Mathf.Min(source.ChargeSpeed * Time.deltaTime, _config.WakingCharge - _charge);
            source.Spend(amount);
            _charge += amount;
            if (_charge >= _config.WakingCharge && _population.HasRoomFor(Race.Robots)) {
                Finish();
            }
        }

        private void Finish() {
            Vector3 place = _grid.GetNeighborFreeTile() ?? transform.position;
            Vector2Int cell = Vector2Int.RoundToInt(place);
            AI.Settler settler = _isAssembling ? _population.Spawn(Subrace.Toster, cell, SettlerOrigin.Assembled) : _sleeper.WakeUp(cell, SettlerOrigin.Repaired);
            if (settler == null) {
                return;
            }

            _sleeper = null;
            _isAssembling = false;
            _stage = Stage.Free;
        }

        private IChargingPlace FindSource() {
            foreach (IChargingPlace place in ActiveObjects<IChargingPlace>.All) {
                if (place.HasElectricity && (place.Position - (Vector2)transform.position).sqrMagnitude <= _config.WireLength * _config.WireLength) {
                    return place;
                }
            }

            return null;
        }

        private Sleeper FindKnown() {
            Vector2 position = transform.position;
            return _sleepers.FindKnownRobot(position, Race.Robots) ?? _sleepers.FindKnownRobot(position, Race.Plants);
        }

        private RectInt GetArea() => new(Vector2Int.RoundToInt(transform.position), new Vector2Int(_grid.SizeX, _grid.SizeY));

        // Вложенные детали больше не цена
        private IReadOnlyList<ResourceData> GetCost(bool isAssembling, List<ResourceData> cost) => _isAssembling == isAssembling && _stage is Stage.Work or Stage.Charge ? null : cost;

        // null — ничто не мешает
        private string GetRepairState() {
            if (!IsFree) {
                return _isAssembling ? "стенд занят" : GetStageState();
            }

            return !_population.HasRoomFor(Race.Robots) ? "нет места" : FindKnown() == null ? "никого не нашли" : null;
        }

        private string GetAssembleState() {
            if (!IsFree) {
                return _isAssembling ? GetStageState() : "стенд занят";
            }

            return _population.HasRoomFor(Race.Robots) ? null : "нет места";
        }

        private string GetStageState() => _stage switch {
            Stage.Wait => "несут",
            Stage.Parts => _station.HasRequired ? "ждёт мастера" : "нужны детали",
            Stage.Work => "чинится",
            _ => FindSource() == null ? "нет тока рядом" : "заряжается"
        };

        private void ShowProgress() {
            _progress.InfoViewEnabled = _stage is Stage.Work or Stage.Charge;
            bool isCharging = _stage == Stage.Charge;
            _progress.Title = isCharging ? "зарядка" : "починка";
            _progress.Needed = isCharging ? Mathf.RoundToInt(_config.WakingCharge) : NeededPoints;
            _progress.Progress.Value = isCharging ? Mathf.RoundToInt(_charge) : _points;
        }

        private enum Stage {
            Free,
            Wait,
            Parts,
            Work,
            Charge
        }
    }
}

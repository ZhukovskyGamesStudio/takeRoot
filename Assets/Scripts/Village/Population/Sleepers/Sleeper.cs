using System.Collections.Generic;
using CodeBase.Services;
using UnityEngine;

namespace Survival {
    // Поселенец, который ещё не проснулся: лежит в доме, едет на руках или ждёт починки на стенде.
    // Ведёт его хост, второй игрок повторяет по состоянию из SleeperService
    [RequireComponent(typeof(Collider2D))]
    public class Sleeper : Selectable {
        // На руках его держат над головой, на стенде он лежит на столешнице
        private static readonly Vector3 CarriedOffset = new(0f, 0.9f), IconOffset = new(0.5f, 1f);
        private const float FrameTime = 0.4f;

        private MainInfoData _info;
        private IReadOnlyList<Sprite> _iconFrames;
        private SpriteRenderer _view, _icon;
        private Collider2D _collider;
        private IPopulationService _population;
        private IFogOfWarService _fog;
        private AI.Settler _carrier;
        private OrderSwitch _order;
        private RepairStand _target;
        private PopulationConfig _config;

        // Одинаковый у обоих игроков
        public int Number { get; private set; }
        public AI.Settler Carrier => _carrier;
        public Subrace Subrace { get; private set; }
        public Race Race { get; private set; }
        public Vector2Int Cell => Vector2Int.RoundToInt(transform.position);

        // Куда его велено отнести
        public RepairStand Target {
            get => _target;
            set {
                _target = value;
                CarryBy = null;
            }
        }

        // Кто за ним уже идёт
        public AI.Settler CarryBy { get; set; }
        public bool IsCarried => _carrier != null;
        public bool IsOnStand { get; private set; }
        public override bool IsVisible => !IsCarried && !IsOnStand && _fog.IsOpened(Cell);

        public void Init(int number, SpeciesConfig species, PopulationConfig config, MainInfoData info, SpriteRenderer view, SpriteRenderer icon) {
            Number = number;
            Subrace = species.Subrace;
            Race = species.Race;
            _config = config;
            _info = info;
            _view = view;
            _icon = icon;
            _iconFrames = species.Race == Race.Robots ? config.SparkIcons : config.SleepIcons;
            _view.sprite = species.SleepingSprite;
            _icon.transform.localPosition = IconOffset;
            _collider = GetComponent<Collider2D>();
            _population = ServiceLocator.Container.Single<IPopulationService>();
            _fog = ServiceLocator.Container.Single<IFogOfWarService>();
            _order = Race == Race.Robots
                ? new OrderSwitch("отнести на стенд", GetArea, GetRobotState, () => Target == null && RepairStand.FindFree(transform.position) != null, () => RepairStand.FindFree(transform.position).Take(this))
                : new OrderSwitch("полить и разбудить", GetArea, GetPlantState, () => IsWarm && _population.HasRoomFor(Race), Wake);
            ActiveObjects<IHouseSwitch>.Add(_order);
        }

        private void OnDestroy() {
            ActiveObjects<IHouseSwitch>.Remove(_order);
            ServiceLocator.Container.Single<ISleeperService>().Forget(this);
        }

        // Второй игрок: где он сейчас у хоста
        public void Follow(Vector2Int cell, AI.Settler carrier, RepairStand target, bool isOnStand) {
            Target = target;
            if (isOnStand) {
                if (!IsOnStand && target != null) {
                    target.Lay(this);
                }

                return;
            }

            if (carrier != _carrier) {
                Drop();
                if (carrier != null) {
                    PickUp(carrier);
                }
            }

            if (carrier == null) {
                transform.position = new Vector3(cell.x, cell.y);
            }
        }

        public override object GetData(Race race) => new InfoDataCombined { MainInfoData = _info, Switches = new IHouseSwitch[] { _order } };

        public bool IsKnownTo(Race race) => _fog.IsExplored(race, Cell);

        public void PickUp(AI.Settler settler) {
            _carrier = settler;
            _collider.enabled = false;
            _icon.enabled = false;
            _view.sortingOrder++;
        }

        // Носильщика отвлекли: кладёт под ноги
        public void Drop() {
            if (!IsCarried) {
                return;
            }

            transform.position = new Vector3(_carrier.Mover.Cell.x, _carrier.Mover.Cell.y);
            _carrier = null;
            CarryBy = null;
            _view.sortingOrder--;
            _collider.enabled = true;
            _icon.enabled = true;
        }

        // Порядок остаётся поднятым: внутри рисунка стенда он выше столешницы
        public void LieOn(Transform stand, Vector3 place) {
            _carrier = null;
            CarryBy = null;
            IsOnStand = true;
            transform.SetParent(stand, false);
            transform.localPosition = place;
            _icon.enabled = false;
        }

        // Очнулся: место спящего занимает поселенец
        public AI.Settler WakeUp(Vector2Int cell, SettlerOrigin origin) {
            AI.Settler settler = _population.Spawn(Subrace, cell, origin);
            if (settler != null) {
                ServiceLocator.Container.Single<ISleeperService>().Remove(this);
            }

            return settler;
        }

        private bool IsWarm => ServiceLocator.Container.Single<IClimateService>().GetTemperature(Cell) >= _config.WakingTemperature;

        private void Wake() {
            WakeUp(Cell, SettlerOrigin.Woken);
        }

        private RectInt GetArea() => new(Cell, Vector2Int.one);

        private string GetRobotState() {
            if (Target != null) {
                return "уже идут";
            }

            return ActiveObjects<RepairStand>.All.Count == 0 ? "нужен стенд" : RepairStand.FindFree(transform.position) == null ? "стенд занят" : "сломан";
        }

        private string GetPlantState() => !_population.HasRoomFor(Race) ? "нет места" : IsWarm ? "засохло" : "холодно";

        private void LateUpdate() {
            if (IsCarried) {
                if (_carrier.Data.Dead || !_carrier.isActiveAndEnabled) {
                    Drop();
                } else {
                    transform.position = _carrier.transform.position + CarriedOffset;
                }
            } else if (_iconFrames.Count > 0 && _icon.enabled) {
                _icon.sprite = _iconFrames[(int)(Time.time / FrameTime) % _iconFrames.Count];
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using UniRx;
using UnityEngine;
using UnityEngine.UI;

namespace Survival {
    // Клик по пустому полу открывает карточку. С включённой линзой климата она следует за курсором
    public class RoomCardPresenter : TimedPresenter {
        private const float Interval = 0.25f;
        private const int MaxReasons = 4, MaxHumidityReasons = 2;

        // Больше — это уже рамка выделения, а не клик
        private const float ClickSize = 0.4f;

        private readonly RoomCardView _view;
        private readonly SurvivalUiConfig _config;
        private readonly IRoomService _rooms;
        private readonly IClimateService _climate;
        private readonly IInputService _input;
        private readonly ISelectionService _selection;
        private readonly INetworkService _network;
        private readonly IFogOfWarService _fog;
        private readonly IOverlayService _overlays;
        private readonly IDenService _den;
        private readonly IAnomalyService _anomalies;
        private readonly RoomHighlight _highlight;
        private readonly List<Toggle> _panelToggles;
        private readonly List<ClimateReason> _reasons = new();

        // Клетка нужна отдельно от комнаты: на улице свет в каждой свой
        private Vector2Int _cell;
        private Room _room;
        private bool _isHovered;

        public RoomCardPresenter(RoomCardView view, SurvivalUiConfig config, RoomHighlight highlight, IRoomService rooms, IClimateService climate, IInputService input, ISelectionService selection,
            INetworkService network, IFogOfWarService fog, IOverlayService overlays, IDenService den, IAnomalyService anomalies, IEnumerable<Toggle> panelToggles, IUpdateService updateService) : base(updateService, Interval) {
            _view = view;
            _config = config;
            _highlight = highlight;
            _rooms = rooms;
            _climate = climate;
            _input = input;
            _selection = selection;
            _network = network;
            _fog = fog;
            _overlays = overlays;
            _den = den;
            _anomalies = anomalies;
            _panelToggles = panelToggles.ToList();
            _view.Init(Close);
            Close();
            _input.OnSelectionEnd += OnClick;
            _selection.SelectedReactive.Where(s => s != null).Subscribe(_ => Close()).AddTo(Subscriptions);
            _panelToggles.ForEach(t => t.onValueChanged.AddListener(isOn => {
                if (isOn) {
                    Close();
                }
            }));
            network.MyRace.Subscribe(_ => Close()).AddTo(Subscriptions);
        }

        public override void Dispose() {
            _input.OnSelectionEnd -= OnClick;
            base.Dispose();
        }

        private void OnClick(Rect area) {
            if (Mathf.Max(area.width, area.height) > ClickSize || !CanShow) {
                return;
            }

            Vector2Int cell = Vector2Int.RoundToInt(area.center);
            Room room = _rooms.Get(cell);
            bool isSame = room == _room && !_isHovered;
            if (isSame || !_fog.IsOpened(cell)) {
                Close();
                return;
            }

            Show(cell, room, false);
        }

        protected override void Refresh() {
            TryHover();
            if (_room != null) {
                ShowRoom();
            }
        }

        private bool CanShow => _selection.IsEnabled.Value && _selection.SelectedReactive.Value == null && _panelToggles.All(t => !t.isOn);

        private void TryHover() {
            bool isLens = _overlays.Current is OverlayType.Temperature or OverlayType.Humidity;
            if (!isLens) {
                if (_isHovered) {
                    Close();
                }

                return;
            }

            // Пока курсор над интерфейсом, остаётся последняя комната: иначе карточку не прочесть
            if (!CanShow || _input.IsPointerOverUi()) {
                return;
            }

            Vector2Int cell = Vector2Int.RoundToInt(_input.GetWorldMousePosition());
            if (_fog.IsOpened(cell)) {
                Show(cell, _rooms.Get(cell), true);
            }
        }

        private void Show(Vector2Int cell, Room room, bool isHovered) {
            _cell = cell;
            _isHovered = isHovered;
            if (room != _room) {
                _room = room;
                _highlight.Show(room);
            }

            _view.gameObject.SetActive(true);
            ShowRoom();
        }

        private void Close() {
            _room = null;
            _isHovered = false;
            _highlight.Show(null);
            _view.gameObject.SetActive(false);
        }

        private void ShowRoom() {
            float temperature = Mathf.Round(_climate.GetTemperature(_room)), humidity = Mathf.Round(_climate.GetHumidity(_room));
            float light = _room.IsOutdoors ? _climate.GetLight(_cell) : _climate.GetLight(_room);
            _view.SetTitle(Localization.Get(_room.GetNameKey()), _room.GetStorey());
            _view.SetClimate(temperature.ToDegrees(), Mathf.RoundToInt(humidity) + " %", Mathf.RoundToInt(light * 100f) + " %");
            // Своя раса первой
            Race race = _network.MyRace.Value;
            _view.SetFits(new List<RoomFitData> { GetFit(race, temperature, humidity), GetFit(race.GetOther(), temperature, humidity) });
            _view.SetPeople(GetPeople());
            _view.SetReasons(GetReasons(_climate.GetReasons, string.Empty, _config.Hot, _config.Cold, MaxReasons), GetReasons(_climate.GetHumidityReasons, " %", _config.Cold, _config.Hot, MaxHumidityReasons));
            _view.SetNotes(GetNotes());
        }

        // Чем место опасно: медведь и замеченные аномалии
        private List<string> GetNotes() {
            List<string> notes = new();
            if (_den.Den == _room && !_den.IsCleared) {
                notes.Add(Localization.Get("Здесь живёт медведь") + (string.IsNullOrEmpty(_den.StateText) ? "" : ": " + Localization.Get(_den.StateText)));
                notes.Add(Localization.Get("Привязан к берлоге на {0} %. На нуле уйдёт насовсем", Mathf.CeilToInt(_den.Attachment)));
            }

            notes.AddRange(_anomalies.Anomalies.Where(a => a.IsKnown && (_room.IsOutdoors ? Vector2.Distance(a.Center, _cell) <= a.Radius : IsInRoom(a.Center)))
                .Select(a => Localization.Get(_anomalies.GetName(a.Type)) + ": " + Localization.Get(_anomalies.GetDescription(a.Type))));
            return notes;
        }

        private RoomFitData GetFit(Race race, float temperature, float humidity) {
            Comfort comfort = Comfort.Get(race);
            bool isGood = ComfortText.IsGood(comfort, temperature, humidity);
            string key = race == Race.Plants ? "растениям {0}" : "роботам {0}";
            return new RoomFitData {
                Icon = _config.GetRaceIcon(race),
                Text = Localization.Get(key, ComfortText.Get(comfort, temperature, humidity)),
                Color = isGood ? _config.Good : ComfortText.IsBad(comfort, temperature, humidity) ? _config.Bad : _config.Text
            };
        }

        private string GetPeople() {
            int people = ActiveObjects<AI.Settler>.All.Count(s => IsInRoom(s.PosOnGrid));
            int beds = ActiveObjects<Bed>.All.Count(b => IsInRoom(Vector2Int.RoundToInt(b.transform.position)));
            return Localization.Get("сейчас здесь: {0}, спальных мест: {1}", people, beds);
        }

        private bool IsInRoom(Vector2Int cell) => _rooms.Get(cell) == _room;

        private List<ThoughtLineData> GetReasons(Action<Room, List<ClimateReason>> collect, string unit, Color more, Color less, int count) {
            collect(_room, _reasons);
            return _reasons.Where(r => Mathf.RoundToInt(r.Degrees) != 0).Take(count).Select(r => new ThoughtLineData {
                Value = r.Degrees.ToSigned() + unit, Text = Localization.Get(r.Key), Color = r.Degrees > 0f ? more : less
            }).ToList();
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;
using Random = System.Random;

namespace Survival {
    // Гасит городские станции по расписанию. Всё остальное (лампы, розетки, батареи, линзы) узнаёт об этом из DistrictUtilities.
    // Расписание составляет и исполняет хост. Второй игрок получает его целиком и сам гасит те же сети и показывает те же строки
    public class CityDecayService : ICityDecayService, IUpdatable {
        private const float CheckInterval = 0.5f, HoursInDay = 24f;

        private static readonly Dictionary<NetworkKind, NetworkKind[]> Together = new() {
            { NetworkKind.LowVoltage, new[] { NetworkKind.HighVoltage, NetworkKind.MidVoltage, NetworkKind.LowVoltage, NetworkKind.Lighting, NetworkKind.Telecom } },
            { NetworkKind.Heat, new[] { NetworkKind.Heat, NetworkKind.HotWater } }
        };

        private readonly CityDecayConfig _config;
        private readonly IUpdateService _update;
        private readonly INotificationsService _notifications;
        private readonly DistrictUtilities _utilities;
        private readonly GameClock _clock;
        private readonly IPlayerService _player;

        // В порядке наступления, прошедшие удаляются
        private readonly List<PlannedStep> _steps = new();
        private readonly List<CityDecayStep> _upcoming = new();
        private readonly Dictionary<NetworkKind, float> _outagesUntil = new();
        private readonly HashSet<NetworkKind> _ended = new();
        private readonly Dictionary<NetworkKind, NotificationData> _alarms = new();
        private float _nextCheckTime;

        public IReadOnlyList<CityDecayStep> Upcoming => _upcoming;
        public event Action<CityDecayStep> Happened;

        // utilities == null на нарисованной карте: сетей там нет, и отмирать нечему
        public CityDecayService(CityDecayConfig config, IUpdateService update, INotificationsService notifications, GameClock clock, DistrictUtilities utilities, int seed, IPlayerService player,
            ISharingService sharing) {
            _config = config;
            _update = update;
            _notifications = notifications;
            _clock = clock;
            _utilities = utilities;
            _player = player;
            if (utilities == null) {
                return;
            }

            if (_player.IsHost) {
                Plan(new Random(seed));
            }

            sharing.Share("city decay", Write, Read, 0.2f);
            _update.Register(this);
        }

        public bool IsRunning(NetworkKind kind) => _utilities == null || _utilities.Flow.IsSupplied(kind);

        public void Update() {
            if (Time.unscaledTime < _nextCheckTime) {
                return;
            }

            _nextCheckTime = Time.unscaledTime + CheckInterval;
            float now = _clock.Hours;
            if (_player.IsHost) {
                EndOutages(now);
                while (_steps.Count > 0 && _steps[0].Hour <= now) {
                    PlannedStep step = _steps[0];
                    _steps.RemoveAt(0);
                    _upcoming.RemoveAt(0);
                    Happen(step, now);
                }
            }

            foreach (PlannedStep step in _steps) {
                step.Shown.HoursLeft = step.Hour - now;
                if (step.Shown.HoursLeft <= _config.WarningHours) {
                    Warn(step);
                }
            }
        }

        public void Dispose() {
            _update.Unregister(this);
        }

        private void Plan(Random random) {
            foreach (CityDecayEvent item in _config.Events) {
                float shift = ((float)random.NextDouble() * 2f - 1f) * _config.SpreadHours;
                _steps.Add(CreateStep(item.Kind, (item.Day - 1) * HoursInDay + item.Hour + shift, item.OutageHours));
            }

            _steps.Sort((a, b) => a.Hour.CompareTo(b.Hour));
            _upcoming.AddRange(_steps.Select(s => s.Shown));
        }

        private static PlannedStep CreateStep(NetworkKind kind, float hour, float outageHours) {
            return new PlannedStep { Hour = hour, OutageHours = outageHours, Shown = new CityDecayStep { Kind = kind, IsOutage = outageHours > 0f } };
        }

        private void Write(SharedWriter writer) {
            writer.Write((byte)_steps.Count);
            foreach (PlannedStep step in _steps) {
                writer.Write((byte)step.Shown.Kind);
                writer.Write(step.Hour);
                writer.Write(step.OutageHours);
            }

            writer.Write((byte)_outagesUntil.Count);
            foreach ((NetworkKind kind, float until) in _outagesUntil) {
                writer.Write((byte)kind);
                writer.Write(until);
            }

            writer.Write((byte)_ended.Count);
            foreach (NetworkKind kind in _ended) {
                writer.Write((byte)kind);
            }
        }

        private void Read(SharedReader reader) {
            ReadSteps(reader);
            Dictionary<NetworkKind, float> outages = new();
            for (int count = reader.ReadByte(); count > 0; count--) {
                outages[(NetworkKind)reader.ReadByte()] = reader.ReadSingle();
            }

            List<NetworkKind> ended = new();
            for (int count = reader.ReadByte(); count > 0; count--) {
                ended.Add((NetworkKind)reader.ReadByte());
            }

            List<NetworkKind> back = _outagesUntil.Keys.Where(k => !outages.ContainsKey(k) && !ended.Contains(k)).ToList();
            List<NetworkKind> off = outages.Keys.Where(k => !_outagesUntil.ContainsKey(k)).ToList(), gone = ended.Where(k => !_ended.Contains(k)).ToList();
            _outagesUntil.Clear();
            foreach ((NetworkKind kind, float until) in outages) {
                _outagesUntil[kind] = until;
            }

            _ended.UnionWith(ended);
            back.ForEach(Restore);
            off.ForEach(k => Stop(new CityDecayStep { Kind = k, IsOutage = true }));
            gone.ForEach(k => Stop(new CityDecayStep { Kind = k }));
        }

        // Уже показанные предупреждения остаются у своих шагов
        private void ReadSteps(SharedReader reader) {
            List<PlannedStep> known = new(_steps);
            _steps.Clear();
            _upcoming.Clear();
            for (int count = reader.ReadByte(); count > 0; count--) {
                PlannedStep step = CreateStep((NetworkKind)reader.ReadByte(), reader.ReadSingle(), reader.ReadSingle());
                PlannedStep same = known.Find(s => s.Shown.Kind == step.Shown.Kind && Mathf.Approximately(s.Hour, step.Hour)) ?? step;
                known.Remove(same);
                same.Shown.HoursLeft = same.Hour - _clock.Hours;
                _steps.Add(same);
                _upcoming.Add(same.Shown);
            }

            known.ForEach(s => Remove(s.Warning));
        }

        private void Happen(PlannedStep step, float now) {
            NetworkKind kind = step.Shown.Kind;
            Remove(step.Warning);
            if (_ended.Contains(kind)) {
                return;
            }

            step.Shown.HoursLeft = 0f;
            if (step.Shown.IsOutage) {
                float until = step.Hour + step.OutageHours;
                if (until <= now) {
                    // Время перемотали через весь перебой
                    return;
                }

                _outagesUntil[kind] = until;
            } else {
                _outagesUntil.Remove(kind);
                _ended.Add(kind);
            }

            Stop(step.Shown);
        }

        private void Stop(CityDecayStep step) {
            SetSupplied(step.Kind, false);
            ForgetAlarm(step.Kind);
            _alarms[step.Kind] = Notify(NotificationType.Alarm, GetHappenedText(step), GetHint(step.Kind, step.IsOutage));
            Happened?.Invoke(step);
        }

        private void EndOutages(float now) {
            foreach (NetworkKind kind in _outagesUntil.Where(o => o.Value <= now).Select(o => o.Key).ToList()) {
                _outagesUntil.Remove(kind);
                Restore(kind);
            }
        }

        private void Restore(NetworkKind kind) {
            SetSupplied(kind, true);
            ForgetAlarm(kind);
            Notify(NotificationType.Info, Localization.Get(kind switch {
                NetworkKind.LowVoltage => "Ток снова есть. Надолго ли?",
                NetworkKind.ColdWater => "Вода снова течёт из кранов",
                NetworkKind.Gas => "Газ снова идёт",
                _ => "Батареи снова теплеют"
            }), "Это ненадолго: запаситесь, пока есть");
        }

        private void SetSupplied(NetworkKind kind, bool isSupplied) {
            _utilities.Flow.SetSupplied(Together.GetValueOrDefault(kind) ?? new[] { kind }, isSupplied);
        }

        private void Warn(PlannedStep step) {
            string text = (step.Shown.Kind, step.Shown.IsOutage) switch {
                (NetworkKind.LowVoltage, true) => "Лампы мигают: часов через {0} пропадёт ток. Зарядите роботов и батареи",
                (NetworkKind.LowVoltage, false) => "Городская подстанция гудит из последних сил: часов через {0} тока не станет навсегда. Нужен свой генератор",
                (NetworkKind.ColdWater, true) => "Краны хрипят: часов через {0} пропадёт вода. Долейте кулеры",
                (NetworkKind.ColdWater, false) => "Напор падает: часов через {0} воды в кранах не станет навсегда. Нужен бак",
                (NetworkKind.Heat, true) => "Батареи остывают: часов через {0} отопление встанет на время",
                (NetworkKind.Heat, false) => "Котельная умолкает: часов через {0} батареи остынут навсегда. Растениям нужна печка",
                (NetworkKind.Gas, _) => "Газ еле идёт: часов через {0} котлы в частных домах погаснут",
                _ => null
            };
            int hours = Mathf.Max(1, Mathf.RoundToInt(step.Shown.HoursLeft));
            if (text == null || hours == step.WarnedHours) {
                return;
            }

            step.WarnedHours = hours;
            string message = Localization.Get(text, hours);
            if (step.Warning == null) {
                step.Warning = Notify(NotificationType.Warning, message, GetHint(step.Shown.Kind, step.Shown.IsOutage));
                return;
            }

            // Обратный отсчёт в той же строке. Если игрок её закрыл, вьюха промолчит
            step.Warning.Message = message;
            _notifications.NotificationChanged?.Invoke(step.Warning);
        }

        private void ForgetAlarm(NetworkKind kind) {
            if (_alarms.Remove(kind, out NotificationData alarm)) {
                Remove(alarm);
            }
        }

        private void Remove(NotificationData notification) {
            if (notification != null) {
                _notifications.NotificationRemoved?.Invoke(notification);
            }
        }

        private static string GetHappenedText(CityDecayStep step) => Localization.Get((step.Kind, step.IsOutage) switch {
            (NetworkKind.LowVoltage, true) => "Ток пропал! Говорят, ненадолго",
            (NetworkKind.LowVoltage, false) => "Город погас навсегда. Дальше ток только свой",
            (NetworkKind.ColdWater, true) => "Вода в кранах кончилась на несколько часов",
            (NetworkKind.ColdWater, false) => "Водопровод пересох навсегда. Остались дождь, снег и баки",
            (NetworkKind.Heat, true) => "Батареи остыли, но ещё могут ожить",
            (NetworkKind.Heat, false) => "Отопление и горячая вода отключились навсегда",
            _ => "Газ кончился: котлы погасли"
        });

        // Беда на весь город, поэтому места у неё нет, но подготовиться можно
        private static string GetHint(NetworkKind kind, bool isOutage) => (kind, isOutage) switch {
            (NetworkKind.LowVoltage, true) => "Пока есть ток, зарядите роботов и батареи",
            (NetworkKind.LowVoltage, false) => "Постройте генератор или зарядное место с батареями",
            (NetworkKind.ColdWater, true) => "Держите кулеры полными",
            (NetworkKind.ColdWater, false) => "Поставьте на улице бак: его наполнят дождь и снег",
            (NetworkKind.Heat, _) => "Растениям нужна печка, занавески в проёмах и утеплённые окна",
            _ => "Переселите растения в комнату со своей печкой"
        };

        private NotificationData Notify(NotificationType type, string text, string hint) {
            NotificationData notification = new() { Type = type, Message = text, Hint = hint, IsDeletable = true };
            _notifications.NewNotification?.Invoke(notification);
            return notification;
        }

        private class PlannedStep {
            public float Hour, OutageHours;
            public int WarnedHours;
            public NotificationData Warning;
            public CityDecayStep Shown;
        }
    }
}

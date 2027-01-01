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

        private void ReadSteps(SharedReader reader) {
            _steps.Clear();
            _upcoming.Clear();
            for (int count = reader.ReadByte(); count > 0; count--) {
                PlannedStep step = CreateStep((NetworkKind)reader.ReadByte(), reader.ReadSingle(), reader.ReadSingle());
                step.Shown.HoursLeft = step.Hour - _clock.Hours;
                _steps.Add(step);
                _upcoming.Add(step.Shown);
            }
        }

        private void Happen(PlannedStep step, float now) {
            NetworkKind kind = step.Shown.Kind;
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
            _alarms[step.Kind] = Notify(NotificationType.Alarm, GetHappenedText(step));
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
                NetworkKind.LowVoltage => "Ток снова есть",
                NetworkKind.ColdWater => "Вода снова есть",
                NetworkKind.Gas => "Газ снова есть",
                _ => "Отопление снова есть"
            }));
        }

        private void SetSupplied(NetworkKind kind, bool isSupplied) {
            _utilities.Flow.SetSupplied(Together.GetValueOrDefault(kind) ?? new[] { kind }, isSupplied);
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
            (NetworkKind.LowVoltage, true) => "Ток пропал",
            (NetworkKind.LowVoltage, false) => "Ток отключён навсегда",
            (NetworkKind.ColdWater, true) => "Вода пропала",
            (NetworkKind.ColdWater, false) => "Водопровод отключён навсегда",
            (NetworkKind.Heat, true) => "Отопление встало",
            (NetworkKind.Heat, false) => "Отопление отключено навсегда",
            _ => "Газ кончился"
        });

        private NotificationData Notify(NotificationType type, string text) {
            NotificationData notification = new() { Type = type, Message = text, IsDeletable = true };
            _notifications.NewNotification?.Invoke(notification);
            return notification;
        }

        private class PlannedStep {
            public float Hour, OutageHours;
            public CityDecayStep Shown;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using UniRx;
using UnityEngine;

// Скорость одна на двоих: меньшая из выбранных. Считает её хост, у второго игрока время идёт так же, как у хоста
public class TimeScaleService : ITimeScaleService, IDisposable {
    private const string SharedKey = "game speed";
    private const float ShareInterval = 0.1f, SpeedStep = 0.01f;

    private readonly TimeScaleConfig _config;
    private readonly INetworkService _network;
    private readonly IPartnerService _partner;

    private TimeMachine _timeMachine;

    private Dictionary<Race, GameSpeedType> _selectedSpeeds = new();

    // Скорость, которая вернётся после вопроса, и сколько причин сейчас держат время
    private float? _heldSpeed;
    private int _holds;

    public TimeScaleService(IConfigsProvider configProvider, INetworkService network, IPartnerService partner, ISharingService sharing) {
        _network = network;
        _partner = partner;
        _config = configProvider.Get<TimeScaleConfig>();
        _selectedSpeeds[Race.Plants] = GameSpeedType.Normal;
        _selectedSpeeds[Race.Robots] = GameSpeedType.Normal;
        sharing.Share(SharedKey, Write, Read, ShareInterval);
        partner.Left += OnPartnerLeft;
    }

    public void Dispose() {
        _partner.Left -= OnPartnerLeft;
    }

    private void Write(SharedWriter writer) {
        writer.WriteRounded(Time.timeScale, SpeedStep);
        writer.Write((byte)_selectedSpeeds[Race.Plants]);
        writer.Write((byte)_selectedSpeeds[Race.Robots]);
        writer.Write(IsReadyForPause.Value);
    }

    private void Read(SharedReader reader) {
        Time.timeScale = reader.ReadRounded(SpeedStep);
        _selectedSpeeds[Race.Plants] = (GameSpeedType)reader.ReadByte();
        _selectedSpeeds[Race.Robots] = (GameSpeedType)reader.ReadByte();
        IsReadyForPause.Value = reader.ReadBoolean();
    }

    // Его выбор больше никого не держит
    private void OnPartnerLeft() {
        if (_network.IsHost) {
            SetTimeScale(_selectedSpeeds[_network.MyRace.Value], _network.MyRace.Value);
        }
    }

    public void Hold(bool isPauseKept = false) {
        _holds++;
        float speed = _heldSpeed ?? Time.timeScale;
        _heldSpeed = isPauseKept ? speed : Mathf.Max(1f, speed);
        Time.timeScale = 0f;
    }

    public void Release() {
        if (--_holds > 0) {
            return;
        }

        _holds = 0;
        Time.timeScale = _heldSpeed ?? 1f;
        _heldSpeed = null;
    }

    private void SetSpeed(float speed) {
        if (_heldSpeed.HasValue) {
            _heldSpeed = speed;
        } else {
            // Второй игрок узнает из общего состояния. Отдельная рассылка обгоняла бы его, и пауза сразу после смены скорости терялась
            Time.timeScale = speed;
        }
    }

    private void Pause() {
        IsReadyForPause.Value = false;
        SetSpeed(0f);
        _timeMachine.Use();
    }

    public void SetTimeMachine(TimeMachine timeMachine) {
        if (_timeMachine != null) {
            Debug.LogError("Time machine is already set");
            return;
        }

        _timeMachine = timeMachine;
    }

    public TimeMachine GetTimeMachine(Race race) {
        if (_timeMachine == null) {
            return null;
        }
        if (_timeMachine.Chargers.ContainsKey(race) && _timeMachine.Chargers[race] == null) {
            return _timeMachine;
        }
        return null;
    }

    public void SetTimeScaleOnly(GameSpeedType type, Race race) {
        _selectedSpeeds[race] = type;
    }

    public void SetTimeScale(GameSpeedType type, Race race) {
        // Пауза стоит заряда машины времени. Кто уже на паузе, за ту же паузу второй раз не платит
        bool isPauseKept = type == GameSpeedType.Paused && _selectedSpeeds[race] == GameSpeedType.Paused;
        if (type == GameSpeedType.Paused && !isPauseKept && !IsReadyForPause.Value) {
            Debug.Log("Not ready to pause");
            return;
        }

        SetTimeScaleOnly(type, race);

        // Скорость выбирают оба игрока, а в соло второй возражать не может
        if (!_partner.HasPartner) {
            SetTimeScaleOnly(type, race.GetOther());
        }

        GameSpeedType min = _selectedSpeeds.Values.OrderBy(v => (int)v).First();

        if (min != GameSpeedType.Paused) {
            SetSpeed(_config.TimeScales[min]);
        } else if (type == GameSpeedType.Paused && !isPauseKept) {
            Pause();
        }
    }

    public GameSpeedType GetTimeScale(Race race) {
        return _selectedSpeeds.TryGetValue(race, out GameSpeedType speed) ? speed : GameSpeedType.Normal;
    }

    public ReactiveProperty<bool> IsReadyForPause { get; set; } = new ReactiveProperty<bool>(false);

    public void SetReadyToPause() {
        IsReadyForPause.Value = true;
    }
}
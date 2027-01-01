using System;
using CodeBase.Services;
using UniRx;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class GameSpeedView : NetworkBehaviour {
    [SerializeField]
    private AYellowpaper.SerializedCollections.SerializedDictionary<GameSpeedType, Toggle> _speedToggles;

    [SerializeField]
    private AYellowpaper.SerializedCollections.SerializedDictionary<GameSpeedType, GameObject> _friendSelection;

    private const float AnswerTime = 1f;

    private float _nextSync;
    private Action<GameSpeedType, Race> _onSpeedSelect;
    private ITimeScaleService _timeScaleService;
    private INetworkService _networkService;

    public void Init(Action<GameSpeedType, Race> onSpeedSelect, ReactiveProperty<bool> isReadyToPause) {
        _onSpeedSelect = onSpeedSelect;
        InitToggles();
        isReadyToPause.Subscribe(ChangeSpeedAvailable);
        _timeScaleService = ServiceLocator.Container.Single<ITimeScaleService>();
        _networkService = ServiceLocator.Container.Single<INetworkService>();
    }

    private void InitToggles() {
        foreach (var kvp in _speedToggles) {
            kvp.Value.onValueChanged.AddListener(isOn => {
                if (isOn) {
                    SelectSpeed(kvp.Key);
                }
            });
        }
    }

    private void Update() {
        //TODO refactor
        var friendRace = _networkService.MyRace.Value.GetOther();
        SetFriendSelection(_timeScaleService.GetTimeScale(friendRace));
        ShowOwnSelection();
    }

    // Хост мог и отказать: пауза без заряда не включается. Сразу после нажатия ответа ещё нет, ждём
    private void ShowOwnSelection() {
        Toggle own = _speedToggles[_timeScaleService.GetTimeScale(_networkService.MyRace.Value)];
        if (Time.unscaledTime > _nextSync && !own.isOn) {
            own.SetIsOnWithoutNotify(true);
        }
    }

    private void ChangeSpeedAvailable(bool isOn) {
        _speedToggles[GameSpeedType.Paused].interactable = isOn;
    }

    private void SelectSpeed(GameSpeedType type) {
        _nextSync = Time.unscaledTime + AnswerTime;
        SelectSpeedServerRpc(type, _networkService.MyRace.Value);
    }

    [ServerRpc(RequireOwnership = false)]
    private void SelectSpeedServerRpc(GameSpeedType speedType, Race race) {
        _onSpeedSelect?.Invoke(speedType, race);
    }

    private void SetFriendSelection(GameSpeedType type) {
        foreach (var kvp in _friendSelection) {
            kvp.Value.SetActive(kvp.Key == type && !DevFlags.IsFakeOnline);
        }
    }
}
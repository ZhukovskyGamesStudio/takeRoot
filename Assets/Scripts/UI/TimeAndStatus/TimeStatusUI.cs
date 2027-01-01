using System;
using System.Linq;
using CodeBase.Services;
using UniRx;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

public class TimeStatusUI : NetworkBehaviour {
    [SerializeField]
    private GameSpeedView _gameSpeedView;

    [SerializeField]
    private DayStatusView _dayStatusView;

    [SerializeField]
    private ColonyStatusView _colonyStatusView;

    [SerializeField]
    private Button _friendButton;

    [SerializeField]
    private Survival.HintTarget _friendHint;

    [SerializeField]
    private StoreyView _storeyView;

    private Action<GameSpeedType, Race> _onChangeSpeed;
    private IPlayerSwitchService _playerSwitch;
    private Vector2 _storeyPlace;

    public void SetData(IngameTimeData data, Action<GameSpeedType,Race> onChangeSpeed, ReactiveProperty<bool> isReadyToPause) {
        _onChangeSpeed = onChangeSpeed;
        _gameSpeedView.Init(ChangeSpeed,isReadyToPause);

        _dayStatusView.SetData(data, ServiceLocator.Container.Single<Survival.IWeatherService>());

        _playerSwitch = ServiceLocator.Container.Single<IPlayerSwitchService>();
        _friendButton.onClick.AddListener(JumpToFriend);
        _storeyPlace = ((RectTransform)_storeyView.transform).anchoredPosition;
        _storeyView.Init(ServiceLocator.Container.Single<IStoreySwitchService>());
        ServiceLocator.Container.Single<INetworkService>().MyRace.Subscribe(OnRaceChanged).AddTo(this);
    }

    private void OnRaceChanged(Race race) {
        _colonyStatusView.SetRace(race);
        _friendHint.Set(_playerSwitch.NextRace == Race.Robots ? "играть за роботов (tab)" : "играть за растения (tab)");
    }

    private void Update() {
        // Вдвоём переключаться не на кого, а если второй вышел, его раса достаётся хосту
        bool canSwitch = _playerSwitch.CanSwitch;
        _friendButton.gameObject.SetActive(canSwitch);
        ((RectTransform)_storeyView.transform).anchoredPosition = canSwitch ? _storeyPlace : ((RectTransform)_friendButton.transform).anchoredPosition;
        var settlers = ServiceLocator.Container.Single<ISettlersService>().MySettlers(ServiceLocator.Container.Single<INetworkService>().MyRace.Value);
        if (settlers.Count == 0) {
            return;
        }

        int maxStress = Mathf.RoundToInt(settlers.Max(s => s.Data.needs.Value.StressData.currentStress));
        _colonyStatusView.SetData(settlers.Count, 100-maxStress);
    }

    private void ChangeSpeed(GameSpeedType speed, Race race) {
        _onChangeSpeed.Invoke(speed, race);
    }

    public void JumpToFriend() {
        _playerSwitch.Switch();
    }
}
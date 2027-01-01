using System;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Unity.Netcode;
using UnityEngine;

public class PartnerService : IPartnerService, IUpdatable, IDisposable {
    private const string ReadyKey = "partner ready", AcceptedKey = "partner accepted";
    private const string RefusedReason = "Хост играет дальше один. Можно попробовать войти ещё раз";
    private const float AskInterval = 0.5f;

    private readonly INetworkService _network;
    private readonly SharingService _sharing;
    private readonly IUpdateService _updateService;
    private bool _isTogether;

    // Возвращаясь, второй игрок сначала строит город и только потом становится подключённым
    private bool _isEntering = RunningGame.IsReturning;
    private int? _partnerMark;
    private bool _isAccepted;
    private int _cityMark;

    public bool HasPartner => !DevFlags.IsFakeOnline && (!_network.IsHost || NetworkManager.Singleton.ConnectedClientsIds.Count > 1);
    public bool IsArriving { get; private set; }
    public bool HadPartner { get; private set; }

    public event Action Left;
    public event Action Arriving;
    public event Action ArrivalFailed;
    public event Action Returned;

    public PartnerService(INetworkService network, SharingService sharing, IUpdateService updateService) {
        _network = network;
        _sharing = sharing;
        _updateService = updateService;
        _isTogether = HadPartner = HasPartner;
        _updateService.Register(this);
        sharing.Answer(ReadyKey, (_, reader) => _partnerMark = reader.ReadInt32());
        sharing.Listen(AcceptedKey, _ => _isAccepted = true);
    }

    public void Update() {
        if (_isTogether) {
            if (!IsConnected) {
                FinishTogether();
            }
        } else if (_network.IsHost && RunningGame.IsOpen) {
            UpdateArrival();
        }
    }

    private void FinishTogether() {
        _isTogether = false;
        if (_network.IsHost) {
            // Остался один: дальше он играет за обе расы, как в соло
            DevFlags.IsFakeOnline = true;
            Forget();
        }

        Left?.Invoke();
    }

    // Пока второй игрок строит город, хост по-прежнему один, только время стоит
    private void UpdateArrival() {
        if (!IsArriving) {
            if (IsConnected) {
                IsArriving = true;
                Arriving?.Invoke();
            }

            return;
        }

        if (!IsConnected) {
            IsArriving = false;
            Forget();
            ArrivalFailed?.Invoke();
        } else if (_partnerMark.HasValue) {
            Accept();
        }
    }

    private void Accept() {
        IsArriving = false;
        _isTogether = HadPartner = true;
        DevFlags.IsFakeOnline = false;
        CompareCities();
        _sharing.StartSending();
        _sharing.CatchUp();
        _sharing.Tell(AcceptedKey);
        Returned?.Invoke();
    }

    private void Forget() {
        _partnerMark = null;
        _sharing.StopSending();
    }

    public void Leave() {
        _isTogether = false;
        NetworkManager.Singleton.Shutdown();
    }

    public void Refuse() {
        NetworkManager network = NetworkManager.Singleton;
        foreach (ulong client in network.ConnectedClientsIds.Where(c => c != network.LocalClientId).ToList()) {
            network.DisconnectClient(client, RefusedReason);
        }
    }

    private bool IsConnected {
        get {
            NetworkManager network = NetworkManager.Singleton;
            if (network.IsHost) {
                return network.ConnectedClientsIds.Count > 1;
            }

            _isEntering &= !network.IsConnectedClient;
            return network.IsConnectedClient || _isEntering && network.IsListening;
        }
    }

    public void Dispose() {
        _updateService.Unregister(this);
    }

    public async UniTask WaitUntilReady() {
        // Второй игрок мог и выйти, пока грузился
        await UniTask.WaitUntil(() => _partnerMark.HasValue || !HasPartner);
        if (!_partnerMark.HasValue) {
            return;
        }

        CompareCities();
        _sharing.StartSending();
        _sharing.Tell(AcceptedKey);
    }

    public void SetCityMark(int mark) => _cityMark = mark;

    private void CompareCities() {
        if (_partnerMark != _cityMark) {
            Debug.LogError($"The cities of the two players differ: {_cityMark} here, {_partnerMark} at the partner. Are the game versions the same?");
        }
    }

    public async UniTask ReportReady(CancellationToken cancellation) {
        // Хост сам мог ещё не догрузиться и просьбу не услышать
        while (!_isAccepted) {
            _sharing.Ask(ReadyKey, w => w.Write(_cityMark));
            await UniTask.WaitForSeconds(AskInterval, true, cancellationToken: cancellation);
        }
    }
}

#if !(UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || STEAMWORKS_WIN || STEAMWORKS_LIN_OSX)
#define DISABLESTEAMWORKS
#endif

using System;
using System.Net;
using System.Net.Sockets;
using CodeBase.Services;
using Cysharp.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine.SceneManagement;
#if !DISABLESTEAMWORKS
using Netcode.Transports;
#endif

// The single place that knows about transports: it selects the NGO transport, applies the
// connect target, and starts the host/client. Menu-phase code (PrepareGamePanel, AdminManager)
// routes through here instead of touching NetworkManager.Singleton / UnityTransport directly.
public static class NetworkBootstrap {
    // Building a big city freezes a player for up to half a minute, and the other one must not take it for a lost connection.
    // A player who quits is noticed at once, this is only for a dead network
    private const int DisconnectTimeoutMs = 90000;

    // While a frozen player builds the city, everything the host tells it waits in the queue
    private const int PacketQueueSize = 12000;

    private const int MaxPlayers = 2;
    private const string MenuScene = "MenuScene";
    private const string FullReason = "Там уже играют вдвоём";

    // Столько секунд стучимся к хосту, прежде чем признать, что его нет
    private const int ConnectAttempts = 10;

    // Один игрок слушает только свой компьютер: иначе брандмауэр Windows спрашивает разрешение при первом запуске
    private const string AnyAddress = "0.0.0.0", OwnComputer = "127.0.0.1";

    // Кто играет вторым
    private static string _partner;

    public static bool StartHost(TransportKind kind) => StartHost(kind, AnyAddress);

    private static bool StartHost(TransportKind kind, string listenAddress) {
        DevFlags.IsFakeOnline = false;
        RunningGame.Close();
        _partner = null;
        SelectTransport(kind);
        NetworkManager network = NetworkManager.Singleton;
        if (kind == TransportKind.Unity) {
            network.GetComponent<UnityTransport>().ConnectionData.ServerListenAddress = listenAddress;
        }

        network.NetworkConfig.ConnectionApproval = true;
        network.ConnectionApprovalCallback = Approve;
        return network.StartHost();
    }

    // Играют вдвоём. До начала входит любой, а в идущую партию только на свободное место
    private static void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response) {
        bool isHost = request.ClientNetworkId == NetworkManager.ServerClientId;
        ConnectionRequest guest = ConnectionRequest.Read(request.Payload);
        response.Reason = isHost ? null : SceneManager.GetActiveScene().name == MenuScene ? GetMenuRefusal() : GetGameRefusal(guest);
        response.Approved = response.CreatePlayerObject = response.Reason == null;
        if (response.Approved && !isHost) {
            _partner = guest.Player;
        }
    }

    // Почему хост отказал или выставил. null — причину знает только сама сеть, она пишет её в квадратных скобках
    public static string HostReason {
        get {
            string reason = NetworkManager.Singleton.DisconnectReason;
            return string.IsNullOrEmpty(reason) || reason.StartsWith("[") ? null : reason;
        }
    }

    private static bool IsFull => NetworkManager.Singleton.ConnectedClientsIds.Count >= MaxPlayers;

    private static string GetMenuRefusal() => DevFlags.IsFakeOnline || IsFull ? FullReason : null;

    // Постройка города останавливает игру на полминуты, за это время соединение отвалилось бы. Поэтому сначала хост отказывает
    // и называет город, игрок готовит его план и стучится снова
    private static string GetGameRefusal(ConnectionRequest guest) {
        if (!RunningGame.IsOpen) {
            return "Игра уже идёт";
        }

        ReturnTicket ticket = RunningGame.CreateTicket();
        if (!IsFull) {
            if (!ticket.Matches(guest.Ticket)) {
                return ticket.ToString();
            }

            NetworkDataHolder.Instance.MainGameNetworkData.ClientRace.Value = ticket.Race;
            NetworkDataHolder.Instance.MainGameNetworkData.HostRace.Value = ticket.Race.GetOther();
            return null;
        }

        if (guest.Player != _partner) {
            return FullReason;
        }

        // Тот же игрок вернулся раньше, чем сеть заметила, что он вылетел
        DropPartner().Forget();
        return ticket.ToString();
    }

    private static async UniTask DropPartner() {
        await UniTask.NextFrame();
        ServiceLocator.Container.Single<IPartnerService>().Refuse();
    }

    // Solo is a regular host session: the one local player owns both races and switches between them.
    public static bool StartSolo(NetworkDataHolder networkDataHolderPrefab) {
        if (!StartHost(TransportKind.Unity, OwnComputer)) {
            return false;
        }

        DevFlags.IsFakeOnline = true;
        if (NetworkDataHolder.Instance == null) {
            NetworkManager.Singleton.SpawnManager.InstantiateAndSpawn(networkDataHolderPrefab.GetComponent<NetworkObject>());
        }

        NetworkDataHolder.Instance.MainGameNetworkData.HostRace.Value = Race.Plants;
        NetworkDataHolder.Instance.MainGameNetworkData.ClientRace.Value = Race.Robots;
        return true;
    }

    // ticket — план города идущей партии готов, и игрок входит в неё
    public static bool StartClient(ConnectTarget target, ReturnTicket ticket = null) {
        DevFlags.IsFakeOnline = false;
        RunningGame.Close(ticket);
        ConnectionRequest.Write(ticket);
        SelectTransport(target.Kind);
        ApplyConnectTarget(target);
        // Настройки сети у обоих должны совпадать
        NetworkManager.Singleton.NetworkConfig.ConnectionApproval = true;
        return NetworkManager.Singleton.StartClient();
    }

    private static void SelectTransport(TransportKind kind) {
        switch (kind) {
            case TransportKind.Unity:
                UnityTransport transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
                transport.DisconnectTimeoutMS = DisconnectTimeoutMs;
                transport.MaxPacketQueueSize = PacketQueueSize;
                SetTransport(transport);
                break;
            case TransportKind.Steam:
#if !DISABLESTEAMWORKS
                SetTransport(NetworkManager.Singleton.GetComponent<SteamNetworkingSocketsTransport>());
                break;
#else
                throw new NotSupportedException("Steam transport is unavailable on non-standalone platforms.");
#endif
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
        }
    }

    private static void ApplyConnectTarget(ConnectTarget target) {
        switch (target.Kind) {
            case TransportKind.Unity:
                UnityTransport transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
                transport.ConnectionData.Address = target.Ip;
                transport.MaxConnectAttempts = ConnectAttempts;
                break;
            case TransportKind.Steam:
#if !DISABLESTEAMWORKS
                NetworkManager.Singleton.GetComponent<SteamNetworkingSocketsTransport>().ConnectToSteamID = target.SteamId;
                break;
#else
                throw new NotSupportedException("Steam transport is unavailable on non-standalone platforms.");
#endif
            default:
                throw new ArgumentOutOfRangeException(nameof(target.Kind), target.Kind, null);
        }
    }

    private static void SetTransport(NetworkTransport transport) {
        NetworkManager.Singleton.NetworkConfig.NetworkTransport = transport;
    }

    // Host-side only: local IPv4 shown as the join code (UnityTransport / LAN path).
    public static string GetLocalIp() {
        var host = Dns.GetHostEntry(Dns.GetHostName());
        foreach (var ip in host.AddressList) {
            if (ip.AddressFamily == AddressFamily.InterNetwork) {
                return ip.ToString();
            }
        }

        throw new Exception("No network adapters with an IPv4 address in the system!");
    }
}

public enum TransportKind {
    Unity,
    Steam
}

// Transport-neutral "where do I connect" descriptor. Unity uses Ip, Steam uses SteamId (host).
public struct ConnectTarget {
    public TransportKind Kind;
    public string Ip;
    public ulong SteamId;

    public static ConnectTarget ForIp(string ip) => new() { Kind = TransportKind.Unity, Ip = ip };
    public static ConnectTarget ForSteam(ulong steamId) => new() { Kind = TransportKind.Steam, SteamId = steamId };
}

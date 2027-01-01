using Cysharp.Threading.Tasks;
using Unity.Netcode;
using UnityEngine;

public class PartnerService : IPartnerService {
    private const string ReadyKey = "partner ready", AcceptedKey = "partner accepted";
    private const float AskInterval = 0.5f;

    private readonly INetworkService _network;
    private readonly SharingService _sharing;
    private int? _partnerMark;
    private bool _isAccepted;

    public bool HasPartner => !DevFlags.IsFakeOnline && (!_network.IsHost || NetworkManager.Singleton.ConnectedClientsIds.Count > 1);

    public PartnerService(INetworkService network, SharingService sharing) {
        _network = network;
        _sharing = sharing;
        sharing.Answer(ReadyKey, (_, reader) => _partnerMark = reader.ReadInt32());
        sharing.Listen(AcceptedKey, _ => _isAccepted = true);
    }

    public async UniTask WaitUntilReady(int mark) {
        // Второй игрок мог и выйти, пока грузился
        await UniTask.WaitUntil(() => _partnerMark.HasValue || !HasPartner);
        if (!_partnerMark.HasValue) {
            return;
        }

        if (_partnerMark != mark) {
            Debug.LogError($"The cities of the two players differ: {mark} here, {_partnerMark} at the partner. Are the game versions the same?");
        }

        _sharing.StartSending();
        _sharing.Tell(AcceptedKey);
    }

    public async UniTask ReportReady(int mark) {
        // Хост сам мог ещё не догрузиться и просьбу не услышать
        while (!_isAccepted) {
            _sharing.Ask(ReadyKey, w => w.Write(mark));
            await UniTask.WaitForSeconds(AskInterval, true);
        }
    }
}

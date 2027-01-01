using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class ChooseRacePanel : NetworkBehaviour {
    private const string LeaveButton = "Leave Button";

    [SerializeField]
    private Button _readyButton, _plantsButton, _robotsButton;

    [SerializeField]
    private Image _plantsImage, _robotsImage;

    [SerializeField]
    private TextMeshProUGUI _readyAmount;

    private TextMeshProUGUI _readyText;

    private static NetworkDataHolder NetworkDataHolder => NetworkDataHolder.Instance;
    private static int MyNumber => NetworkManager.Singleton.IsHost ? 1 : 2;

    private static bool IsReady {
        get {
            SelectRaceNetworkData data = NetworkDataHolder.SelectRaceData;
            return (NetworkManager.Singleton.IsHost ? data.HostReady : data.ClientReady).Value;
        }
    }

    private void Awake() {
        _readyText = _readyButton.GetComponentInChildren<TextMeshProUGUI>(true);
        transform.Find(LeaveButton).GetComponent<Button>().onClick.AddListener(() => MenuEntryPoint.Instance.LeaveLobby());
    }

    public void ChooseRace(int raceIndex) {
        NetworkDataHolder.ChooseClientRaceServerRpc(MyNumber, (Race)raceIndex);
    }

    // Второе нажатие отменяет готовность
    public void SetReady() {
        NetworkDataHolder.SetClientReadyServerRpc(MyNumber, !IsReady);
    }

    private void Update() {
        if (NetworkDataHolder == null || !NetworkDataHolder.IsSpawned) {
            return;
        }

        Race mine = NetworkDataHolder.GetRace(), other = NetworkDataHolder.GetOtherRace();
        _plantsImage.enabled = mine == Race.Plants;
        _robotsImage.enabled = mine == Race.Robots;
        _plantsButton.interactable = mine != Race.Plants;
        _robotsButton.interactable = mine != Race.Robots;
        _readyButton.gameObject.SetActive(mine != Race.None && other != Race.None);
        _readyButton.interactable = mine != other;
        _readyText.SetLocalized(IsReady ? "не готов" : "начать игру");
        UpdateReadyAmount();
    }

    private void UpdateReadyAmount() {
        int amount = 0;
        if (NetworkDataHolder.SelectRaceData.HostReady.Value) {
            amount++;
        }

        if (NetworkDataHolder.SelectRaceData.ClientReady.Value) {
            amount++;
        }

        _readyAmount.SetLocalized("готов {0}/2", amount);
    }
}

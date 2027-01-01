using Unity.Netcode;
using UnityEngine;

public class DirectChargeCable : NetworkBehaviour {
    [SerializeField]
    private LineRenderer _lineRenderer;

    [SerializeField]
    private int _segments = 20;

    [SerializeField]
    private float _sagAmount = 0.5f;

    [SerializeField]
    private float _speed = 1f;

    [SerializeField]
    private float _pulseLength = 0.2f;

    private Transform _target;
    private ChargeCable _cable;

    public void Connect(AI.Settler settler) {
        ConnectCable(settler);
        ConnectClientRpc(settler.NetworkObject);
    }

    private void ConnectCable(AI.Settler settler) {
        gameObject.SetActive(true);
        _target = settler.transform;
    }

    [ClientRpc]
    private void ConnectClientRpc(NetworkObjectReference settler) {
        if (settler.TryGet(out NetworkObject target)) {
            ConnectCable(target.GetComponent<AI.Settler>());
        }
    }

    public void Disconnect() {
        DisconnectCable();
        DisconnectClientRpc();
    }

    private void DisconnectCable() {
        gameObject.SetActive(false);
        _target = null;
        _cable.Hide();
    }

    [ClientRpc]
    private void DisconnectClientRpc() {
        DisconnectCable();
    }

    public static void RegisterCatchUp(ISharingService sharing) {
        sharing.CatchUpEach<DirectChargeCable>("charge cables", c => c._target != null, (writer, cable) => writer.WriteReference(cable._target), (reader, cable) => {
            if (reader.ReadReference<AI.Settler>() is { } settler) {
                cable.ConnectCable(settler);
            }
        });
    }

    private void Awake() {
        _cable = new ChargeCable(_lineRenderer, _segments, _sagAmount, _speed, _pulseLength);
    }

    public override void OnNetworkSpawn() {
        base.OnNetworkSpawn();
        gameObject.SetActive(false);
    }

    private void Update() {
        if (_target != null) {
            _cable.Draw(transform.position, _target.position);
        }
    }
}

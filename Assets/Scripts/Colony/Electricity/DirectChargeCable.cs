using System.Linq;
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
        ConnectClientRpc(settler.PosOnGrid, settler.Data.names.Name);
    }

    private void ConnectCable(AI.Settler settler) {
        gameObject.SetActive(true);
        _target = settler.transform;
    }

    [ClientRpc]
    private void ConnectClientRpc(Vector2Int pos, string settlerName) {
        AI.Settler s = ActiveObjects<AI.Settler>.All
            .First(s => s.PosOnGrid == pos && s.Data.names.Name == settlerName);
        ConnectCable(s);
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

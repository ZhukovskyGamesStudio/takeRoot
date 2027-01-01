using System;
using UniRx;
using Unity.Netcode;
using System.Collections.Generic;
using UnityEngine;

public class ElectricityLevel : NetworkBehaviour, IWorkplace, IChargingPlace {
    [Header("Electricity Settings")]
    public float maxElectricity = 100;

    [Header("DirectCharge Settings")]
    public bool CanDirectlyCharge = true;

    [SerializeField]
    public DirectChargeCable DirectChargeCable;

    [Tooltip("В секунду")]
    public float DirectChargeSpeed = 1f;

    [SerializeField]
    [Range(0f, 1f)]
    private float _canDirectChargeThreshold = 0.3f;

    [field: SerializeField]
    public Transform DirectChargePos;

    public AI.Settler User { get; set; }
    public Vector2 Position => transform.position;
    public float ChargeSpeed => DirectChargeSpeed;
    public bool IsWorthGoing => CanDirectlyCharge && CurrentElectricity.Value / maxElectricity >= _canDirectChargeThreshold;

    [SerializeField]
    private Progress _linkedProgress;

    private RoughLevel _sent;

    [HideInInspector]
    public ReactiveProperty<float> CurrentElectricity = new();

    public bool EnoughElectricity => Mathf.Approximately(CurrentElectricity.Value, maxElectricity);
    public bool HasElectricity => CurrentElectricity.Value > 0;

    public void ChangeElecticity(float amount) {
        CurrentElectricity.Value += amount;
        CurrentElectricity.Value = Math.Clamp(CurrentElectricity.Value, 0, maxElectricity);
        TryUpdateLinkedProgress();
        if (_sent.TrySend(CurrentElectricity.Value, maxElectricity)) {
            SyncElectricityClientRpc(CurrentElectricity.Value);
        }
    }

    [ClientRpc]
    private void SyncElectricityClientRpc(float amount) {
        CurrentElectricity.Value = amount;
        TryUpdateLinkedProgress();
    }

    public static void RegisterCatchUp(ISharingService sharing) {
        sharing.CatchUpEach<ElectricityLevel>("charge levels", l => l.CurrentElectricity.Value != 0f, (writer, level) => writer.Write(level.CurrentElectricity.Value), (reader, level) => {
            level.CurrentElectricity.Value = reader.ReadSingle();
            level.TryUpdateLinkedProgress();
        });
    }

    private void TryUpdateLinkedProgress() {
        if (_linkedProgress) {
            _linkedProgress.ProgressData.Needed = Mathf.RoundToInt(maxElectricity);
            _linkedProgress.ProgressData.Progress.Value = Mathf.RoundToInt(CurrentElectricity.Value);
        }
    }

    public IEnumerable<(Transform point, RaceFlags races)> GetWorkplaces() {
        yield return (DirectChargePos, RaceFlags.Robots);
    }

    // Поселенцы строят их сами, искать не нужно
    public bool IsKnownTo(Race race) => true;

    public bool TryGetReachablePlace(AI.Settler settler, out Vector3 position) => settler.TryGetReachablePlace(this, DirectChargePos.position, out position);

    public void Connect(AI.Settler settler) => DirectChargeCable.Connect(settler);

    public void Disconnect() => DirectChargeCable.Disconnect();

    public void Spend(float amount) {
        ChangeElecticity(-amount);
    }

    private void OnEnable() {
        ActiveObjects<IChargingPlace>.Add(this);
    }

    private void OnDisable() {
        ActiveObjects<IChargingPlace>.Remove(this);
    }
}
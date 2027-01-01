using System;
using UniRx;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Serialization;

public class WaterLevel : NetworkBehaviour {
    // Грядка сохнет каждый кадр: ровно полной её не застать, и поливали её без конца
    private const float Full = 0.95f;

    [FormerlySerializedAs("maxMoisture"), Header("Water Settings")]
    public float maxWater = 1;

    [HideInInspector]
    public ReactiveProperty<float> CurrentWater = new();

    [SerializeField]
    private Progress _linkedProgress;

    private RoughLevel _sent;

    public bool EnoughWater => CurrentWater.Value >= maxWater * Full;

    [ServerRpc]
    public void DryServerRpc(float amount) {
        CurrentWater.Value -= amount;
        TryUpdateLinkedProgress();
        Sync();
    }

    [ServerRpc]
    public void ChangeWaterServerRpc(float amount) => Change(amount);

    // Только у хоста
    public void Change(float amount) {
        CurrentWater.Value = Math.Clamp(CurrentWater.Value + amount, 0, maxWater);
        TryUpdateLinkedProgress();
        Sync();
    }

    private void Sync() {
        if (_sent.TrySend(CurrentWater.Value, maxWater)) {
            SyncWaterClientRpc(CurrentWater.Value);
        }
    }

    [ClientRpc]
    private void SyncWaterClientRpc(float amount) {
        CurrentWater.Value = amount;
        TryUpdateLinkedProgress();
    }

    public static void RegisterCatchUp(ISharingService sharing) {
        sharing.CatchUpEach<WaterLevel>("water levels", l => l.CurrentWater.Value != 0f, (writer, level) => writer.Write(level.CurrentWater.Value), (reader, level) => {
            level.CurrentWater.Value = reader.ReadSingle();
            level.TryUpdateLinkedProgress();
        });
    }

    private void TryUpdateLinkedProgress() {
        if (_linkedProgress) {
            _linkedProgress.ProgressData.Needed = Mathf.RoundToInt(maxWater);
            _linkedProgress.ProgressData.Progress.Value = Mathf.RoundToInt(CurrentWater.Value);
        }
    }
}
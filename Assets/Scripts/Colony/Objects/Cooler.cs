using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[RequireComponent(typeof(WaterLevel))]
public class Cooler : MonoBehaviour, IWorkplace {
    [Header("В секунду")]
    public float WaterLevelChange = 1;
    public float SatietyChange = 2;
    public bool HasWater => _waterLevel != null && _waterLevel.CurrentWater.Value > 0;

    [Range(0, 1)]
    public float LowWaterThreshold = 0.3f;

    // Не ровно 1: пока кулер доливают, из него могут пить
    [Range(0, 1)]
    public float HighWaterThreshold = 0.95f;

    public bool LowWater => WaterPercentage <= LowWaterThreshold;
    public bool HighWater => WaterPercentage >= HighWaterThreshold;

    // Налить кулер — пара минут, а без воды растения бросают вообще всё
    public static bool IsAnyDry => ActiveObjects<Cooler>.All.Any(c => c.LowWater);

    [NonSerialized]
    public AI.Settler Filler;

    public bool IsFreeToFill => Filler == null;
    public CommandTarget CommandTarget { get; private set; }

    private float WaterPercentage => _waterLevel.CurrentWater.Value / _waterLevel.maxWater;
    private WaterLevel _waterLevel;

    public Transform InteractPos;

    [SerializeField]
    private SpriteRenderer _spriteRenderer;

    [SerializeField]
    private Sprite _fullSprite, _emptySprite;

    private void Awake() {
        _waterLevel = GetComponent<WaterLevel>();
        CommandTarget = GetComponent<CommandTarget>();
    }

    private void Update() {
        UpdateWaterLevelView();
    }

    public IEnumerable<(Transform point, RaceFlags races)> GetWorkplaces() {
        yield return (GetComponent<CommandTarget>().InteractPosition, RaceFlags.Plants);
    }

    private void UpdateWaterLevelView() {
        _spriteRenderer.sprite = HasWater ? _fullSprite : _emptySprite;
    }

    public void DecreaseWater() {
        _waterLevel.ChangeWaterServerRpc(-WaterLevelChange * Time.deltaTime);
    }

    private void OnEnable() {
        ActiveObjects<Cooler>.Add(this);
    }

    private void OnDisable() {
        ActiveObjects<Cooler>.Remove(this);
    }
}
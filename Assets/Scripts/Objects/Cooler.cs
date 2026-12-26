using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(WaterLevel))]
public class Cooler : MonoBehaviour, IWorkplace {
    [Header("В секунду")]
    public float WaterLevelChange = 1;
    public float SatietyChange = 2;
    public bool HasWater => _waterLevel != null && _waterLevel.CurrentWater.Value > 0;

    private WaterLevel _waterLevel;

    public Transform InteractPos;

    [SerializeField]
    private SpriteRenderer _spriteRenderer;

    [SerializeField]
    private Sprite _fullSprite, _emptySprite;

    private void Awake() {
        _waterLevel = GetComponent<WaterLevel>();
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
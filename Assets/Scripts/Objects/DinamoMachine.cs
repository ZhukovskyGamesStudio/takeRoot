using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[RequireComponent(typeof(ElectricityLevel))]
public class DinamoMachine : MonoBehaviour, IWorkplace {
    public IDinamoCharger DinamoCharger;
    public float ElectricityChange = 1;

    [Range(0, 1)]
    public float LowElectricityThreshold = 0.3f;

    [Range(0, 1)]
    public float HighElectricityThreshold = 1f;

    public bool HasElectricity => _electricityLevel.CurrentElectricity.Value > 0;

    public bool LowElectricity => _electricityLevel.CurrentElectricity.Value / _electricityLevel.maxElectricity <= LowElectricityThreshold;
    public bool HighElectricity => _electricityLevel.CurrentElectricity.Value / _electricityLevel.maxElectricity >= HighElectricityThreshold;

    public bool IsFree => DinamoCharger == null;

    // Роботы умирали с пустым зарядом рядом с динамо: крутить её было некогда из-за приказов
    public static bool IsBlackout => ActiveObjects<DinamoMachine>.All.All(m => m.LowElectricity);

    private ElectricityLevel _electricityLevel;
    private CommandTarget _commandTarget;

    [SerializeField]
    private SpriteRenderer _spriteRenderer;

    [SerializeField]
    private Sprite _fullSprite, _emptySprite;

    private void Awake() {
        _electricityLevel = GetComponent<ElectricityLevel>();
        _commandTarget = GetComponent<CommandTarget>();
    }

    private void Update() {
        UpdateElectricityLevelView();
    }

    public IEnumerable<(Transform point, RaceFlags races)> GetWorkplaces() {
        yield return (GetComponent<CommandTarget>().InteractPosition, RaceFlags.Both);
    }

    private void UpdateElectricityLevelView() {
        // _spriteRenderer.sprite = HasWater ? _fullSprite : _emptySprite;
    }

    public void DecreaseCharge() {
        _electricityLevel.ChangeElecticity(-ElectricityChange);
    }

    public void Charge() {
        _electricityLevel.ChangeElecticity(ElectricityChange);
    }

    public void PlayWorkAnimation() {
        _commandTarget.SetPerform(true);
    }

    public void PlayIdleAnimation() {
        _commandTarget.SetPerform(false);
    }

    private void OnEnable() {
        ActiveObjects<DinamoMachine>.Add(this);
    }

    private void OnDisable() {
        ActiveObjects<DinamoMachine>.Remove(this);
    }
}
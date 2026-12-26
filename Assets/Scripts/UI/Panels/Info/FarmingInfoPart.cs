using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Грядка: что посажено, что с ним происходит, насколько выросло и сколько осталось воды
public class FarmingInfoPart : MonoBehaviour {
    [SerializeField]
    private Image _plantIcon;

    [SerializeField]
    private TextMeshProUGUI _plantName, _status, _growthText, _waterText;

    [SerializeField]
    private Slider _growthSlider, _waterSlider;

    private FarmingPlot _plot;

    public void SetData(FarmingPlot plot) {
        _plot = plot;
        gameObject.SetActive(true);
        UpdateData();
    }

    public void Disable() {
        _plot = null;
        gameObject.SetActive(false);
    }

    // Растение растёт, пока панель открыта
    private void Update() {
        if (_plot != null) {
            UpdateData();
        }
    }

    private void UpdateData() {
        FarmingPlantConfig plant = _plot.PlantConfig;
        _plantIcon.gameObject.SetActive(plant != null);
        _growthSlider.gameObject.SetActive(plant != null);
        if (plant != null) {
            _plantIcon.sprite = plant.MainData.Icon;
            _plantName.SetLocalized(plant.MainData.Name);
            ShowBar(_growthSlider, _growthText, "рост {0}%", _plot.GrowingLevel / _plot.GrowThreshold);
        } else {
            _plantName.SetLocalized("ничего не посажено");
        }

        _status.SetLocalized(GetStatusKey(_plot.PlantState));
        ShowBar(_waterSlider, _waterText, "вода {0}%", _plot.WaterPercentage);
    }

    private static void ShowBar(Slider slider, TMP_Text text, string key, float value) {
        slider.value = Mathf.Clamp01(value);
        text.SetLocalized(key, Mathf.RoundToInt(slider.value * 100f));
    }

    private static string GetStatusKey(FarmingPlantState state) {
        return state switch {
            FarmingPlantState.WaitingForPlanting => "ждёт посадки",
            FarmingPlantState.WaitingForWater => "засыхает: нужен полив",
            FarmingPlantState.Growing => "растёт",
            FarmingPlantState.ReadyToHarvest => "созрело, можно собирать",
            _ => "выберите растение в меню фермы"
        };
    }
}

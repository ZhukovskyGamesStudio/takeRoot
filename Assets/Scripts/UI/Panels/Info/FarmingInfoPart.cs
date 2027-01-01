using Survival;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Грядка: что посажено, что с ним происходит, насколько выросло, сколько осталось воды и каково растению в этом месте
public class FarmingInfoPart : MonoBehaviour {
    [SerializeField]
    private Image _plantIcon;

    [SerializeField]
    private TextMeshProUGUI _plantName, _status, _growthText, _waterText, _healthText, _temperatureText, _lightText, _speedText;

    [SerializeField]
    private Slider _growthSlider, _waterSlider, _healthSlider;

    [SerializeField]
    private Image _temperatureIcon, _lightIcon, _speedIcon;

    private FarmingPlot _plot;

    private void Awake() {
        _temperatureIcon.gameObject.AddComponent<HintTarget>().Set("температура");
        _lightIcon.gameObject.AddComponent<HintTarget>().Set("освещённость");
        _speedIcon.gameObject.AddComponent<HintTarget>().Set("скорость роста");
    }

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

        _status.gameObject.SetActive(plant != null);
        _status.SetLocalized(_plot.GetStateKey());
        ShowBar(_waterSlider, _waterText, "вода {0}%", _plot.WaterPercentage);
        // Здоровому полоска ни к чему
        _healthSlider.gameObject.SetActive(_plot.IsAlive && _plot.Health < 0.995f);
        ShowBar(_healthSlider, _healthText, "здоровье {0}%", _plot.Health);

        PlantPlace place = _plot.Place;
        _temperatureText.text = place.Temperature.ToDegrees();
        _lightText.text = ToPercent(place.Light);
        _speedIcon.gameObject.SetActive(_plot.IsAlive);
        _speedText.gameObject.SetActive(_plot.IsAlive);
        _speedText.text = ToPercent(_plot.Speed);
    }

    private static string ToPercent(float share) => Mathf.RoundToInt(share * 100f) + " %";

    private static void ShowBar(Slider slider, TMP_Text text, string key, float value) {
        slider.value = Mathf.Clamp01(value);
        text.SetLocalized(key, Mathf.RoundToInt(slider.value * 100f));
    }
}

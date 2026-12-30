using TMPro;
using UniRx;
using UnityEngine;
using UnityEngine.UI;

public class DayStatusView : MonoBehaviour {
    [SerializeField]
    private Image _dayIconImage;

    [SerializeField]
    private TextMeshProUGUI _dayCounter, _timeUntilChange;

    [SerializeField]
    private Sprite _moonIcon, _dayIcon;

    public void SetData(IngameTimeData data, Survival.IWeatherService weather) {
        data.Day.Subscribe(SetCurrentCycle);
        data.CurrentDayPartType.Subscribe(SetDayIcon);
        data.TimeLeftToChange.Subscribe(_ => SetHour(weather.Hour)).AddTo(this);
        
        SetCurrentCycle(data.Day.Value);
        SetDayIcon(data.CurrentDayPartType.Value);
        SetHour(weather.Hour);
    }

    private void SetCurrentCycle(int day) {
        _dayCounter.text = day.ToString();
    }

    private void SetDayIcon(DayPartType day) {
        _dayIconImage.sprite = day == DayPartType.Daytime ? _moonIcon : _dayIcon;
    }
    
    // Час суток: в часах считают и прогноз, и отключения города, и мысли
    private void SetHour(float hour) {
        int tenMinutes = Mathf.FloorToInt(hour * 6f);
        _timeUntilChange.text = $"{tenMinutes / 6 % 24:00}:{tenMinutes % 6}0";
    }
}
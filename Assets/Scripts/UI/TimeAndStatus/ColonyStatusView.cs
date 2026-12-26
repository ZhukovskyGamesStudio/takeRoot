using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ColonyStatusView : MonoBehaviour {
    [SerializeField]
    private TextMeshProUGUI _settlersCountText, _maxStressText;

    [SerializeField]
    private Image _settlersCountIcon;

    [SerializeField]
    private Sprite _plantsIcon, _robotsIcon;

    public void SetRace(Race race) {
        _settlersCountIcon.sprite = race == Race.Robots ? _robotsIcon : _plantsIcon;
    }

    public void SetData(int settlersCount, int maxStress) {
        _settlersCountText.text = settlersCount.ToString();
        _maxStressText.text = $"{maxStress}%";
    }
}
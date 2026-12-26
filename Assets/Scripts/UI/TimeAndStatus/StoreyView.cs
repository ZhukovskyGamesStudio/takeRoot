using TMPro;
using UniRx;
using UnityEngine;
using UnityEngine.UI;

// Кнопка, которая показывает другой этаж. Без двухэтажных домов её нет
public class StoreyView : MonoBehaviour {
    [SerializeField]
    private Button _button;

    [SerializeField]
    private Image _icon;

    [SerializeField]
    private Sprite _upIcon, _downIcon;

    [SerializeField]
    private TextMeshProUGUI _text;

    public void Init(IStoreySwitchService storeys) {
        gameObject.SetActive(storeys.CanSwitch);
        _button.onClick.AddListener(storeys.Switch);
        storeys.IsUpperShown.Subscribe(OnStoreyChanged).AddTo(this);
    }

    private void OnStoreyChanged(bool isUpper) {
        _icon.sprite = isUpper ? _downIcon : _upIcon;
        _text.SetLocalized(isUpper ? "первый этаж (f)" : "второй этаж (f)");
    }
}

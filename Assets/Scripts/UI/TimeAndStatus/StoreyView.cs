using TMPro;
using UniRx;
using UnityEngine;
using UnityEngine.UI;

// Кнопка, которая показывает следующий этаж. Без высоких домов её нет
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
        storeys.Storey.Subscribe(OnStoreyChanged).AddTo(this);
    }

    private void OnStoreyChanged(int storey) {
        bool isLast = storey == Storeys.Count - 1;
        _icon.sprite = isLast ? _downIcon : _upIcon;
        if (Storeys.Count == 2) {
            _text.SetLocalized(isLast ? "первый этаж (f)" : "второй этаж (f)");
        } else {
            _text.text = $"этаж {storey + 1} из {Storeys.Count} (f)";
        }
    }
}

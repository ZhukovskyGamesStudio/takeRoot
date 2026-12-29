using TMPro;
using UniRx;
using UnityEngine;
using UnityEngine.UI;

// Кнопка, которая показывает следующий этаж. Без высоких домов и подвалов её нет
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
        int next = Storeys.GetNext(storey);
        _icon.sprite = next < storey ? _downIcon : _upIcon;
        if (Storeys.Count <= 2) {
            // Этажей мало: кнопка называет тот, который покажет
            _text.SetLocalized(next switch { Storeys.Basement => "подвал (f)", 0 => "первый этаж (f)", _ => "второй этаж (f)" });
        } else if (storey == Storeys.Basement) {
            _text.SetLocalized("подвал (f)");
        } else {
            _text.SetLocalized("этаж {0} из {1} (f)", storey + 1, Storeys.Count);
        }
    }
}

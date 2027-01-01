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

    [SerializeField]
    private Survival.HintTarget _hint;

    public void Init(IStoreySwitchService storeys) {
        gameObject.SetActive(storeys.CanSwitch);
        _button.onClick.AddListener(storeys.Switch);
        storeys.Storey.Subscribe(OnStoreyChanged).AddTo(this);
    }

    private void OnStoreyChanged(int storey) {
        int next = Storeys.GetNext(storey);
        _icon.sprite = next < storey ? _downIcon : _upIcon;
        _text.text = storey == Storeys.Basement ? $"{Storeys.Basement} (F)" : $"{storey + 1}/{Storeys.Count} (F)";
        _hint.Set(next switch { Storeys.Basement => "подвал (f)", 0 => "первый этаж (f)", 1 => "второй этаж (f)", _ => Phrase.Of("этаж {0} из {1} (f)", next + 1, Storeys.Count) });
    }
}

using System.Linq;
using TMPro;
using UnityEngine;

// Держит ключ текста и обновляет его при смене языка
[RequireComponent(typeof(TMP_Text))]
public class LocalizedText : MonoBehaviour {
    private TMP_Text _text;
    private string _key;
    private object[] _args;
    private bool _hasKey;

    private void Awake() {
        // У статичных надписей ключ — текст, записанный в префабе
        if (!_hasKey) {
            Init(GetComponent<TMP_Text>().text, null);
        }

        Localization.OnLanguageChanged += Refresh;
        Refresh();
    }

    private void OnDestroy() {
        Localization.OnLanguageChanged -= Refresh;
    }

    public void Set(string key, params object[] args) {
        if (_hasKey && _key == key && HasSameArgs(args)) {
            return;
        }

        Init(key, args);
        Refresh();
    }

    private void Init(string key, object[] args) {
        _text = GetComponent<TMP_Text>();
        _key = key;
        _args = args;
        _hasKey = true;
    }

    private bool HasSameArgs(object[] args) {
        return (_args ?? new object[0]).SequenceEqual(args ?? new object[0]);
    }

    private void Refresh() {
        _text.text = Localization.Get(_key, _args);
    }
}

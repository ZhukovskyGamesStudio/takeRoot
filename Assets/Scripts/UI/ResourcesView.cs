using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

public class ResourcesView : MonoBehaviour {
    [SerializeField]
    private int _maxVisibleResources = 10;

    [SerializeField]
    private Button _upButton, _downButton;

    [SerializeField]
    private ResourceLineView _resorceLinePrefab;

    [SerializeField]
    private Transform _resourcesContainer;

    private const int ScrollStep = 3;
    private List<ResourceLineView> _resourceLines;
    private int _firstShown;

    private void InitEmptyLines() {
        _resourceLines = new List<ResourceLineView>();
        for (int i = 0; i < _maxVisibleResources; i++) {
            ResourceLineView line = Instantiate(_resorceLinePrefab, _resourcesContainer);
            _resourceLines.Add(line);
            line.gameObject.SetActive(false);
        }
        _upButton.gameObject.SetActive(false);
        _downButton.gameObject.SetActive(false);
        _upButton.onClick.AddListener(() => _firstShown -= ScrollStep);
        _downButton.onClick.AddListener(() => _firstShown += ScrollStep);
    }

    public void SetData(Dictionary<ResourceType, int> dictionary) {
        if (_resourceLines == null) {
            InitEmptyLines();
        }

        int last = Mathf.Max(0, dictionary.Count - _maxVisibleResources);
        _firstShown = Mathf.Clamp(_firstShown, 0, last);
        SetActive(_upButton, _firstShown > 0);
        SetActive(_downButton, _firstShown < last);
        int curShown = Mathf.Min(dictionary.Count, _maxVisibleResources);
        // Выключать и включать строки каждый кадр нельзя: канвас перестраивался бы целиком
        for (int i = curShown; i < _resourceLines!.Count; i++) {
            _resourceLines[i].gameObject.SetActive(false);
        }

        for (int i = 0; i < curShown; i++) {
            ResourceLineView line = _resourceLines[i];
            ResourceType type = dictionary.Keys.ElementAt(_firstShown + i);
            int amount = dictionary.Values.ElementAt(_firstShown + i);
            line.gameObject.SetActive(true);
            line.SetData(type, amount);
        }
    }

    private static void SetActive(Button button, bool isActive) {
        if (button.gameObject.activeSelf != isActive) {
            button.gameObject.SetActive(isActive);
        }
    }
}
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

    private List<ResourceLineView> _resourceLines;

    private void InitEmptyLines() {
        _resourceLines = new List<ResourceLineView>();
        for (int i = 0; i < _maxVisibleResources; i++) {
            ResourceLineView line = Instantiate(_resorceLinePrefab, _resourcesContainer);
            _resourceLines.Add(line);
            line.gameObject.SetActive(false);
        }
        _upButton.gameObject.SetActive(false);
        _downButton.gameObject.SetActive(false);
    }

    public void SetData(Dictionary<ResourceType, int> dictionary) {
        if (_resourceLines == null) {
            InitEmptyLines();
        }

        bool isTooLong = dictionary.Count >= _maxVisibleResources;
        _upButton.gameObject.SetActive(isTooLong);
        _downButton.gameObject.SetActive(isTooLong);
        int curShown = Mathf.Min(dictionary.Count, _maxVisibleResources);
        // Выключать и включать строки каждый кадр нельзя: канвас перестраивался бы целиком
        for (int i = curShown; i < _resourceLines!.Count; i++) {
            _resourceLines[i].gameObject.SetActive(false);
        }

        for (int i = 0; i < curShown; i++) {
            ResourceLineView line = _resourceLines[i];
            ResourceType type = dictionary.Keys.ElementAt(i);
            int amount = dictionary.Values.ElementAt(i);
            line.gameObject.SetActive(true);
            line.SetData(type, amount);
        }
    }

    //TODO add working up and down buttons
}
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ProgressInfoPart : MonoBehaviour {
    [SerializeField]
    private TextMeshProUGUI _titleText, _progressText;

    [SerializeField]
    private Slider _progressSlider;

    private ProgressData _progressData;
    
    public void SetData(ProgressData data) {
        gameObject.SetActive(true);
        _progressData = data;
    }

    private void UpdateData() {
        _titleText.gameObject.SetActive(_progressData.InfoViewEnabled);
        _progressSlider.gameObject.SetActive(_progressData.InfoViewEnabled);
        if (!_progressData.InfoViewEnabled) {
            return;
        }
        
        _progressSlider.value = (float)_progressData.Progress.Value / _progressData.Needed;
        _titleText.SetLocalized(_progressData.Title);
        _progressText.text = $"{_progressData.Progress}/{_progressData.Needed}";
    }

    private void FixedUpdate() {
        UpdateData();
    }

    public void Disable() {
        gameObject.SetActive(false);
    }
}

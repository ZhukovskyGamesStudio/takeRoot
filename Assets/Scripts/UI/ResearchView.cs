using System.Collections.Generic;
using Survival;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ResearchView : MonoBehaviour {
    private const float RewardSize = 64f;
    private static readonly Color LockedReward = new(0.3f, 0.32f, 0.25f, 0.85f);

    [SerializeField]
    private AYellowpaper.SerializedCollections.SerializedDictionary<Graphic, Color> _startedColors, _inProcessColors, _completedColors, _lockedColors;

    private AYellowpaper.SerializedCollections.SerializedDictionary<Graphic, Color> _defaultColors = new();

    [SerializeField]
    private Image _bg;

    [SerializeField]
    private Sprite _startedBg, _inProcessBg, _completedBg;

    [SerializeField]
    private TextMeshProUGUI _titleText, _progressText;

    [SerializeField]
    private Button _researchButton;

    [SerializeField]
    private Slider _progressSlider;

    // Светлая рамка у того, что можно изучать прямо сейчас
    [SerializeField]
    private Outline _availableOutline;

    [SerializeField]
    private Transform _rewardsContainer;

    [field: SerializeField]
    public Research Id { get; private set; }

    private ResearchData _data;
    private Sprite _defaultBg;
    private readonly List<Image> _rewards = new();

    // Узлы, которых нет в префабе панели, копируются с готового
    public void SetId(Research id) {
        Id = id;
        name = id.ToString();
    }

    public void InitData(ResearchData data, ResearchPanelView panelView) {
        _data = data;
        _defaultBg = _bg.sprite;

        _titleText.SetLocalized(data.DisplayName);
        if (data.IsDisabled) {
            _researchButton.interactable = false;
        }
        
        _researchButton.onClick.AddListener(() => panelView.SelectResearch(_data));

        foreach (KeyValuePair<Graphic, Color> pair in _lockedColors) {
            _defaultColors[pair.Key] = pair.Key.color;
        }

        foreach (SpriteAndName reward in data.Rewards) {
            // Сетка растягивает свои ячейки, поэтому рисунок лежит внутри ячейки
            RectTransform cell = new GameObject("Reward", typeof(RectTransform)).GetComponent<RectTransform>();
            cell.SetParent(_rewardsContainer, false);
            Image image = new GameObject("Icon").AddComponent<Image>();
            image.transform.SetParent(cell, false);
            image.SetPixelIcon(reward.Sprite, RewardSize);
            _rewards.Add(image);
        }
    }

    public void UpdateData(int progress, bool inProcess) {
        bool isCompleted = progress == _data.Price, isLocked = !isCompleted && !_data.Researchable;
        _progressSlider.value = (float)progress / _data.Price;
        _availableOutline.enabled = !isCompleted && !isLocked;
        _rewards.ForEach(r => r.color = isLocked ? LockedReward : Color.white);

        if (isCompleted) {
            Show(_completedColors, _completedBg, "изучено");
        } else if (isLocked) {
            Show(_lockedColors, _defaultBg, "закрыто");
        } else if (inProcess) {
            Show(_inProcessColors, _inProcessBg, "идёт {0}/{1}", progress, _data.Price);
        } else if (progress > 0) {
            Show(_startedColors, _startedBg, "начато {0}/{1}", progress, _data.Price);
        } else {
            Show(_defaultColors, _defaultBg, "изучить: {0}", _data.Price);
        }
    }

    private void Show(AYellowpaper.SerializedCollections.SerializedDictionary<Graphic, Color> colors, Sprite bg, string state, params object[] values) {
        ApplyColors(colors);
        _bg.sprite = bg;
        _progressText.SetLocalized(state, values);
    }

    private void ApplyColors(AYellowpaper.SerializedCollections.SerializedDictionary<Graphic, Color> colors) {
        foreach (KeyValuePair<Graphic, Color> pair in colors) {
            pair.Key.color = pair.Value;
        }
    }
}
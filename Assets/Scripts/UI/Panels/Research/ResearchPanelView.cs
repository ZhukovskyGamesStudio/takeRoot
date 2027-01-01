using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ResearchPanelView : MonoBehaviour {
    [SerializeField]
    private List<ResearchView> _researches;

    [SerializeField]
    private TextMeshProUGUI _titleText, _descriptionText, _progressText, _selectedText, _researchButtonText;

    [SerializeField]
    private List<LayoutGroup> _layoutGroups;

    [SerializeField]
    private GameObject _selectedPanel;

    [SerializeField]
    private Slider _progressSlider;

    [SerializeField]
    private Button _researchButton;

    [SerializeField]
    private ResearchReward _rewardPrefab;

    [SerializeField]
    private ResearchRequirement _requirementPrefab;
    
    [SerializeField]
    private Transform _rewardsContainer, _requirementsContainer;
    
    [SerializeField]
    private ScrollRect _treeScroll;

    private ResearchSaveData _saveData;
    private ResearchViewPresenter _presenter;

    private ResearchData _selectedResearch;
    
    public void InitData(Dictionary<Research, ResearchData> researches, ResearchSaveData saveData, ResearchViewPresenter presenter) {
        _saveData = saveData;
        _presenter = presenter;
        
        _researches = new ResearchTreeBuilder(_treeScroll.content, _titleText.font).Build(_researches, researches.Values);
        foreach (ResearchView research in _researches) {
            research.InitData(researches[research.Id], this);
        }
    }

    // Сразу видно, что изучать: идущее исследование или первое доступное, лучше из своей ветки
    private void OnEnable() {
        if (_presenter != null && _presenter.GetSuggested() is { } research && research != Research.None) {
            ShowResearch(research);
        }
    }

    private void FixedUpdate() {
        UpdateData();
    }

    private void UpdateData() {
        foreach (ResearchView research in _researches) {
            research.UpdateData(_saveData.ResearchProgress[research.Id], _saveData.CurrentResearch == research.Id);
        }

        if (_selectedResearch != null) {
            bool researchCompleted = _saveData.ResearchProgress[_selectedResearch.Id] == _selectedResearch.Price;
            bool isCurrent = _saveData.CurrentResearch == _selectedResearch.Id;
            _researchButton.interactable = !researchCompleted && !isCurrent && _selectedResearch.Researchable;
            _researchButtonText.SetLocalized(researchCompleted ? "изучено" : isCurrent ? "изучается" : _selectedResearch.Researchable ? "изучить" : "закрыто");
        }
        
        if (_saveData.CurrentResearch != Research.None) UpdateCurrentResearchData();
        else {
            _progressSlider.gameObject.SetActive(false);
            _selectedText.SetLocalized("Не выбрана");
        }
    }

    private void UpdateCurrentResearchData() {
        _progressSlider.gameObject.SetActive(true);
        ResearchData selectedResearchData = _presenter.GetResearchData(_saveData.CurrentResearch);
        
        int progress = _saveData.ResearchProgress[_saveData.CurrentResearch];
        int price = selectedResearchData.Price;
        
        _progressText.text = $"{progress}/{price}";
        _progressSlider.value = (float)progress / price;

        _selectedText.SetLocalized(selectedResearchData.DisplayName);
    }

    public void SelectResearch(ResearchData research) {
        _selectedResearch = research;
        _selectedPanel.SetActive(true);

        _titleText.SetLocalized(research.DisplayName);
        _descriptionText.SetLocalized(research.Description);
        _descriptionText.gameObject.SetActive(!string.IsNullOrEmpty(research.Description));

        ClearContainer(_rewardsContainer);
        ClearContainer(_requirementsContainer);
        
        foreach (SpriteAndName reward in research.Rewards) {
            ResearchReward newReward = Instantiate(_rewardPrefab, _rewardsContainer);
            newReward.Init(reward);
        }
        if (research.Rewards.Count == 0) {
            Instantiate(_rewardPrefab, _rewardsContainer).Init(null);
        }

        foreach (Research requirement in research.Requirements) {
            ResearchRequirement newReq = Instantiate(_requirementPrefab, _requirementsContainer);
            ResearchData researchData = _presenter.GetResearchData(requirement);
            newReq.Init(researchData.DisplayName, _saveData.ResearchProgress[requirement] == researchData.Price);
        }
        // Очки изучения дают только за столом, а он строится
        Instantiate(_requirementPrefab, _requirementsContainer).Init("стол исследований", _presenter.HasStation);
        
        UpdateLayoutGroups();
    }

    public void UnselectResearch() {
        _selectedResearch = null;
        _selectedPanel.SetActive(false);
    }
    
    public void StartResearch() {
        if (_selectedResearch == null) return;
        
        _presenter.SelectResearch(_selectedResearch.Id);
    }

    // Выделить исследование и поставить его по центру дерева
    public void ShowResearch(Research id) {
        ResearchView view = _researches.Find(r => r.Id == id);
        if (view == null) {
            return;
        }

        SelectResearch(_presenter.GetResearchData(id));
        Canvas.ForceUpdateCanvases();
        CenterOn((RectTransform)view.transform);
    }

    private void CenterOn(RectTransform target) {
        RectTransform content = _treeScroll.content;
        Vector2 viewSize = _treeScroll.viewport.rect.size;
        Vector2 hidden = Vector2.Max(content.rect.size - viewSize, Vector2.zero);
        Vector2 point = content.InverseTransformPoint(target.TransformPoint(target.rect.center));

        // Начало координат дерева — его левый верхний угол
        _treeScroll.StopMovement();
        content.anchoredPosition = new Vector2(
            Mathf.Clamp(viewSize.x / 2 - point.x, -hidden.x, 0),
            Mathf.Clamp(-viewSize.y / 2 - point.y, 0, hidden.y));
    }

    // Destroy срабатывает только в конце кадра, поэтому старые строки отцепляем: иначе лейаут посчитает и их
    private static void ClearContainer(Transform container) {
        for (int i = container.childCount - 1; i >= 0; i--) {
            Transform child = container.GetChild(i);
            child.SetParent(null);
            Destroy(child.gameObject);
        }
    }

    private void UpdateLayoutGroups() {
        foreach (LayoutGroup group in _layoutGroups) {
            LayoutRebuilder.ForceRebuildLayoutImmediate(group.transform as RectTransform);
        }
    }
}
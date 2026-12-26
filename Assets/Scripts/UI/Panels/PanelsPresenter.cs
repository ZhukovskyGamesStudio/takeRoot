using System;
using System.Collections.Generic;
using UniRx;
using UnityEngine;
using UnityEngine.UI;

public class PanelsPresenter : IDisposable {
	private readonly PanelTogglesView _togglesView;
	private readonly PanelsView _panelsView;
	private readonly INetworkService _networkService;
	private readonly IResearchService _researches;
	private readonly ISelectionService _selection;
	private readonly BuildingsPanelView _buildingsPanelView;
	private readonly ResearchPanelView _researchPanelView;
	private readonly IDisposable _raceSubscription;

	public PanelsPresenter(PanelTogglesView togglesView, PanelsView panelsView, ISelectionService selectionService, INetworkService networkService, IResearchService researches,
		BuildingsPanelView buildingsPanelView, ResearchPanelView researchPanelView) {
		_togglesView = togglesView;
		_panelsView = panelsView;
		_networkService = networkService;
		_researches = researches;
		_selection = selectionService;
		_buildingsPanelView = buildingsPanelView;
		_researchPanelView = researchPanelView;
		_buildingsPanelView.OnShowResearch += ShowResearch;
		foreach (KeyValuePair<PanelType, Toggle> kvp in _togglesView.Toggles) {
			if (panelsView.Panels.TryGetValue(kvp.Key, out GameObject panel)) {
				PanelType panelType = kvp.Key;
				kvp.Value.onValueChanged.AddListener(isOn => SetActivePanel(panel, panelType, isOn));
			}
		}

		_researches.OnResearchFinished += UpdatePanels;
		UpdatePanels();
		_raceSubscription = _networkService.MyRace.Skip(1).Subscribe(_ => OnPlayerSwitched());
		selectionService.SelectedReactive.Subscribe(_ => CloseAllPanels());
		CloseAllPanels();
	}

	private void SetActivePanel(GameObject panel, PanelType type, bool isActive) {
		if(isActive) {
			CloseAllPanelsExcept(type);
			_selection.Unselect();
			panel.SetActive(true);
		}
		else panel.SetActive(false);
	}

	private void CloseAllPanelsExcept(PanelType type) {
		foreach (KeyValuePair<PanelType, Toggle> kvp in _togglesView.Toggles) {
			if (kvp.Key == type) continue;
			kvp.Value.isOn = false;
		}
	}
	
	public void CloseAllPanels() {
		foreach (KeyValuePair<PanelType, Toggle> kvp in _togglesView.Toggles) {
			kvp.Value.isOn = false;
		}
	}

	private void OnPlayerSwitched() {
		CloseAllPanels();
		UpdatePanels();
	}

	public void CloseAllIfNoneSelected(Selectable selectable) {
		if (selectable == null) {
			CloseAllPanels();
		}
	}

	public void UpdatePanels() {
		foreach (KeyValuePair<PanelType, Toggle> kvp in _togglesView.Toggles) {
			if (_panelsView.Panels.TryGetValue(kvp.Key, out GameObject panel)) {
				var toggle = _togglesView.ToggleData[kvp.Key];
				if ((toggle.ResearchRequirement == Research.None ||
				     _researches.IsResearched(toggle.ResearchRequirement)) && (toggle.RaceRequirement == Race.Both || _networkService.MyRace.Value == toggle.RaceRequirement))
					kvp.Value.gameObject.SetActive(true);
				else
					kvp.Value.gameObject.SetActive(false);
			}
		}
	}
    
	private void ShowResearch(Research research) {
		_togglesView.Toggles[PanelType.Research].isOn = true;
		_researchPanelView.ShowResearch(research);
	}

	public void Dispose() {
		_buildingsPanelView.OnShowResearch -= ShowResearch;
		_raceSubscription.Dispose();
	}
}
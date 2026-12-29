using System;
using UniRx;
using UnityEngine;

namespace Settlers.UI.Commands {
	public class TacticalPresenter : IDisposable {
		private const string CONTROL_TEXT = "управлять\n(space)";
		private const string REGULAR_TEXT = "к делам\n(space)";

		private readonly TacticalView _tacticalView;
		private readonly ISelectionService _selection;
		private readonly ITacticalService _tacticalService;
		private readonly INetworkService _network;
		private readonly IExplorationService _exploration;
		private readonly IHouseSwitchService _switches;
		private readonly IDisposable _selectionSubscription;

		public TacticalPresenter(TacticalView tacticalView, ISelectionService selection, ITacticalService tacticalService, INetworkService network,
			IExplorationService exploration, IHouseSwitchService switches) {
			_tacticalView = tacticalView;
			_selection = selection;
			_tacticalService = tacticalService;
			_network = network;
			_exploration = exploration;
			_switches = switches;
			_exploration.OnOrderRefused += ShowRefusal;
			_switches.OnOrderRefused += ShowRefusal;
			_tacticalView.Init(OnChange);
			_tacticalView.TacticalDescription.SetLocalized(_tacticalView.TacticalDescription.text);
			_selectionSubscription = _selection.SelectedReactive.Subscribe(_ => OnSelectionChange());
			_tacticalService.OnTacticalChanged += SwitchMode;
			_tacticalService.OnOrderGiven += ShowOrderMarker;
		}

		private void ShowOrderMarker(Vector2 position, bool isAccepted) {
			_tacticalView.ShowOrderMarker(position, isAccepted);
		}

		private void ShowRefusal(Vector2Int cell) {
			ShowOrderMarker(cell, false);
		}

		private void SwitchMode() {
			_tacticalView.TacticalToggle.isOn = !_tacticalView.TacticalToggle.isOn;
		}

		private void OnChange(bool isOn) {
			_tacticalService.SetTacticalForSelectedSettlers(isOn);
			SetTacticalElements(isOn);
		}

		private void OnSelectionChange() {
			bool isMySettler = _selection.SelectedReactive.Value is SettlerSelectable selectable && selectable.Settler.Race == _network.MyRace.Value;
			_tacticalView.TacticalContainer.SetActive(isMySettler);
			if (isMySettler) {
				SetTacticalElements(((SettlerSelectable)_selection.SelectedReactive.Value).Settler.Data.tactical.IsTactical);
			}
		}

		private void SetTacticalElements(bool isTactical) {
			_tacticalView.TacticalToggle.SetIsOnWithoutNotify(isTactical);
			_tacticalView.TacticalDescription.gameObject.SetActive(isTactical);
			_tacticalView.TacticalIcon.gameObject.SetActive(!isTactical);
			_tacticalView.RegularIcon.gameObject.SetActive(isTactical);
			_tacticalView.TacticalText.SetLocalized(isTactical ? REGULAR_TEXT : CONTROL_TEXT);
		}

		public void Dispose() {
			_selectionSubscription.Dispose();
			_tacticalService.OnTacticalChanged -= SwitchMode;
			_tacticalService.OnOrderGiven -= ShowOrderMarker;
			_exploration.OnOrderRefused -= ShowRefusal;
			_switches.OnOrderRefused -= ShowRefusal;
		}
	}
}

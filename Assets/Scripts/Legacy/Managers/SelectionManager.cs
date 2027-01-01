using System;
using UnityEngine;
[Obsolete]
public class SelectionManager : MonoBehaviour {
    [SerializeField]
    private CommandsPanel _commandsPanel;

    [SerializeField]
    private bool _autoOpenInfoPanel;

    public Interactable Interactable { get; private set; }
    public ISelectable TacticalInteractable { get; private set; }

    private void Awake() {
        ObsoleteCoreEntryPoint.SelectionManager = this;
    }

    public void SetSelected(Interactable obj) {
        Interactable = obj;
    }

    public void TryClearSelected(Interactable obj) {
        if (Interactable == obj) {
            Interactable = null;
        }
    }

    public void SetTacticalSelected(ISelectable obj) {
        TacticalInteractable = obj;
    }

    public void TryClearTacticalSelected(ISelectable obj) {
        if (TacticalInteractable == obj) {
            TacticalInteractable = null;
        }
    }
}
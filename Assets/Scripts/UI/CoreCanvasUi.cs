using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class CoreCanvasUi : NetworkBehaviour {
    [SerializeField]
    private InfoPanelView _infoPanel;

    [SerializeField]
    private SettlerInfoPanel _settlerPanel;

    [SerializeField]
    private Toggle _infoToggle;

    [field: SerializeField]
    public AvatarsView AvatarsView { get; private set; }

    [field: SerializeField]
    public ResearchPanelView ResearchPanelView { get; private set; }
    
    [field: SerializeField]
    public FarmingPanelView FarmingPanelView { get; private set; }

    [field: SerializeField]
    public PanelsView PanelsView { get; private set; }

    [field: SerializeField]
    public PanelTogglesView PanelTogglesView { get; private set; }

    [field: SerializeField]
    public ResourcesView ResourcesView { get; private set; }
    
    [field: SerializeField]
    public OverlaysView OverlaysView { get; private set; }
    [field: SerializeField]
    public NotificationsView NotificationsView { get; private set; }

    [SerializeField]
    private RectTransform _selection;

    private Vector3 _selectionStartWorldPos;

    public void InitRace(Race race) {
        SetRace(race);
    }

    private void SetRace(Race race) {
        IHasRaceVariant[] variableChildren = transform.GetComponentsInChildren<IHasRaceVariant>();
        foreach (IHasRaceVariant variable in variableChildren) {
            variable.SetVariant(race);
        }
    }

    private void Update() {
        UpdateSelection();
    }

    private void UpdateSelection() {
        if (Input.GetMouseButtonDown(0) && !EventSystem.current.IsPointerOverGameObject()) {
            _selectionStartWorldPos = Camera.main!.ScreenToWorldPoint(Input.mousePosition);
            _selection.gameObject.SetActive(true);
        }

        if (!_selection.gameObject.activeSelf) {
            return;
        }

        if (Input.GetMouseButton(0)) {
            // Начало хранится в мире, чтобы рамка не съезжала при движении и зуме камеры
            DrawSelection(Camera.main!.WorldToScreenPoint(_selectionStartWorldPos), Input.mousePosition);
        } else {
            _selection.gameObject.SetActive(false);
        }
    }

    // Канвас масштабируется, поэтому пиксели экрана нужно переводить в его локальные координаты
    private void DrawSelection(Vector2 startScreenPos, Vector2 endScreenPos) {
        RectTransform parent = (RectTransform)_selection.parent;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, startScreenPos, null, out Vector2 start);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, endScreenPos, null, out Vector2 end);

        _selection.pivot = Vector2.zero;
        _selection.localPosition = Vector2.Min(start, end);
        _selection.sizeDelta = Vector2.Max(start, end) - Vector2.Min(start, end);
    }

    [Obsolete]
    public void OpenInfoPanel(ISelectable selectable) {
       /*
        CloseInfoPanel();
        _infoToggle.isOn = true;

        if (selectable.GetGameObject().TryGetComponent(out CraftingStationable craftingStationable)) {
            _infoPanel.Init(craftingStationable);
            return;
        }

        _infoPanel.Init(selectable.GetInfoData());*/
    }

    public void CloseInfoPanel() {
        _settlerPanel.gameObject.SetActive(false);
        _infoPanel.gameObject.SetActive(false);
        _infoToggle.isOn = false;
    }

    public void ExitCore() {
        CursorManager.ChangeCursor(CursorType.Normal);
        NetworkManager.Singleton.Shutdown();
        Time.timeScale = 1f;
        UnityEngine.SceneManagement.SceneManager.LoadScene("MenuScene");
    }
}
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

public class InputService : IInputService, IUpdatable, IDisposable {
    private readonly IUpdateService _updateService;
    public Camera CameraMain => Camera.main != null ? Camera.main : null;

    private const float MinVisibleAlpha = 0.05f;

    private readonly List<RaycastResult> _uiHits = new();
    private bool _isSelectionStarted;
    private Vector2 _startPos;

    public InputService(IUpdateService updateService) {
        _updateService = updateService;
        _updateService.Register(this);
    }

    public bool GetMouseButtonDown(MouseButton mouseButton) {
        bool res = Input.GetMouseButtonDown((int)mouseButton) && !IsPointerOverUi();
        if (res && mouseButton == MouseButton.Left) {
            _isSelectionStarted = true;
            _startPos = GetWorldMousePosition();
        }

        return res;
    }

    public bool GetMouseButtonUp(MouseButton mouseButton) {
        bool res = Input.GetMouseButtonUp((int)mouseButton) && !IsPointerOverUi();
        return res;
    }

    public Action<Rect> OnSelectionEnd { get; set; }
    public Rect? CurrentSelection => _isSelectionStarted ? GetSelectedArea() : null;

    public bool IsPointerOverUi() {
        return IsUiAt(Input.mousePosition);
    }

    private bool IsUiAt(Vector2 screenPosition) {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null) {
            return false;
        }

        _uiHits.Clear();
        eventSystem.RaycastAll(new PointerEventData(eventSystem) { position = screenPosition }, _uiHits);
        return _uiHits.Any(hit => IsBlocking(hit.gameObject));
    }

    private static bool IsBlocking(GameObject element) {
        if (ExecuteEvents.GetEventHandler<IPointerClickHandler>(element) != null || ExecuteEvents.GetEventHandler<IDragHandler>(element) is { } handler &&
            handler.GetComponent<Scrollbar>() != null) {
            return true;
        }

        bool isHiddenMask = element.TryGetComponent(out Mask mask) && !mask.showMaskGraphic;
        return !isHiddenMask && element.TryGetComponent(out Image image) && image.color.a * image.canvasRenderer.GetInheritedAlpha() > MinVisibleAlpha;
    }

    public Vector2 GetScreenMousePosition() {
        return CameraMain ? (Vector2)UnityEngine.Input.mousePosition : Vector2.zero;
    }

    public Vector2 GetWorldMousePosition() {
        if (CameraMain == null) {
            return Vector2.zero;
        }

        Vector3 screenPosition = new(Input.mousePosition.x, Input.mousePosition.y, CameraMain.nearClipPlane);
        Vector3 worldPos = CameraMain.ScreenToWorldPoint(screenPosition);

        return new Vector2(worldPos.x, worldPos.y);
    }

    public bool GetKeyDown(KeyCode keyCode) {
        return Input.GetKeyDown(keyCode) && (keyCode == KeyCode.Escape || !IsTyping());
    }

    // Буквы, набранные в поле ввода, не горячие клавиши
    private static bool IsTyping() {
        GameObject selected = EventSystem.current == null ? null : EventSystem.current.currentSelectedGameObject;
        return selected != null && selected.TryGetComponent(out TMP_InputField field) && field.isFocused;
    }

    public void Update() {
        if (GetMouseButtonDown(MouseButton.Left)) {
            _isSelectionStarted = true;
        }

        if (_isSelectionStarted && Input.GetMouseButtonUp((int)MouseButton.Left)) {
            _isSelectionStarted = false;
            OnSelectionEnd?.Invoke(GetSelectedArea());
        }
    }

    private Rect GetSelectedArea() {
        Vector2 endPos = GetWorldMousePosition();
        return new Rect(Vector2.Min(_startPos, endPos), Vector2.Max(_startPos, endPos) - Vector2.Min(_startPos, endPos));
    }

    public void Dispose() {
        _updateService.Unregister(this);
    }
}
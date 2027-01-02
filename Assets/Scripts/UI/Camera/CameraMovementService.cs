using System;
using LevelGeneration;
using UniRx;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public class CameraMovementService : ICameraMovementService, IUpdatable, IDisposable {
    private readonly CameraMovementConfig _config;

    private Transform _cameraTransform;

    private Vector2 _currentPosition;
    private bool _isDragging;
    private Camera _main;

    private Vector2 _startPosition;
    private float _targetZoom;
    private Vector2 _zoomScreenPoint;
    private readonly IUpdateService _updateService;
    private readonly ReactiveProperty<bool> _isFar = new(false);

    private readonly ReactiveProperty<int> _storey = new(0);
    private LowerStoreyView _lowerStorey;
    private StoreyFade _fade;

    public IReadOnlyReactiveProperty<bool> IsFar => _isFar;
    public IReadOnlyReactiveProperty<int> Storey => _storey;

    public CameraMovementService(IConfigsProvider configProvider, IUpdateService updateService) {
        _config = configProvider.Get<CameraMovementConfig>();
        _updateService = updateService;
        _updateService.Register(this);
    }

    private void FindMainCamera() {
        _main = Camera.main;
        _cameraTransform = _main!.transform;
        _targetZoom = _main.orthographicSize;
    }

    public Vector2 Position {
        get {
            if (_main == null) {
                FindMainCamera();
            }

            return _cameraTransform.position;
        }
    }

    public void CenterOn(Vector2 position) {
        if (_main == null) {
            FindMainCamera();
        }

        SetStorey(Storeys.GetStorey(position.y));
        _cameraTransform.position = new Vector3(position.x, position.y, _cameraTransform.position.z);
        ClampCameraPosition();
    }

    // Дом при этом остаётся на том же месте экрана
    public void ShowStorey(int storey) {
        if (_main == null) {
            FindMainCamera();
        }

        if (_storey.Value == storey) {
            return;
        }

        if (_fade == null) {
            _fade = StoreyFade.Create(_main, _config.LowerStoreyMaterial);
        }

        Vector2 shift = Storeys.GetViewShift(storey) - Storeys.GetViewShift(_storey.Value);
        _fade.Play(shift, storey > _storey.Value);
        _cameraTransform.position += (Vector3)shift;
        SetStorey(storey);
        ClampCameraPosition();
    }

    private void SetStorey(int storey) {
        _storey.Value = storey;
        if (storey > 0 && _lowerStorey == null) {
            _lowerStorey = LowerStoreyView.Create(_main, _config.LowerStoreyMaterial);
        }

        if (_lowerStorey != null) {
            _lowerStorey.Storey = storey;
            _lowerStorey.gameObject.SetActive(storey > 0);
        }
    }

    public void Update() {
        if (_main == null) {
            FindMainCamera();
        }

        if (Mouse.current == null) {
            return;
        }

        if (_config.IsDragMoving) {
            TryDragCameraWithMouse();
        }

        if (!_isDragging && _config.IsEdgeMoving) {
            TryMoveCameraNearScreenEdge();
        }

        HandleZoom();

        ClampCameraPosition();
    }

    private void OnDrawGizmos() {
        if (_config == null) {
            return;
        }

        Gizmos.color = Color.white;
        Gizmos.DrawWireCube(new Vector3(_config.CameraBounds.center.x, _config.CameraBounds.center.y, 0),
            new Vector3(_config.CameraBounds.width, _config.CameraBounds.height, 0));
    }

    private void TryMoveCameraNearScreenEdge() {
        Vector3 cameraMovement = Vector3.zero;
        Vector3 mousePosition = Input.mousePosition;

        if (mousePosition.x <= _config.EdgeMargin) {
            cameraMovement.x = -1;
        } else if (mousePosition.x >= Screen.width - _config.EdgeMargin) {
            cameraMovement.x = 1;
        }

        if (mousePosition.y <= _config.EdgeMargin) {
            cameraMovement.y = -1;
        } else if (mousePosition.y >= Screen.height - _config.EdgeMargin) {
            cameraMovement.y = 1;
        }

        if (cameraMovement != Vector3.zero) {
            _cameraTransform.position += cameraMovement * _config.CameraSpeed * Time.deltaTime;
        }
    }

    private void TryDragCameraWithMouse() {
        bool isPressed = _config.MouseButtonToUse == MouseButton.Right
            ? Mouse.current.rightButton.isPressed
            : Mouse.current.middleButton.isPressed;

        if (!isPressed) {
            _isDragging = false;
            return;
        }

        if (!_isDragging) {
            _startPosition = Mouse.current.position.ReadValue();
            _isDragging = true;
        }

        _currentPosition = Mouse.current.position.ReadValue();
        DragCamera();
    }

    private void DragCamera() {
        Vector3 current = Camera.main.ScreenToWorldPoint(_currentPosition);
        Vector3 start = Camera.main.ScreenToWorldPoint(_startPosition);
        Vector3 movement = current - start;
        movement.z = 0;

        _cameraTransform.position -= movement;

        _startPosition = _currentPosition;
    }

    private Rect Bounds => LevelBounds.Ground is { } ground ? new Rect(ground.position, ground.size) : _config.CameraBounds;

    private void ClampCameraPosition() {
        Rect bounds = Bounds;
        bounds.position += Storeys.GetViewShift(_storey.Value);
        if (_storey.Value < 0) {
            // Пол подвала на экране ниже земли: у домов на переднем краю карты его иначе не увидеть
            bounds.yMin -= Storeys.Height;
        }


        float halfHeight = _main.orthographicSize;
        float halfWidth = halfHeight * _main.aspect;

        float clampedX = Mathf.Clamp(_cameraTransform.position.x, bounds.xMin + halfWidth, bounds.xMax - halfWidth);
        float clampedY = Mathf.Clamp(_cameraTransform.position.y, bounds.yMin + halfHeight, bounds.yMax - halfHeight);
        _cameraTransform.position = new Vector3(clampedX, clampedY, _cameraTransform.position.z);
    }

    private void HandleZoom() {
        float scrollInput = Mouse.current.scroll.ReadValue().y;
        if (scrollInput != 0 && !EventSystem.current.IsPointerOverGameObject()) {
            // Одно деление колеса = один шаг, в каких бы единицах его ни отдавала платформа
            float notches = Mathf.Clamp(scrollInput, -1f, 1f);
            _targetZoom = Mathf.Clamp(_targetZoom * Mathf.Pow(_config.ZoomStep, -notches), _config.MinZoom, GetMaxZoom());
            _zoomScreenPoint = Mouse.current.position.ReadValue();
        }

        if (Mathf.Approximately(_main.orthographicSize, _targetZoom)) {
            return;
        }

        // Точка мира под курсором остаётся под курсором
        Vector3 worldBefore = _main.ScreenToWorldPoint(_zoomScreenPoint);
        float zoom = Mathf.Lerp(_main.orthographicSize, _targetZoom, 1f - Mathf.Exp(-_config.ZoomSharpness * Time.unscaledDeltaTime));
        _main.orthographicSize = Mathf.Abs(zoom - _targetZoom) < 0.005f ? _targetZoom : zoom;
        Vector3 movement = worldBefore - _main.ScreenToWorldPoint(_zoomScreenPoint);
        movement.z = 0;
        _cameraTransform.position += movement;
        // Два порога, чтобы на границе дома не мигали
        _isFar.Value = _main.orthographicSize > (_isFar.Value ? _config.NearZoom : _config.FarZoom);
    }

    private float GetMaxZoom() {
        float boundsLimit = Mathf.Min(Bounds.width / (2f * _main.aspect), Bounds.height / 2f);
        return Mathf.Min(_config.MaxZoom, boundsLimit);
    }

    public void Dispose() {
        _updateService.Unregister(this);
    }
}
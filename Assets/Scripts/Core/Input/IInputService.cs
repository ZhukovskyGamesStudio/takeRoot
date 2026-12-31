using System;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;

public interface IInputService : IService {
    public bool GetMouseButtonDown(MouseButton mouseButton);

    public bool GetMouseButtonUp(MouseButton mouseButton);
    
    public Vector2 GetScreenMousePosition();
    public Vector2 GetWorldMousePosition();
    // Невидимые подложки и надписи клики по миру не перехватывают
    public bool IsPointerOverUi();
    public bool GetKeyDown(KeyCode keyCode);

    public Action<Rect> OnSelectionEnd {get; set;}

    // Область в мире, которую игрок сейчас обводит. Пусто, если левая кнопка не зажата
    public Rect? CurrentSelection { get; }
}
using System;
using UnityEngine;

[Serializable]
public class NotificationData {
    public NotificationType Type;
    public string Message;
    public bool IsDeletable;

    // Куда ведёт клик
    public Vector2? Position;

    // Что делать: русский ключ, всплывает при наведении
    public string Hint;

    // Сколько одинаковых сложено в одну строку
    public int Count = 1;

    // Будничная новость: повтор не возвращает строку, которая уже ушла с экрана
    public bool IsRoutine;
}
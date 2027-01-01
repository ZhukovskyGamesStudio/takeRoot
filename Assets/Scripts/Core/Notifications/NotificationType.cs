using System;

[Serializable]
public enum NotificationType {
    Info = 0,
    Warning = 1,
    Alarm = 2,

    // Ждёт ответа игрока, по клику открывается панель
    Question = 3,
}

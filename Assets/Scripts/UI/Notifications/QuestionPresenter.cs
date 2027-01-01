using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Вопрос висит строкой в общей ленте. Клик по ней открывает панель рядом с лентой, повторный клик закрывает
public class QuestionPresenter {
    private readonly IQuestionService _questions;
    private readonly INotificationsService _notifications;
    private readonly DialogWindow _prefab;
    private readonly Transform _root;
    private readonly Dictionary<Question, NotificationData> _lines = new();
    private DialogWindow _panel;
    private Question _opened;

    public QuestionPresenter(IQuestionService questions, INotificationsService notifications, DialogWindow prefab, Transform root) {
        _questions = questions;
        _notifications = notifications;
        _prefab = prefab;
        _root = root;
        _questions.Appeared += ShowLine;
        _questions.Gone += HideLine;
    }

    private void ShowLine(Question question) {
        NotificationData line = new() { Type = NotificationType.Question, Message = question.Line.ToString(), OnClick = () => Toggle(question) };
        _lines[question] = line;
        _notifications.NewNotification?.Invoke(line);
    }

    private void HideLine(Question question) {
        if (_lines.Remove(question, out NotificationData line)) {
            _notifications.NotificationRemoved?.Invoke(line);
        }

        if (_opened == question) {
            Close();
        }
    }

    private void Toggle(Question question) {
        bool isOpened = _opened == question;
        Close();
        if (isOpened) {
            return;
        }

        _opened = question;
        _panel = Object.Instantiate(_prefab, _root);
        _panel.ShowAside(question.Title, question.Text, Close, question.Answers.Select((answer, i) => (answer, (System.Action)(() => Answer(question, i)))).ToArray());
    }

    private void Answer(Question question, int answer) {
        Close();
        _questions.Answer(question, answer);
    }

    private void Close() {
        _opened = null;
        if (_panel != null) {
            Object.Destroy(_panel.gameObject);
            _panel = null;
        }
    }
}

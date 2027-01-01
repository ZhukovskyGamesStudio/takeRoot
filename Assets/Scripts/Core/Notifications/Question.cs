using System;
using System.Collections.Generic;

// Вопрос одному игроку. Висит строкой в ленте уведомлений, пока на него не ответят или не выйдет срок
public class Question {
    public int Id;

    // Чьё это дело. В соло видно всё
    public Race To;

    // Строка в ленте
    public Phrase Line;

    // Панель, которая открывается по клику
    public Phrase Title, Text;
    public IReadOnlyList<Phrase> Answers;

    // Есть только у хоста
    public int DefaultAnswer;
    public float Deadline;
    public Action<int> OnAnswered;
}

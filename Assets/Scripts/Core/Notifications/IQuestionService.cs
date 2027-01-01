using System;

public interface IQuestionService : IService {
    // Хост. Через столько игровых часов без ответа выбирается question.DefaultAnswer
    void Ask(Question question, float hours);

    // Хост. Спрашивать больше не о чем
    void Withdraw(Question question);

    // Ответ игрока. Решает хост
    void Answer(Question question, int answer);

    // Вопросы этого игрока
    event Action<Question> Appeared;
    event Action<Question> Gone;
}

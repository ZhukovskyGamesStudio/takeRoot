using System;

namespace Survival {
    public interface IDialogService : IService {
        // Окна показываются по одному, пока открыто хоть одно — игра стоит
        event Action<SurvivalDialog> Shown;
        event Action Closed;

        // Кто-то из двоих выбрал ответ или передумал
        event Action AnswersChanged;

        // Этот игрок решил выйти в меню
        event Action ExitChosen;
        SurvivalDialog Current { get; }

        // Спросить может только хост: окно откроется у обоих игроков
        void Show(SurvivalDialog dialog);
        void Choose(int answer);

        // Что выбрал игрок в открытом окне. null — ещё ничего
        int? GetAnswer(Race race);
    }

    public class SurvivalDialog {
        public Phrase Title, Text;
        public Phrase[] Answers;

        // С этим ответом игрок выходит в меню. Такое окно каждый закрывает сам, остальные вопросы решаются вдвоём
        public int? ExitAnswer;
        public bool IsPersonal => ExitAnswer.HasValue;

        // Номер ответа. Зовётся только у хоста
        public Action<int> OnAnswer;
    }
}

using System;

namespace Survival {
    public interface IDialogService : IService {
        // Окна показываются по одному, пока открыто хоть одно — игра стоит
        event Action<SurvivalDialog> Shown;
        event Action Closed;
        SurvivalDialog Current { get; }
        void Show(SurvivalDialog dialog);
        void Choose(int answer);
    }

    // Тексты уже переведены: в них бывают имена и числа
    public class SurvivalDialog {
        public string Title, Text;
        public string[] Answers;

        // Номер ответа
        public Action<int> OnAnswer;
    }
}

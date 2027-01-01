using System;
using System.Linq;
using System.Text;

namespace Survival {
    // Конец партии: чем кончилась, сколько прожили и что было по дороге
    public class ResultsPresenter : IDisposable {
        // Больше в окно не помещается
        private const int MaxLines = 7;

        private readonly IGoalService _goals;
        private readonly IDialogService _dialogs;
        private readonly IPopulationService _population;
        private readonly IChronicleService _chronicle;
        private readonly IDenService _den;
        private readonly GameClock _time;
        private readonly Action _exit;

        public ResultsPresenter(IGoalService goals, IDialogService dialogs, IPopulationService population, IChronicleService chronicle, IDenService den, GameClock time, Action exit) {
            _goals = goals;
            _dialogs = dialogs;
            _population = population;
            _chronicle = chronicle;
            _den = den;
            _time = time;
            _exit = exit;
            _goals.Finished += Show;
        }

        public void Dispose() {
            _goals.Finished -= Show;
        }

        private void Show(bool isVictory) {
            _dialogs.Show(new SurvivalDialog {
                Title = Localization.Get(isVictory ? "Поселение прижилось!" : "Никого не осталось"),
                Text = GetText(isVictory),
                Answers = new[] { Localization.Get(isVictory ? "Играть дальше" : "Осмотреться"), Localization.Get("В меню") },
                OnAnswer = answer => {
                    if (answer == 1) {
                        _exit();
                    }
                }
            });
        }

        private string GetVerdict(bool isVictory) {
            if (!isVictory) {
                return "Дом опустел. В следующий раз запасов нужно больше.";
            }

            return _den.Den == null ? "Зима позади, поселение живо." : "Зима позади, магазин снова ваш.";
        }

        private string GetText(bool isVictory) {
            StringBuilder text = new();
            text.AppendLine(Localization.Get(GetVerdict(isVictory))).AppendLine();
            text.AppendLine(Localization.Get("Прожито дней: {0}", _time.Day));
            if (isVictory) {
                text.AppendLine(Localization.Get("Растений: {0}, роботов: {1}", _population.Count(Race.Plants), _population.Count(Race.Robots)));
            }

            int repaired = _population.CountArrived(SettlerOrigin.Repaired) + _population.CountArrived(SettlerOrigin.Assembled);
            int found = _population.CountArrived(SettlerOrigin.Woken) + _population.CountArrived(SettlerOrigin.Guest);
            text.AppendLine(Localization.Get("Выращено: {0}, починено: {1}, приютили: {2}", _population.CountArrived(SettlerOrigin.Grown), repaired, found));
            text.AppendLine(Localization.Get("Погибло: {0}", _population.DeathsCount)).AppendLine();
            foreach (ChronicleLine line in _chronicle.Lines.Skip(Math.Max(0, _chronicle.Lines.Count - MaxLines))) {
                text.AppendLine(Localization.Get("день {0}: {1}", line.Day, line.Text));
            }

            return text.ToString().TrimEnd();
        }
    }
}

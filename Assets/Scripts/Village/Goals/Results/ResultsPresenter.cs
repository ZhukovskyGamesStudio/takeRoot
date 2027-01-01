using System;
using System.Collections.Generic;
using System.Linq;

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
            _dialogs.ExitChosen += _exit;
        }

        public void Dispose() {
            _goals.Finished -= Show;
            _dialogs.ExitChosen -= _exit;
        }

        private void Show(bool isVictory) {
            _dialogs.Show(new SurvivalDialog {
                Title = isVictory ? "Поселение прижилось!" : "Никого не осталось",
                Text = GetText(isVictory),
                Answers = new Phrase[] { isVictory ? "Играть дальше" : "Осмотреться", "В меню" },
                ExitAnswer = 1
            });
        }

        private string GetVerdict(bool isVictory) {
            if (!isVictory) {
                return "Дом опустел. В следующий раз запасов нужно больше.";
            }

            return _den.Den == null ? "Зима позади, поселение живо." : "Зима позади, магазин снова ваш.";
        }

        private Phrase GetText(bool isVictory) {
            List<Phrase> numbers = new() { Phrase.Of("Прожито дней: {0}", _time.Day) };
            if (isVictory) {
                numbers.Add(Phrase.Of("Растений: {0}, роботов: {1}", _population.Count(Race.Plants), _population.Count(Race.Robots)));
            }

            int repaired = _population.CountArrived(SettlerOrigin.Repaired) + _population.CountArrived(SettlerOrigin.Assembled);
            int found = _population.CountArrived(SettlerOrigin.Woken) + _population.CountArrived(SettlerOrigin.Guest);
            numbers.Add(Phrase.Of("Выращено: {0}, починено: {1}, приютили: {2}", _population.CountArrived(SettlerOrigin.Grown), repaired, found));
            numbers.Add(Phrase.Of("Погибло: {0}", _population.DeathsCount));
            List<Phrase> blocks = new() { GetVerdict(isVictory), Phrase.Join("\n", numbers) };
            if (_chronicle.Lines.Count > 0) {
                blocks.Add(Phrase.Join("\n", _chronicle.Lines.Skip(Math.Max(0, _chronicle.Lines.Count - MaxLines)).Select(l => Phrase.Of("день {0}: {1}", l.Day, l.Text))));
            }

            return Phrase.Join("\n\n", blocks);
        }
    }
}

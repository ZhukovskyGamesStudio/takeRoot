using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Имена одной партии: пока список не кончился, не повторяются, потом идут с номером
    public class SettlerNames {
        private static readonly string[] All = {
            "Гоша", "Паша", "Дима", "Дима II", "Ира", "Вова", "Марина", "Алёна", "Дима III", "Кирилл",
            "Боря", "Варя", "Глаша", "Даня", "Егор", "Женя", "Зина", "Игнат", "Клава", "Лёва",
            "Люся", "Макар", "Маша", "Митя", "Нина", "Никита", "Оля", "Петя", "Рита", "Рома",
            "Саша", "Света", "Сёма", "Соня", "Степан", "Тася", "Тимофей", "Толик", "Ульяна", "Федя",
            "Филипп", "Шура", "Эдик", "Юля", "Яша", "Агата", "Антон", "Аркаша", "Валера", "Вася",
            "Витя", "Галя", "Гена", "Денис", "Захар", "Инна", "Катя", "Костя", "Лида", "Лиза"
        };

        private readonly List<string> _left = new();
        private int _round;

        public string Take() {
            if (_left.Count == 0) {
                _left.AddRange(All);
                _round++;
            }

            int number = Random.Range(0, _left.Count);
            string name = _left[number];
            _left.RemoveAt(number);
            return _round == 1 ? name : $"{name} {_round}";
        }
    }
}

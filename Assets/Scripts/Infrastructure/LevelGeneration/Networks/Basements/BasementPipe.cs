using UnityEngine;

namespace LevelGeneration {
    // Труба или кабель, который висит в подвале открыто. Одни и те же данные рисуют и мир, и линза
    public class BasementPipe {
        public NetworkKind Kind;

        // Обратка отопления
        public bool IsReturn;
        public PipeThickness Thickness;

        // Углы пути в клетках дома: x вправо, y вглубь, z вверх от пола. Каждый кусок идёт вдоль одной оси.
        // Середина клетки — целые координаты, на экране точка стоит в (x, y + z)
        public Vector3[] Way;
        public PipeEnd Start, End;

        // В земле: под полом подвала или там, где подвала под домом нет. Видно только в линзе
        public bool IsBuried;
    }

    public enum PipeThickness {
        // Кабель или провод в гофре
        Cable,

        // Разводка к стояку
        Thin,

        // Стояк, канализация 110 мм
        Middle,

        // Магистраль, тепло в изоляции, выпуск канализации
        Big
    }

    public enum PipeEnd {
        // Стык с другой трубой: тройник рисуется на той, в которую входят
        Joint,

        // Уходит в потолок к стояку дома
        Ceiling,

        // Уходит сквозь наружную стену к городской сети
        Wall,

        // Уходит в пол
        Floor,

        // Приходит к патрубку оборудования
        Device,

        // Стояк внутри стены: на рисунке труба просто уходит в неё. Бывает только на схеме, см. DrawnPipes
        Riser
    }
}

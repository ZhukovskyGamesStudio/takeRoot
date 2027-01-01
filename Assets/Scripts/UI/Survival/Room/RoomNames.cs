using LevelGeneration;

namespace Survival {
    public static class RoomNames {
        public static string GetNameKey(this Room room) => room.Type is { } type ? GetNameKey(type) : "улица";

        public static string GetStorey(this Room room) {
            return room.IsOutdoors ? Localization.Get("под открытым небом") : room.Storey < 0 ? Localization.Get("подвал") : Localization.Get("этаж {0}", room.Storey + 1);
        }

        private static string GetNameKey(RoomType type) {
            return type switch {
                RoomType.Hall => "прихожая",
                RoomType.LivingRoom => "гостиная",
                RoomType.Kitchen => "кухня",
                RoomType.Bedroom => "спальня",
                RoomType.Study => "кабинет",
                RoomType.Bathroom => "ванная",
                RoomType.Toilet or RoomType.Toilets => "туалет",
                RoomType.Pantry => "кладовка",
                RoomType.Workshop => "мастерская",
                RoomType.Landing => "лестничная площадка",
                RoomType.Stairwell => "лестница",
                RoomType.Tambour or RoomType.Vestibule => "тамбур",
                RoomType.Porch => "крыльцо",
                RoomType.Garage => "гараж",
                RoomType.Transformer => "трансформаторная",
                RoomType.Shop => "торговый зал",
                RoomType.Storeroom => "склад",
                RoomType.StaffRoom => "комната персонала",
                RoomType.Shed => "сарай",
                RoomType.Corridor => "коридор",
                RoomType.Classroom => "класс",
                RoomType.Canteen => "столовая",
                RoomType.CanteenKitchen => "кухня столовой",
                RoomType.Gym => "спортзал",
                RoomType.ChangingRoom or RoomType.Cloakroom => "раздевалка",
                RoomType.Library => "библиотека",
                RoomType.Playroom => "игровая",
                RoomType.Dormitory => "спальня группы",
                RoomType.MusicHall => "музыкальный зал",
                RoomType.MedicalRoom => "медкабинет",
                RoomType.Laundry => "прачечная",
                RoomType.LiftShaft => "шахта лифта",
                RoomType.HeatPoint => "тепловой пункт",
                RoomType.BasementPassage => "проход подвала",
                RoomType.BasementUtility => "узел ввода",
                RoomType.BasementSwitchroom => "электрощитовая",
                RoomType.BasementStorage => "кладовая жильцов",
                RoomType.Cellar => "погреб",
                _ => "комната"
            };
        }
    }
}

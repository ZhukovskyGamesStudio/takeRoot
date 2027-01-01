namespace Survival {
    // Название линзы: в подсказке кнопки и на экране, пока линза включена
    public static class LensName {
        public static string GetKey(OverlayType type) => type switch {
            OverlayType.Electricity => "Провода",
            OverlayType.Plumbing => "Водопровод",
            OverlayType.Heating => "Отопление",
            OverlayType.Sewer => "Стоки",
            OverlayType.Gas => "Газ",
            OverlayType.Telecom => "Связь",
            OverlayType.Temperature => "Температура",
            _ => "Влажность"
        };
    }
}

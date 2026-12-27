namespace LevelGeneration {
    // Кто живёт в квартире или доме: от этого зависят отделка, обстановка и порядок в шкафах
    public enum Household {
        Pensioners,
        Family,
        Couple,
        Students,
        Tenants,

        // Ремонт в разгаре: голые стены, материалы посреди комнат
        Renovation,

        // Хозяева съехали: осталось то, что не жалко
        Vacant
    }
}

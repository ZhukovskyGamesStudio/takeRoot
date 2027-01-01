namespace LevelGeneration {
    // Номера записаны в LevelGenerationConfig.Floors
    public enum FloorType {
        None = 0,
        Concrete = 1,

        // Подъезды
        StairConcrete = 10,
        Metlakh = 11,
        Terrazzo = 12,
        Gres = 13,

        // Линолеум
        LinoParquet = 20,
        LinoTile = 21,
        LinoNineties = 22,
        LinoOak = 23,
        LinoSpeckGreen = 24,
        LinoSpeckGrey = 25,

        // Дерево
        Parquet = 30,
        HerringboneOak = 31,
        HerringboneDark = 32,
        PlanksOak = 33,
        PlanksLight = 34,
        PlanksWalnut = 35,
        PlanksGrey = 36,
        BoardsBrown = 37,
        BoardsOchre = 38,

        LaminateOak = 40,
        LaminateGrey = 41,

        // Плитка
        MetlakhBrown = 50,
        TileWhite = 51,
        TileBlue = 52,
        TileSand = 53,
        TileTerracotta = 54,
        TileGraphite = 55,
        TileChecker = 56
    }
}

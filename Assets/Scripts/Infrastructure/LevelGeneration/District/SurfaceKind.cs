namespace LevelGeneration {
    // Чем покрыта площадка. Playground — для детских (18 клеток глубиной), остальные под спортплощадку 24×42 с разметкой
    public enum SurfaceKind {
        RedRubber,
        GreenRubber,
        SandRubber,
        GreenWithIslands,
        BlueWithIslands,
        RubberTiles,
        FootballGreen,
        BasketballBlue,
        BasketballAsphalt,

        // Отмостка вокруг домов, рисует её ApronPaint
        ApronOldConcrete,
        ApronAsphalt,
        ApronConcrete,
        ApronTiles
    }
}

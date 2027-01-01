namespace Survival {
    // Всё, что место даёт растению прямо сейчас
    public struct PlantPlace {
        public float Temperature;

        // 0…1
        public float Light;

        // Дождь льёт прямо на землю и медный ли он
        public bool IsRained, IsBurned;
    }
}

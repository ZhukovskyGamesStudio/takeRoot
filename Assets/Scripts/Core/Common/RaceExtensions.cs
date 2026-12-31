public static class RaceExtensions {
    public static Race GetOther(this Race race) {
        return race switch {
            Race.Plants => Race.Robots,
            Race.Robots => Race.Plants,
            _ => Race.None
        };
    }
}

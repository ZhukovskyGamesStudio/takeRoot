namespace Survival {
    // Всё, что существу нужно знать о городе
    public class CreatureWorld {
        public GameClock Clock;
        public GiantMap Map;
        public CreatureGround Ground;
        public CreaturePlaces Places;
        public CreatureHomes Homes;
        public CreatureSenses Senses;
        public CreatureTracks Tracks;
        public IFilthService Filth;
        public DoorBreaker Doors;
        public DangerNews News;
        public IWeatherService Weather;
        public IClimateService Climate;
        public IWoundService Wounds;
        public IMoodService Mood;
        public ISharingService Sharing;
    }
}

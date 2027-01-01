namespace Survival {
    // У каждого характера есть и плюс, и минус
    public class TraitInfo {
        public string Name;
        public string Description;
        public RaceFlags Races = RaceFlags.Both;

        // С чем не уживается в одной голове
        public SettlerTrait Opposite;
    }
}

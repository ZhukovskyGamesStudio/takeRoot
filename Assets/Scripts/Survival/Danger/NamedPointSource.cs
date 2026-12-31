namespace Survival {
    // То же, но в карточке помещения видно, что именно греет или студит
    public class NamedPointSource : PointSource, INamedClimateSource {
        public string NameKey { get; set; }
    }
}

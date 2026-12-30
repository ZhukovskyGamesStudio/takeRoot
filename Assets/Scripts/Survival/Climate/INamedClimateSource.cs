namespace Survival {
    // Источник, который в карточке помещения показан под своим именем: «печка +6»
    public interface INamedClimateSource : IClimateSource {
        string NameKey { get; }
    }
}

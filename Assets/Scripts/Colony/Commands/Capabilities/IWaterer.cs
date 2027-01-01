public interface IWaterer : IPerformerComponent {
    // Есть ли откуда набрать воды
    bool HasWater { get; }

    public void Water(CommandTarget target);
}
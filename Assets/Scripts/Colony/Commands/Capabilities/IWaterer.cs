using UnityEngine;

public interface IWaterer : IPerformerComponent {
    // Можно поливать прямо сейчас: вода течёт на месте или уже принесена
    bool HasWater(Component target);

    // Вода есть хотя бы на улице
    bool CanGetWater(Component target);

    // Набрать дождя или снега с собой
    void Scoop();

    // Вылить одну порцию. false — нечего
    bool TryTake(Component target);

    public void Water(CommandTarget target);
}

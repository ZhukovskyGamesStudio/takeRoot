using UniRx;

public interface ILightingService : IService {
    // Днём 1, ночью меньше
    IReadOnlyReactiveProperty<float> SkyBrightness { get; }

    // Доля дневного света, которая доходит до клетки: на улице 1, в подвале 0
    float GetDaylight(UnityEngine.Vector2Int cell);

    // Яркость ламп в клетке
    float GetLampLight(UnityEngine.Vector2Int cell);

    // Погода и время года меняют цвет неба и длину дня
    void SetSky(SkyLook look);
}

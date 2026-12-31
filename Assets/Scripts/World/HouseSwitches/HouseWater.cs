using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UniRx;
using UnityEngine;

// Вода одного хозяина, частного дома или квартиры: вводной кран, кран перед котлом и по крану у каждого прибора
public class HouseWater {
    // Насколько далеко от трубы или прибора можно стоять
    private const float MaxReach = 1.5f, MaxWallReach = 4f;

    private readonly Dictionary<PipePoint, WaterValve> _valves = new();
    private readonly Dictionary<FurniturePlan, WaterValve> _devices = new();
    private readonly IReadOnlyReactiveProperty<bool> _cold, _hot, _gas;

    // Номер квартиры, 0 — отдельный дом или общие стояки
    public int Flat { get; }

    public WaterValve Main { get; private set; }

    // null, если котла в доме нет
    public WaterValve Boiler { get; private set; }

    // Есть ли вода в самих трубах, до кранов
    public bool HasCold => IsMainOn && HasColdBeforeMain;

    // Греет котёл, а без него она приходит по своей трубе
    public bool HasHot => Boiler != null ? HasCold && Boiler.IsOn && _gas.Value : IsMainOn && HasHotBeforeMain;

    // До вводного крана: стояк идёт мимо него
    public bool HasColdBeforeMain => _cold.Value;
    public bool HasHotBeforeMain => _hot is { Value: true };

    private bool IsMainOn => Main == null || Main.IsOn;

    // Краны, которые видно в окне котла и водомера
    public IReadOnlyList<IHouseSwitch> Common => new[] { Main, Boiler }.Where(v => v != null).ToList();

    public HouseWater(int flat, IReadOnlyReactiveProperty<bool> cold, IReadOnlyReactiveProperty<bool> hot, IReadOnlyReactiveProperty<bool> gas) {
        Flat = flat;
        _cold = cold;
        _hot = hot;
        _gas = gas;
    }

    public void AddStorey(HousePlan plan, PlumbingPlan part, Vector2Int position) {
        foreach (PipePoint point in part.Points.Where(p => p.Type is not (PipePointType.Riser or PipePointType.Inlet))) {
            ValveType type = point.Type switch { PipePointType.Meter => ValveType.Main, PipePointType.Boiler => ValveType.Boiler, _ => ValveType.Tap };
            WaterValve valve = new(this, type, point.HasHot, position + point.Position, GetStandingCells(plan, point).Select(c => c + position).ToList());
            _valves[point] = valve;
            if (point.Device != null) {
                _devices[point.Device] = valve;
            }

            if (type == ValveType.Main) {
                Main = valve;
            } else if (type == ValveType.Boiler) {
                Boiler = valve;
            }
        }
    }

    public WaterValve GetValve(PipePoint point) => _valves.GetValueOrDefault(point);

    public WaterValve GetValve(FurniturePlan device) => _devices.GetValueOrDefault(device);

    // Только из той комнаты, куда кран выходит: сквозь стену до него не дотянуться
    private static List<Vector2Int> GetStandingCells(HousePlan plan, PipePoint point) {
        RectInt target = point.Device?.Footprint ?? new RectInt(point.Position, Vector2Int.one);
        float reach = point.Device == null ? MaxWallReach : MaxReach;
        IEnumerable<RoomPlan> rooms = point.Device != null ? new[] { plan.GetRoom(target.position) }
            : new[] { Vector2Int.down, Vector2Int.left, Vector2Int.right, Vector2Int.up }.Select(s => plan.GetRoom(point.Position + s));
        return rooms.Where(r => r != null).Distinct().SelectMany(r => r.Cells).Select(c => (cell: c, distance: GetDistance(target, c)))
            .Where(c => c.distance > 0f && c.distance <= reach).OrderBy(c => c.distance).ThenBy(c => (c.cell - point.Position).sqrMagnitude).Select(c => c.cell).ToList();
    }

    private static float GetDistance(RectInt area, Vector2Int cell) {
        Vector2Int nearest = new(Mathf.Clamp(cell.x, area.xMin, area.xMax - 1), Mathf.Clamp(cell.y, area.yMin, area.yMax - 1));
        return (cell - nearest).magnitude;
    }
}

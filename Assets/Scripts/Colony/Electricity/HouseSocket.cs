using System.Collections.Generic;
using System.Linq;
using CodeBase.Services;
using LevelGeneration;
using UnityEngine;

// Свободная розетка частного дома: пока автомат включён, от неё заряжаются роботы.
// Саму розетку рисует навесной предмет, здесь только кабель
public class HouseSocket : MonoBehaviour, IChargingPlace {
    // Докуда дотягивается кабель, если вплотную к розетке стоит мебель
    private const float CableLength = 2.3f;

    // Наискосок от розетки или дальше: вплотную робот закрывает собой и её, и кабель
    private const float ClearViewDistance = 1.4f;
    private const string CableKey = "socket cable";

    [SerializeField]
    private LineRenderer _line;

    [SerializeField]
    private int _segments = 14;

    [SerializeField]
    private float _sag = 0.3f, _speed = 0.5f, _pulseLength = 0.15f;

    [field: SerializeField]
    public float ChargeSpeed { get; private set; } = 10f;

    private HousePower _power;
    private Circuits _circuit;
    private List<Vector2Int> _places;
    private ChargeCable _cable;
    private AI.Settler _connected;
    private IGridService _grid;
    private IFogOfWarService _fog;

    public AI.Settler User { get; set; }
    public Vector2 Position => transform.position;
    public bool HasElectricity => _power.IsLive(_circuit);
    public bool IsWorthGoing => HasElectricity;

    private IGridService Grid => _grid ??= ServiceLocator.Container.Single<IGridService>();
    private IFogOfWarService Fog => _fog ??= ServiceLocator.Container.Single<IFogOfWarService>();

    // Есть ли у розетки место, где робот поместится. Спящий он шире клетки, и вплотную к боковой стене голова уходит в неё
    public static bool HasPlace(HousePlan plan, WirePoint socket) => GetPlaces(plan, socket).Any();

    private static IEnumerable<Vector2Int> GetPlaces(HousePlan plan, WirePoint socket) {
        return socket.Room.Cells
            .Where(c => (c - socket.Position).magnitude <= CableLength && !plan.Walls.Contains(c + Vector2Int.left) && !plan.Walls.Contains(c + Vector2Int.right))
            .OrderBy(c => (c - socket.Position).magnitude < ClearViewDistance)
            .ThenBy(c => (c - socket.Position).sqrMagnitude);
    }

    public void Init(HousePower power, HousePlan plan, WirePoint socket, Vector2Int house) {
        _power = power;
        _circuit = socket.Circuit;
        _places = GetPlaces(plan, socket).Select(c => c + house).ToList();
        _cable = new ChargeCable(_line, _segments, _sag, _speed, _pulseLength);
        _cable.Hide();
    }

    public bool IsKnownTo(Race race) => _places.Any(p => Fog.IsExplored(race, p));

    public bool TryGetReachablePlace(AI.Settler settler, out Vector3 position) {
        // Почти разряженный идёт искать розетку сам, не дожидаясь, пока игрок откроет комнату
        bool isDesperate = settler.Data.needs.Value.SatietyData.IsCritical;
        foreach (Vector2Int place in _places) {
            position = new Vector3(place.x, place.y);
            if ((isDesperate || Fog.IsExplored(settler.Race, place)) && Grid.OnMap(position) && !Grid.IsOccupiedPos(position) && settler.Mover.HasPath(position)) {
                return true;
            }
        }

        position = default;
        return false;
    }

    public void Connect(AI.Settler settler) {
        ShowCable(settler);
        TellCable(settler);
    }

    public void Disconnect() {
        ShowCable(null);
        TellCable(null);
    }

    private void ShowCable(AI.Settler settler) {
        _connected = settler;
        if (settler == null) {
            _cable.Hide();
        }
    }

    // Розетка в сети не живёт, второй игрок находит её по месту
    private void TellCable(AI.Settler settler) {
        ServiceLocator.Container.Single<ISharingService>().Tell(CableKey, writer => WriteCable(writer, Position, settler));
    }

    public static void ListenToCables(ISharingService sharing) {
        sharing.Listen(CableKey, ReadCable);
        sharing.CatchUp("socket cables", writer => {
            List<HouseSocket> connected = Sockets.Where(s => s._connected != null).ToList();
            writer.Write(connected.Count);
            connected.ForEach(s => WriteCable(writer, s.Position, s._connected));
        }, reader => {
            for (int i = reader.ReadInt32(); i > 0; i--) {
                ReadCable(reader);
            }
        });
    }

    private static IEnumerable<HouseSocket> Sockets => ActiveObjects<IChargingPlace>.All.OfType<HouseSocket>();

    private static void WriteCable(SharedWriter writer, Vector2 position, AI.Settler settler) {
        writer.Write(position);
        writer.WriteReference(settler);
    }

    private static void ReadCable(SharedReader reader) {
        Vector2 position = reader.ReadPosition();
        AI.Settler settler = reader.ReadReference<AI.Settler>();
        HouseSocket socket = Sockets.FirstOrDefault(s => (s.Position - position).sqrMagnitude < 0.01f);
        if (socket != null && !reader.IsIncomplete) {
            socket.ShowCable(settler);
        }
    }

    // Ток приходит с улицы, он не кончается
    public void Spend(float amount) { }

    private void OnEnable() {
        ActiveObjects<IChargingPlace>.Add(this);
    }

    private void OnDisable() {
        ActiveObjects<IChargingPlace>.Remove(this);
    }

    private void Update() {
        if (_connected != null) {
            _cable.Draw(transform.position, _connected.transform.position);
        }
    }
}

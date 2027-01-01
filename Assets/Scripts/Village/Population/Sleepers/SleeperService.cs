using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    public class SleeperService : ISleeperService {
        private static readonly RoomType[] ToasterRooms = { RoomType.Kitchen, RoomType.CanteenKitchen, RoomType.StaffRoom };
        private static readonly RoomType[] LampRooms = { RoomType.LivingRoom, RoomType.Bedroom, RoomType.Study, RoomType.Library, RoomType.Workshop, RoomType.Garage };
        private static readonly RoomType[] PlantRooms = { RoomType.LivingRoom, RoomType.Bedroom, RoomType.Study, RoomType.Playroom, RoomType.Hall };

        // Не ближе друг к другу: два тостера в одной кухне — уже не находка
        private const int MinDistance = 8;

        // Выше за ними никто не полезет
        private const int MaxStorey = 2;

        private readonly PopulationConfig _config;
        private readonly DistrictPlan _plan;
        private readonly IRoomService _rooms;
        private readonly IGridService _grid;
        private readonly List<Sleeper> _sleepers = new();
        private Transform _root;
        private int _lastNumber;

        public IReadOnlyList<Sleeper> All => _sleepers;

        public SleeperService(PopulationConfig config, DistrictPlan plan, IRoomService rooms, IGridService grid, ISharingService sharing) {
            _config = config;
            _plan = plan;
            _rooms = rooms;
            _grid = grid;
            sharing.Share("sleepers", Write, Read, 0.25f);
        }

        public void Place() {
            if (_plan == null) {
                return;
            }

            // Свой генератор: остальная карта от числа спящих не меняется
            System.Random random = new(_plan.StartHouse.Position.x * 73 + _plan.StartHouse.Position.y * 7919 + _plan.Houses.Count);
            List<Room> rooms = _rooms.Rooms.Where(r => r.Storey is >= 0 and <= MaxStorey).OrderBy(_ => random.Next()).ToList();

            // Первые лежат в стартовом доме, внизу: ради них и затеяли бы стенд
            List<Room> home = rooms.Where(r => r.House == _plan.StartHouse && r.Storey == 0).ToList();
            int robots = random.Next(_config.SleepingRobots.x, _config.SleepingRobots.y + 1);
            for (int i = 0; i < robots; i++) {
                bool isToaster = i % 2 == 0;
                RoomType[] types = isToaster ? ToasterRooms : LampRooms;
                Subrace subrace = isToaster ? Subrace.Toster : Subrace.Lamp;
                if (i > 1 || !TryPlace(subrace, home, types, random)) {
                    TryPlace(subrace, rooms, types, random);
                }
            }

            int plants = random.Next(_config.SleepingPlants.x, _config.SleepingPlants.y + 1);
            for (int i = 0; i < plants; i++) {
                TryPlace(Subrace.Succulent, rooms, PlantRooms, random);
            }
        }

        public Sleeper Add(Subrace subrace, Vector2Int cell) => Add(++_lastNumber, subrace, cell);

        private Sleeper Add(int number, Subrace subrace, Vector2Int cell) {
            if (_root == null) {
                _root = new GameObject("Sleepers").transform;
            }

            SpeciesConfig species = _config.Get(subrace);
            GameObject item = new($"Sleeper {subrace}");
            item.transform.SetParent(_root, false);
            item.transform.position = new Vector3(cell.x, cell.y);
            BoxCollider2D collider = item.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(1.2f, 1.2f);
            collider.offset = new Vector2(0f, 0.2f);

            // Рисуется тем же светом, что и сам поселенец
            SpriteRenderer sample = species.Prefab.GetComponentsInChildren<SpriteRenderer>(true).First(r => r.sprite != null);
            SpriteRenderer view = CreateRenderer("View", item.transform, sample);
            view.transform.localPosition = new Vector3(0f, -0.4f);
            SpriteRenderer icon = CreateRenderer("Icon", item.transform, sample);
            icon.sortingOrder++;
            Sleeper sleeper = item.AddComponent<Sleeper>();
            sleeper.Init(number, species, _config, species.Race == Race.Robots ? _config.SleepingRobotInfo : _config.SleepingPlantInfo, view, icon);
            _sleepers.Add(sleeper);
            return sleeper;
        }

        public void Forget(Sleeper sleeper) => _sleepers.Remove(sleeper);

        private void Write(SharedWriter writer) {
            writer.Write((ushort)_sleepers.Count);
            foreach (Sleeper sleeper in _sleepers) {
                writer.Write((ushort)sleeper.Number);
                writer.Write((byte)sleeper.Subrace);
                // На руках клетка меняется с каждым шагом, а нужна, только когда положат
                writer.Write(sleeper.IsCarried || sleeper.IsOnStand ? default : sleeper.Cell);
                writer.WriteReference(sleeper.Carrier);
                writer.WriteReference(sleeper.Target);
                writer.Write(sleeper.IsOnStand);
            }
        }

        private void Read(SharedReader reader) {
            HashSet<int> numbers = new();
            for (int i = reader.ReadUInt16(); i > 0; i--) {
                int number = reader.ReadUInt16();
                Subrace subrace = (Subrace)reader.ReadByte();
                Vector2Int cell = reader.ReadCell();
                numbers.Add(number);
                Sleeper sleeper = _sleepers.Find(s => s.Number == number) ?? Add(number, subrace, cell);
                sleeper.Follow(cell, reader.ReadReference<AI.Settler>(), reader.ReadReference<RepairStand>(), reader.ReadBoolean());
            }

            foreach (Sleeper sleeper in _sleepers.Where(s => !numbers.Contains(s.Number)).ToList()) {
                Remove(sleeper);
            }
        }

        public void Remove(Sleeper sleeper) {
            _sleepers.Remove(sleeper);
            Object.Destroy(sleeper.gameObject);
        }

        public Sleeper FindKnownRobot(Vector2 near, Race seenBy) {
            return _sleepers.Where(s => s.Race == Race.Robots && s.Target == null && !s.IsOnStand && s.IsKnownTo(seenBy)).OrderBy(s => ((Vector2)s.transform.position - near).sqrMagnitude).FirstOrDefault();
        }

        public Sleeper FindWanted(AI.Settler settler) {
            foreach (Sleeper sleeper in _sleepers) {
                if (sleeper.Target != null && !sleeper.IsOnStand && !sleeper.IsCarried && (sleeper.CarryBy == null || sleeper.CarryBy == settler) && settler.Mover.HasPath(sleeper.transform.position)) {
                    return sleeper;
                }
            }

            return null;
        }

        private bool TryPlace(Subrace subrace, IEnumerable<Room> rooms, RoomType[] types, System.Random random) {
            foreach (Room room in rooms.Where(r => types.Contains(r.Type.Value) && r.Cells.All(c => _sleepers.All(s => (s.Cell - c).sqrMagnitude > MinDistance * MinDistance)))) {
                List<Vector2Int> free = room.Cells.Where(c => IsFree(room, c)).ToList();
                if (free.Count > 0) {
                    Add(subrace, free[random.Next(free.Count)]);
                    return true;
                }
            }

            return false;
        }

        // У стены или мебели, но не в проходе: техника стоит там, где её оставили
        private bool IsFree(Room room, Vector2Int cell) {
            bool isOpen = !_grid.IsOccupiedPos(cell.x, cell.y) && room.Cells.Contains(cell + Vector2Int.left) && room.Cells.Contains(cell + Vector2Int.right);
            return isOpen && _grid.IsOccupiedPos(cell.x, cell.y + 1) && !_grid.IsOccupiedPos(cell.x, cell.y - 1);
        }

        private static SpriteRenderer CreateRenderer(string name, Transform parent, SpriteRenderer sample) {
            SpriteRenderer renderer = new GameObject(name).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent, false);
            renderer.sharedMaterial = sample.sharedMaterial;
            renderer.sortingLayerID = sample.sortingLayerID;
            renderer.sortingOrder = sample.sortingOrder;
            renderer.spriteSortPoint = sample.spriteSortPoint;
            return renderer;
        }
    }
}

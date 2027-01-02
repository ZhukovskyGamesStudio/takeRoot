using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Квартал поверх готовых улиц: дома с комнатами, двор, заборы, дорожки от дверей до тротуара и вводы сетей. В улицы он ничего не ставит
    public class BlockGenerator {
        private readonly CityPlan _city;
        private readonly CityPiece _piece;
        private readonly CityBlock _block;
        private readonly DistrictPlan _plan;
        private readonly RoadsPlanner _roads;
        private readonly Random _random;

        public BlockGenerator(CityPlan city, CityPiece piece, DistrictPlan plan, RoadsPlanner roads, Random random) {
            _city = city;
            _piece = piece;
            _block = piece.Block;
            _plan = plan;
            _roads = roads;
            _random = random;
        }

        public void Generate() {
            CourtyardPlanner courtyards = new(_random, _plan);
            HousePlanner houses = new(_random, _plan, _roads, courtyards);
            AddHouses(houses);
            // Самая долгая часть дома. Ни случайности, ни соседей ей не нужно, поэтому дома считаются сразу все.
            // Дворы планируются позже: кусты не должны закрывать щиты на фасадах
            Parallel.ForEach(_plan.Houses.Where(h => !h.Plan.IsUtility), h => HouseNetworksPlanner.PlanAll(h.Plan));
            new HouseStyler(_random, _plan).StyleAll();
            NetworkBuildings networkBuildings = new(_plan, _random.Next());
            networkBuildings.PlaceAll(_block.Buildings);
            AddEach(houses.AddUtility, BuildingKind.Garage, BuildingKind.Transformer);
            AddLots();
            AddPaths();
            ParkingPlanner parking = new(_plan, _random.Next());
            parking.PlanDrives();
            new FootwayPlanner(_plan).PlanAll();
            ApronPlanner aprons = new(_plan);
            aprons.PlanAll();
            new RoadsidePlanner(_random, _plan).AddBarriers();
            AddGreens();
            new PlotPlanner(_plan).Divide();
            aprons.PlanPrivate();
            // Сарай ставят, когда участки уже поделены: на границе ему не место
            AddEach(houses.AddUtility, BuildingKind.Shed);
            AddPublicGrounds();
            new YardPlanner(_random, _plan).PlanAll();
            GatePlanner gates = new(_plan);
            gates.OpenAll();
            gates.CutDetours();
            parking.AddCars();
            AddPlaygrounds(courtyards);
            new CommonGroundPlanner(_random, _plan).PlanAll();
            new GarbagePlanner(_random, _plan).PlanAll();
            new LampPlanner(_random, _plan).AddYardLamps();
            new CenterPavingPlanner(_plan).PlanAll();
            new LawnPlanner(_plan, IsWild).PlanAll();
            new BackyardPlanner(_plan, _random.Next()).PlanAll();
            new TreePlanner(_random, _plan, IsWild).PlanAll();
            _plan.RemoveObjects(_plan.IsPoleBehindRoof);
            PowerLinePlanner wires = new(_plan);
            wires.ConnectHouses();
            new NetworkPlanner(_plan, _city, networkBuildings, wires).PlanAll();
        }

        private void AddEach(System.Action<CityBuilding> add, params BuildingKind[] kinds) => _block.Buildings.Where(b => kinds.Contains(b.Kind)).OrderBy(b => b.Area.y).ThenBy(b => b.Area.x).ToList().ForEach(add);

        private void AddHouses(HousePlanner houses) {
            AddEach(houses.AddPublic, BuildingKind.School, BuildingKind.Kindergarten);
            // Дома торцом к нам встают последними: им проще всего подвинуться
            _block.Buildings.Where(CityCells.IsApartments).OrderBy(CityCells.IsEndOn).ToList().ForEach(houses.AddApartments);
            AddEach(houses.AddHouse, BuildingKind.PrivateHouse);
            _block.Buildings.Where(b => b.Kind == BuildingKind.Shop || CityCells.IsSupermarket(b)).ToList().ForEach(houses.AddShop);
        }

        private void AddLots() {
            LotPlanner lots = new(_random, _plan, _roads);
            AddEach(lots.Add, BuildingKind.Parking);
            _block.Lots.ForEach(l => lots.AddReady(l, _block.LotExits));
        }

        private void AddPaths() {
            DoorPathPlanner paths = new(_random, _plan);
            foreach (PlacedHouse house in _plan.Houses.Where(h => !h.Plan.IsUtility || h.Plan.IsShop)) {
                paths.AddPaths(house);
                foreach (PassagePlan door in house.Plan.Passages.Where(p => p.IsToShop && !p.IsMirrored && p.Outside == Side.South)) {
                    // У двойных дверей вторая створка справа
                    paths.AddPorchThings(house, house.Plan.IsSupermarket ? new RectInt(door.Area.position, new Vector2Int(2 * door.Area.width, 1)) : door.Area);
                }
            }

            foreach (PlacedHouse market in _plan.Houses.Where(h => h.Plan.IsSupermarket)) {
                paths.AddMarketWay(market);
            }
        }

        private void AddGreens() {
            GardenPlanner gardens = new(_plan);
            IEnumerable<(RectInt area, bool isGarden)> greens = _block.Parts.Where(p => p.Kind == YardPartKind.Garden).Select(p => (p.Area, true)).Concat(_city.Greens.Select(g => (g.Area, g.IsGarden)));
            foreach ((RectInt green, bool isGarden) in greens) {
                RectInt area = new(Vector2Int.RoundToInt(_plan.ToLocal(green.min)), green.size * CityCells.TilesPerMeter);
                if (_plan.Owns(Vector2Int.RoundToInt(area.center)) && !(isGarden && gardens.Plan(area))) {
                    area.ClampToBounds(_plan.Area);
                    _plan.Groves.Add(area);
                }
            }
        }

        private void AddPublicGrounds() {
            PublicGroundPlanner grounds = new(_random, _plan);
            DoorPathPlanner paths = new(_random, _plan);
            foreach (PlacedHouse house in _plan.Houses.Where(h => h.Plan.IsPublic)) {
                foreach (PassagePlan door in house.Plan.Passages.Where(p => p.IsEntrance)) {
                    paths.AddPorchThings(house, door.Area);
                }

                if (grounds.Plan(house) is { } track) {
                    _roads.Add(track);
                }

                grounds.AddFence(house);
            }
        }

        private void AddPlaygrounds(CourtyardPlanner courtyards) {
            List<PlacedHouse> apartments = _plan.Houses.Where(h => h.Plan.IsApartments).ToList();
            apartments.ForEach(courtyards.AddPlayground);
            // В частном секторе площадка одна на всех, на незастроенном участке
            if (apartments.Count == 0 && _plan.Houses.Where(h => h.Plan.IsPrivate).OrderBy(h => ((Vector2)h.Area.center - _plan.Area.center).sqrMagnitude).FirstOrDefault() is { } middle) {
                courtyards.AddPlayground(middle);
            }
        }

        // Вокруг нет ни квартала, ни отведённого участка: край города, берег, поле
        private bool IsWild(Vector2Int cell) {
            const float reach = 24f;
            Vector2 point = (Vector2)(cell + _plan.Origin) / CityCells.TilesPerMeter;
            return new[] { Vector2.zero, Vector2.up, Vector2.down, Vector2.left, Vector2.right }.All(s => _city.Ground.GetBlock(point + s * reach) == BlockKind.Field);
        }
    }
}

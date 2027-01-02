using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Готовые планы кусков города. Кусок строится один раз и только из плана города и тех, на ком он стоит: улица поверх своих перекрёстков, квартал поверх своих улиц.
    // Поэтому он не зависит от того, с кем его загрузили
    public class PieceStore {
        // Вещей в одном куске меньше: номер вещи — номер куска и номер внутри него
        private const int IdStep = 1 << 16;

        private readonly CityPlan _city;
        private readonly int _seed;
        private readonly StreetNeeds _needs;
        private readonly ConcurrentDictionary<int, System.Lazy<DistrictPlan>> _plans = new();

        public CityPieces Pieces { get; }

        public PieceStore(CityPlan city, int seed) {
            _city = city;
            _seed = seed;
            Pieces = new CityPieces(city);
            _needs = new StreetNeeds(city, Pieces);
        }

        public DistrictPlan Get(CityPiece piece) => _plans.GetOrAdd(piece.Number, _ => new System.Lazy<DistrictPlan>(() => Create(piece))).Value;

        private DistrictPlan Create(CityPiece piece) {
            // Вокруг куска видно на ширину самой большой улицы: там зебры, проезды и трубы соседей
            const int margin = 64;
            RectInt window = new(piece.Bounds.position - Vector2Int.one * margin, piece.Bounds.size + 2 * margin * Vector2Int.one);
            List<CityPiece> under = (piece.Kind switch { PieceKind.Block => piece.Crossroads.Concat(piece.Streets), PieceKind.Street => piece.Crossroads, _ => Enumerable.Empty<CityPiece>() }).ToList();
            DistrictPlan plan = new() { Area = new RectInt(Vector2Int.zero, window.size), Origin = window.position };
            plan.SetOwners(Pieces.Draw(window), new[] { piece.Number }, under.Select(p => p.Number));
            RoadsPlanner roads = new(plan);
            roads.AddAll(_city);
            PlanCopier copier = new(plan);
            under.ForEach(p => copier.Add(Get(p)));
            System.Random random = new(piece.GetSeed(_seed));
            PlanMark mark;
            if (piece.Kind == PieceKind.Block) {
                mark = new PlanMark(plan);
                new BlockGenerator(_city, piece, plan, roads, random).Generate();
            } else {
                AddStubs(plan, window);
                mark = new PlanMark(plan);
                new StreetGenerator(_city, Pieces, piece, plan, _needs, random).Generate();
            }

            mark.KeepOwn(plan);
            SetNumbers(plan, piece);
            return plan;
        }

        // Домов ещё нет, но улица знает, где они встанут
        private void AddStubs(DistrictPlan plan, RectInt window) {
            foreach (CityBuilding building in _city.Buildings.Where(b => b.Kind is not (BuildingKind.BusStop or BuildingKind.Kiosk or BuildingKind.Parking or BuildingKind.Shed))) {
                RectInt area = new(building.Area.position * CityCells.TilesPerMeter - window.position, building.Area.size * CityCells.TilesPerMeter);
                if (area.Overlaps(plan.Area)) {
                    plan.AddStub(new PlacedHouse { Plan = CreateStub(building, area.size), Position = area.position, Plot = area, Grounds = building.Plot.width > 0 ? new RectInt(building.Plot.position * CityCells.TilesPerMeter - window.position, building.Plot.size * CityCells.TilesPerMeter) : default });
                }
            }
        }

        private static HousePlan CreateStub(CityBuilding building, Vector2Int size) {
            HousePlan plan = null;
            for (int i = 0; i < Mathf.Max(1, building.Storeys); i++) {
                plan = new HousePlan { Size = size, Upper = plan, Scheme = GetScheme(building) };
            }

            return plan;
        }

        private static HouseScheme GetScheme(CityBuilding building) => building.Kind switch {
            BuildingKind.PrivateHouse => HouseScheme.OneBedroom,
            BuildingKind.School => HouseScheme.School,
            BuildingKind.Kindergarten => HouseScheme.Kindergarten,
            BuildingKind.Shop => HouseScheme.Shop,
            BuildingKind.Supermarket or BuildingKind.Mall => HouseScheme.Supermarket,
            BuildingKind.Transformer or BuildingKind.TransformerKiosk or BuildingKind.GasCabinet => HouseScheme.Transformer,
            BuildingKind.HeatPoint => HouseScheme.HeatPoint,
            BuildingKind.Garage => HouseScheme.Garages,
            _ => HouseScheme.Apartments
        };

        private static void SetNumbers(DistrictPlan plan, CityPiece piece) {
            int next = piece.Number * IdStep;
            foreach (PlacedHouse house in plan.Houses) {
                house.Id = ++next;
            }

            foreach (FurniturePlan item in plan.Objects) {
                item.Id = ++next;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Многоэтажная часть города кварталами: делит землю улицами и застраивает каждый кусок по краю, с двором посередине
    public class CityBlockBuilder {
        private const int PeoplePerSchool = 5500, PeoplePerKindergarten = 2300;
        private const float DriveWidth = 6f;
        private static readonly Vector2Int SchoolPlot = new(104, 88);

        private readonly Random _random;
        private readonly CityPlan _plan;
        private readonly CityBlockSplitter _splitter;
        private readonly List<Demand> _demands;
        public CityBlockMap Map { get; }
        private int _schools, _kindergartens, _people;

        public CityBlockBuilder(Random random, CityPlan plan, CityDirections directions, CityBlockFiller filler) {
            _random = random;
            _plan = plan;
            _splitter = new CityBlockSplitter(random, plan, directions);
            Map = new CityBlockMap(plan);
            // Всё, ради чего едут в центр, получает свой квартал
            _demands = new List<Demand> {
                new() { Kind = BlockKind.Park, Name = "Городской парк", Size = new Vector2Int(150, 120), MinHectares = 3.5f, MaxHectares = 8f, MinDistance = 200f, IsWhole = true, Fill = filler.FillPark },
                new() { Kind = BlockKind.Hospital, Name = "Районная больница", Size = new Vector2Int(170, 130), MinHectares = 2.8f, MaxHectares = 5.5f, MinDistance = 600f, IsWhole = true, Fill = filler.FillHospital },
                new() { Kind = BlockKind.Stadium, Name = "Стадион", Size = new Vector2Int(160, 110), MinHectares = 2.2f, MaxHectares = 4.5f, MinDistance = 330f, IsWhole = true, Fill = filler.FillStadium },
                new() { Kind = BlockKind.Square, Name = "Площадь Ленина", Size = new Vector2Int(120, 90), MinHectares = 1.1f, MaxHectares = 3f, Fill = filler.FillSquare },
                new() { Kind = BlockKind.Trade, Name = "Торговый центр", Size = new Vector2Int(130, 102), MinHectares = 1.3f, MaxHectares = 3.5f, Fill = filler.FillTrade },
                new() { Kind = BlockKind.Trade, Name = "Рынок", Size = new Vector2Int(100, 80), MinHectares = 0.8f, MaxHectares = 2.5f, Fill = filler.FillMarket }
            };
        }

        public void Build(CityRegion region, BlockKind kind) {
            bool isOld = kind is BlockKind.OldCenter or BlockKind.LowRise;
            float largest = kind == BlockKind.Panel ? 6.5f : 5.2f;
            List<BlockField> lands = _splitter.Split(region, () => isOld ? _random.Range(1.3f, 2.7f) : _random.Range(2.2f, largest), TakeWhole);
            foreach (Demand demand in _demands.Where(d => !d.IsWhole).ToList()) {
                BlockField best = lands.Where(l => demand.IsSuitable(l) && !HasPlot(l)).OrderBy(l => Vector2.Distance(l.GetCenter(), _plan.Center)).FirstOrDefault();
                if (best != null) {
                    Fill(demand, best);
                    lands.Remove(best);
                }
            }

            foreach (BlockField land in lands) {
                BuildYard(land, kind);
            }
        }

        // Участки стоят рядами вдоль улиц, и длинный квартал здесь обычен, но обойти его пешком должно быть можно
        public List<CityStreet> SplitPrivate(CityRegion region) {
            int first = _plan.Streets.Count;
            _splitter.Split(region, () => _random.Range(3.2f, 4.2f), _ => false, float.MaxValue);
            return _plan.Streets.Skip(first).ToList();
        }

        private bool TakeWhole(BlockField land) {
            Demand demand = _demands.Find(d => d.IsWhole && d.IsSuitable(land) && !HasPlot(land) && Vector2.Distance(land.GetCenter(), _plan.Center) > d.MinDistance);
            if (demand == null) {
                return false;
            }

            Fill(demand, land);
            return true;
        }

        private bool HasPlot(BlockField land) => _plan.Plots.Any(p => p.GetCells().Any(c => land.Has(c.x, c.y)));

        private void Fill(Demand demand, BlockField land) {
            BlockKind kind = demand.Kind;
            CityBlock block = Map.Add(land, kind);
            Map.FindStreets(block, land);
            block.Name = demand.Name;
            _plan.Ground.Draw(land, kind, GroundFlags.Reserved);
            _plan.Places.Add(new CityPlace { Position = block.Center, Kind = kind, Name = demand.Name });
            int first = _plan.Buildings.Count;
            demand.Fill(land.Erode(3).FindPlace(demand.Size, 2, p => Vector2.Distance(p.center, block.Center)).Value);
            block.Buildings.AddRange(_plan.Buildings.Skip(first));
            if (kind == BlockKind.Hospital) {
                new CityBlockYard(_random, _plan, block, land, new CityBlockHouses(_random, _plan, block, land)).AddLot(new Vector2Int(44, 18));
                Draw(block);
            }

            _demands.Remove(demand);
        }

        private void BuildYard(BlockField land, BlockKind kind) {
            CityBlock block = Map.Add(land, kind);
            Map.FindStreets(block, land);
            // Во дворы уже ведут выезды: эту улицу обрезать нельзя
            block.Streets.ForEach(s => s.IsFixed = true);
            _plan.Ground.Draw(land, kind, GroundFlags.None);
            CityBlockHouses houses = new(_random, _plan, block, land);
            // Вокзал построили раньше. Рядом с ним встают и дома, если хватит места
            const float withStation = 2.2f;
            foreach (RectInt plot in _plan.Plots.Where(p => p.GetCells().Any(c => land.Has(c.x, c.y)))) {
                houses.Reserve(plot);
                if (block.Hectares < withStation) {
                    block.Kind = BlockKind.Station;
                    _plan.Ground.Draw(land, BlockKind.Station, GroundFlags.None);
                    return;
                }
            }

            if (_schools * PeoplePerSchool <= _people && TryAddSchool(block, land, houses)) {
                _schools++;
            }

            houses.Place();
            PlanYard(block, land, houses);
            _people += block.Buildings.Sum(b => b.Residents);
            _kindergartens += block.Buildings.Count(b => b.Kind == BuildingKind.Kindergarten);
            if (block.Buildings.Any(b => b.Kind == BuildingKind.School)) {
                block.Yard = YardKind.School;
            }

            if (!block.Buildings.Any(b => b.Residents > 0 || b.Kind == BuildingKind.School)) {
                // Клин между улицами, где не встал ни один дом, остаётся сквером
                block.Yard = YardKind.None;
                block.Kind = BlockKind.Park;
                _plan.Ground.Draw(land, BlockKind.Park, GroundFlags.None);
            }

            Draw(block);
        }

        // Улицу могли подрезать уже после того, как к ней вывели двор
        private static void LeadToStreet(CityBlock block, List<Vector2> exit) {
            const float touch = 1f, maxGap = 9f;
            Vector2 end = exit[^1];
            (Vector2 point, float distance) = block.Streets.Select(s => (s, near: CityCurve.GetNearest(s.Points, end))).Select(n => (CityCurve.GetPoint(n.s.Points, n.near.along).point, n.near.distance)).OrderBy(n => n.distance).FirstOrDefault();
            if (distance > touch && distance < maxGap) {
                exit.Add(point);
            }
        }

        // Дом, к которому не подъехать или который запер двор, здесь лишний
        private void PlanYard(CityBlock block, BlockField land, CityBlockHouses houses) {
            const int minExits = 2, tries = 8;
            for (int i = 0; i < tries; i++) {
                CityBlockYard yard = new(_random, _plan, block, land, houses);
                yard.Plan(_kindergartens * PeoplePerKindergarten <= _people);
                CityBuilding extra = yard.FindUnreachable() ?? (yard.CountExits() < minExits ? block.Buildings.Where(b => b.EntranceCount > 0).OrderBy(b => b.Residents).FirstOrDefault() : null);
                if (extra == null) {
                    return;
                }

                yard.Clear();
                houses.Remove(extra);
            }
        }

        // Школа стоит в углу квартала, остальное место у домов
        private bool TryAddSchool(CityBlock block, BlockField land, CityBlockHouses houses) {
            RectInt bounds = land.Bounds;
            Vector2 corner = new(_random.Chance(0.5f) ? bounds.xMin : bounds.xMax, _random.Chance(0.5f) ? bounds.yMin : bounds.yMax);
            if (land.Erode(3).FindPlace(SchoolPlot, 2, p => houses.Solid.Any(s => s.Overlaps(p)) ? float.MaxValue : Vector2.Distance(p.center, corner)) is not { } plot) {
                return false;
            }

            CityBuilding school = CityBlockYard.CreatePublic(plot, BuildingKind.School, SchoolGenerator.Size, 3, $"Школа № {_schools + 1}");
            _plan.Buildings.Add(school);
            block.Buildings.Add(school);
            houses.Reserve(plot);
            return true;
        }

        private void Draw(CityBlock block) {
            block.Buildings.ForEach(b => _plan.Ground.DrawRect(b.Plot.width > 0 ? b.Plot : b.Area, b.Plot.width > 0 ? GroundFlags.Reserved : GroundFlags.Building));
            block.Lots.Concat(block.Pockets).Concat(block.Parts.Select(p => p.Area)).ToList().ForEach(a => _plan.Ground.DrawRect(a, GroundFlags.Reserved));
            block.Drives.Concat(block.Exits).Concat(block.LotExits).ToList().ForEach(d => _plan.Ground.DrawLine(d.Points, DriveWidth, GroundFlags.Street));
        }

        // После обрезки городских улиц: она не должна трогать готовые дворы
        public void Finish() {
            // Обрезанные улицы на земле больше не числятся
            _plan.Ground.Clear(GroundFlags.Street);
            _plan.Streets.ForEach(s => _plan.Ground.DrawLine(s.Points, s.Width, GroundFlags.Street));
            CityBlockAccess.RemoveOnRoad(_plan);
            Map.AddOthers();
            new CityBlockAccess(_plan).Connect();
            Map.AddBuildings();
            _plan.BlockMap = Map;
            foreach (CityBlock block in _plan.Blocks) {
                block.Exits.Concat(block.LotExits).ToList().ForEach(e => LeadToStreet(block, e.Points));
                _plan.Drives.AddRange(block.Drives);
                _plan.Drives.AddRange(block.Exits);
                _plan.Drives.AddRange(block.LotExits);
                block.Drives.Concat(block.Exits).Concat(block.LotExits).ToList().ForEach(d => _plan.Ground.DrawLine(d.Points, DriveWidth, GroundFlags.Street));
            }
        }

        private class Demand {
            public BlockKind Kind;
            public string Name;
            public Vector2Int Size;
            public float MinHectares, MaxHectares, MinDistance;

            // Забирает большой кусок раньше, чем его поделят
            public bool IsWhole;
            public Action<RectInt> Fill;

            public bool IsSuitable(BlockField land) => CityBlockSplitter.GetHectares(land) is var hectares && hectares > MinHectares && hectares < MaxHectares && land.Erode(3).FindPlace(Size, 4, _ => 0f).HasValue;
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Какие сети лежат под каждой улицей: магистрали города и то, чем живут дома по сторонам. Считается сразу на весь город, поэтому соседние куски не расходятся
    public class StreetNeeds {
        private readonly Dictionary<CityPiece, Dictionary<NetworkKind, bool>> _kinds = new();
        private readonly CityPieces _pieces;

        public StreetNeeds(CityPlan city, CityPieces pieces) {
            _pieces = pieces;
            foreach (CityPiece street in pieces.Streets) {
                _kinds[street] = new Dictionary<NetworkKind, bool>();
                if (!street.Street.IsRural) {
                    Add(street, NetworkKind.Storm, NetworkKind.Lighting);
                }
            }

            foreach (CityMain main in city.Utilities.Mains.Where(m => m.Street != null && m.Kind != NetworkKind.HighVoltage)) {
                AddMain(main);
            }

            foreach (CityPiece block in pieces.Blocks.Where(b => b.Streets.Count > 0)) {
                AddBlock(block);
            }

            foreach (CityBuilding kiosk in city.Buildings.Where(b => b.Kind == BuildingKind.Kiosk)) {
                Add(pieces.FindStreet(kiosk.Area.center, s => StreetProfile.Create(s.Street).HasMarking), NetworkKind.LowVoltage);
            }
        }

        // Значение — магистраль ли это
        public IReadOnlyDictionary<NetworkKind, bool> Get(CityPiece street) => _kinds[street];

        private void Add(CityPiece street, params NetworkKind[] kinds) {
            if (street != null) {
                foreach (NetworkKind kind in kinds) {
                    _kinds[street].TryAdd(kind, false);
                }
            }
        }

        private void AddMain(CityMain main) {
            const float half = 0.5f, enough = 20f;
            float from = CityCurve.GetNearest(main.Street.Points, main.Points[0]).along, to = CityCurve.GetNearest(main.Street.Points, main.Points[^1]).along;
            (from, to) = (Mathf.Min(from, to), Mathf.Max(from, to));
            foreach (CityPiece street in _pieces.Streets.Where(s => s.Street == main.Street)) {
                float start = CityCurve.GetNearest(main.Street.Points, street.Points[0] / CityCells.TilesPerMeter).along, end = CityCurve.GetNearest(main.Street.Points, street.Points[^1] / CityCells.TilesPerMeter).along;
                if (Mathf.Min(to, end) - Mathf.Max(from, start) >= Mathf.Min(enough, (end - start) * half)) {
                    _kinds[street][main.Kind] = main.IsTrunk || _kinds[street].GetValueOrDefault(main.Kind);
                }
            }
        }

        // Каждое здание берёт своё с ближайшей улицы квартала
        private void AddBlock(CityPiece block) {
            List<CityBuilding> buildings = block.Block.Buildings;
            bool hasHeat = Has(BuildingKind.HeatPoint), hasGas = Has(BuildingKind.GasCabinet), hasPower = Has(BuildingKind.Transformer) || Has(BuildingKind.TransformerKiosk);
            foreach (CityBuilding building in buildings) {
                CityPiece street = block.Streets.OrderBy(s => CityCurve.GetNearest(s.Points, building.Area.center * CityCells.TilesPerMeter).distance).First();
                switch (building.Kind) {
                    case BuildingKind.Transformer or BuildingKind.TransformerKiosk:
                        Add(street, NetworkKind.MidVoltage);
                        break;
                    case BuildingKind.HeatPoint:
                        Add(street, NetworkKind.Heat, NetworkKind.ColdWater);
                        break;
                    case BuildingKind.GasCabinet:
                        Add(street, NetworkKind.Gas);
                        break;
                    case BuildingKind.PrivateHouse:
                        Add(street, NetworkKind.ColdWater, NetworkKind.Gas, NetworkKind.Telecom, NetworkKind.Sewer);
                        break;
                    case BuildingKind.Garage or BuildingKind.Shed or BuildingKind.Parking or BuildingKind.BusStop or BuildingKind.Kiosk:
                        break;
                    default:
                        Add(street, NetworkKind.ColdWater, NetworkKind.Telecom, NetworkKind.Sewer);
                        if (!hasHeat) {
                            Add(street, NetworkKind.Heat, NetworkKind.HotWater);
                        }

                        if (!hasGas) {
                            Add(street, NetworkKind.Gas);
                        }

                        if (!hasPower) {
                            Add(street, NetworkKind.LowVoltage, NetworkKind.Lighting);
                        }

                        break;
                }
            }

            bool Has(BuildingKind kind) => buildings.Any(b => b.Kind == kind);
        }
    }
}

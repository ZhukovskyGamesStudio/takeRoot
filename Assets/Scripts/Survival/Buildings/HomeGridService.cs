using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // По сети не передаётся: дома с током есть только в сгенерированном городе, а он пока открыт в одиночной игре
    public class HomeGridService : IHomeGridService {
        // Длина провода от постройки во дворе до стены дома
        private const int CableLength = 4;
        private const float SocketLoad = 2f;

        private readonly DistrictBuilder _district;
        private readonly IRoomService _rooms;

        // district == null на нарисованной карте: ток там есть везде
        public HomeGridService(DistrictBuilder district, IRoomService rooms) {
            _district = district;
            _rooms = rooms;
        }

        public PlacedHouse FindHouse(Vector2Int cell) => FindRoom(cell)?.House;

        public bool HasPower(Vector2Int cell) {
            if (_district == null) {
                return true;
            }

            Room room = FindRoom(cell);
            if (room == null) {
                return false;
            }

            HouseElectricity electricity = _district.GetPower(room.House);
            if (electricity == null) {
                return _district.Utilities.Watch(room.House, NetworkKind.LowVoltage).Value;
            }

            HousePower power = electricity.Get(room.Storey, room.Plan.Flat);
            // На лестнице и в школе своего вводного автомата нет
            bool hasMain = power.Breakers.Any(b => b.Circuit == Circuits.Main);
            return power.IsLive(hasMain ? Circuits.Main : Circuits.Street);
        }

        public void SetOwnSource(Vector2Int cell, NetworkKind kind, object source, bool isOn) {
            PlacedHouse house = FindHouse(cell);
            if (house != null) {
                _district?.Utilities.SetOwnSource(house, kind, source, isOn);
            }
        }

        public float GetLoad(PlacedHouse house) {
            if (house == null) {
                return 0f;
            }

            float load = ActiveObjects<IPowerConsumer>.All.Where(c => c.Load > 0f && FindHouse(c.Cell) == house).Sum(c => c.Load);
            foreach (IChargingPlace place in ActiveObjects<IChargingPlace>.All) {
                if (place is HouseSocket && place.User != null && FindHouse(Vector2Int.RoundToInt(place.Position)) == house) {
                    load += SocketLoad;
                }
            }

            return load;
        }

        private Room FindRoom(Vector2Int cell) {
            Room own = _rooms.Get(cell);
            if (!own.IsOutdoors) {
                return own;
            }

            return GetCellsAround(cell).Select(_rooms.Get).FirstOrDefault(r => !r.IsOutdoors);
        }

        private static IEnumerable<Vector2Int> GetCellsAround(Vector2Int cell) {
            for (int radius = 1; radius <= CableLength; radius++) {
                for (int i = -radius; i <= radius; i++) {
                    yield return cell + new Vector2Int(i, radius);
                    yield return cell + new Vector2Int(i, -radius);
                    yield return cell + new Vector2Int(radius, i);
                    yield return cell + new Vector2Int(-radius, i);
                }
            }
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Что сделать с воздухом там, где стоит поселенец. На улице печка не поможет, а гасить её советуем, только если она рядом
    public class ClimateAdvice {
        private readonly IRoomService _rooms;
        private readonly IClimateService _climate;
        private readonly List<ClimateReason> _reasons = new();

        public ClimateAdvice(IRoomService rooms, IClimateService climate) {
            _rooms = rooms;
            _climate = climate;
        }

        public string GetForCold(Vector2Int cell) {
            Room room = _rooms.Get(cell);
            if (room.IsOutdoors) {
                return "На улице холодно: отведите в тёплую комнату.";
            }

            _climate.GetReasons(room, _reasons);
            return FindStrongest(false) switch {
                ClimateReasons.Draught or ClimateReasons.StreetDraught => "Из проёма дует: занавесьте его.",
                ClimateReasons.Windows => "Холод идёт от окон: утеплите их.",
                _ => "Поставьте и растопите печку или отведите в комнату потеплее."
            };
        }

        public string GetForHeat(Vector2Int cell) {
            Room room = _rooms.Get(cell);
            if (room.IsOutdoors) {
                return "На улице жарко: отведите в тень или в подвал.";
            }

            _climate.GetReasons(room, _reasons);
            if (FindStrongest(true) == ClimateReasons.Radiator) {
                return "Жарко от батареи: перекройте её вентилем.";
            }

            return FindHeater(room) is { } name ? Localization.Get("Комнату греет {0}: погасите или отведите в другую комнату.", name) : "Отведите в комнату попрохладнее, лучше всего в подвал.";
        }

        public string GetForDryness(Vector2Int cell) {
            return _rooms.Get(cell).IsOutdoors ? "На улице сухо: отведите в комнату, где воздух влажнее." : "Поставьте в тёплом углу таз с водой.";
        }

        public string GetForDampness(Vector2Int cell) {
            Room room = _rooms.Get(cell);
            if (room.IsOutdoors) {
                return "На улице сыро: отведите в сухую комнату.";
            }

            _climate.GetHumidityReasons(room, _reasons);
            return FindStrongest(true) is ClimateReasons.Draught or ClimateReasons.StreetDraught ? "Сырость идёт из проёма: занавесьте его." : "Найдите комнату посуше или поставьте осушитель.";
        }

        // Список уже отсортирован по силе
        private string FindStrongest(bool isRaising) {
            foreach (ClimateReason reason in _reasons) {
                if (reason.Degrees > 0f == isRaising) {
                    return reason.Key;
                }
            }

            return null;
        }

        // Прибор, который можно погасить. Гудящий сосед и свои роботы не в счёт
        private string FindHeater(Room room) {
            string name = null;
            float heat = 0f;
            IReadOnlyList<IClimateSource> sources = ActiveObjects<IClimateSource>.All;
            for (int i = 0; i < sources.Count; i++) {
                if (sources[i] is Appliance and INamedClimateSource named && named.Heat > heat && _rooms.Get(named.Cell) == room) {
                    name = named.NameKey;
                    heat = named.Heat;
                }
            }

            return name;
        }
    }
}

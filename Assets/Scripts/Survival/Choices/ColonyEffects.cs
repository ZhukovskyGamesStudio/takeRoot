using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Survival {
    // Чем платят и что получают за решение: склад, заряд, тепло и память поселенцев
    public class ColonyEffects {
        private readonly ColonyState _colony;
        private readonly IStorageService _storages;
        private readonly IMoodService _mood;
        private readonly GameClock _time;
        private readonly List<TimedHeat> _heats = new();

        public ColonyEffects(ColonyState colony, IStorageService storages, IMoodService mood, GameClock time) {
            _colony = colony;
            _storages = storages;
            _mood = mood;
            _time = time;
        }

        // Из кучи на полу не берём: её как раз могут нести
        public int CountStored(params ResourceType[] types) => _storages.Storages.Sum(s => types.Sum(s.GetAmount));

        public void Take(int amount, params ResourceType[] types) {
            foreach (ResourceType type in types) {
                foreach (Storage storage in _storages.Storages) {
                    int taken = Mathf.Min(amount, storage.GetAmount(type));
                    if (taken > 0) {
                        storage.Take(type, taken);
                        amount -= taken;
                    }
                }
            }
        }

        // Своих батарей, а не городских розеток
        public bool HasBatteries => GetBatteries().Any();

        public void Charge(float amount) {
            foreach (ElectricityLevel battery in GetBatteries().OrderBy(b => b.CurrentElectricity.Value)) {
                float added = Mathf.Min(amount, battery.maxElectricity - battery.CurrentElectricity.Value);
                if (added > 0f) {
                    battery.ChangeElecticity(added);
                    amount -= added;
                }
            }
        }

        public void Warm(Race race, string nameKey, float heat, float hours) {
            Room room = _colony.FindBedroom(race);
            if (room == null) {
                return;
            }

            TimedHeat source = new() { NameKey = nameKey, Cell = _colony.GetMiddle(room), Heat = heat, EndHour = _time.Hours + hours };
            ActiveObjects<IClimateSource>.Add(source);
            _heats.Add(source);
        }

        public void Remember(Race race, string key, float mood, float hours) {
            foreach (AI.Settler settler in ActiveObjects<AI.Settler>.All) {
                if (settler.Race == race && !settler.Data.Dead) {
                    _mood.Remember(settler, key, mood, hours);
                }
            }
        }

        public void RememberAll(string key, float mood, float hours) {
            Remember(Race.Plants, key, mood, hours);
            Remember(Race.Robots, key, mood, hours);
        }

        public void Expire() {
            foreach (TimedHeat heat in _heats) {
                if (_time.Hours >= heat.EndHour) {
                    ActiveObjects<IClimateSource>.Remove(heat);
                }
            }

            _heats.RemoveAll(h => _time.Hours >= h.EndHour);
        }

        public void Dispose() {
            foreach (TimedHeat heat in _heats) {
                ActiveObjects<IClimateSource>.Remove(heat);
            }

            _heats.Clear();
        }

        private static IEnumerable<ElectricityLevel> GetBatteries() => ActiveObjects<IChargingPlace>.All.OfType<ElectricityLevel>();
    }
}

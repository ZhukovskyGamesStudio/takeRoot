using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Survival {
    // Числа в текстах берутся из настроек игры: {MoodConfig.Sad}, {MoodConfig.SadSpeed:0%}, у зверей, людей и растений грядки по виду: {Bear.TrapHours}, {Potato.Needs.WitherHours}. Поменялся баланс — поменялась и страница
    public class GuideValues {
        private static readonly Regex _pattern = new(@"\{(\w+)\.([\w.]+)(?::([^}]+))?\}");

        private readonly Dictionary<string, ScriptableObject> _configs;

        public GuideValues(IEnumerable<CreatureConfig> creatures, IEnumerable<FarmingPlantConfig> plants, params ScriptableObject[] configs) {
            _configs = configs.ToDictionary(c => c.GetType().Name);
            foreach (CreatureConfig creature in creatures) {
                _configs[creature.Kind.ToString()] = creature;
            }

            foreach (FarmingPlantConfig plant in plants) {
                _configs[plant.PlantType.ToString()] = plant;
            }
        }

        public string Fill(string text) => _pattern.Replace(text, match => {
            object value = _configs.TryGetValue(match.Groups[1].Value, out ScriptableObject config) ? config : null;
            foreach (string part in match.Groups[2].Value.Split('.')) {
                value = Read(value, part);
            }

            if (value is not IFormattable number) {
                Debug.LogError($"Guide: no such value {match.Value}");
                return "?";
            }

            string format = match.Groups[3].Success ? match.Groups[3].Value : value is float ? "0.##" : null;
            return number.ToString(format, CultureInfo.InvariantCulture);
        });

        private static object Read(object owner, string name) {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;
            Type type = owner?.GetType();
            return type?.GetField(name, flags)?.GetValue(owner) ?? type?.GetProperty(name, flags)?.GetValue(owner);
        }
    }
}

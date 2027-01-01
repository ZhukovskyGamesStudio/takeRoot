using System.Collections.Generic;

namespace Survival {
    public static class TraitBook {
        public static readonly Dictionary<SettlerTrait, TraitInfo> All = new() {
            [SettlerTrait.LovesDry] = new TraitInfo {
                Name = "любит сухость", Description = "Пьёт вдвое меньше и хорошо чувствует себя в сухом воздухе, но сырость не выносит.",
                Races = RaceFlags.Plants
            },
            [SettlerTrait.FearsDark] = new TraitInfo {
                Name = "боится темноты", Description = "На свету работает быстрее, а в тёмном месте ему страшно."
            },
            [SettlerTrait.Loner] = new TraitInfo {
                Name = "одиночка", Description = "Радуется, когда рядом никого, и устаёт от тесной компании.", Opposite = SettlerTrait.Companionable
            },
            [SettlerTrait.Companionable] = new TraitInfo {
                Name = "душа компании", Description = "Поднимает настроение всем вокруг, но сам тоскует без соседей.", Opposite = SettlerTrait.Loner
            },
            [SettlerTrait.Freezing] = new TraitInfo {
                Name = "мерзляк", Description = "Ему нужно заметно теплее остальных, зато жара нипочём.", Races = RaceFlags.Plants
            },
            [SettlerTrait.ColdLover] = new TraitInfo {
                Name = "моржовый мотор", Description = "На морозе счастлив и работает быстрее, но перегревается раньше других.", Races = RaceFlags.Robots
            },
            [SettlerTrait.Humming] = new TraitInfo {
                Name = "гудит", Description = "Греет комнату не хуже батареи, но мешает спать всем рядом.", Races = RaceFlags.Robots
            },
            [SettlerTrait.Hoarder] = new TraitInfo {
                Name = "барахольщик", Description = "Счастлив среди хлама и обыскивает быстрее, но в чистой комнате грустит.", Opposite = SettlerTrait.Tidy
            },
            [SettlerTrait.EarlyBird] = new TraitInfo {
                Name = "жаворонок", Description = "До обеда работает быстрее всех, а к вечеру еле шевелится.", Opposite = SettlerTrait.NightOwl
            },
            [SettlerTrait.NightOwl] = new TraitInfo {
                Name = "сова", Description = "Ночью бодр и быстр, а утром раскачивается.", Opposite = SettlerTrait.EarlyBird
            },
            [SettlerTrait.Tidy] = new TraitInfo {
                Name = "аккуратист", Description = "Первым берётся за уборку и радуется порядку, но хлам выводит его из себя.", Opposite = SettlerTrait.Hoarder
            },
            [SettlerTrait.Sensitive] = new TraitInfo {
                Name = "чуткий к явлению", Description = "Заранее чувствует странную погоду и любит аномалии, но сама она его пугает."
            }
        };
    }
}

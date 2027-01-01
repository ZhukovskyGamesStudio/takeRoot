using System.Collections.Generic;

namespace Survival {
    public static class TraitBook {
        public static readonly Dictionary<SettlerTrait, TraitInfo> All = new() {
            [SettlerTrait.LovesDry] = new TraitInfo {
                Name = "любит сухость", Description = "жажда -50 %, нужен сухой воздух",
                Races = RaceFlags.Plants
            },
            [SettlerTrait.FearsDark] = new TraitInfo {
                Name = "боится темноты", Description = "на свету работа +12 %, в темноте настроение -9"
            },
            [SettlerTrait.Loner] = new TraitInfo {
                Name = "одиночка", Description = "один +6, в толпе -8", Opposite = SettlerTrait.Companionable
            },
            [SettlerTrait.Companionable] = new TraitInfo {
                Name = "душа компании", Description = "соседям +4, в компании +5, один -6", Opposite = SettlerTrait.Loner
            },
            [SettlerTrait.Freezing] = new TraitInfo {
                Name = "мерзляк", Description = "нужно теплее на 4 гр.", Races = RaceFlags.Plants
            },
            [SettlerTrait.ColdLover] = new TraitInfo {
                Name = "моржовый мотор", Description = "на морозе работа +20 %, настроение +6", Races = RaceFlags.Robots
            },
            [SettlerTrait.Humming] = new TraitInfo {
                Name = "гудит", Description = "греет комнату, соседям по спальне -7", Races = RaceFlags.Robots
            },
            [SettlerTrait.Hoarder] = new TraitInfo {
                Name = "барахольщик", Description = "обыск +20 %, хлам +6, пусто -4", Opposite = SettlerTrait.Tidy
            },
            [SettlerTrait.EarlyBird] = new TraitInfo {
                Name = "жаворонок", Description = "до 13 ч работа +20 %, с 18 ч -15 %", Opposite = SettlerTrait.NightOwl
            },
            [SettlerTrait.NightOwl] = new TraitInfo {
                Name = "сова", Description = "с 20 ч работа +20 %, утром -15 %", Opposite = SettlerTrait.EarlyBird
            },
            [SettlerTrait.Tidy] = new TraitInfo {
                Name = "аккуратист", Description = "порядок +6, хлам -10", Opposite = SettlerTrait.Hoarder
            },
            [SettlerTrait.Sensitive] = new TraitInfo {
                Name = "чуткий к явлению", Description = "чует явление заранее, при нём -8"
            }
        };
    }
}

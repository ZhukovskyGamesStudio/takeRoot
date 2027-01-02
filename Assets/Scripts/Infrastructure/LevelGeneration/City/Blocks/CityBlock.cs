using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // Квартал: земля, со всех сторон ограниченная улицами, рекой, путями или опушкой
    public class CityBlock {
        public int Id;
        public BlockKind Kind;
        public YardKind Yard;
        public string Name;

        // Край земли квартала без улиц вокруг
        public List<Vector2> Outline;
        public Vector2 Center;
        public float Hectares;

        public readonly List<CityBuilding> Buildings = new();
        public readonly List<CityStreet> Streets = new();

        // Проезд мимо подъездов и отдельно выезды с него на улицы
        public readonly List<CityDrive> Drives = new();
        public readonly List<CityDrive> Exits = new();

        // Карманы для машин вдоль проезда и стоянка торгового центра
        public readonly List<RectInt> Pockets = new();
        public readonly List<RectInt> Lots = new();

        // Въезд на стоянку и выезд с неё, ворота школы и детского сада
        public readonly List<CityDrive> LotExits = new();

        // Пешеходная середина двора. null — двора нет
        public List<Vector2> Core;
        public readonly List<CityYardPart> Parts = new();

        // Пешком из двора на улицу между домами
        public readonly List<List<Vector2>> Footways = new();

        public bool IsApartments => Yard != YardKind.None;
    }

    // Площадка или сад внутри двора
    public class CityYardPart {
        public YardPartKind Kind;
        public RectInt Area;
    }

    public enum YardPartKind {
        Playground,
        SportGround,
        Garden
    }

    // Чем занята середина двора
    public enum YardKind {
        None,
        Small,
        Ordinary,
        Garden,
        Club,
        Kindergarten,
        School
    }

    // Что стоит вдоль одной стороны квартала
    public enum BlockSideUse {
        Houses,
        Steps,
        Trade,
        Garden,
        Garages
    }
}

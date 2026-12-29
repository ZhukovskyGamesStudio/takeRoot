using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // Сети всего города: откуда всё приходит и по каким улицам идут магистрали. Размеры в метрах
    public class CityUtilities {
        public readonly List<CityFacility> Facilities = new();
        public readonly List<CityMain> Mains = new();
    }

    // Место под станцию. Самих построек пока нет, в её клетку войти нельзя
    public class CityFacility {
        public FacilityKind Kind;
        public RectInt Area;
        public string Name;
    }

    // Кусок магистрали между двумя узлами. От From к To течёт всё, кроме стоков: те текут обратно
    public class CityMain {
        public NetworkKind Kind;
        public List<Vector2> Points;

        // Под какой улицей лежит. null — идёт своей дорогой
        public CityStreet Street;
        public bool IsOverhead;

        // Главная магистраль, а не распределительная сеть
        public bool IsTrunk;
    }

    public enum FacilityKind {
        // ТЭЦ: и ток, и тепло на весь город
        HeatPlant,

        // Городская подстанция 110/10 кВ
        Substation,

        // Скважины, резервуары и насосная
        WaterIntake,

        // Очистные сооружения: ниже города по реке
        SewageWorks,

        // Газ приходит из магистрального газопровода
        GasGate
    }
}

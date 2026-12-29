using System.Collections.Generic;
using System.Linq;

namespace LevelGeneration {
    // Коммуникации готового города. Улицы и дома уже стоят и не меняются, случайных чисел здесь нет
    public class CityUtilitiesPlanner {
        // Девятиэтажкам газ не положен
        private const int MaxGasStoreys = 5;

        private readonly CityPlan _plan;

        public CityUtilitiesPlanner(CityPlan plan) {
            _plan = plan;
        }

        public void Create() {
            HashSet<UnityEngine.Vector2Int> open = CityCells.FindOpen(_plan).Keys.ToHashSet();
            new CityFacilityPlanner(_plan, open).Plan();
            new CityUtilityPlacer(_plan).Place();
            new CityMainsPlanner(_plan, open).Plan();
        }

        public static bool HasGas(CityBuilding building) => building.Kind == BuildingKind.PrivateHouse || CityCells.IsApartments(building) && building.Storeys <= MaxGasStoreys;
    }
}

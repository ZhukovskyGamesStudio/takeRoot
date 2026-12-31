using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Что не так дома: топливо, вода, комнаты обеих рас, пустой проращиватель
    public class HomeGoals {
        // Запас у порогов, чтобы цель не мигала
        private const float SpareDays = 0.5f, SpareDegrees = 1.5f, SpareHumidity = 5f, FullShare = 0.95f;

        private readonly GoalsConfig _config;
        private readonly ColonyState _colony;
        private readonly IWeatherService _weather;
        private readonly IRoomService _rooms;
        private readonly IClimateService _climate;
        private readonly IPopulationService _population;
        private readonly ICityDecayService _city;
        private readonly IResearchService _research;
        private readonly HouseSearch _houses;
        private readonly ClimateAdvice _advice;

        public HomeGoals(GoalsConfig config, ColonyState colony, IWeatherService weather, IRoomService rooms, IClimateService climate, IPopulationService population, ICityDecayService city,
            IResearchService research, HouseSearch houses) {
            _config = config;
            _colony = colony;
            _weather = weather;
            _rooms = rooms;
            _climate = climate;
            _population = population;
            _city = city;
            _research = research;
            _houses = houses;
            _advice = new ClimateAdvice(rooms, climate);
        }

        public IEnumerable<StateGoal> Create() => new[] {
            new StateGoal(Race.None, LookAtWater),
            new StateGoal(Race.None, LookAtFuel),
            new StateGoal(Race.Plants, LookAtPlantRoom),
            new StateGoal(Race.Robots, LookAtRobotRoom),
            new StateGoal(Race.Plants, LookAtGerminator)
        };

        // Снег и дождь поселенцы носят в кулеры и сами, но весной снег сойдёт, а следующий дождь ещё когда
        private bool LookAtWater(StateGoal goal) {
            bool isRunning = _city.IsRunning(NetworkKind.ColdWater);
            if (isRunning && !_city.Upcoming.Any(s => s.Kind == NetworkKind.ColdWater && !s.IsOutage && s.HoursLeft <= _config.WaterWarningHours)) {
                return false;
            }

            float days = _colony.CountWaterDays();
            if (days >= _config.WaterDays + (goal.IsOpen ? SpareDays : 0f)) {
                return false;
            }

            string title = Localization.Get(isRunning ? "Воды на {0} дн., а водопровод скоро пересохнет" : "Воды на {0} дн., а водопровода нет", Format(days));
            string hint = Localization.Get("Под открытым небом бак сам собирает дождь и снег, а кулеры наполняются из него. В мороз вода в нём замерзает, но не пропадает: весной оттает. В доме бак не замёрзнет, зато и дождя не поймает. Пока лежит снег, растения топят его сами, но к весне он сойдёт.");
            List<WaterTank> outdoors = ActiveObjects<WaterTank>.All.Where(t => _rooms.Get(Vector2Int.RoundToInt(t.transform.position)).IsOutdoors).ToList();
            if (outdoors.Count == 0) {
                string step = _research.IsResearched(Research.OwnWater) ? "поставить бак под открытым небом" : "изучить «Свою воду»: она открывает бак";
                return goal.Show(title, Localization.Get(step), hint, HouseSearch.GetEntrance(_houses.HomeHouse));
            }

            // Второй бак нужен, только когда первый уже не вмещает
            float stored = outdoors.Sum(t => t.Stored), capacity = outdoors.Sum(t => t.Capacity);
            Vector2 place = outdoors[0].transform.position;
            return stored < capacity * FullShare
                ? goal.Show(title, Localization.Get("набрать в баки дождя или снега"), hint, place, Mathf.FloorToInt(stored), Mathf.RoundToInt(capacity))
                : goal.Show(title, Localization.Get("поставить на улице ещё один бак"), hint, place);
        }

        private bool LookAtFuel(StateGoal goal) {
            if (_weather.Season.Value != Season.Winter) {
                return false;
            }

            List<Burner> stoves = ActiveObjects<Burner>.All.Where(b => b is not Generator && !_rooms.Get(b.Cell).IsOutdoors).ToList();
            if (stoves.Count == 0) {
                return false;
            }

            float winterDays = _weather.DaysInSeason - _weather.DayOfSeason + 1 - _weather.Hour / GameCalendar.HoursInDay;
            float fuelDays = (_colony.CountFuelHours() + stoves.Sum(s => s.HoursLeft)) / GameCalendar.HoursInDay / stoves.Count;
            if (fuelDays >= winterDays + (goal.IsOpen ? SpareDays : 0f)) {
                return false;
            }

            Burner weakest = stoves.OrderBy(s => s.HoursLeft).First();
            return goal.Show(Localization.Get("Топлива не хватит до весны"),
                Localization.Get("запас на {0} дн., а зимы ещё {1} дн.", Format(fuelDays), Format(winterDays)),
                Localization.Get("Печка в мороз горит почти без остановки. Уголь лежит в подвалах, доски дают старые шкафы в чужих домах (команда «разобрать»). Генератор ест тот же уголь: решите вместе, что важнее."), weakest.transform.position);
        }

        private bool LookAtPlantRoom(StateGoal goal) {
            Room room = _colony.FindBedroom(Race.Plants);
            if (room == null) {
                return false;
            }

            float temperature = _climate.GetTemperature(room);
            if (temperature >= _config.WarmRoom + (goal.IsOpen ? SpareDegrees : 0f)) {
                return false;
            }

            Vector2Int place = _colony.GetMiddle(room);
            return goal.Show(Localization.Get("В комнате растений холодно"), Localization.Get("сейчас {0} гр., нужно {1}", Mathf.RoundToInt(temperature), Mathf.RoundToInt(_config.WarmRoom)),
                Localization.Get(_advice.GetForCold(place)), place);
        }

        // Роботам зимой мешает не холод, а печка соседей и сырость
        private bool LookAtRobotRoom(StateGoal goal) {
            Room room = _colony.FindBedroom(Race.Robots);
            if (room == null) {
                return false;
            }

            Comfort comfort = Comfort.Get(Race.Robots);
            Vector2Int place = _colony.GetMiddle(room);
            float temperature = _climate.GetTemperature(room), humidity = _climate.GetHumidity(room);
            if (temperature > comfort.BearableMax - (goal.IsOpen ? SpareDegrees : 0f)) {
                return goal.Show(Localization.Get("В комнате роботов жарко"), Localization.Get("сейчас {0} гр., нужно не больше {1}", Mathf.RoundToInt(temperature), Mathf.RoundToInt(comfort.BearableMax)),
                    Localization.Get(_advice.GetForHeat(place)), place);
            }

            if (humidity > comfort.HumidityBearableMax - (goal.IsOpen ? SpareHumidity : 0f)) {
                return goal.Show(Localization.Get("В комнате роботов сыро"), Localization.Get("влажность {0}%, нужно не больше {1}%", Mathf.RoundToInt(humidity), Mathf.RoundToInt(comfort.HumidityBearableMax)),
                    Localization.Get(_advice.GetForDampness(place)), place);
            }

            return false;
        }

        // Первый росток ведёт обучающая цель, дальше напоминаем сами
        private bool LookAtGerminator(StateGoal goal) {
            if (_population.CountArrived(SettlerOrigin.Grown) == 0 || !_population.HasRoomFor(Race.Plants) || !_colony.HasSeedsForSprout()) {
                return false;
            }

            Germinator free = ActiveObjects<Germinator>.All.FirstOrDefault(g => !g.IsGrowing);
            return free != null && goal.Show(Localization.Get("Проращиватель пустует"), Localization.Get("посадить ещё одного поселенца"),
                Localization.Get("Семена и земля есть. Росту нужны три дня, тепло и свет: чем раньше посадите, тем раньше появятся лишние руки."), free.transform.position);
        }

        private static string Format(float days) => days.ToString("0.#");
    }
}

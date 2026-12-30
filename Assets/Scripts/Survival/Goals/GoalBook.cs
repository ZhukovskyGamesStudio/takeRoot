using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Все цели первой партии: чему и в каком порядке учат, зачем и как
    public class GoalBook {
        private const int FirstWater = 40, FirstCharge = 100;

        private readonly GoalsConfig _config;
        private readonly ColonyState _colony;
        private readonly IPopulationService _population;
        private readonly IWeatherService _weather;
        private readonly IDenService _den;
        private readonly IResearchService _research;
        private readonly GameClock _time;
        private bool _wasWinter;

        // Весна после зимы, а не та, с которой мог начаться год
        public bool HasSurvivedWinter { get; private set; }
        public bool IsDenCleared => _den.Den == null || _den.IsCleared;

        public GoalBook(GoalsConfig config, ColonyState colony, IPopulationService population, IWeatherService weather, IDenService den, IResearchService research, GameClock time) {
            _config = config;
            _colony = colony;
            _population = population;
            _weather = weather;
            _den = den;
            _research = research;
            _time = time;
        }

        public void Watch() {
            _wasWinter |= _weather.Season.Value == Season.Winter;
            HasSurvivedWinter |= _wasWinter && _weather.Season.Value == Season.Spring;
        }

        // Каждая цепочка показывает одну цель за раз
        public List<List<GoalPlan>> CreateChains() => new() { CreatePlants(), CreateRobots(), CreateHome(), CreateWinter(), CreateDen() };

        private List<GoalPlan> CreatePlants() => new() {
            new GoalPlan(Race.Plants, "Запасти воду", "Без воды растения гибнут на второй день. Постройте кулер: растения сами наполнят его и будут из него пить.")
                .Step("построить кулер", () => ActiveObjects<Cooler>.All.Count > 0)
                .Step("набрать воды", _colony.CountWater, () => FirstWater),
            new GoalPlan(Race.Plants, "Уложить растения спать", "На голой земле растения спят плохо и просыпаются не в духе. Их кровати есть в книге построек. Летом хорошо и на улице, но к осени кровати понадобятся в тёплой комнате.")
                .Step("кровати для растений", () => _colony.CountBeds(Race.Plants), () => _population.Count(Race.Plants)),
            new GoalPlan(Race.Plants, "Вырастить новенького", "Больше рук — больше дел за день. Семена лежат на кухнях и в кладовых. Поставьте проращиватель в тепле и на свету, посадите ромашку и поливайте: через три дня она станет поселенцем.")
                .Step("изучить проращивание", () => _research.IsResearched(Research.Sprouting))
                .Step("построить проращиватель", () => ActiveObjects<Germinator>.All.Count > 0)
                .Step("посадить семена", () => HasSprout() || HasGrown())
                .Step("дождаться нового поселенца", HasGrown)
        };

        private List<GoalPlan> CreateRobots() => new() {
            new GoalPlan(Race.Robots, "Найти ток", "Разряженный робот погибает. Отметьте тёмную комнату кнопкой «исследовать» (E): там могут быть розетки. Пока в городе есть ток, роботы сами подключаются к розеткам в разведанных комнатах. Сеть скоро отключат, поэтому заранее постройте свою динамо-машину или батарею.")
                .Step("разведать дом (E) и найти розетку с током", () => _colony.HasLivePlace(Race.Robots))
                .Step("накопить ток в динамо или батарее", _colony.CountCharge, () => FirstCharge),
            new GoalPlan(Race.Robots, "Уложить роботов спать", "На полу робот отдыхает вдвое дольше. Поставьте кровати роботов в прохладной комнате: в жаре они перегреваются.")
                .Step("кровати для роботов", () => _colony.CountBeds(Race.Robots), () => _population.Count(Race.Robots)),
            new GoalPlan(Race.Robots, "Починить новенького", "В домах спят сломанные тостеры и лампы, над ними мерцает искра. Постройте ремонтный стенд у розетки или батареи, прикажите отнести на него находку и принесите детали.")
                .Step("изучить починку роботов", () => _research.IsResearched(Research.RobotRepair))
                .Step("построить ремонтный стенд", () => ActiveObjects<RepairStand>.All.Count > 0)
                .Step("починить робота", HasRepaired)
        };

        private List<GoalPlan> CreateHome() => new() {
            new GoalPlan(Race.None, "Осмотреть свой дом", "Стены здесь не строят, поэтому сначала узнайте, какие комнаты есть: светлая у окна для растений, прохладная для роботов. Нажмите «исследовать» (E) и укажите тёмное место, шкафы обыскивают кнопкой (S).")
                .Step("разведать комнаты кнопкой (E)", _colony.CountExploredRooms, () => _config.RoomsToExplore),
            new GoalPlan(Race.None, "Искать дальше", "Своих шкафов хватит на пару дней. Поднимитесь на другие этажи, выломайте двери квартир и загляните к соседям: доски, уголь и семена теперь там. Отправляйте двоих, а не всех, и следите за медведем.")
                .Step("заглянуть в другие комнаты дома", _colony.CountExploredRooms, () => Mathf.Min(_config.FarRoomsToExplore, _colony.RoomsAtHome))
                .Step("зайти в чужие дома", _colony.CountExploredHouses, () => _config.HousesToExplore)
        };

        private List<GoalPlan> CreateWinter() => new() {
            new GoalPlan(Race.None, "Подготовиться к зиме", "Зимой на улице до −15, а город останется без тока, воды и тепла. Растения выживут только в тёплой комнате с печкой, роботам нужен свой ток. Договоритесь, кому какая комната, и сделайте запасы до двенадцатого дня.")
                .Step("кровати растений в тёплой комнате", _colony.CountWarmBeds, () => _population.Count(Race.Plants))
                .Step("растопить свою печку", _colony.HasOwnHeat)
                .Step("запас топлива", _colony.CountFuel, () => _config.FuelForWinter)
                .Step("запас воды", _colony.CountWater, () => _config.WaterForPlant * _population.Count(Race.Plants))
                .Step("запас заряда", _colony.CountCharge, () => _config.ChargeForRobot * _population.Count(Race.Robots))
                .OpenWhen(() => _time.Day >= _config.WinterReminderDay && !_wasWinter),
            new GoalPlan(Race.None, "Пережить зиму", "Держите печку растопленной, а растения рядом с ней. Роботам холод нравится, но их комната не должна промёрзнуть совсем. С весной всё снова пойдёт в рост.")
                .Step("дожить до весны", GetWinterDays, GetWinterLength)
                .OpenWhen(() => _wasWinter)
        };

        private List<GoalPlan> CreateDen() => new() {
            new GoalPlan(Race.None, "Позже: освободить магазин", "В магазине устроил берлогу медведь. Внутри много добра и холодная кладовая. В драке он сильнее, поэтому сначала окрепните, а потом выживайте его ловушками, приманкой, шумом и светом.")
                .Step("прогнать медведя насовсем", () => _den.IsCleared)
                .OpenWhen(() => _den.Den != null)
        };

        // Последний шаг закрывает только сама весна
        private int GetWinterDays() => HasSurvivedWinter ? int.MaxValue : _weather.DayOfSeason - 1;
        private int GetWinterLength() => HasSurvivedWinter ? 1 : _weather.DaysInSeason;

        private bool HasGrown() => _population.CountArrived(SettlerOrigin.Grown) > 0;
        private bool HasRepaired() => _population.CountArrived(SettlerOrigin.Repaired) + _population.CountArrived(SettlerOrigin.Assembled) > 0;

        private static bool HasSprout() {
            foreach (Germinator germinator in ActiveObjects<Germinator>.All) {
                if (germinator.IsGrowing) {
                    return true;
                }
            }

            return false;
        }
    }
}

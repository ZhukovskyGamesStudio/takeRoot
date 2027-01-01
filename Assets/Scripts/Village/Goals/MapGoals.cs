using System.Collections.Generic;
using System.Linq;
using GameResources;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Зачем выходить из дома: берлога, находки у аномалий, спящая техника, необысканные дома
    public class MapGoals {
        private const string Hibernation = "Спячка";

        private readonly GoalsConfig _config;
        private readonly ColonyState _colony;
        private readonly IWeatherService _weather;
        private readonly IRoomService _rooms;
        private readonly IFogOfWarService _fog;
        private readonly IResourceManager _resources;
        private readonly IDenService _den;
        private readonly ISleeperService _sleepers;
        private readonly HouseSearch _houses;

        public MapGoals(GoalsConfig config, ColonyState colony, IWeatherService weather, IRoomService rooms, IFogOfWarService fog, IResourceManager resources, IDenService den, ISleeperService sleepers, HouseSearch houses) {
            _config = config;
            _colony = colony;
            _weather = weather;
            _rooms = rooms;
            _fog = fog;
            _resources = resources;
            _den = den;
            _sleepers = sleepers;
            _houses = houses;
        }

        public IEnumerable<StateGoal> Create() => new[] {
            new StateGoal(Race.None, LookAtDen),
            new StateGoal(Race.None, LookAtArtifact),
            new StateGoal(Race.Robots, LookAtKnownRobot),
            new StateGoal(Race.None, LookAtHiddenRobot),
            new StateGoal(Race.None, LookAtHouse)
        };

        private bool LookAtDen(StateGoal goal) {
            if (_den.Den == null || _den.IsCleared) {
                return false;
            }

            if (_den.StateText == Hibernation) {
                List<LootContainer> inside = ActiveObjects<LootContainer>.All.Where(c => _den.Den.Cells.Contains(c.Cell)).ToList();
                int left = inside.Count(c => c.CanSearch);
                return left > 0 && goal.Show(Localization.Get("Медведь в спячке: берлогу можно обыскать"), Localization.Get("обыскать шкафы берлоги"),
                    Localization.Get("До весны он не встанет сам, но шум его разбудит. Идите вдвоём-втроём, ничего там не ломайте и не разбирайте. Внутри уголь, ткань и микросхемы."), _den.MarkPosition, inside.Count - left, inside.Count);
            }

            if (_den.Attachment <= _config.WeakAttachment) {
                return goal.Show(Localization.Get("Медведь готов уйти"), Localization.Get("держится за берлогу на {0}%", Mathf.RoundToInt(_den.Attachment)),
                    Localization.Get("Ещё немного, и он уйдёт насовсем. Приманка подальше от магазина, свет внутри и шум по ночам отваживают быстрее всего."), _den.MarkPosition);
            }

            return _weather.Season.Value == Season.Spring && goal.Show(Localization.Get("Медведь проснулся голодным"), Localization.Get("отвадить его: держится на {0}%", Mathf.RoundToInt(_den.Attachment)),
                Localization.Get("Весной он бродит по всей округе. Уводите его приманкой прочь от дома, ставьте ловушки, а пока он ходит, обыскивайте берлогу."), _den.MarkPosition);
        }

        private bool LookAtArtifact(StateGoal goal) {
            foreach (Resource resource in _resources.ResourcesOnGround) {
                if (resource == null || !ArtifactShowcase.IsArtifact(resource.Type)) {
                    continue;
                }

                Vector2Int cell = Vector2Int.RoundToInt(resource.transform.position);
                if (IsKnown(cell) && _rooms.Get(cell).IsOutdoors) {
                    return goal.Show(Localization.Get("У аномалии лежит находка"), Localization.Get("принести домой: {0}", resource.Type.GetNameKey()), Localization.Get(GetArtifactHint(resource.Type)), cell);
                }
            }

            return false;
        }

        private static string GetArtifactHint(ResourceType type) => type switch {
            ResourceType.ArtifactEmber => "Уголёк греет комнату без топлива, но сушит воздух и мешает спать. Растениям он нужнее, роботы его не обрадуются. Обходите саму аномалию.",
            ResourceType.ArtifactFrost => "Студень холодит и разводит сырость. Роботам приятно, растениям зимой опасно. Решите, в чью комнату его положить.",
            ResourceType.ArtifactGlow => "Искра светит растениям даже зимой, но рядом с ней никто не выспится. Решите, где её держать.",
            _ => "Находка успокаивает всех в комнате, но усыпляет за работой. Решите, чьей расе она нужнее."
        };

        private bool LookAtKnownRobot(StateGoal goal) {
            Sleeper robot = _sleepers.FindKnownRobot(_houses.Home, Race.Robots);
            return robot != null && goal.Show(Localization.Get("Найдена спящая техника: {0}", robot.Subrace.GetNameKey()),
                Localization.Get(ActiveObjects<RepairStand>.All.Count == 0 ? "построить ремонтный стенд" : "отнести на ремонтный стенд"),
                Localization.Get("Выберите находку и прикажите отнести её на стенд. Для починки нужны металлолом, провода и микросхема."), robot.transform.position);
        }

        // Искру видно в окне, саму находку покажет только разведка
        private bool LookAtHiddenRobot(StateGoal goal) {
            if (_sleepers.FindKnownRobot(_houses.Home, Race.Robots) != null) {
                return false;
            }

            PlacedHouse house = _sleepers.All.Where(s => s.Race == Race.Robots && s.Target == null && !IsKnown(s.Cell)).Select(s => _rooms.Get(s.Cell).House).Where(h => h != null && h != _den.Den?.House)
                .OrderBy(_houses.GetDistance).FirstOrDefault();
            return house != null && goal.Show(Localization.Get(house == _houses.HomeHouse ? "Где-то в доме мерцает искра" : "В окне соседнего дома мерцает искра"), Localization.Get("разведать дом и найти технику"),
                Localization.Get("Там спит сломанный робот: после починки он станет поселенцем. Отметьте тёмные комнаты кнопкой «исследовать» (E). Лишний робот — это ещё и лишний потребитель тока."), HouseSearch.GetEntrance(house));
        }

        private bool LookAtHouse(StateGoal goal) {
            HouseSearch.Target target = _houses.FindNext(_den.Den?.House);
            return target != null && goal.Show(
                Localization.Get(target.IsBasement ? target.House == _houses.HomeHouse ? "Свой подвал ещё не осмотрен" : "В доме рядом есть подвал" : "Дом рядом ещё не обыскан"),
                Localization.Get("разведать комнаты"),
                Localization.Get(target.IsBasement
                    ? "В подвалах лежит уголь, зимой там теплее, чем на улице, а летом прохладно роботам. Растениям там темно: посылайте роботов."
                    : _weather.Season.Value == Season.Winter
                        ? "Своих запасов до весны не хватит: у соседей остались доски, ткань и еда. Выходите в ясный день, метель на улице растения не переживут."
                        : "У соседей остались доски, ткань и детали. Сухие дни весны лучше всего подходят для дальних походов."),
                HouseSearch.GetEntrance(target.House), target.Explored, target.Total);
        }

        private bool IsKnown(Vector2Int cell) => _fog.IsExplored(Race.Plants, cell) || _fog.IsExplored(Race.Robots, cell);
    }
}

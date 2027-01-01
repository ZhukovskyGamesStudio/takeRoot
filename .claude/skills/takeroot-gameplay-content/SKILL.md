---
name: takeroot-gameplay-content
description: >-
  Добавление и правка игрового контента Take Root: здание, рецепт крафта, растение, тип
  ресурса, occurence (явление/волна), квест, шутер/турель, электрический объект. Data-driven
  паттерн ScriptableObject + IConfigsProvider, host-authoritative правила, карта live-vs-legacy
  по геймплей-папкам. Используй при добавлении/правке геймплей-контента. Triggers: building,
  здание, crafting, рецепт, recipe, farming, растение, plant, resource, ресурс, occurence,
  явление, quest, квест, turret, турель, electricity, контент, IConfigsProvider, config.
---

# Take Root — игровой контент

> Сначала `takeroot-project-context`. Это большой кластер с «мёртвыми двойниками» — сверяйся со стеком перед правкой. Единая точка регистрации всех SO-списков — **`IConfigsProvider`**. Общий сетевой паттерн: `ServerRpc(RequireOwnership=false)` → мутация на хосте → `ClientRpc`-синк, гейт на `IsHost` (см. `takeroot-netcode`). Разделение хранения SO (`Resources/Configs` vs `Assets/Configs`) — в `takeroot-code-style`.

## Карта live-vs-legacy (контент)

| Система | Живое | Мёртвое |
|---|---|---|
| Building | `BuildingService` / `BuildingBlueprint` / `BuildingRecipeConfig` | `BuildingManager` / `BuildingPlan` |
| Crafting | `CraftingService` / `CraftingStation` / `CraftingRecipeConfig` | `CraftingManager` / `CraftingStationable` |
| Farming | весь новый стек | — |
| Электричество | `Colony/Electricity/` (per-object `ElectricityLevel`) | `Legacy/Power/` (сеть проводов) |
| Ресурсы | `Colony/GameResources/ResourcesManager` | `Legacy/Managers/ResourceManager` |
| Quests | — | целиком legacy (`QuestManager`/`GameEventsManager`) |
| Shoot/Tactical | — | legacy ECS (`ECSEntity`, привязка к `ObsoleteCoreEntryPoint`) |

## Добавить здание

Создай `BuildingRecipeConfig` (меню `Scriptable Objects/BuildingRecipeConfig`) в `Resources/Configs/BuildingRecipes`: `mainInfo`, `BuildingPrefab` (префаб с `CommandTarget`), `Footprint`, `RequiredBuildPoints`, `Ingridients`, `RequiredResearch`. Убедись, что попадает в `IConfigsProvider.GetAll<BuildingRecipeConfig>()`. Размещение **host-authoritative** (early-return при `!IsHost`). Шорткат: `AdminManager.IsInstaBuild`.

## Добавить рецепт крафта

`CraftingRecipeConfig`: `MainInfo`, `CraftingPoints`, `RequiredResources`, `ResultingResource`, `RequiredResearch`. Добавь в `StationData.AvailableCraftingRecipes` станции. Рецепт идентифицируется по `ResultingResource.ResourceType` — **станция не может держать два рецепта на один тип результата**. Результат спавнится в `InteractPos[0]` через `IResourceManager`. Хранение по GUID → `Assets/Configs/Crafting Recipes/<Station>/`.

## Добавить растение

Добавь в `enum FarmingPlantType`; создай `FarmingPlantConfig` (`PlantType`, `MainData`, `GrowthStages` float→Sprite, `DropOnHarvest`) в `Resources/Configs/FarmingPlants` → `IConfigsProvider.GetAll<FarmingPlantConfig>()`.
- Рост, жажда и гибель считаются одной формулой `PlantNeeds` (`Climate/Plants`) по `PlantPlace` клетки: тепло, свет, дождь, медный дождь. Числа у каждого растения свои, в `FarmingPlantConfig.Needs`; у проращивателя в `PopulationConfig.SproutNeeds`.
- Погибшее (`FarmingPlot.Wither`) само ждёт тепла и сажается заново. Грядку не переносят, в доме строят новую.
- Вода: `IWaterSupplyService.HasWater(cell)` и `TryTake(cell, …)` всегда с местом. Дождь и снег бесплатны только под открытым небом; в дом их приносит `Action_FetchWater` (запас в `Waterer`), умирающий от жажды пьёт на улице сам.
- ⚠️ Харвест **не уничтожает** растение (сбрасывает в `Growing`).
- ⚠️ Проверь инвертированную на вид семантику `NeedsWatering` перед правками ИИ.

## Добавить тип ресурса

Добавь в `enum ResourceType` (`Core/Items/ResourceType.cs`); префаб `Resource` в `ResourcesConfig.ResourcesPrefabs`; иконку в `ResourcesTable`; вес в `ResourcesConfig.ResourceWeights` (если спавнится случайно). Многие системы итерируют `Enum.GetValues` (пропуская `None`), поэтому потребители подхватят автоматически. Стандартная карта количеств — `SerializedDictionary<ResourceType,int>`.

## Добавить occurence (явление)

Occurence = **режиссёр эмерджентных угроз** (не путать с Quest). Добавь `OccurenceType` (если новая категория); создай `OccurenceConfig` (`Type`, `DifficultyCost`, `RandomPrefabToSpawn` с `NetworkBehaviour`) → `IConfigsProvider.GetAll<OccurenceConfig>()`. Host-only режиссёр на бюджете сложности спавнит **первый по порядку** доступный конфиг — **порядок в списке важен**. ⚠️ `PickSpawnPos` может зациклиться; LINQ `Max`/`Min` бросают на пустом списке поселенцев.

## Добавить квест/шаг (LEGACY-стек)

⚠️ Целиком на старом стеке (`QuestManager` = `IInitableInstance` через `ObsoleteCoreEntryPoint`/`GameEventsManager`). `QuestConfig` (меню `Quests/QuestConfig`) в `Resources/Quests`: `ID`, `Race`, `NextQuests`, `QuestStages`→`QuestStepPrefabs`, пререквизиты. Сабкласс `QuestStep`: подпишись на событие `GameEvents` в `Start`, вызови `FinishStep`. Шаги инстанцируются off-map в `(999,0,0)`. `StartQuest("door")` захардкожен. Миграция на новый стек — открытый вопрос к Гоше.

## Добавить шутер/турель или электрический объект (LEGACY ECS)

⚠️ `Shoot/*` и `Tactical/*` — **legacy ECS** на `ObsoleteCoreEntryPoint`. Турель: префаб `TurretEntity`/`ECSEntity` с `Shooter`/`Turret` + `TacticalInteractable` + `Gridable` + `Animator` + спавн-точкой снаряда + `RandomProjectileSelector`. Поток снаряда — через Animator-события; цели захардкожены на `AI.Zombie`. Электрообъект: добавь `ElectricityLevel` (+ опц. `Progress`/`DirectChargeCable`).

## Ток в домах

Все дома сгенерированного города: `HouseElectricity` собирает щитки дома, `HousePower` — один щиток: какие автоматы (`Circuits`) есть и какие включены, `Watch(автомат)` даёт поток «есть ли ток». `DistrictBuilder` подключает к нему потолочные лампы, фонарь у крыльца и всё, у чего есть `AutoLamp` (торшер, телевизор). **Новый прибор:** тип в `WiringPlanner.IsElectric`, а в `DistrictBuilder.DrawStorey` передай ему `power.Watch(socket.Circuit)`.
- Автомат переключает поселенец: клик по щитку (`SwitchPanel`) → окно `PanelInfoPart` → `IHouseSwitchService.Order` → `Job_FlipSwitches`. Автоматы (`Breaker`) и краны (`WaterValve`) идут одной дорогой через `IHouseSwitch`: новому выключателю в доме нужны только этот интерфейс и место в окне.
- **Вдвоём:** переключает хост, `HouseSwitchService` передаёт второму игроку приказы и положение каждого выключателя, тот просит через `Ask`. Выключатель узнают по `SwitchName` (место + `NameKey` + номер). Состояние приборов передаёт `BuildingsSharing`: постройке со своим состоянием нужен `ISharedBuilding`.
- **Зарядка роботов:** всё, откуда берут ток, реализует `IChargingPlace` и записано в `ActiveObjects<IChargingPlace>`: `ElectricityLevel` (батарея, динамо-машина) и `HouseSocket` (розетка без прибора, префаб `Prefabs/Structures/HouseSocket`). Робот идёт к ближайшему, к розетке — только в разведанной комнате. Снесённую постройку проверяй через `Exists()`, сравнение с null для интерфейса не сработает.
- Холодильник, плита, стиралка, микроволновка и компьютер подключены, но сами ничего не делают.

## Вода в домах

`HouseWater` (`Scripts/Colony/HouseSwitches`) — один на дом со всеми этажами: вводной кран у водомера, кран перед котлом и по крану (`WaterValve`) у каждого прибора. `HasCold`/`HasHot` — есть ли вода в трубах; без холодной нет и горячей. Кран прибора: компонент `HouseTap`, его ставит `DistrictBuilder.DrawStorey`; есть ли вода, говорит `HouseTap.Valve.IsLive`.
- Перекрывает поселенец. Кран прибора — в окне прибора. Ввод и котёл — в окне котла и водомера. Водомер спрятан в стене и выбирается только в линзе воды (`SwitchPanel._lens`, префаб `Prefabs/Structures/WaterMeter`).
- Приказ отклоняется, если дойти нельзя: закрытая дверь непроходима, пока её не сломают.
- Приборы пока только знают, сухие ли они: из кранов не пьют, вода не расходуется.

## Сети района

`DistrictUtilities` (`Scripts/Colony/HouseSwitches`) — живое состояние всех сетей клетки поверх `NetworkFlow`: дошла ли сеть до узла. `GetInlet(дом, сеть)` даёт ввод, `Watch(дом, сеть)` — поток «есть ли она». Дом живёт от своего ввода: погасла будка — гаснут все её дома и фонари.
- Отключается: будка и киоск (линии к домам, фонари), теплообменник и насосы (отопление, горячая вода), газовый шкаф, задвижки в водопроводных колодцах и тепловых камерах. Каждый выключатель — `UtilitySwitch : IHouseSwitch`, приказ идёт той же дорогой, что автомат щитка. У будки, теплообменника и насосов компонент `HouseTap`, у шкафов, щитов и люков — `SwitchPanel`.
- Горячую воду тепловой пункт делает из холодной и тепла: пропало одно — нет и её. Правила перехода сетей — `NetworkFlow.CanFeed`.
- **Новая постройка с сетями:** добавь её вводы в `InletPlacer`, планировщик дома в `HouseNetworksPlanner`, а если она сама раздаёт сеть — узел в `NetworkPlanner.AddBuildings`.
- Линзы вблизи показывают сети дома, а издали (`ICameraMovementService.IsFar`, порог `FarZoom`) дома закрыты крышами и видна только улица, её значки вдвое крупнее (`StreetNetworks`). Снимая проверочный кадр мельче 14, сначала включи `IsFar`, иначе выйдет то, чего в игре не бывает: раскрытый дом без сетей.
- В общей стене линии двух квартир лежат рядом: `HouseLens.SetLanes` даёт каждой дорожку с её стороны стены, общие линии дома идут посередине. Новый значок на линии сдвигай вместе с дорожкой, а розетки, щитки и счётчики оставляй ровно там, где они висят.
- Кабель от вводного щита к стоякам рисуется отдельно от ввода с улицы (`WiresLens.AddUnder`), иначе кажется, что ток щит обходит. На боковой стене лишнюю петлю у прибора убирает `CutLoop`.
- Стояк не ставят в клетку под окном или витриной любого из этажей (`HousePlan.IsUnderWindow`), а розетку в одном столбце со стояком, щитом или другой розеткой.
- Провод на улице кончается на опоре, на вводе или за краем карты (`OutgoingWire`), столбу без места ищут другое, в том числе через дорогу.
- Рисунок одной вещи меняется через `View` и список `Views` в `LevelGenerationConfig`: у киоска без воздушного ввода кабельный вид, в будке второй шкаф — силовой трансформатор.
- У опоры 10 кВ три вида: линия поперёк экрана, вглубь и угол (`NetworkPlanner.HangMidVoltage`). Провод вешается на свой изолятор вида. Меняешь рисунок опоры — поправь и точки изоляторов.
- Опоры 10 кВ ставятся в стороне от линии 0,4 кВ (`OverheadLinePlanner.IsUnderWires`). Что ближе, провод или опора, решает `PoleSilhouette` по каждому пикселю.
- Розетку квартиры не ставят над кабелем от вводного щита к стоякам (`RoomWiring.UnderFloor`): она казалась бы подключённой до щита. Правило мягкое, если другого места нет, розетка остаётся.
- Трубы теплового пункта и насосов — `HousePlan.FloorPipes` (`FloorPipe`): концы стоят точно на нарисованных патрубках, рисует `FloorPipeLines`. Сдвинул патрубок на рисунке — поправь числа в `HeatPointPipes`.
- Чтобы линии в линзе не читались ложной связью: у каждой квартиры своя дорожка из четырёх (`HouseLens.SpreadLanes`, полный перебор по цене; чем дорожка плоха самой квартире, считает `WiresLens.GetLaneCost`: розетка под чужим кабелем, отвод к лампе поперёк пучка); ввод в этажный щит — со своей стороны (`WiresLens.GetSlot`); в пучке кабелей ставится маленькая коробка (`IsBundle`), обычная накрыла бы соседей; поворот под чужим кабелем или под низом стояка закрывает коробка (`AddPartings`, `AddBoxes`); подводка под полом идёт рядом со стояком (`NetworkLens.MoveAside`).
- **Подвал:** у дома с подвалом вводы сетей приходят в него, а не на первый этаж. Трубы и кабели лежат в `HousePlan.Pipes` (`BasementPipe`: точки x, глубина, высота; на экране y = глубина + высота), прокладывает `Networks/Basements`, рисуют и мир (`BasementPipesView`), и линза. Новый вид концов — `BasementPipe.Start/End`. В узле ввода две клетки у входной стены свободны под вводы, оборудование стоит у дальней.
- Трассы подвала считаются в осях «вдоль, поперёк, высота» (`BasementAxes`). У пути есть цена за то, что труба закроет на экране: прибор, дверь, марш, лампу (`BasementSpace.AddView`). Новый прибор с патрубками добавляй в `BasementDevice.Flanges`, ввод ставь через `Inlets.Add` с `getPenalty`. Шкаф связи может сдвинуться при прокладке, его место читай после `HouseNetworksPlanner.PlanAll`.
- **Запреты и цена:** марш, шахта лифта и двери запрещены трубе жёстко (`BasementSpace.IsForbidden`), прибор только дорог.
- **Стояки:** места сначала бронируются (`ReserveRiser`), потом сдвигаются от чужих труб (`MoveRisers`), выход из потолка бери из `GetDrop`. Сдвиг в перекрытии — кусок `Ceiling`→`Ceiling` с `IsBuried`: он виден только в линзе. Так же в перекрытии идут кабели к стояку рядом со щитом и шкафом связи (`LiftRackCable`), иначе они свисают петлёй.
- **Концы труб:** `Ceiling`, `Floor` и `Wall` всегда закрыты розеткой, гильзой или кольцом. Проверяй на 50+ домах со всеми сторонами входа: на 18 часть обрывов не попадается. Труба, прошедшая внутри стены, на экране — две трубы, у каждой своя гильза. Сдвинул стояк — тяни за ним конец магистрали.
- **Лампы и коврики** окончательно встают после труб: `BasementLampsPlacer.MoveHidden` (не дальше 3 клеток, иначе полкомнаты в темноте), `BathMatShifter`.
- **Линза подвала:** линии строит `World/Overlays/BasementPipeWays` по пути, который нарисовал `PipeTiler` (`DrawnPipes`), а не по `HousePlan.Pipes`: тайлер сам сдвигает стояки до 18 px, и линия шла бы мимо трубы. Яркая линия идёт только по нарисованной трубе, скрытое в стене, перекрытии и земле бледное. Пересечение одного цвета без общего узла рисуется с тёмным разрывом, узел даёт только конец трубы, а не поворот рядом с чужой.
- **Наложения на экране** проверяй по нарисованным кускам (`PipeTiler.GetColumns`), а не по данным: стояк, уходящий из стены вглубь, рисуется до её среза. Правила: чужая отвесная труба не стоит за патрубками теплоузла, насосов и счётчика; чашка подъёма не садится на чужую трубу; кабель не ложится на трубу и кран; подача и обратка не идут в одном столбце.
- **Лежачие трубы:** несоединённые трубы одной сети держат на экране от 4 px между краями (`BasementRows`), иначе читаются одной. Отвод стока вдоль внутри поперечной стены рисуется на её лице (`PipeTiler.GetDrainFace`), сравнивать его с чужими трубами надо по этой глубине. Порядок в `PlanAll`: `BasementRows` до ламп, `BasementColumns` последним. После любого сдвига проверяй двери, приборы и лампы (`BasementColumns.GetCovered`).
- **Стояки из потолка:** стояк со своей врезкой виден всегда. Если место занято своей же сетью или он целиком в дальней стене, он сдвигается вдоль магистрали вместе с врезкой. Чашка не ложится на срез боковой стены, отвод от потолка идёт перед лотками вместе с краном, тенью и чашкой (`GetLayer`). Короткий отвод гаснет целиком, одной сеткой (`FindBends`, `PipeGroup.Span`).
- **Труба не идёт вдоль внутри продольной стены** дольше 3,6 клетки: на рисунке она обрывается на кромке и выходит из торца. Это чинит `BasementColumns.LeaveWalls` после раскладки, а не цена в `BasementSpace`. Труба, которая поворачивает внутри стены, уходит из неё уже после 1 клетки: ветка к своей магистрали поворачивает до поперечной стены. Порядок: `LeaveWalls` → `BasementRows` → лампы → `LeaveDoors` → `BasementColumns.Spread`. Остаток (63 прогона на 100 домов каждого вида, 45 из них в `Low`) уходит только сменой плана подвала.
- **Тройник на лице стены** не конец трубы: над ним кольцо, через которое она уходит в стену. К такой трубе отвод ведут не выше 5,2 клетки, иначе кольцу нет места.
- **Краны** не ставят на пересечение с чужой трубой и у её конца (запас 8 px, в тесноте 3). Нет места на своей прямой или соседнем куске отвода — крана нет. **Хомут** не ставят там, где он выглядывает из-за трубы впереди: читается фланцем.
- **Врезки:** каждое настоящее соединение видно тройником. Перемычка, спрятанная за трубой своей сети, получает муфту поверх (`AddCrossings`). Стояк и отвод над лежаком стоков врезаются по отдельности, сверху и снизу. Стояк, вошедший в угол своей трубы, не удалять.
- **Прозрачность:** труба гаснет вместе со стеной, которую закрывает. У перегородки и внутри неё кусок берёт прозрачность соседнего (`PipeTiler.GetGroup`), иначе посреди бледной трубы остаётся яркая заплатка.
- Видимые стоки в квартирах — `DrainPipesView`: сифоны, лежаки и стояки у стен.
- **Связь дома** хранится кусками в `HouseNetwork.Parts` (`TelecomPart`: ввод, стояк, линия квартиры, комнаты), новый кусок добавляй через `TelecomStorey.Lay`, в конце `Finish()`. Кому положен роутер, решает `TelecomRouters.HasInternet`, без случайных чисел. Живое состояние бери из `HouseTelecom`, а не из `DistrictUtilities`: там учтён ток.
- `HouseNodeType` хранится числом в `NetworksLensConfig`: новые значения только в конец.
- Карта города в меню показывает одну сеть за раз, остальные бледные (`CityMapPainter.PaintUtilities`).
- Чего нет: аварий, давления, расхода, холода в доме без отопления. Плита без газа и батарея без тепла только выглядят отключёнными в линзе.

## Кросс-режущее

- `IConfigsProvider` — единая регистрация всех SO-списков контента.
- Host-authoritative: `ServerRpc(RequireOwnership=false)` → мутация → `ClientRpc`, гейт `IsHost`.
- Не мешай legacy `ECSComponent` с сетевым `CommandTarget` на одном префабе.
- Избегай пер-кадровых `FindObjectsByType` и рекурсивного flood-fill (перф-смелл).
- ⚠️ `WorldState.GlobalEnergyChangeMultiplier` всегда 0 (потребитель закомментирован) — проверь у Гоши: баг или намеренно.
- ⚠️ `ResearchStation.StopWorking` дублирует `StartWorking` — проверь.

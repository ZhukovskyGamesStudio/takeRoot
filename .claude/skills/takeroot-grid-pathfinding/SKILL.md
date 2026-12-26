---
name: takeroot-grid-pathfinding
description: >-
  Пространственный слой Take Root: целочисленная сетка (1 юнит = 1 клетка), проходимость/
  occupancy, ТРИ сосуществующих A*-пасфайндера, тайлмап, туман войны, слои-этажи, host-only
  генерация уровня и её сетевой детерминизм. Используй при запросе/мутации проходимости,
  выборе/отладке пасфайндера, работе с тайлмапом, туманом, слоями, генерацией уровня, и при
  вопросах детерминизма пространственного состояния по сети. Triggers: grid, сетка, walkability,
  проходимость, occupancy, pathfinding, пасфайндинг, A*, AStar, GridService, tilemap, тайлмап,
  fog of war, туман войны, layers, слои, level generation, генерация уровня, Node, координаты.
---

# Take Root — сетка, пасфайндинг, мир

> Сначала `takeroot-project-context`. Кластер «коварный»: несколько пасфайндеров, две абстракции occupancy, координаты в стадии рефактора. Уточни выбор источника истины у Гоши (открытый вопрос).

## Координаты

- **1 мировой юнит = 1 клетка сетки**, без масштабирования.
- `GridObject.Init` — floor-to-int. ⚠️ `Gridable.VectorUtils.ToVector2Int` **флорит X и СЕЙЛИТ Y** (асимметрия → источник off-by-one).
- **Три типа координат, не взаимозаменяемы:** `int3` (живая сетка/`AStar`), `Vector2Int`+`Node` (legacy `AStarPathfinding`), `Point`+`NodeData` (`AStarPathfindingVertical`). Каждый завязан на свой источник occupancy.

## Два источника occupancy

- `MapFromSceneObjects` (`Dictionary<int3,bool>`, сканится из `GridObject`) → питает `GridService` + `AStar`.
- `Gridable` (`Vector2Int`-футпринты, `IsBlockingPath`/`IsBlockingView`) → питает только legacy-пасфайндеры.

Предпочитай `IGridService`, но знай, что муверы могут ходить через `Gridable`-пасфайндеры.

## Три пасфайндера — какой актуальный (разрешено по истории коммитов)

**Живой и самый свежий — int3 `AStar`** (`Pathfinder/AStar/AStar.cs`, `SimpleGraph`/`int3`): создан 2025-07-04, реальная работа до 2025-09-01, зарегистрирован как DI `IPathfindService`. **Это источник истины вперёд.**

Legacy (подключены через `ObsoleteCoreEntryPoint`, реальной работы нет — только mass-format 2025-08-26):
- `GridHelpers/AStarPathfinding` (`Vector2Int`, создан 2025-01-11) — зомби/мульти-таргет.
- `GridHelpers/AStarPathfindingVertical` (`Point`/3D, слои+варпы, создан 2025-05-27) — движение поселенца/зомби/зданий.
- `Pathfinder/AStar/IterativeDeepeningAStar` — не зарегистрирован, мёртв.

> ⚠️ **Нюанс вертикальности:** этажи/слои добавлялись в мае (`AStarPathfindingVertical`), но июльский int3 `AStar` (новее) их **не несёт** — `GridService` хардкодит `z=0`. Сейчас вертикальность живёт только в legacy-вертикальном пасфайндере. Понадобится вперёд — переносить в int3-стек (Гоша: «решим по ходу»).

## Запрос проходимости (правильно)

- Гарди `IGridService.OnMap(pos)` **до** `IsOccupiedPos(pos)` (иначе `KeyNotFoundException`). `true` = занято/заблокировано.
- Legacy-альтернативы: `AStarPathfinding.IsWalkable`, `Gridable.IsBlockingPath`.
- ⚠️ `FindPath` возвращает `null` и при throttling, и при отсутствии пути — **null-чек обязателен** (Mover может разыменовать null).

## Мутация сетки

- `IGridService.Occupy(GridObject)`/`Free(GridObject)`. `GridObject` с `Obstacle` сам занимает клетки в `Start` и освобождает в `OnDestroy`: вручную клетки не трогай. Клетка освобождается, только если её не накрывает другое препятствие (мебель у стен перекрывает клетки стен).
- `SimpleGraph` обновляется точечно, `MapFromSceneObjects.Version` растёт при каждом изменении, и `AStar` по нему сбрасывает сохранённые пути. Объекты тайлов стен пересоздаются после `CreateMap` (`ClearAndCombineTilemaps`), поэтому на разовый скан сцены полагаться нельзя.

## Порядок DI (`ServiceLocatorLoader_Main`)

Mock `IPathfindService` → затем `AStar` (после `CreateMap`/`CreateSimpleGraph`). Карта строится до `AStar`/`GridService`. Legacy `GridManager`/`AStarPathfinding(Vertical)`/`WarpManager`/`LayerManager` используют статический `ObsoleteCoreEntryPoint`-локатор.

## Тайлмап

`TilemapType` + `IsMain`. Поток объединения оркестрируется через `ClientRpc` `NetworkDataHolder` с захардкоженным ожиданием 0.5с (`//TODO`, race-prone, неидемпотентно). Туман-тайлмапы (`FogOfWarBlack`/`Grey`) находятся по типу. Кастомные `RuleTile`. ⚠️ Стены живут **и** на тайлмапе, **и** как `Gridable`/`WallTile` — удалять в обоих местах.

## Туман войны

Клиент-локальный, **по-расовый, не сетевой**. Обзор закрывают `GridObject` с флагом `BlocksView` (стены, двери; у высоких объектов только нижний ряд клеток). Видимость считается сразу по всем своим поселенцам. Стены рисует `WallsView`: целый тайл меняется на срезанный (пары в `FogOfWarConfig.WallTiles`), когда открыта клетка за стеной; туман с клеток под целой стеной снимается. Двери по тому же правилу делает полупрозрачными `DoorsView`. `FogRect`/`GridSize` должны примерно совпадать. Дебаг-инпут вшит в сервис. Туман рисует не тайлмап, а шейдер `TakeRoot/FogOfWar` (`FogLayerView`, по слою на серый и чёрный): маска вдвое мельче клетки (`TILES_PER_CELL`), а пиксель всегда 1/32 клетки. Тайлмапы остались только владельцами порядка отрисовки и цвета. Цвета, частота кадров и колыхание настраиваются в `Assets/Shaders/FogOfWar.mat`. У полных стен, к которым снизу примыкает другая стена, под верхушкой нарисован срез, а не обои. Объекты с `BlocksView` занимают на сетке только нижний ряд клеток (`GridObject.OccupiedSizeY`).

## Освещение

`LightingService` (`Assets/Scripts/Lighting`), клиент-локальный, на геймплей не влияет. `LightMap` считает свет на полу: улица это клетки без тайла `TilemapType.Floor`, стены и двери (`BlocksView`) свет не пускают, окна (`WallDecor.IsWindow`) и пустые проёмы пускают внутрь. `LightView` переводит его на экран двумя `Light2D` типа Sprite (день и лампы): целая стена освещена как пол перед ней, стекло как то, что за ним. Прибор светит, пока включён объект с компонентом `LightSource` (его же включает анимация работы). Числа в `Resources/Configs/LightingConfig`. `AutoLamp` на корне предмета включает его `Glow` (рисунок свечения неосвещаемым материалом плюс `LightSource`) в сумерках или на весь день; работает ли лампа, решает её клетка, а не `Random`, чтобы у игроков горели одни и те же. Цвет неба берётся из `IngameTimeConfig.DaynightLightColorGradient`. Темнее `LightingConfig.Darkest` не бывает нигде. Стёкла прозрачные: `SpriteMask` в префабе окна вырезает под ними стену (`VisibleOutsideMask` у тайлмапов стен и обоев), поэтому видно настоящую комнату или улицу. Ночью стёкла уличных окон (`WallDecor.Glow`) светятся цветом самой яркой лампы, которую видно из окна. Часы (`IngameTimeService`) тикают у каждого игрока сами, хост раз в 5 секунд сверяет их через `NetworkDataHolder.SetTimeOfDayClientRpc`. Новый предмет со светом, скопированный из другого префаба, должен получить свой `GlobalObjectIdHash` и попасть в `DefaultNetworkPrefabs`. Туман освещается только цветом неба (`_DaylightColor`).

## Этажи домов (живое, `Scripts/Storeys/`)

- **Второй этаж лежит на той же карте**, но на `Storeys.MapOffset` клеток выше улицы. Поэтому сетка, стены, свет, туман, мебель и клики работают без правок, `z` по-прежнему 0. Этаж клетки — `Storeys.IsUpper(y)`. На экране он на `Storeys.Height` (высота стены) выше первого, сдвиг — `Storeys.ViewShift`.
- **План:** `HousePlan.Upper` и `HousePlan.Stairs`, схема `HouseScheme.TwoStoreys`. Такие дома стоят только на стороне улицы, что смотрит на нас, один есть всегда, в нём и начинают игру. Узлы карты даёт трава, под вторым этажом её заменяет `StreetBuilder.AddUpperGround`.
- **Путь:** `Stairs` связывает клетки `Foot` и `Top` ребром графа (`MapFromSceneObjects.ConnectStorey`). Эвристика `AStar` считает по `Storeys.GetGroundY`. Ход по лестнице рисует `StairsClimber` (в `Mover` и `ZombieMover`). Где поселенец на самом деле — `Mover.Cell`, а не округлённая позиция.
- **Снаружи** фасад второго этажа — копия его передней стены внутри `Roof` первого этажа (`StreetBuilder.ShowUpperFacade`), пропадает вместе с крышей.
- **Камера:** `ICameraMovementService.ShowStorey`, клавиша F и кнопка в верхней панели (`StoreySwitchService`). Первый этаж под вторым снимает вторая камера (`LowerStoreyView`).
- Карта тумана и света улицы — `FogOfWarConfig.StreetRect`: она должна накрывать и вторые этажи.

## Слои-этажи (legacy, не для домов)

`WorldLayer`/`HasLayer`/`LayerRenderer`/`LayerManager` + варпы. ⚠️ Только `AStarPathfindingVertical` учитывает ось z/слой; `GridService` хардкодит `z=0`. Формула `sortingOrder` хрупкая для слоя 0/отрицательных.

## Генерация улицы и домов (`Infrastructure/LevelGeneration`)

Цель — максимально обычные и правдоподобные дома: странности добавляются потом, поверх. Режим выбирает `LevelSelection` (город или улица с сидом). Чистые классы без сцены: `Houses/HouseLayoutGenerator` (планировка: комнаты, стены, проёмы), `HouseFurnisher` (что стоит в какой комнате), `FurniturePlacer` (можно ли поставить: стена нужной стороны, свободные двери, мебель не спрятана за стеной, до каждой свободной клетки можно дойти), `Street/StreetGenerator`. Сцену по готовому плану собирает `StreetBuilder`, префабы и тайлы лежат в `Resources/Configs/LevelGenerationConfig`.

- 1 клетка ≈ 0,5 м. Двери нарисованы только спереди, поэтому стоят лишь в горизонтальных стенах, в вертикальных — проёмы.
- Габариты мебели — в `FurnitureShapes`; `FurnitureType` сериализуется числом, новые значения только в конец.
- Объекты создаются до конца загрузки сцены с выключенным `NetworkObject`, иначе NGO считает их расставленными в сцене и падает. Включает и спавнит их `SpawnOverNetwork`.
- **Навесное** (полки, шкафчики, картины, кондиционеры): `WallItemsPlacer` решает, что висит в какой комнате, `WallSpace` — свободно ли место (окна, шторы, двери, высокая мебель, ближняя стена), размеры и высота в `WallItemShapes`. Это `WallDecor`-префабы из `Prefabs/Structures/WallItems` без сети и сетки, рисунки делает `Tools/ArtGeneration/wall_items.py`. С `IsHiddenWithWall` предмет исчезает вместе со срезанной стеной, окна и двери остаются призраками.
- **Отделка дома** — `HouseStyle` (`Assets/Configs/HouseStyles`): обои и пол по типам комнат, перекрашенная мебель и шторы. План хранит только `PlacedHouse.StyleNumber`, стили перечислены в `LevelGenerationConfig.Styles`. Чего в стиле нет, то выглядит как на префабе. Обои лежат на своём тайлмапе с `WallCover`, `WallsView` убирает их у срезанной стены. Рисунки делают `Tools/ArtGeneration/styles.py` и `draw.py`.
- **Снаружи дома.** `YardPlanner` (план) даёт каждому участку характер (`YardCharacter`: цветы, огород, семья, запущенный; соседи разные), и из него следует всё, что стоит во дворе. Между соседями растут кусты, штакетник только вдоль улицы и сзади, с проёмами у дорожек. `PlacedHouse.Setback` — насколько дом отступил от улицы. Случайные цветы и камни убирает с построенного `StreetBuilder.TidyDecor`. `YardBuilder` (сцена) ставит крыши, крыльцо, козырёк, фонарь, номер и заборы. Цвет крыши, отделка фасада и забор берутся из `HouseStyle`. Рисунки делает `Tools/ArtGeneration/yard.py`. Дворовые предметы — простые `GridObject` без сети и команд: разобрать их пока нельзя.
- **Крыши.** `HousePlan.GetBlocks()` делит дом на прямоугольники (дом и пристройка), у каждого своя `Roof` с тайлами от `RoofTiler`. `RoofsView` прячет крышу, если внутрь заглянули или за домом стоит свой поселенец.
- **Отдаление.** `ICameraMovementService.IsFar` (пороги `FarZoom`/`NearZoom` в `CameraMovementConfig`): издали передние стены целые, двери непрозрачные, крыши на месте. Под крышей `LightView` рисует свет неба, а не комнаты.
- Только соло: клиенту улица не передаётся.

## Генерация города и вылазок — ЕЁ ЕЩЁ НЕТ (писать с нуля)

> Подтверждено Гошей: **настоящей процедурной генерации уровня пока нет** — её предстоит написать. Намеченная модель: **хост генерирует уровень и реплицирует клиенту**.

Что есть сейчас (`Infrastructure/LevelGeneration/LevelGenerationService.cs`) — **плейсхолдер**, вызывается host-only из `CoreEntryPoint.OnNetworkPostSpawn`:
- комбинирует **пред-нарисованные** тайлмапы (`ClearAndCombineTilemaps` + `…ClientRpc`);
- рандомит декор по сиду (`GenerateRandomDecor(seed)` → `decor.Init(seed)`, host + `…ClientRpc`);
- рандомит имена поселенцев (`GenerateSettlers`) — host-only, имена **реплицируются** через `UpdateNamesDataClientRpc` (т.е. имена синхронны, десинка нет — поправка к аудиту);
- `//TODO` с захардкоженным ожиданием `WaitForSeconds(0.5f)` вместо нормальной синхронизации инициализации.

**Когда будешь писать настоящую генерацию** (host-authoritative → реплика клиенту):
- ⚠️ Не полагайся на `GetInstanceID()` для сидирования — он **различается** у хоста и клиента. Сейчас `RandomDecorObject`/`RandomView` рискуют десинком декора; делай host-authoritative с явной репликацией результата по RPC (как уже сделано с именами), а не «одинаковый сид на обоих пирах».
- Замени `WaitForSeconds(0.5f)` на корректное ожидание готовности.

## План города

`LevelGeneration/City/`: `CityGenerator(seed).Generate()` даёт `CityPlan` — весь город на ~30 тысяч жителей только данными, без объектов сцены (~0,1 с). Размеры **в метрах** (1 м = 2 клетки), карта 4600×3800 м. Внутри — улицы (`CityStreet`), кварталы (`CityBlock`), здания с этажностью и числом жителей (`CityBuilding`), река, железная дорога.
- `CityGenerator` режет территорию улицами и решает, где что растёт: центр у перекрёстка, потом микрорайоны, потом частный сектор, пока не наберётся население. Лишние куски улиц срезает `TrimStreets`.
- `CityBlockFiller` ставит здания в квартал. Новый вид квартала — `BlockKind` + `Fill…` + цвет в `CityMapPainter`.
- `CityMapPainter` рисует карту в `Texture2D`.
- ⚠️ К игре пока **не подключён**: `StreetBuilder` по-прежнему строит улицу из `StreetGenerator`.

## Overlays

⚠️ `OverlayService` — заглушка (no-op). Enum/презентер/`ReactiveProperty` есть; реальный оверлей требует рендера в `OverlayService` (+ вероятно отдельный тайлмап/рендерер).

## Известные баги (проверить/чинить)

- Границы `max.x - min.y` в `GridManager.FillGrass`.
- Инклюзив (`<=`) футпринт в `CreateMap` vs эксклюзив (`<`) `GridObject.IsObstacle`.
- `AStarPathfinding.InitializeGrid` баг `y = min.x`.
- Асимметричное округление `ToVector2Int`.
- `AStarPathfindingVertical`: аллокация 1000×1000×4 + полный `Array.Clear` на каждый запрос.

- **Чертежи** (`IGridService.Plan/Unplan/IsPlannedPos`): клетки под размещённой, но не построенной постройкой остаются свободными, но `AStar` берёт за них огромную цену — поселенцы обходят чертёж и идут сквозь него, только если другого пути нет.

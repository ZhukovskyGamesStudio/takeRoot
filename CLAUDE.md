# Take Root — гид по проекту для Claude

> Этот файл — оглавление и карта проекта. Глубина по каждой подсистеме вынесена в **скиллы** (`.claude/skills/`). Здесь — только то, что нужно знать всегда, и указатели куда идти за деталями.

## Что это за игра

**Take Root** — кооперативный симулятор колонии на двоих по сети (Unity 6, URP, 2D, вид сверху). Двое игроков управляют поселением: один — **роботами**, второй — **растениями** (это две `Race` — `Plants` / `Robots`). Они исследуют город «Н», где произошло «явление»: люди потеряли рассудок, а предметы и существа его обрели. Геймплей сессионный: управление хабом (основное поселение) + вылазки на процедурно генерируемые клетки города за ресурсами.

Проект ведёт один программист (Гоша). Цель — MVP для привлечения инвестиций и команды. Это долгострой: **порядок, консистентность и читаемость важнее скорости**.

## ⚠️ Правило №1: сначала пойми, на каком стеке файл

В репозитории **параллельно живут две архитектуры**: актуальная и большой ещё-подключённый **legacy-слой**, который под снос. У многих систем есть «мёртвый двойник». Расширять legacy вместо живой системы — самая дорогая ошибка здесь.

- **Живое** = реализует `IService`, регистрируется в `ServiceLocatorLoader_Main`, резолвится через `ServiceLocator.Container.Single<T>()`.
- **Legacy** = папка `Legacy/`: `[Obsolete]` `ObsoleteCoreEntryPoint` + `Managers/` (синглтоны) + `GameEventsManager` + кастомный «ECS» (`ECSEntity`/`ECSComponent`) + старые `BaseCommand`/`Worker` + `IInitableInstance`.

Полная карта live-vs-legacy и как различать одноимённые типы — в скилле **`takeroot-project-context`**. Читай его **первым** перед работой над любой подсистемой.

## Стек

- **Unity 6** (`6000.6.0f1`), **URP 17** (2D). Код собирается четырнадцатью частями, см. «Части кода».
- **Сеть:** Netcode for GameObjects (NGO) поверх `UnityTransport` (прямой IP). Модель строго **host-authoritative**.
- **Async:** Cysharp **UniTask** (через `IAsyncRunner`). **Реактивность:** **UniRx** `ReactiveProperty` (вендорится в `Assets/Plugins/UniRx`).
- **Инспектор-словари:** AYellowpaper `SerializedDictionary`.
- **DI:** свой статический `ServiceLocator` (НЕ Zenject/VContainer).
- **Загрузка ресурсов:** только Unity `Resources` (Addressables нет).
- **Плагины:** ParrelSync (мульти-эдитор для теста сети), Steamworks.NET (присутствует, но **не подключён** — Steam-транспорт/лобби мёртвы), Input System, Cinemachine, Tilemap.
- C# **без** nullable reference types. Конвенции кода — в скилле **`takeroot-code-style`**.

## ⚠️ Правило №2: нарисованный арт не трогать

Всё сгенерированное лежит **только** в `Assets/Sprites/Generated` (мебель, двор, крыши, обои, полы, стены со срезом, иконки). Любая другая картинка в `Assets` нарисована людьми, и ИИ **никогда** её не меняет: ни пиксели, ни цвета, ни размер, ни файл целиком.

- Нужна переделка нарисованного (перекраска, срез, вырезанная деталь) → новый файл в `Generated`, исходник только читается. Ссылки в игре переключаются на новый файл.
- Скрипты рисуют через `Tools/ArtGeneration/`, там `guard.py` не даёт сохранить мимо `Generated`. Свой разовый скрипт тоже начинай с `import guard`.
- Перед коммитом: `python Tools/ArtGeneration/guard.py`, он падает, если задет рисунок художника.
- Не знаешь, чей рисунок, — считай нарисованным.

## Карта архитектуры

```
Boot:  EntryPointBase сцены  →  MenuScene → LoadingScene → MenuScene → CoreScene
                                                                          │
CoreEntryPoint.Awake  =  композиционный корень:                          ▼
   ServiceLocatorLoader_Main.RegisterServices()   →  ~30 сервисов (IService)
   заполнение DataProvider
   InitPresenters()                               →  MVP-презентеры UI

Поток геймплея:
   клик игрока → CommandTarget (ServerRpc) → ICommandService (реестр джоб, на хосте)
              → дерево поведения поселенца (AI/Node) → capability-компонент → сетевой эффект (ClientRpc)
```

Слои рантайма: (1) сервисы `Core/Services`; (2) тик-цикл `IUpdateService`/`IUpdatable` + UniTask; (3) host-authoritative сеть через `NetworkDataHolder`; (4) геймплей-сервисы (Building/Crafting/Farming/Resources/Occurences/Tactical/Research); (5) деревья поведения ИИ → capability-компоненты; (6) пространственный слой Grid/Pathfinding/FogOfWar/Layers; (7) UI на uGUI (MVP).

## Части кода (`.asmdef`)

Каждая часть собирается отдельно и видит только те, что выше по таблице. Ссылка в обратную сторону не скомпилируется.

| Часть | Папка | Что внутри | Видит |
|---|---|---|---|
| `TakeRoot.Core` | `Core/` | `ServiceLocator`, тик-цикл, async, ввод, локализация, движок деревьев поведения, `IConfigsProvider`, общие слова игры (`Race`, `ResourceType`, …) | — |
| `TakeRoot.City` | `Infrastructure/LevelGeneration/` | генератор города: только планы, без объектов сцены | Core |
| `TakeRoot.World` | `World/` | сетка, поиск пути, туман, свет, этажи, сети дома, линзы | City |
| `TakeRoot.Climate` | `Climate/` | погода, сезоны, тепло, комнаты, отмирание города | World |
| `TakeRoot.Steam` | `Steam/` | мёртвый Steam-транспорт | — |
| `TakeRoot.Colony` | `Colony/` | поселенец и его данные, команды, постройка, крафт, грядки, склад, ресурсы, двери, добыча, сеть | Climate, Steam |
| `TakeRoot.Mood` | `Mood/` | настроение, характеры, болезни, удобство комнат, приоритеты работ | Colony |
| `TakeRoot.Creatures` | `Creatures/` | люди и звери города: одна система на все виды | Mood |
| `TakeRoot.Danger` | `Danger/` | толпы, аномалии, тревога, явления | Creatures |
| `TakeRoot.Behavior` | `Behavior/` | что поселенец делает: узлы `Action_`, `Job_`, `Behavior_`, корень дерева | Danger |
| `TakeRoot.Village` | `Village/` | печки и приборы, новые поселенцы, гости, цели | Behavior |
| `TakeRoot.CityScene` | `CityScene/` | постройка сгенерированного города в сцене | Village |
| `TakeRoot.Ui` | `UI/` | весь интерфейс, меню, выделение, камера | Village, Steam |
| `TakeRoot.Legacy` | `Legacy/` | старый слой под снос | Ui |
| `Assembly-CSharp` | `Infrastructure/` | сборка игры из частей: `CoreEntryPoint`, `ServiceLocatorLoader_Main`, `ConfigsProvider` | всё |

- Нижней части нужно что-то сверху → узкий интерфейс внизу, реализация наверху: `IInhabitant` (поселенец глазами тумана и климата), `ISettlerBrain` и `ISettlerSpirit` (дерево и настроение глазами поселенца), `IBuiltDistrict`, `ICommandable`.
- Настройки: `IConfigsProvider.Get<ТипНастройки>()` и `GetAll<Тип>()`. Отладочные флаги: `DevFlags`.
- Из живых частей `Legacy` не видна: сослаться на старый слой случайно нельзя.
- Новую систему начинай в той части, где хватает её зависимостей, чем ниже, тем лучше. Не нашлось подходящей — заведи свою папку с `.asmdef`.
- Переносишь класс, на который ссылается кнопка в префабе, — поправь имя части в `m_TargetAssemblyTypeName`.

## Ключевые директории (`Assets/Scripts/`)

| Папка | Назначение | Статус | Скилл |
|---|---|---|---|
| `Core/` | сервисы, тик-цикл, async, общие типы, движок деревьев поведения | живое | `takeroot-bootstrap-and-di` |
| `Infrastructure/` | boot, композиционный корень, настройки, генератор города (`LevelGeneration`) | живое | `takeroot-bootstrap-and-di` |
| `World/`, `CityScene/` | пространство, A*, туман, свет, линзы; постройка города в сцене | живое | `takeroot-grid-pathfinding` |
| `Colony/Online`, `Steam/` | сеть | `Online` живое (UTP); `Steam` мёртв | `takeroot-netcode` |
| `Colony/Settlers`, `Behavior/` | поселенцы, нужды, деревья поведения | живое (`AI.*`) | `takeroot-ai-behavior-trees` |
| `Colony/Commands` | `JobType`/`CommandTarget`/capabilities | живое | `takeroot-commands` |
| `Colony/` остальное, `Danger/Occurences` | постройка, крафт, грядки, ток, ресурсы, явления | живое | `takeroot-gameplay-content` |
| `Climate/` `Mood/` `Creatures/` `Danger/` `Village/` | погода, настроение, звери и люди, опасности, приборы, цели | живое | `takeroot-survival` |
| `UI/` | uGUI + MVP | живое | `takeroot-ui-mvp` |
| `Legacy/` | **LEGACY** — не расширять | мёртвое | `takeroot-project-context` |

Корни ассетов: `Assets/Resources` (грузится по пути — `Resources.Load(All)`), `Assets/Configs` (SO по GUID-ссылкам), `Assets/Prefabs`, `Assets/Sprites`, `Assets/Scenes`. Правила организации ассетов — в `takeroot-code-style`.

## Сборка / запуск / тесты

- Открывать проект в **Unity 6** из корня репозитория.
- **Билд под Windows:** `Unity.exe -batchmode -quit -projectPath . -buildTarget Win64 -executeMethod BuildScript.BuildWindows [-buildOutput папка]`, по умолчанию в `Builds/Windows`. После каждой пачки правок собирать билд: Гоша играет в нём, а не в редакторе. `TakeRoot.exe -solo` сразу открывает соло-игру. `TakeRoot.exe -cell сид номер [номер…]` открывает квартал сгенерированного города, можно несколько соседних сразу (в меню — «карта города»), сид и номера пишутся в лог. Вдвоём: `-host сид номер…` и `-join адрес`.
- Боевые сцены: `Scenes/MenuScene` → `Scenes/LoadingScene` → `Scenes/CoreScene` (вход через `MenuScene`).
- **Соло-игра:** кнопка «играть одному» в меню (`MenuEntryPoint.PlaySolo` → `NetworkBootstrap.StartSolo`) поднимает хост и ставит `AdminManager.IsFakeOnline`. Tab или кнопка в верхней панели переключает между растениями и роботами (`IPlayerSwitchService`): меняется `INetworkService.MyRace`, на него подписан весь зависящий от расы UI и туман. F или кнопка рядом показывает следующий этаж дома (`IStoreySwitchService`).
- **Тест сети на двоих:** клоны через **ParrelSync** (хост входит по кнопке Play; клиент подключается по IP и едет за хостом через сетевую загрузку сцены).
- **Автотестов как источника истины нет.** `Scenes/Tests/*` — ручные тестовые сцены. Юнит-тесты есть только в `Legacy/Commands/Tests`.
- Доступен **Unity MCP** для автоматизации редактора — см. скилл `unity-mcp-skill`.

## Сеть: три правила (кратко)

Детали — в `takeroot-netcode`. Главное:
1. **Host-authoritative.** Клиент только шлёт `ServerRpc(RequireOwnership=false)`; хост меняет состояние и рассылает `ClientRpc`. Host-only работу гейти на `INetworkService.IsHost` (он же OR'ится с `AdminManager.IsFakeOnline`).
2. **Идентичность игрока = `Race`** (`Plants`/`Robots`) через `NetworkDataHolder`, **никогда** `OwnerClientId`. Хост — условно клиент 1, присоединившийся — клиент 2.
3. **Состояние — через общий канал `ISharingService`** (`Core/Sharing`): `Share`/`ShareEach` для состояния, `Tell` для случившегося один раз, `Ask` для просьбы второго игрока. Сервис сам шлёт только изменившееся. `NetworkVariable<SettlerData>` сериализует только `curMovePos`, новые данные поселенца дописывай в `SettlerSharing`.

**Кооператив — основа игры.** Любая новая система сразу делается общей для двоих и проверяется запуском вдвоём, а не только в соло.

## Скиллы (что когда читать)

- **`takeroot-project-context`** — *первым делом*, и всегда когда неясно live/legacy, кто что симулирует, или что означает терминология Гоши.
- **`takeroot-pixel-art`** — *до первого пикселя* любого нового или исправленного спрайта: проекция камеры, числа, обязательная проверка. После рисования — агент-критик `takeroot-art-critic` (`.claude/agents/`), отдельно и в композиции.
- **`takeroot-code-style`** — при написании/правке любого C#, SO-конфига, префаба или ассета.
- **`takeroot-bootstrap-and-di`** — добавление/правка сервиса, boot-флоу, update-цикл, загрузка конфигов, отладка null-сервисов.
- **`takeroot-netcode`** — любой сетевой код: RPC, `NetworkVariable`, spawn, репликация состояния, дебаг десинков.
- **`takeroot-ai-behavior-trees`** — поведение поселенцев: новые `Action_`/`Job_`/`Behavior_`, capability-компоненты, нужды.
- **`takeroot-commands`** — как клик игрока превращается в работу поселенца: новый `JobType`, `CommandTarget`, capability.
- **`takeroot-gameplay-content`** — добавить здание/рецепт/растение/ресурс/явление/квест и понять data-driven паттерн `IConfigsProvider`.
- **`takeroot-survival`** — всё выживание (`Climate`, `Mood`, `Creatures`, `Danger`, `Village`): климат, погода, настроение, характеры, обыск и двери, печки и генератор, звери и люди, аномалии, цели. Замысел — `Docs/survival-design.md`.
- **`takeroot-grid-pathfinding`** — проходимость/occupancy, выбор пасфайндера, тайлмап, туман войны, слои, генерация уровня, детерминизм по сети.
- **`takeroot-ui-mvp`** — любая UI-панель/презентер/вью, выделение, инфо-панели, нотификации, контролы времени/исследований.

## Известные опасные места

> Аудит-находки. Помечены ⚠️ те, что **требуют проверки у Гоши** (могли быть неверно прочитаны). Детали и владелец — в соответствующем скилле.

- ⚠️ `IGameFactory` потребляется (`ResourceSpawnPoint`, `TacticalMergable`), но **не зарегистрирован** — недописанный/заброшенный путь (`TacticalMergable` — legacy ECS), а не активный краш. См. `takeroot-bootstrap-and-di`.
- `ServiceLocator` — статический и **никогда не сбрасывается** между сессиями/перезагрузкой сцены: стейл-сервисы переживают возврат в меню. См. `takeroot-bootstrap-and-di`.
- `IPathfindService` регистрируется дважды (`MockPathfindService`, затем int3 `AStar` — актуальный). См. `takeroot-grid-pathfinding`.
- Сгенерированный город режется на кварталы, улицы и перекрёстки; клетка = квартал и улицы вокруг (`Docs/city-blocks.md`). Улица не должна зависеть от того, с каким кварталом её загрузили: случайность бери из зерна куска. Открыт город **не весь**: какие кварталы доступны, решает `CityCells.IsOpen`. Вдвоём оба строят их из одного сида и номеров. Вылазок между кварталами и хранения изменений улиц ещё нет. См. `takeroot-grid-pathfinding`.
- Коммуникации (ток, вода, отопление, стоки, газ, связь) проложены от станций города до квартир и отключаются, но здания ТЭЦ и станций не построены: на карте только их места. См. `takeroot-gameplay-content`, «Сети района».
- ⚠️ `WorldState.GlobalEnergyChangeMultiplier` всегда 0 (строка-потребитель закомментирована) — проверить. См. `takeroot-gameplay-content`.

## Память

Долгоживущие факты о пользователе и проекте — в `C:\Users\grafe\.claude\projects\D--Unity-Projects-takeRoot\memory\` (индекс — `MEMORY.md`).

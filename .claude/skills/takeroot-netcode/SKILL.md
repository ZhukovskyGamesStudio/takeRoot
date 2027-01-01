---
name: takeroot-netcode
description: >-
  Сетевая модель Take Root (Netcode for GameObjects): строго host-authoritative,
  идентичность игрока через Race (а не ownership), канонический паттерн ServerRpc→ClientRpc,
  ловушка сериализации NetworkVariable<SettlerData> (только curMovePos), NetworkDataHolder,
  spawn/despawn, лобби-флоу, возврат второго игрока в идущую партию (Share и CatchUp), мёртвый Steam-транспорт, AdminManager.IsFakeOnline. Используй
  при любом сетевом коде: RPC, NetworkVariable, spawn/despawn, репликация состояния,
  отладка десинков и вопросов «кто это выполняет». Triggers: network, netcode, RPC,
  ServerRpc, ClientRpc, NetworkVariable, NetworkBehaviour, IsHost, IsOwner, spawn,
  NetworkDataHolder, Race, десинк, сеть, репликация, host,
  возврат, реконнект, CatchUp.
---

# Take Root — сеть (NGO, host-authoritative)

> Сначала `takeroot-project-context`. Живой транспорт — `UnityTransport` (прямой IP). `Steam/`-транспорт мёртв.

## Топология

Строго **host-authoritative**. Два игрока: **Host** (+играет) и **Client**.
- Клиент **только** шлёт `[ServerRpc(RequireOwnership=false)]` и получает `[ClientRpc]`-эхо.
- Host-only работу гейти на `INetworkService.IsHost` (он **OR'ится** с `AdminManager.IsFakeOnline` — учитывай в одиночной отладке).

## Идентичность игрока = Race

Идентичность — **`Race`** (`Plants`/`Robots`), хранится в `NetworkVariable`-ах `MainGameNetworkData` на `NetworkDataHolder`. **Никогда `OwnerClientId`.**
- Используй `MyRace()` / `INetworkService.MyRace`.
- Host = условно клиент 1, присоединившийся = клиент 2.

## Канонический паттерн RPC

```csharp
// публичная обёртка → ServerRpc (мутация на хосте) → парный ClientRpc (общий apply)
public void DoThing(Race race) => DoThingServerRpc(race);

[ServerRpc(RequireOwnership = false)]
private void DoThingServerRpc(Race race) {
    // ... мутируем авторитетное состояние ...
    DoThingClientRpc(race);          // рассылаем всем
}

[ClientRpc]
private void DoThingClientRpc(Race race) {
    // общий apply-метод; ВЫПОЛНЯЕТСЯ И НА ХОСТЕ ТОЖЕ
}
```

> ⚠️ Хост **двойно применяет** состояние из собственного `ClientRpc`. Поэтому пиши **идемпотентные мутации абсолютных значений**, а не аддитивные (`x = value`, не `x += delta`). `Race` передавай явным аргументом RPC.

Предметы и работы (`Colony`) целиком идут этим путём:
- **Чья просьба:** `NetworkDataHolder.GetRaceOf(rpc, race)`. Расе из просьбы второго игрока хост не верит, свою знает сам.
- **Непрерывное** (вода, заряд, рост) не слать каждый кадр: `RoughLevel.TrySend(значение, максимум)` пропускает только заметные изменения и края.
- **Уведомление одному игроку:** `INotificationsService.Show(…, onlyFor: race)`, зовёт хост. **Вопрос одному игроку:** `IQuestionService.Ask`, ответ хост принимает только от этой расы.
- **Что клиент должен знать о созданной вещи с первой секунды** — `NetworkVariable`, заданная в `prepare` у `INetworkService.InstantiateAndSpawn`.
- **Предмет исчезает:** событие о причине (`Health.DieClientRpc`, `BreakableDoor` через `Tell`) отправляй до `Despawn`, порядок сохраняется. Сетка и туман у второго игрока освобождаются сами, в `GridObject.OnDestroy`.
- Чертёж в курсоре у каждого игрока свой: `IBuildingService.IsPlacing` отвечает за `MyRace`.

## ⚠️ Ловушка сериализации SettlerData

`INetworkSerializable.NetworkSerialize` у `SettlerData` шлёт **только `curMovePos`**. Остальное состояние поселенца идёт общим каналом `ISharingService`, а не авто-синком `NetworkVariable`:
- `SettlerSharing` (имя, нужды, сон, место стоящего), `MoodService` (настроение, срыв, мысли, причины скорости), `HealthService`, `TraitService`, `WorkPriorityService`. Новое поле дописывай туда же и в `write`, и в `read`.
- **Ходьба:** хост шлёт каждый шаг с его длительностью (`Mover.StepTo`), у клиента его доигрывает `StepFollower`. Сам клиент пути не ищет, `moveTime` и `SpeedFactor` ему не нужны. Перенос без ходьбы только через `Mover.Place`.
- **Анимации:** `WorkerAnimator` показывает у себя и шлёт RPC. Если тело у клиента ещё идёт, дело подождёт конца шага. Анимация ходьбы по сети не идёт.
- Ссылки на объекты сами не реплицируются: `WriteReference`/`ReadReference`.
- `Equals`/`GetHashCode` покрывают несериализуемые поля (детект «грязного» состояния расцеплён с реальным синком).

## Реальность ownership

`ChangeOwnership`/`SpawnWithOwnership` **нигде не вызывается**. Поселенцы — пред-размещённые scene `NetworkObject`, поэтому `IsOwner == host` для всех → **хост гоняет все деревья поведения поселенцев**.
- Тик поселенца гейтится на `(IsOwner || IsFakeOnline)`; существа (`Creatures/`) думают **только у хоста**.
- ⚠️ Долгосрочная модель владения — открытый вопрос к Гоше (давать ли клиенту реальный ownership своей расы). До ответа новый ИИ-код считай host-исполняемым.

## Spawn / despawn

- Только на хосте: `INetworkService.InstantiateAndSpawn<T>` и `NetworkObject.Despawn` (⚠️ внутреннего гарда нет — гейти вызовы на `IsHost` сам).
- Очистка — в `OnNetworkDespawn` → `Destroy`.
- Сетевая инициализация — в `OnNetworkPostSpawn`.
- Перед обращением к `NetworkDataHolder` гарди через `NetworkDataHolder.IsCreated` / `OnCreated`.

## NetworkDataHolder (`Colony/Online/NetworkDataHolder.cs`)

`DontDestroyOnLoad`-синглтон, агрегирует `MainGameNetworkData` / `SelectRaceNetworkData` / `ResearchNetworkData`.
- ⚠️ Часть `NetworkVariable` объявлена **без инициализатора** (`HostRace`/`ClientRace`/`HostReady`/`ClientReady`) → NRE-ловушка, должны быть проставлены через инспектор; `ResearchNetworkData` использует `= new()`.
- ⚠️ Возможен **двойной спавн**: одни пути гардят `FindAnyObjectByType`, другие нет.
- `Instance` должен быть заспавнен **до** RPC времени/исследований (иначе NRE).

## Транспорт и лобби

- **Живое:** `UnityTransport` поверх LAN IP (`IpConnection` в `Assets/TestPrototype/Scripts`). Вход ведёт `GameEntrance`, пускает `NetworkBootstrap.Approve`.
- **Мёртвое:** `SteamNetworkTransport` (legacy P2P, AppId-заглушка 480) — **не предполагай**, что Steam P2P/лобби работают.
- Лобби-флоу: `StartHost` + спавн `NetworkDataHolder` → `Lobby` открывает обоим выбор расы и карту по общему состоянию → планы города готовы у обоих → host-only `SceneManager.LoadScene(CoreScene)`.
- ⚠️ Не копируй `PrepareGamePanel.SpawnDataHolder`: `[ServerRpc]` на не-`NetworkBehaviour` бессмысленен (выполнится локально).

## Второй игрок вернулся в идущую партию

Он может выйти или вылететь и войти снова сколько угодно раз, в ту же партию и за ту же расу. Город он строит заново из сида, поэтому **ничего из случившегося за игру у него нет, пока хост не расскажет**. Каждая новая система обязана это пережить.

**Правило.** Всё, что длится дольше мгновения, должно уметь прийти целиком:
1. **Состояние — через `Share` / `ShareEach`.** При возврате канал сам забывает отправленное и шлёт всё заново (`SharingService.StartSending`). Выбирай это по умолчанию, больше ничего писать не надо.
2. **Состояние, о котором рассказывает `ClientRpc` или `Tell`, обязано иметь `CatchUp` / `CatchUpEach`.** Это снимок: он уходит один раз, только вернувшемуся. Для компонентов на предметах — статический `RegisterCatchUp(ISharingService)` и строка в `ItemsCatchUp`. Первым аргументом условие «уже не как после постройки города», чтобы не слать тысячи нетронутых предметов. Опрашивать тысячи предметов через `ShareEach` дорого, им подходит как раз это.
3. **Без снимка можно оставить только мгновенное:** звук, вспышку, сообщение, дрожь.

**Чтение** у вернувшегося:
- ставит абсолютные значения и годится для чистого листа: ни «прибавь», ни «переключи»;
- молчит: не поднимает новость, звук, обломки. Это случилось давно. Тихую часть отдели от показа события (`BreakableDoor.CreateDoorway` и `ShowBroken`, `Settler.SetAsDead` и `DieClientRpc`);
- ссылается на предметы по номеру (`WriteReference`) или клетке, а не по порядку в списке;
- не поднимает отдельных событий «появился», если их слушает счётчик: счётчик шли сам (`PopulationService`).

**Предметы города.** Разобранное и съеденное сеть вернувшемуся не назовёт, и `CityItems.RemoveGone` уберёт это из построенного города. Если на месте предмета что-то остаётся (косяк, голое окно), компонент реализует `IGoneItem.ShowGone`. Часть города без `NetworkObject` сама не исчезнет: её изменения нужны в `Share` или `CatchUp`. Выключенный через `SetActive(false)` сетевой объект приходит снова включённым.

**Чего не делать в конструкторе сервиса:**
- не трогай `NetworkDataHolder.Instance`: у вернувшегося он появляется после постройки города. Раса уже есть в `INetworkService.MyRace`;
- не запоминай `HasPartner` и «второй есть» навсегда: за партию это меняется много раз. Слушай `IPartnerService.Left` и `Returned`;
- `IsHost` запоминать можно, хост всю партию один.

**Не мешай два пути для одного значения.** `Share` шлёт, только если значение отличается от отправленного в прошлый раз. Если то же самое попутно меняет `ClientRpc`, он этого не знает и молчит: так второй игрок однажды остался без паузы. Общее значение ведёт один канал.

**Долгое ожидание (`UniTask`) привязывай к сцене** (`destroyCancellationToken`): второй игрок может уйти в меню и войти снова в том же запуске, и недождавшийся код прошлой попытки сработает в новой.

**Как идёт возврат:** хост отвечает на первый стук отказом с `ReturnTicket` (сид, клетка, раса) → меню (`GameEntrance`) готовит план и стучится снова → хост ставит время на паузу (`IPartnerService.Arriving`), сам до конца играет один → сеть отдаёт предметы, `RemoveGone` убирает лишние → второй сообщает, что готов → `StartSending`, `CatchUp`, `Returned`. Вылетел раньше — `ArrivalFailed`, время идёт дальше. Игрока узнают по номеру из `ConnectionRequest`: если прежнее соединение ещё не признано потерянным, хост сбрасывает его сам. Нарисованный город (`LevelType.DrawnCity`) вернуться не даёт: сида у него нет.

**Проверка:** поменять состояние до ухода и без второго, вернуться и сравнить окна. Вернуться дважды: второй раз ловит то, что осталось от первого.

## AdminManager.IsFakeOnline

Одиночный шорткат: поднимает host-сессию, фейкает ready, назначает `HostRace=Plants`/`ClientRace=Robots`, **OR'ится в `IsHost`/`IsOwner`**. Весь сетевой код обязан корректно работать при включённом `IsFakeOnline`.

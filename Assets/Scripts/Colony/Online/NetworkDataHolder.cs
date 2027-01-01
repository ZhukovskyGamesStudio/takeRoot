using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase.Services;
using Cysharp.Threading.Tasks;
using LevelGeneration;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

public class NetworkDataHolder : NetworkBehaviour {
    public static NetworkDataHolder Instance;

    public static Action OnCreated;
    public static bool IsCreated = false;

    public SelectRaceNetworkData SelectRaceData;
    public MainGameNetworkData MainGameNetworkData;
    public ResearchNetworkData ResearchNetworkData;

    private bool _isPartnerPrepared;

    private void Awake() {
        Instance = this;
        IsCreated = true;
        DontDestroyOnLoad(gameObject);
        OnCreated?.Invoke();
    }

    public void ResetSelections() {
        MainGameNetworkData.HostRace.Value = Race.None;
        MainGameNetworkData.ClientRace.Value = Race.None;
        SelectRaceData.HostReady.Value = false;
        SelectRaceData.ClientReady.Value = false;
    }

    public bool IsHost => NetworkManager.Singleton.IsHost;

    [ServerRpc(RequireOwnership = false)]
    public void ChooseClientRaceServerRpc(int client, Race race) {
        (client == 1 ? MainGameNetworkData.HostRace : MainGameNetworkData.ClientRace).Value = race;
    }

    [ServerRpc(RequireOwnership = false)]
    public void SetClientReadyServerRpc(int client) {
        (client == 1 ? SelectRaceData.HostReady : SelectRaceData.ClientReady).Value = true;
    }

    public static Race GetRace() {
        return NetworkManager.Singleton.IsHost ? Instance.MainGameNetworkData.HostRace.Value : Instance.MainGameNetworkData.ClientRace.Value;
    }

    public static Race GetOtherRace() {
        return NetworkManager.Singleton.IsHost ? Instance.MainGameNetworkData.ClientRace.Value : Instance.MainGameNetworkData.HostRace.Value;
    }

    // Оба игрока строят город сами, по сети идут только его номер и клетка
    [ClientRpc]
    public void SelectCellClientRpc(int citySeed, Vector2Int cell) {
        LevelSelection.SelectCell(citySeed, cell);
        DistrictStorage.Prepare(citySeed, cell);
        if (IsHost) {
            _isPartnerPrepared = false;
        } else {
            ReportPrepared(citySeed, cell).Forget();
        }
    }

    // Постройка города надолго останавливает хост, и недоподключившийся второй игрок за это время отвалился бы.
    // Поэтому сцену открываем, когда планы готовы у обоих
    public bool AreBothPrepared => _isPartnerPrepared && DistrictStorage.IsPrepared(LevelSelection.CitySeed, LevelSelection.Cell);

    private async UniTask ReportPrepared(int citySeed, Vector2Int cell) {
        await UniTask.WaitUntil(() => DistrictStorage.IsPrepared(citySeed, cell));
        ReportPreparedServerRpc(citySeed, cell);
    }

    [ServerRpc(RequireOwnership = false)]
    private void ReportPreparedServerRpc(int citySeed, Vector2Int cell) {
        // Пока второй считал, могли выбрать другую клетку
        if (citySeed == LevelSelection.CitySeed && cell == LevelSelection.Cell) {
            _isPartnerPrepared = true;
        }
    }

    [ClientRpc]
    public void SetGameSpeedClientRpc(float speed) {
        Time.timeScale = speed;
    }

    [ClientRpc]
    public void SetTimeOfDayClientRpc(int day, float timeOfDayInSeconds) {
        if (IsHost) {
            return;
        }

        // Клиент может ещё загружать сцену
        ServiceLocator.Container.Single<IIngameTimeService>()?.SetTime(day, timeOfDayInSeconds);
    }

    [ClientRpc]
    public void SetSelectedTimeScaleClientRpc(GameSpeedType type, Race race) {
        ServiceLocator.Container.Single<ITimeScaleService>().SetTimeScaleOnly(type, race);
    }

    [ServerRpc(RequireOwnership = false)]
    public void OrderExploreServerRpc(Race race, Vector2Int cell) {
        if (ServiceLocator.Container.Single<IExplorationService>().TryAddOrder(race, cell)) {
            ShowExploreMarkClientRpc(race, cell);
        } else {
            RefuseExploreClientRpc(race, cell);
        }
    }

    [ClientRpc]
    private void RefuseExploreClientRpc(Race race, Vector2Int cell) {
        ServiceLocator.Container.Single<IExplorationService>().RefuseOrder(race, cell);
    }

    [ServerRpc(RequireOwnership = false)]
    public void CancelExploreServerRpc(Race race, Vector2Int cell) {
        if (ServiceLocator.Container.Single<IExplorationService>().RemoveOrder(race, cell)) {
            HideExploreMarkClientRpc(race, cell);
        }
    }

    [ClientRpc]
    private void ShowExploreMarkClientRpc(Race race, Vector2Int cell) {
        ServiceLocator.Container.Single<IExplorationService>().ShowMark(race, cell);
    }

    [ClientRpc]
    private void HideExploreMarkClientRpc(Race race, Vector2Int cell) {
        ServiceLocator.Container.Single<IExplorationService>().HideMark(race, cell);
    }

    [ClientRpc]
    public void ClearAndCombineTilemapsClientRpc() {
        ClearAndCombineTilemaps();
    }

    public void ClearAndCombineTilemaps() {
        CombineTilemaps();
        ClearUnderTilemaps();
    }

    private static void CombineTilemaps() {
        List<TilemapTypeData> tilemaps = Object.FindObjectsByType<TilemapTypeData>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .ToList();

        var grouped = tilemaps.GroupBy(t => t.Type);

        foreach (var group in grouped) {
            TilemapTypeData mainData = group.FirstOrDefault(t => t.IsMain);
            if (mainData == null) {
                Debug.LogWarning($"No main Tilemap set for type {group.Key}, skipping.");
                continue;
            }

            Tilemap mainTilemap = mainData.Tilemap;

            foreach (var data in group) {
                if (data == mainData) continue;

                Tilemap tm = data.Tilemap;
                BoundsInt bounds = tm.cellBounds;

                foreach (Vector3Int localPos in bounds.allPositionsWithin) {
                    TileBase tile = tm.GetTile(localPos);
                    if (tile == null) continue;

                    // Мировая позиция тайла с учётом позиции тайлмапа
                    Vector3Int worldPos = localPos + new Vector3Int((int)tm.transform.position.x, (int)tm.transform.position.y, 0);
                    mainTilemap.SetTile(worldPos, tile);
                }

                tm.ClearAllTiles();
            }
        }
    }

    private static void ClearUnderTilemaps() {
        List<TilemapUnderCleaner> tilemapUnderCleaners =
            Object.FindObjectsByType<TilemapUnderCleaner>(FindObjectsInactive.Include, FindObjectsSortMode.None).ToList();
        foreach (TilemapUnderCleaner tilemap in tilemapUnderCleaners) {
            tilemap.ClearUnderTilemap();
        }
    }

    [ClientRpc]
    public void GenerateRandomDecorClientRpc(float seed) {
        GenerateRandomDecor(seed);
    }

    public void GenerateRandomDecor(float seed) {
        List<RandomDecorObject> decors = Object.FindObjectsByType<RandomDecorObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .ToList();
        foreach (RandomDecorObject decor in decors) {
            decor.Init(seed);
        }
    }
}
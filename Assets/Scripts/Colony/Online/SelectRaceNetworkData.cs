using System;
using Unity.Netcode;
using UnityEngine;

// Что оба игрока выбирают до начала игры. Меняет только хост, второй игрок просит через NetworkDataHolder
public class SelectRaceNetworkData : NetworkData {
    public static readonly Vector2Int NoCell = new(-1, -1);

    public NetworkVariable<bool> HostReady;
    public NetworkVariable<bool> ClientReady;

    // Город хоста и клетка, на которую показал кто-то из двоих. -1 — хост ещё не открыл карту
    [NonSerialized]
    public NetworkVariable<int> CitySeed = new(-1);
    [NonSerialized]
    public NetworkVariable<Vector2Int> Cell = new(NoCell);

    // Хост уже вошёл в клетку, выбор закончен
    [NonSerialized]
    public NetworkVariable<bool> IsEntering = new();

    public bool AreBothReady => HostReady.Value && ClientReady.Value;
}

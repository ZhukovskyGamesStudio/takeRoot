using System;
using Unity.Netcode;

// Что оба игрока выбирают до начала игры. Меняет только хост, второй игрок просит через NetworkDataHolder
public class SelectRaceNetworkData : NetworkData {
    public const int NoBlock = 0;

    public NetworkVariable<bool> HostReady;
    public NetworkVariable<bool> ClientReady;

    // Город хоста и квартал, на который показал кто-то из двоих. -1 — хост ещё не открыл карту
    [NonSerialized]
    public NetworkVariable<int> CitySeed = new(-1);
    [NonSerialized]
    public NetworkVariable<int> Block = new(NoBlock);

    // Хост уже вошёл в квартал, выбор закончен
    [NonSerialized]
    public NetworkVariable<bool> IsEntering = new();

    public bool AreBothReady => HostReady.Value && ClientReady.Value;
}

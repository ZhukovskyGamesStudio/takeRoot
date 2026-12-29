using System.Collections.Generic;
using UnityEngine;

// Приказ сходить к щитку или крану и переключить его
public class SwitchOrder {
    public Race Race;
    public Vector2Int Place;
    public readonly List<IHouseSwitch> Switches = new();

    // Свободная клетка, откуда до него дотянуться
    public Vector3 Destination;
    // Ближайший поселенец берёт приказ первым, остальные ждут до этого времени
    public AI.Settler Closest;
    public float OpenForAllTime;

    public AI.Settler Assigned;
    public float NextTryTime;
}

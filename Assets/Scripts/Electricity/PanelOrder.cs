using System.Collections.Generic;
using LevelGeneration;
using UnityEngine;

// Приказ сходить к щитку и переключить автоматы
public class PanelOrder {
    public Race Race;
    public HousePower House;
    public readonly List<Circuits> Breakers = new();

    // Свободная клетка перед щитком
    public Vector3 Destination;
    // Ближайший поселенец берёт приказ первым, остальные ждут до этого времени
    public AI.Settler Closest;
    public float OpenForAllTime;

    public AI.Settler Assigned;
    public float NextTryTime;
}

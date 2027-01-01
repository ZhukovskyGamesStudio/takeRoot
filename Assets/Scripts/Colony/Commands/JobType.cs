using System;

[Flags, Serializable]
public enum JobType {
    None = 0,
    Search = 1 << 1,
    Destroy = 1 << 2,
    Water = 1 << 3,
    Transport = 1 << 4,
    Cancel = 1 << 5,
    Plant = 1 << 6,
    Explore = 1 << 7,
    BreakDoor = 1 << 8,

    // Только инструмент игрока: сам предмет получает «перенести» или «разобрать»
    Clean = 1 << 9,
}

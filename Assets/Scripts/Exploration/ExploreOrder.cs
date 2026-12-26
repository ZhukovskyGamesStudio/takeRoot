using UnityEngine;

public class ExploreOrder {
    public Race Race;
    public Vector2Int Cell;

    // Свободная клетка, на которую встанет поселенец: на отмеченной может быть стена или мебель
    public Vector3 Destination;

    // Ближайший поселенец берёт приказ первым, остальные ждут до этого времени
    public AI.Settler Closest;
    public float OpenForAllTime;

    public AI.Settler Assigned;
    public float NextTryTime;
}

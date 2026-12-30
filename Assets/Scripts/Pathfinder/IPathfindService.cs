using System.Collections.Generic;
using UnityEngine;

public interface IPathfindService : IService {
    public List<Vector2> FindPath(Vector2 start, Vector2 end, IPathfinderUser user);

    // Дешёвый ответ на вопрос, дойти ли туда вообще
    bool IsReachable(Vector2 start, Vector2 end);

    // Клетки с одним номером сообщаются, −1 — по клетке не ходят
    int GetRegion(Vector2 cell);
}
using System;
using UnityEngine;

namespace Survival {
    // Где поселенцу хорошо и когда ему пора спать. Этим пользуется дерево поведения
    public interface IComfortService : IService {
        // Чем больше, тем лучше месту подходит этот поселенец: воздух, свет, земля, порядок, соседи
        float GetScore(AI.Settler settler, Vector2Int cell);

        // Лучшее место, куда можно дойти. isSuitable отсекает негодные клетки
        bool TryFindPlace(AI.Settler settler, out Vector2Int cell, out float score, Func<Vector2Int, bool> isSuitable = null);

        // Куда уйти от холода, жары или дождя, если дорога того стоит
        bool TryFindRescue(AI.Settler settler, out Vector2Int cell);

        // Вредит ли место здоровью
        bool IsHarmful(AI.Settler settler, Vector2Int cell);

        // Места, где не отдыхают: в бракованных клетках плохо, в закрытые комнаты не ходят вовсе
        void AvoidCells(Func<Vector2Int, bool> isBad);
        void AvoidRooms(Func<Room, bool> isClosed);

        bool WantsToSleep(AI.Settler settler);

        // Время, когда ложатся, даже если ещё есть силы. У роботов его нет
        bool IsBedtime(AI.Settler settler);

        // Идёт ли дождь, от которого этой расе надо прятаться
        bool IsBadWeather(AI.Settler settler);

        // Своя постель, если она свободна и в ней не замёрзнешь, иначе лучшая свободная
        Bed FindBed(AI.Settler settler);
        void ClaimBed(AI.Settler settler, Bed bed);

        // Свободная клетка, где никто не стоит
        bool IsFree(Vector2Int cell, AI.Settler settler);
    }
}

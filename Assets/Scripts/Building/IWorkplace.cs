using System;
using System.Collections.Generic;
using UnityEngine;

// Постройка, у которой поселенцы работают или отдыхают, стоя на определённых клетках
public interface IWorkplace {
    IEnumerable<(Transform point, RaceFlags races)> GetWorkplaces();
}

[Flags]
public enum RaceFlags {
    None = 0,
    Plants = 1,
    Robots = 2,
    Both = Plants | Robots
}
using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Спящая техника и засохшие растения, которых поселенцы находят в домах
    public interface ISleeperService : IService {
        IReadOnlyList<Sleeper> All { get; }

        // Раскладывает их по домам один раз, когда карта уже построена
        void Place();
        Sleeper Add(Subrace subrace, Vector2Int cell);
        void Remove(Sleeper sleeper);

        // Спящий исчез вместе со стендом, на котором лежал
        void Forget(Sleeper sleeper);

        // Ближайший робот, которого уже видели и никому не обещали
        Sleeper FindKnownRobot(Vector2 near, Race seenBy);

        // Кого пора нести на стенд
        Sleeper FindWanted(AI.Settler settler);
    }
}

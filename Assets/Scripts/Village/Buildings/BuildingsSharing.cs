using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace Survival {
    // Показывает второму игроку, что включено, сколько топлива в печках и воды в баках
    public class BuildingsSharing {
        private const float Interval = 0.25f;

        public BuildingsSharing(ISharingService sharing) {
            sharing.ShareEach("buildings", () => ActiveObjects<ISharedBuilding>.All.Where(IsSpawned), (w, b) => w.WriteReference((Component)b), (w, b) => b.Write(w),
                r => r.ReadReference<ISharedBuilding>(), (r, b) => b.Read(r), Interval);
        }

        // Силуэт под курсором тоже постройка, но только у того, кто её ставит
        private static bool IsSpawned(ISharedBuilding building) => ((Component)building).GetComponentInParent<NetworkObject>(true) is { IsSpawned: true };
    }
}

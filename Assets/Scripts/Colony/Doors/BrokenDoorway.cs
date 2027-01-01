using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Survival {
    // Косяк, оставшийся от двери, которую выломали поселенцы. Великаны выносят двери вместе с косяком
    public class BrokenDoorway : MonoBehaviour {
        private Vector2Int Cell => Vector2Int.RoundToInt(transform.position);

        // Вернувшийся игрок видит только, что двери нет, и ставит косяк на месте каждой: лишние хост отсеивает
        public static void RegisterCatchUp(ISharingService sharing) {
            sharing.CatchUp("broken doorways", writer => {
                List<BrokenDoorway> doorways = ActiveObjects<BrokenDoorway>.All.ToList();
                writer.Write(doorways.Count);
                doorways.ForEach(d => writer.Write(d.Cell));
            }, reader => {
                HashSet<Vector2Int> cells = new();
                for (int i = reader.ReadInt32(); i > 0; i--) {
                    cells.Add(reader.ReadCell());
                }

                foreach (BrokenDoorway extra in ActiveObjects<BrokenDoorway>.All.Where(d => !cells.Contains(d.Cell)).ToList()) {
                    Destroy(extra.gameObject);
                }
            });
        }

        private void OnEnable() {
            ActiveObjects<BrokenDoorway>.Add(this);
        }

        private void OnDisable() {
            ActiveObjects<BrokenDoorway>.Remove(this);
        }
    }
}

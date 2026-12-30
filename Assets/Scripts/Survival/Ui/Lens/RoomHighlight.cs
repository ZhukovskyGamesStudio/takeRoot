using UnityEngine;

namespace Survival {
    // Подсветка комнаты, про которую карточка
    public class RoomHighlight {
        // Над туманом, но под линзами
        private const int Order = 1005;
        private static readonly Color Color = new(1f, 1f, 1f, 0.14f);

        private readonly Material _material;
        private readonly IFogOfWarService _fog;
        private RoomMesh _mesh;

        public RoomHighlight(Material material, IFogOfWarService fog) {
            _material = material;
            _fog = fog;
        }

        public void Show(Room room) {
            bool isShown = room is { IsOutdoors: false };
            if (_mesh == null) {
                if (!isShown) {
                    return;
                }

                _mesh = new RoomMesh(null, _material, Order);
                _mesh.Paint(Color);
            }

            _mesh.SetActive(isShown);
            if (isShown) {
                _mesh.SetCells(room.Cells, _fog.IsOpened);
            }
        }
    }
}

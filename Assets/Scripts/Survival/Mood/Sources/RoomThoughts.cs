using System.Collections.Generic;

namespace Survival {
    // Порядок и простор: важны роботам и тем, у кого такой характер
    public class RoomThoughts : IThoughtSource {
        private const int Mess = 3;
        private const float Tight = 8f, Spacious = 25f;

        private readonly IRoomService _rooms;
        private readonly RoomClutter _clutter;
        private readonly Neighbourhood _neighbourhood;
        private readonly ITraitService _traits;
        private readonly IStorageService _storages;

        public RoomThoughts(IRoomService rooms, RoomClutter clutter, Neighbourhood neighbourhood, ITraitService traits, IStorageService storages) {
            _rooms = rooms;
            _clutter = clutter;
            _neighbourhood = neighbourhood;
            _traits = traits;
            _storages = storages;
        }

        public void Collect(AI.Settler settler, List<Thought> thoughts) {
            Room room = _rooms.Get(settler.PosOnGrid);
            bool isRobot = settler.Race == Race.Robots;
            if (room.IsOutdoors) {
                if (isRobot) {
                    thoughts.Add(new Thought("нет крыши над головой", -3f, "Роботам нужна сухая комната или подвал."));
                }

                return;
            }

            AddOrder(settler, thoughts, _clutter.Get(room) >= Mess, isRobot);
            float space = room.Cells.Count / (float)System.Math.Max(1, _neighbourhood.CountIn(room));
            if (space < Tight) {
                thoughts.Add(new Thought("тесно", -4f, "Расселите поселенцев по разным комнатам."));
            } else if (isRobot && space > Spacious) {
                thoughts.Add(new Thought("просторно", 3f));
            }
        }

        private void AddOrder(AI.Settler settler, List<Thought> thoughts, bool isMess, bool isRobot) {
            const string mess = "хлам под ногами";
            string hint = _storages.Storages.Count == 0 ? "Постройте ящик: вещи с пола перенесут в него." : "Унесите вещи на склад.";
            if (_traits.Has(settler, SettlerTrait.Hoarder)) {
                thoughts.Add(isMess ? new Thought("вокруг полно добра", 6f) : new Thought("пусто, ни одной вещи", -4f, "Барахольщику нужны вещи на полу."));
            } else if (_traits.Has(settler, SettlerTrait.Tidy)) {
                thoughts.Add(isMess ? new Thought(mess, -10f, hint) : new Thought("идеальный порядок", 6f));
            } else if (isRobot) {
                thoughts.Add(isMess ? new Thought(mess, -5f, hint) : new Thought("порядок в комнате", 3f));
            }
        }
    }
}

using System.Collections.Generic;

namespace Survival {
    // Порядок и простор: важны роботам и тем, у кого такой характер
    public class RoomThoughts : IThoughtSource {
        private const int Mess = 3;
        private const float Tight = 8f, Spacious = 25f;

        private readonly IRoomService _rooms;
        private readonly RoomClutter _clutter;
        private readonly IFilthService _filth;
        private readonly FilthConfig _filthConfig;
        private readonly Neighbourhood _neighbourhood;
        private readonly ITraitService _traits;

        public RoomThoughts(IRoomService rooms, RoomClutter clutter, IFilthService filth, FilthConfig filthConfig, Neighbourhood neighbourhood, ITraitService traits) {
            _rooms = rooms;
            _clutter = clutter;
            _filth = filth;
            _filthConfig = filthConfig;
            _neighbourhood = neighbourhood;
            _traits = traits;
        }

        public void Collect(AI.Settler settler, List<Thought> thoughts) {
            Room room = _rooms.Get(settler.PosOnGrid);
            bool isRobot = settler.Race == Race.Robots;
            if (room.IsOutdoors) {
                if (isRobot) {
                    thoughts.Add(new Thought("нет крыши над головой", -3f));
                }

                return;
            }

            float cleanliness = _filth.GetCleanliness(room);
            AddOrder(settler, thoughts, _clutter.Get(room) >= Mess, cleanliness >= _filthConfig.Tidy, isRobot);
            AddFilth(settler, thoughts, cleanliness, isRobot);
            float space = room.Cells.Count / (float)System.Math.Max(1, _neighbourhood.CountIn(room));
            if (space < Tight) {
                thoughts.Add(new Thought("тесно", -4f));
            } else if (isRobot && space > Spacious) {
                thoughts.Add(new Thought("просторно", 3f));
            }
        }

        private void AddOrder(AI.Settler settler, List<Thought> thoughts, bool isMess, bool isClean, bool isRobot) {
            const string mess = "хлам под ногами";
            if (_traits.Has(settler, SettlerTrait.Hoarder)) {
                thoughts.Add(isMess ? new Thought("вокруг полно добра", 6f) : new Thought("пусто, ни одной вещи", -4f));
            } else if (_traits.Has(settler, SettlerTrait.Tidy)) {
                AddOrder(thoughts, isMess, isClean, new Thought(mess, -10f), new Thought("идеальный порядок", 6f));
            } else if (isRobot) {
                AddOrder(thoughts, isMess, isClean, new Thought(mess, -5f), new Thought("порядок в комнате", 3f));
            }
        }

        // Порядок — это когда и вещи не валяются, и пол чистый
        private static void AddOrder(List<Thought> thoughts, bool isMess, bool isClean, Thought bad, Thought good) {
            if (isMess) {
                thoughts.Add(bad);
            } else if (isClean) {
                thoughts.Add(good);
            }
        }

        // Земля под ногами растениям привычна: им неприятна только настоящая грязь
        private void AddFilth(AI.Settler settler, List<Thought> thoughts, float cleanliness, bool isRobot) {
            bool isTidy = _traits.Has(settler, SettlerTrait.Tidy);
            if (cleanliness < _filthConfig.Filthy) {
                thoughts.Add(new Thought("грязь кругом", isTidy ? -9f : isRobot ? -6f : -3f));
            } else if (cleanliness < _filthConfig.Dirty && (isRobot || isTidy)) {
                thoughts.Add(new Thought("грязный пол", isTidy ? -5f : -3f));
            }
        }
    }
}

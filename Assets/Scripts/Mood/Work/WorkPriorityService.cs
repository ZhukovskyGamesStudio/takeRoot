using System;
using System.Collections.Generic;
using System.Linq;
using AI.Node;
using UnityEngine;

namespace Survival {
    // Кто что делает и в каком порядке. Таблица живёт у хоста, второй игрок просит его поменять строки своих поселенцев
    public class WorkPriorityService : IWorkPriorityService {
        public const int MaxPriority = 4;
        private const string SetKey = "set work priority";
        private const float Interval = 0.2f, MaxAnswerTime = 2f;

        private static readonly WorkType[] Works = (WorkType[])Enum.GetValues(typeof(WorkType));

        private readonly MoodConfig _config;
        private readonly ITraitService _traits;
        private readonly INetworkService _network;
        private readonly ISharingService _sharing;
        private readonly Dictionary<AI.Settler, Dictionary<WorkType, int>> _chosen = new();

        // Второй игрок щёлкнул, а хост ещё не ответил: следующий щелчок считается от этого числа, иначе быстрые щелчки терялись бы
        private readonly Dictionary<(AI.Settler, WorkType), (int priority, float until)> _asked = new();
        private readonly List<ExtraWork> _extraWorks = new();
        private readonly Dictionary<AI.Settler, bool> _isBuilder = new();
        private readonly Dictionary<Race, int> _metCount = new();

        public event Action Changed;
        public int Version { get; private set; }
        public IReadOnlyList<ExtraWork> ExtraWorks => _extraWorks;

        public WorkPriorityService(MoodConfig config, ITraitService traits, INetworkService network, ISharingService sharing) {
            _config = config;
            _traits = traits;
            _network = network;
            _sharing = sharing;
            _sharing.Answer(SetKey, Answer);
            _sharing.ShareEach("work priorities", () => ActiveObjects<AI.Settler>.All.Where(s => s.IsReady), (writer, settler) => writer.WriteReference(settler), Write, SettlerSharing.FindReady, Read, Interval);
        }

        public int Get(AI.Settler settler, WorkType work) {
            if (_asked.TryGetValue((settler, work), out (int priority, float until) asked) && Time.unscaledTime < asked.until) {
                return asked.priority;
            }

            return _chosen.TryGetValue(settler, out Dictionary<WorkType, int> own) && own.TryGetValue(work, out int priority) ? priority : GetDefault(settler, work);
        }

        public void Set(AI.Settler settler, WorkType work, int priority) {
            priority = Mathf.Clamp(priority, 0, MaxPriority);
            if (_network.IsHost) {
                Choose(settler, work, priority);
                OnChanged();
                return;
            }

            _asked[(settler, work)] = (priority, Time.unscaledTime + MaxAnswerTime);
            _sharing.Ask(SetKey, writer => {
                writer.WriteReference(settler);
                writer.Write((byte)work);
                writer.Write((byte)priority);
            });
        }

        private void Answer(Race race, SharedReader reader) {
            AI.Settler settler = reader.ReadReference<AI.Settler>();
            if (settler != null && !settler.Data.Dead && settler.Race == race) {
                Set(settler, (WorkType)reader.ReadByte(), reader.ReadByte());
            }
        }

        private void Write(SharedWriter writer, AI.Settler settler) {
            foreach (WorkType work in Works) {
                writer.Write((byte)Get(settler, work));
            }
        }

        private void Read(SharedReader reader, AI.Settler settler) {
            foreach (WorkType work in Works) {
                int priority = reader.ReadByte();
                Choose(settler, work, priority);
                if (_asked.TryGetValue((settler, work), out (int priority, float until) asked) && asked.priority == priority) {
                    _asked.Remove((settler, work));
                }
            }

            OnChanged();
        }

        private void Choose(AI.Settler settler, WorkType work, int priority) {
            if (!_chosen.TryGetValue(settler, out Dictionary<WorkType, int> own)) {
                _chosen[settler] = own = new Dictionary<WorkType, int>();
            }

            own[work] = priority;
        }

        private void OnChanged() {
            Version++;
            Changed?.Invoke();
        }

        public void AddWork(WorkType work, Func<AI.Settler, BTNode> create, Action<AI.Settler> cancel = null, Func<bool> isUrgent = null, Func<AI.Settler, bool> hasOrder = null) {
            _extraWorks.Add(new ExtraWork { Type = work, Create = create, Cancel = cancel, IsUrgent = isUrgent, HasOrder = hasOrder });
        }

        // Пока игрок не трогал клетку таблицы, порядок подсказывают раса и характер
        private int GetDefault(AI.Settler settler, WorkType work) {
            if (work == WorkType.Haul && _traits.Has(settler, SettlerTrait.Hoarder)) {
                return 1;
            }

            if (work is WorkType.Haul or WorkType.Clean && _traits.Has(settler, SettlerTrait.Tidy)) {
                return 3;
            }

            if (work is WorkType.Orders or WorkType.Build && IsBuilder(settler)) {
                work = work == WorkType.Orders ? WorkType.Build : WorkType.Orders;
            }

            return _config.GetPriority(settler.Race, work);
        }

        // Приказов обыскать и разобрать всегда в избытке, и до чертежей руки не доходили сутками. Каждый третий сначала строит
        private bool IsBuilder(AI.Settler settler) {
            if (!_isBuilder.TryGetValue(settler, out bool isBuilder)) {
                int number = _metCount.GetValueOrDefault(settler.Race);
                _metCount[settler.Race] = number + 1;
                _isBuilder[settler] = isBuilder = number % _config.SettlersPerBuilder == _config.SettlersPerBuilder - 1;
            }

            return isBuilder;
        }
    }
}

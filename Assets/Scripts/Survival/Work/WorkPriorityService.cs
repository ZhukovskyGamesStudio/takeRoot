using System;
using System.Collections.Generic;
using AI.Node;
using UnityEngine;

namespace Survival {
    // Кто что делает и в каком порядке. Решает хост; у соло-игрока он и есть единственный, поэтому по сети таблица не передаётся
    public class WorkPriorityService : IWorkPriorityService {
        public const int MaxPriority = 4;

        private readonly MoodConfig _config;
        private readonly ITraitService _traits;
        private readonly Dictionary<AI.Settler, Dictionary<WorkType, int>> _chosen = new();
        private readonly List<ExtraWork> _extraWorks = new();
        private readonly Dictionary<AI.Settler, bool> _isBuilder = new();
        private readonly Dictionary<Race, int> _metCount = new();

        public event Action Changed;
        public int Version { get; private set; }
        public IReadOnlyList<ExtraWork> ExtraWorks => _extraWorks;

        public WorkPriorityService(MoodConfig config, ITraitService traits) {
            _config = config;
            _traits = traits;
        }

        public int Get(AI.Settler settler, WorkType work) {
            return _chosen.TryGetValue(settler, out Dictionary<WorkType, int> own) && own.TryGetValue(work, out int priority) ? priority : GetDefault(settler, work);
        }

        public void Set(AI.Settler settler, WorkType work, int priority) {
            if (!_chosen.TryGetValue(settler, out Dictionary<WorkType, int> own)) {
                _chosen[settler] = own = new Dictionary<WorkType, int>();
            }

            own[work] = Mathf.Clamp(priority, 0, MaxPriority);
            Version++;
            Changed?.Invoke();
        }

        public void AddWork(WorkType work, Func<AI.Settler, BTNode> create, Action<AI.Settler> cancel = null, Func<bool> isUrgent = null) {
            _extraWorks.Add(new ExtraWork { Type = work, Create = create, Cancel = cancel, IsUrgent = isUrgent });
        }

        // Пока игрок не трогал клетку таблицы, порядок подсказывают раса и характер
        private int GetDefault(AI.Settler settler, WorkType work) {
            if (work == WorkType.Haul && _traits.Has(settler, SettlerTrait.Hoarder)) {
                return 1;
            }

            if (work == WorkType.Haul && _traits.Has(settler, SettlerTrait.Tidy)) {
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

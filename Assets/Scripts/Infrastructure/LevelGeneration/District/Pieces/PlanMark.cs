using System.Collections.Generic;
using System.Linq;

namespace LevelGeneration {
    // Запоминает, что в плане уже лежало от соседних кусков. Всё, что появится потом, принадлежит самому куску
    public class PlanMark {
        private readonly HashSet<object> _old;
        private readonly int _playgrounds, _surfaces, _groves, _gardens, _lots, _markings, _grounds, _worn, _gaps;

        public PlanMark(DistrictPlan plan) {
            _old = Enumerable.Empty<object>().Concat(plan.Roads).Concat(plan.Trails).Concat(plan.Houses).Concat(plan.Objects).Concat(plan.Pavilions).Concat(plan.PowerLines).Concat(plan.Networks.Nodes).Concat(plan.Networks.Lines).ToHashSet();
            (_playgrounds, _surfaces, _groves, _gardens, _lots) = (plan.Playgrounds.Count, plan.Surfaces.Count, plan.Groves.Count, plan.Gardens.Count, plan.Lots.Count);
            (_markings, _grounds, _worn, _gaps) = (plan.Markings.Count, plan.Grounds.Count, plan.Worn.Count, plan.Gaps.Count);
        }

        public bool IsOwn(object item) => !_old.Contains(item);

        // Оставляет в плане только своё. Клетки дорог и дорожек общие, при сборке они просто складываются
        public void KeepOwn(DistrictPlan plan) {
            plan.Roads.RemoveAll(r => !IsOwn(r) && r.Street == null && r.Drive == null);
            plan.Trails.RemoveAll(t => !IsOwn(t));
            plan.Houses.RemoveAll(h => !IsOwn(h));
            plan.Objects.RemoveAll(o => !IsOwn(o));
            plan.Pavilions.RemoveAll(p => !IsOwn(p));
            plan.PowerLines.RemoveAll(l => !IsOwn(l));
            plan.Networks.Nodes.RemoveAll(n => !IsOwn(n));
            plan.Networks.Lines.RemoveAll(l => !IsOwn(l));
            plan.Playgrounds.RemoveRange(0, _playgrounds);
            plan.Surfaces.RemoveRange(0, _surfaces);
            plan.Groves.RemoveRange(0, _groves);
            plan.Gardens.RemoveRange(0, _gardens);
            plan.Lots.RemoveRange(0, _lots);
            plan.Markings.RemoveRange(0, _markings);
            plan.Grounds.RemoveRange(0, _grounds);
            plan.Worn.RemoveRange(0, _worn);
            plan.Gaps.RemoveRange(0, _gaps);
        }
    }
}

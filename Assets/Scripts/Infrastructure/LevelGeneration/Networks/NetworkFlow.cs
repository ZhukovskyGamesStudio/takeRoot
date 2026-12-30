using System;
using System.Collections.Generic;
using System.Linq;

namespace LevelGeneration {
    // До каких узлов доходит сеть. Перекрытый узел живой, пока питание есть перед ним, но дальше ничего не пускает
    public class NetworkFlow {
        private readonly DistrictNetworks _networks;
        private readonly ILookup<NetworkNode, NetworkLine> _outgoing;
        private readonly HashSet<(NetworkNode node, NetworkKind kind)> _closed = new(), _live = new();
        private readonly HashSet<NetworkLine> _liveLines = new();

        // Сети, которые город больше не подаёт
        private readonly HashSet<NetworkKind> _stopped = new();

        public event Action Changed;

        public NetworkFlow(DistrictNetworks networks) {
            _networks = networks;
            _outgoing = networks.Lines.ToLookup(l => l.From);
            Refresh();
        }

        // Пришла ли сеть в этот узел
        public bool IsLive(NetworkNode node, NetworkKind kind) => _live.Contains((node, kind));

        public bool IsLive(NetworkLine line) => _liveLines.Contains(line);

        public bool IsOpen(NetworkNode node, NetworkKind kind) => !_closed.Contains((node, kind));

        public void SetOpen(NetworkNode node, NetworkKind kind, bool isOpen) {
            if (isOpen ? _closed.Remove((node, kind)) : _closed.Add((node, kind))) {
                Refresh();
                Changed?.Invoke();
            }
        }

        public bool IsSupplied(NetworkKind kind) => !_stopped.Contains(kind);

        // Остановить или снова запустить городские станции: гаснет всё, что начинается на краю клетки
        public void SetSupplied(IEnumerable<NetworkKind> kinds, bool isSupplied) {
            bool isChanged = false;
            foreach (NetworkKind kind in kinds) {
                isChanged |= isSupplied ? _stopped.Remove(kind) : _stopped.Add(kind);
            }

            if (isChanged) {
                Refresh();
                Changed?.Invoke();
            }
        }

        private void Refresh() {
            _live.Clear();
            _liveLines.Clear();
            Queue<NetworkNode> queue = new();
            foreach (NetworkNode source in _networks.Nodes.Where(n => n.IsSource && IsSupplied(n.Kind))) {
                _live.Add((source, source.Kind));
                queue.Enqueue(source);
            }

            while (queue.Count > 0) {
                NetworkNode node = queue.Dequeue();
                foreach (NetworkLine line in _outgoing[node]) {
                    if (!_liveLines.Contains(line) && CanFeed(node, line.Kind)) {
                        _liveLines.Add(line);
                        _live.Add((line.To, line.Kind));
                        // Узел мог ждать именно эту сеть, чтобы отдать другую
                        queue.Enqueue(line.To);
                    }
                }
            }
        }

        private bool CanFeed(NetworkNode node, NetworkKind kind) {
            if (!IsOpen(node, kind)) {
                return false;
            }

            return IsLive(node, kind) || node.Type switch {
                NetworkNodeType.Transformer => kind switch {
                    NetworkKind.LowVoltage or NetworkKind.Lighting => IsLive(node, NetworkKind.MidVoltage),
                    NetworkKind.MidVoltage => IsLive(node, NetworkKind.HighVoltage),
                    _ => false
                },
                // Горячую воду тепловой пункт делает из холодной
                NetworkNodeType.HeatPoint => kind == NetworkKind.HotWater && IsLive(node, NetworkKind.Heat) && IsLive(node, NetworkKind.ColdWater),
                _ => false
            };
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Собирает потребителей одной сети в дерево: каждый следующий подключается к ближайшему уже проложенному месту
    public class NetworkDigger {
        // Кабель и труба выходят из-под стены здания, а из шкафа — прямо из-под него
        private const int FromBuilding = 2, FromThing = 1;

        private readonly NetworkGround _ground;
        private readonly NetworkRouter _router;
        private readonly List<NetworkTree> _laid = new();

        // Клетки вокруг будки или шкафа, где сеть уже начинается
        private readonly Dictionary<Vector2Int, (NetworkNode node, Vector2 wall)> _origins = new();
        private NetworkTree _tree;

        // Кого подключить не вышло
        public List<NetworkNode> Lost { get; } = new();
        public IReadOnlyList<NetworkTree> Laid => _laid;

        public NetworkDigger(NetworkGround ground) {
            _ground = ground;
            _router = new NetworkRouter(ground);
        }

        // Дерево, которое уже лежит и дальше только мешает другим
        public void Add(NetworkTree tree) => _laid.Add(tree);

        public void Begin(NetworkTree tree) {
            _tree = tree;
            _origins.Clear();
            if (!_laid.Contains(tree)) {
                _laid.Add(tree);
            }

            _router.Begin(tree.Kind, _laid.Where(t => t != tree));
            foreach (NetworkLink link in tree.Links.Where(l => !l.IsOverhead)) {
                _router.AddGoal(link.Points);
            }

            AvoidWells(tree.Nodes.Where(n => tree.GetLinks(n).Count() > 2));
        }

        // Отсюда сеть расходится во все стороны
        public void AddOrigin(NetworkNode node) {
            _tree.Roots.Add(node);
            AddPlace(node);
        }

        // Отсюда — только через выход в стене
        public void AddOutlet(NetworkNode node, HouseInlet outlet) {
            Vector2Int wall = node.House.Position + outlet.Position, start = NetworkConsumer.AtWall(new NetworkNode { Position = wall }, outlet.Side, _ground).Starts[0].cell;
            _tree.Roots.Add(node);
            _origins[start] = (node, wall);
            _router.AddGoal(new[] { start });
        }

        // К этому узлу тоже можно подойти: столб или само здание
        public void AddPlace(NetworkNode node) {
            RectInt body = GetBody(node);
            List<Vector2Int> cells = new();
            foreach ((Vector2Int cell, Vector2Int direction) in NetworkConsumer.GetRing(body, node.House != null ? FromBuilding : FromThing)) {
                if (_ground.Area.Contains(cell) && _origins.TryAdd(cell, (node, cell - direction * (node.House != null ? FromBuilding : FromThing)))) {
                    cells.Add(cell);
                }
            }

            _router.AddGoal(cells);
        }

        // Сеть приходит с края карты со стороны цели
        public NetworkNode AddBorder(Vector2 from, Vector2 target) {
            const float toHouse = 5f;
            Vector2 way = target - from, exit = from;
            RectInt area = _ground.Area;
            for (float part = 0f; part <= 1f; part += 0.002f) {
                exit = from + way * part;
                if (exit.x < 1f || exit.y < 1f || exit.x > area.xMax - 2 || exit.y > area.yMax - 2) {
                    break;
                }
            }

            IEnumerable<Vector2Int> border = Enumerable.Range(3, area.width - 6).SelectMany(i => new[] { new Vector2Int(i, 0), new Vector2Int(i, area.yMax - 1), new Vector2Int(0, i), new Vector2Int(area.xMax - 1, i) });
            Vector2Int place = border.OrderBy(c => (c - exit).magnitude + (_ground.GetDistanceToHouse(c) < toHouse ? 1000f : 0f) + (_ground.GetPlot(_ground.GetIndex(c)) != 0 ? 60f : 0f) + _router.GetCrowding(c) + _ground.GetCost(_ground.GetIndex(c), _tree.Kind)).First();
            NetworkNode edge = new() { Type = NetworkNodeType.Edge, Kind = _tree.Kind, Position = place, IsSource = true };
            _tree.Roots.Add(edge);
            _origins[place] = (edge, place);
            _router.AddGoal(new[] { place });
            return edge;
        }

        public static RectInt GetBody(NetworkNode node) => node.House?.Area ?? node.Object?.Footprint ?? new RectInt(Vector2Int.RoundToInt(node.Position), Vector2Int.one);

        public NetworkConsumer CreateAround(NetworkNode node) => NetworkConsumer.Around(node, GetBody(node), node.House != null ? FromBuilding : FromThing);

        public void ConnectAll(IEnumerable<NetworkConsumer> consumers) {
            List<NetworkConsumer> left = consumers.ToList();
            while (left.Count > 0) {
                NetworkConsumer next = left.OrderBy(c => c.Starts.Min(s => _router.GetDistanceToGoal(s.cell))).First();
                left.Remove(next);
                if (!TryConnect(next)) {
                    Lost.Add(next.Node);
                }
            }
        }

        private List<Vector2Int> GetCommon(List<Vector2> points) => Enumerable.Range(0, Mathf.CeilToInt(CityCurve.GetLength(points))).Select(i => Vector2Int.RoundToInt(CityCurve.GetPoint(points, i).point))
            .Where(c => _ground.Area.Contains(c) && _ground.GetPlot(_ground.GetIndex(c)) == 0).ToList();

        // Готовый кусок, до которого уже дотянулись: дальше подключаются и к нему
        public void Open(IEnumerable<NetworkLink> links) {
            foreach (NetworkLink link in links) {
                _router.AddGoal(link.Points);
            }
        }

        // Куски магистралей, которые ни с чем не сошлись, соединяются с остальной сетью. Если питать не от чего — с края карты
        public void JoinIslands(NetworkTree tree, Vector2 target) {
            List<HashSet<NetworkNode>> islands = tree.GetComponents().Where(c => !c.Overlaps(tree.Roots)).ToList();
            if (islands.Count == 0) {
                return;
            }

            List<List<NetworkLink>> links = islands.Select(c => tree.Links.Where(l => c.Contains(l.A)).ToList()).ToList();
            tree.Links.RemoveAll(l => links.Any(i => i.Contains(l)));
            Begin(tree);
            if (tree.Roots.Count == 0) {
                AddBorder(islands[0].First().Position, target);
            }

            for (int i = 0; i < islands.Count; i++) {
                NetworkConsumer nearest = islands[i].Where(n => _ground.Area.Contains(Vector2Int.RoundToInt(n.Position))).Select(n => NetworkConsumer.Around(n, GetBody(n), n.Object != null ? FromThing : 0)).OrderBy(GetDistance).First();
                ConnectAll(new[] { nearest });
                tree.Links.AddRange(links[i]);
                Open(links[i].Where(l => !l.IsOverhead));
            }
        }

        // Не проходит ли линия под домом
        public bool IsClear(List<Vector2> line) {
            const float toWall = 1.2f;
            return Enumerable.Range(0, Mathf.CeilToInt(CityCurve.GetLength(line)) + 1).All(i => _ground.GetDistanceToHouse(CityCurve.GetPoint(line, i).point) >= toWall);
        }

        // Насколько тесно вдоль всей линии
        public float GetCrowding(List<Vector2> line) {
            float length = CityCurve.GetLength(line), crowding = 0f;
            for (float along = 0f; along < length; along++) {
                Vector2Int cell = Vector2Int.RoundToInt(CityCurve.GetPoint(line, along).point);
                crowding += _ground.Area.Contains(cell) ? _router.GetCrowding(cell) + _ground.GetCost(_ground.GetIndex(cell), _tree.Kind) : 0f;
            }

            const float underHouse = 1000000f;
            return IsClear(line) ? crowding : underHouse;
        }

        public float GetDistance(NetworkConsumer consumer) => consumer.Starts.Min(s => _router.GetDistanceToGoal(s.cell));

        public bool TryConnect(NetworkConsumer consumer) {
            List<Vector2> points = _router.Find(consumer.Starts, _ground.GetPlot(consumer.Node.House));
            if (points == null) {
                return false;
            }

            Vector2 start = points[0], wall = new(Mathf.Clamp(start.x, consumer.Body.xMin, consumer.Body.xMax - 1), Mathf.Clamp(start.y, consumer.Body.yMin, consumer.Body.yMax - 1));
            points.Insert(0, wall);
            points = NetworkTree.RemoveStraight(points);
            NetworkNode end;
            if (_origins.TryGetValue(Vector2Int.RoundToInt(points[^1]), out (NetworkNode node, Vector2 wall) origin)) {
                end = origin.node;
                if (origin.wall != points[^1]) {
                    points.Add(origin.wall);
                }
            } else {
                end = Meet(points);
            }

            if (end == consumer.Node) {
                return true;
            }

            points.Reverse();
            points = NetworkTree.RemoveStraight(points);
            _tree.Add(end, consumer.Node, points);
            // К чужому дому через соседский участок не подключаются. Общей бывает только часть ветки на ничьей земле
            if (consumer.Node.House is { Plan: { IsPrivate: true } }) {
                _router.Mark(points, _tree.Kind);
                _router.AddGoal(GetCommon(points));
            } else {
                _router.AddGoal(points);
            }

            AvoidWells(new[] { end });
            return true;
        }

        // Последний прямой участок доходит ровно до трубы, даже если она лежит под углом
        private NetworkNode Meet(List<Vector2> points) {
            const float maxShift = 2f;
            (NetworkLink link, float along, float _) = _tree.FindNearest(points[^1]);
            Vector2 from = points[^2], way = (points[^1] - from).normalized, end = CityCurve.GetPoint(link.Points, along).point;
            float best = maxShift;
            for (int i = 1; i < link.Points.Count; i++) {
                Vector2 other = link.Points[i] - link.Points[i - 1], offset = link.Points[i - 1] - from;
                float cross = way.x * other.y - way.y * other.x;
                if (Mathf.Abs(cross) < 0.05f) {
                    continue;
                }

                float distance = (offset.x * other.y - offset.y * other.x) / cross, part = (offset.x * way.y - offset.y * way.x) / cross, shift = Vector2.Distance(from + way * distance, points[^1]);
                if (part is >= 0f and <= 1f && distance > 0f && shift < best) {
                    (best, end) = (shift, from + way * distance);
                }
            }

            NetworkNode node = _tree.Split(link, CityCurve.GetNearest(link.Points, end).along);
            points[^1] = node.Position;
            return node;
        }

        // Ответвление либо в готовом колодце, либо поодаль от него
        private void AvoidWells(IEnumerable<NetworkNode> nodes) {
            if (_tree.Kind is NetworkKind.Sewer or NetworkKind.Heat or NetworkKind.HotWater or NetworkKind.ColdWater or NetworkKind.Telecom) {
                foreach (NetworkNode node in nodes) {
                    _router.AddWell(node.Position);
                }
            }
        }
    }
}

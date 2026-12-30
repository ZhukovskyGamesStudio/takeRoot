using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Что в подвале уже занято: трубы, проёмы, марш, оборудование. По нему трубы расходятся, не задевая друг друга
    public class BasementSpace {
        // Просвет между чужими трубами, чтобы они не читались одной
        private const float Gap = 3f / 32f;

        // Чего стоит столкнуться, лечь на экране поверх чужой трубы вдоль неё и пересечь её на экране
        public const float HitCost = 1000f;
        private const float HideCost = 12f, DeviceCost = 200f, CrossCost = 0.5f, ColumnCost = 30f;

        // Тянуться рядом с чужой ближе Close и идти вдоль стены в самой её толще, за клетку
        private const float CloseCost = 4f, WallCost = 3f, Close = 5f / 32f;

        // С такой лишней ценой стоит искать обход
        public const float BadCost = 12f;

        // Чуть выше среза ближней стены
        private const float CutHeight = 0.7f;

        private readonly List<Piece> _pieces = new();

        // Куски рядом и их номера по полосам поперёк экрана: перебирать все дорого, это десятки тысяч раз на дом
        private const float StripeSize = 1f;
        private readonly List<List<int>> _stripes = new();
        private Piece[] _near = new Piece[0];
        private int[] _nearStart = new int[0];
        private float _stripesFrom;

        // Цена уже посчитанных кусков: у соседних путей много общих. Недосчитанная — та, что и так вышла за предел
        private readonly Dictionary<Key, (float Cost, bool IsFull)> _known = new();
        private BasementPipe _knownPipe;
        private bool _isChanged = true;

        // Двери, марш, шахта и оборудование: их нельзя загораживать
        private readonly List<View> _views = new(), _nearViews = new();
        // Крыша шкафа связи на экране: чужая труба, которая кончается над ней, читается воткнутой в шкаф
        private readonly List<Rect> _roofs = new();

        // Столбцы на экране над патрубками приборов: чужая отвесная труба в них читается входящей в чужой фланец
        private readonly List<(Rect Area, NetworkKind Kind)> _flanges = new();

        // Выпуски канализации на экране: чужая труба перед ними закрыла бы и тройник, и спуск под пол
        private readonly List<Vector2> _outlets = new();
        private readonly HashSet<Vector2Int> _walls = new();

        // Те же стены сеткой: по ней искать быстрее
        private bool[,] _wallMap;

        // У дома торцом «вдоль» на экране — вверх
        private readonly bool _isUpright;

        private readonly struct Key : IEquatable<Key> {
            private readonly Vector3 _from, _to;
            private readonly BasementPipe _target;

            public Key(Vector3 from, Vector3 to, BasementPipe target) {
                _from = from;
                _to = to;
                _target = target;
            }

            public bool Equals(Key other) => _from.x == other._from.x && _from.y == other._from.y && _from.z == other._from.z && _to.x == other._to.x && _to.y == other._to.y && _to.z == other._to.z && ReferenceEquals(_target, other._target);

            public override bool Equals(object other) => other is Key key && Equals(key);

            public override int GetHashCode() {
                const float step = 32f * 32f;
                int hash = (int)(_from.x * step) * 397 ^ (int)(_from.y * step);
                hash = hash * 397 ^ (int)(_from.z * step);
                hash = hash * 397 ^ (int)(_to.x * step);
                hash = hash * 397 ^ (int)(_to.y * step);
                return hash * 397 ^ (int)(_to.z * step);
            }
        }

        // Прямоугольник на экране. Depth — где он стоит вглубь: загораживает только то, что ближе к нам
        private readonly struct View {
            public readonly Rect Area;
            public readonly float Depth, Cost;

            // Шахта, марш, полотно двери: перед ними не проходит ни одна труба
            public bool IsForbidden => Cost >= HitCost;

            public View(Rect area, float depth, float cost) {
                Area = area;
                Depth = depth;
                Cost = cost;
            }
        }

        private readonly struct Piece {
            public readonly Vector3 Min, Max;
            public readonly Vector2 ScreenMin, ScreenMax;
            public readonly bool IsLying;

            // Фланец у потолка, из которого выходит стояк: на экране это верхний конец куска
            public readonly bool HasFlange;

            // null — не труба
            public readonly BasementPipe Pipe;

            public Piece(Vector3 from, Vector3 to, float radius, bool isUpright, BasementPipe pipe) {
                Min = Vector3.Min(from, to) - Vector3.one * radius;
                Max = Vector3.Max(from, to) + Vector3.one * radius;
                Vector2 start = GetScreen(from, isUpright), end = GetScreen(to, isUpright);
                ScreenMin = Vector2.Min(start, end) - Vector2.one * radius;
                ScreenMax = Vector2.Max(start, end) + Vector2.one * radius;
                IsLying = start.y == end.y;
                HasFlange = pipe != null && from.x == to.x && from.y == to.y && Mathf.Max(from.z, to.z) == BasementNetworksPlanner.Ceiling;
                Pipe = pipe;
            }

            // Лёг на чужой фланец
            public bool HidesFlange(in Piece other) => other.HasFlange && Pipe.Kind != other.Pipe.Kind && ScreenMin.y < other.ScreenMax.y && ScreenMax.y > other.ScreenMax.y - (other.ScreenMax.x - other.ScreenMin.x);

            public bool Hits(in Piece other) => Min.x < other.Max.x && Max.x > other.Min.x && Min.y < other.Max.y && Max.y > other.Min.y && Min.z < other.Max.z && Max.z > other.Min.z;

            // Одна и та же труба сети: коснуться её некрасиво, но это не столкновение
            public static bool IsSame(BasementPipe a, BasementPipe b) => b != null && a.Kind == b.Kind && a.IsReturn == b.IsReturn;

            // Две ветки подошли к одной точке с разных сторон: это крестовина
            public static bool Meet(BasementPipe a, ReadOnlySpan<Vector3> way, BasementPipe b) {
                const float near = 0.01f;
                return IsSame(a, b) && b.Way != null && b.End == PipeEnd.Joint && a.End == PipeEnd.Joint && (way[^1] - b.Way[^1]).sqrMagnitude < near * near;
            }

            // gap — считать и тех, кто не дальше этого
            public bool Hides(in View view, bool isUpright) {
                float front = isUpright ? Min.x : Min.y, back = isUpright ? Max.x : Max.y;
                return front < view.Depth && ScreenMin.x < view.Area.xMax && ScreenMax.x > view.Area.xMin && ScreenMin.y < view.Area.yMax && Mathf.Min(ScreenMax.y, Mathf.Min(back, view.Depth) + Max.z) > view.Area.yMin;
            }

            public bool Hides(in Piece other, float gap = 0f) => ScreenMin.x < other.ScreenMax.x + gap && ScreenMax.x > other.ScreenMin.x - gap && ScreenMin.y < other.ScreenMax.y + gap && ScreenMax.y > other.ScreenMin.y - gap;

            public static Vector2 GetScreen(Vector3 point, bool isUpright) => isUpright ? new Vector2(point.y, point.x + point.z) : new Vector2(point.x, point.y + point.z);
        }

        public BasementSpace(bool isUpright) {
            _isUpright = isUpright;
        }

        // Половина нарисованной толщины в клетках
        public static float GetRadius(NetworkKind kind, PipeThickness thickness) {
            bool isCable = kind is NetworkKind.LowVoltage or NetworkKind.Telecom, isWater = kind is NetworkKind.ColdWater or NetworkKind.HotWater;
            return thickness switch {
                PipeThickness.Cable => 2f,
                PipeThickness.Thin => 2.5f,
                _ => isCable ? 5f : isWater ? 3.5f : thickness == PipeThickness.Middle ? 4f : kind == NetworkKind.Sewer ? 5f : 6f
            } / 32f;
        }

        public void AddObstacle(Vector3 min, Vector3 max) {
            _isChanged = true;
            _pieces.Add(new Piece(min, max, 0f, _isUpright, null));
        }

        // isDevice — лицо прибора: перед ним труба идёт, только если больше никак
        public void AddView(Rect area, float depth, bool isDevice) => _views.Add(new View(area, depth, isDevice ? DeviceCost : HitCost));

        public void AddRoof(Rect area) => _roofs.Add(area);

        // point — верх патрубка
        public void AddFlange(Vector3 point, NetworkKind kind) {
            const float height = 3f;
            float radius = GetRadius(kind, PipeThickness.Big);
            _isChanged = true;
            _flanges.Add((new Rect(Piece.GetScreen(point, _isUpright) + Vector2.left * radius, new Vector2(radius * 2f, height)), kind));
        }

        // Стояк с коротким шагом вбок при рисовании сразу встаёт туда, куда шагнёт
        private bool IsDrawnOverFlange(BasementPipe pipe, ReadOnlySpan<Vector3> way) {
            const float shortStep = 19f / 32f;
            if (_flanges.Count == 0 || pipe.Start != PipeEnd.Ceiling || !_walls.Contains(Vector2Int.RoundToInt((Vector2)way[0]))) {
                return false;
            }

            if (_isUpright) {
                // Из стены от зрителя: до её среза. К зрителю она выходит под потолком
                int leave = 0;
                while (leave < way.Length && way[leave].x == way[0].x && way[leave].y == way[0].y) {
                    leave++;
                }

                return leave < way.Length && way[leave].x > way[0].x && IsOverFlange(new Piece(way[0], new Vector3(way[0].x, way[0].y, CutHeight), GetRadius(pipe.Kind, pipe.Thickness), true, pipe), Gap);
            }

            int turn = 0;
            while (turn < way.Length && way[turn].x == way[0].x) {
                turn++;
            }

            if (turn == way.Length || Mathf.Abs(way[turn].x - way[0].x) >= shortStep) {
                return false;
            }

            Vector3 top = new(way[turn].x, way[0].y, way[0].z);
            return IsOverFlange(new Piece(top, new Vector3(top.x, top.y, CutHeight), GetRadius(pipe.Kind, pipe.Thickness), _isUpright, pipe), Gap);
        }

        private bool IsOverFlange(in Piece piece, float gap) {
            foreach ((Rect area, NetworkKind kind) in _flanges) {
                if (piece.Pipe.Kind != kind && piece.ScreenMin.x < area.xMax + gap && piece.ScreenMax.x > area.xMin - gap && piece.ScreenMin.y < area.yMax && piece.ScreenMax.y > area.yMin) {
                    return true;
                }
            }

            return false;
        }

        // point — где на лежаке начинается спуск
        public void AddOutlet(Vector3 point) {
            _isChanged = true;
            _outlets.Add(Piece.GetScreen(point, _isUpright));
        }

        // Насколько прямой кусок трубы загородит двери, марш и приборы
        public float CountHidden(Vector3 from, Vector3 to, float radius) {
            Piece piece = new(from, to, radius, _isUpright, null);
            float cost = 0f;
            foreach (View view in _views) {
                cost += piece.Hides(view, _isUpright) ? view.Cost : 0f;
            }

            return cost / HideCost;
        }

        // Заденет ли кусок марш, шахту или проём и ляжет ли на экране поверх них
        public bool IsForbidden(Vector3 from, Vector3 to, float radius) {
            Piece piece = new(from, to, radius, _isUpright, null);
            return IsForbidden(piece) || HitsObstacle(piece);
        }

        private bool IsForbidden(in Piece piece) {
            foreach (View view in _views) {
                if (view.IsForbidden && piece.Hides(view, _isUpright)) {
                    return true;
                }
            }

            return false;
        }

        private bool HitsObstacle(in Piece piece) {
            foreach (Piece other in _pieces) {
                if (other.Pipe == null && piece.Hits(other)) {
                    return true;
                }
            }

            return false;
        }

        // Сядет ли стояк на экране на трубу другой сети: в одном с ней столбце или фланцем поверх. Читается врезкой
        public bool IsOnPipes(BasementPipe pipe, Vector3 top, Vector3 bottom) {
            float radius = GetRadius(pipe.Kind, pipe.Thickness);
            const float lowest = BasementRouter.LowestAbove;
            Piece piece = new(top, bottom, radius, _isUpright, pipe), flange = new(top, top, radius, _isUpright, pipe), full = new(top, new Vector3(top.x, top.y, lowest), radius, _isUpright, pipe);
            // Стояк уходит от зрителя из стены: рисуется до самого её среза, а от боковой стены рядом ещё и отходит
            const float aside = 13f / 32f;
            Vector2Int cell = Vector2Int.RoundToInt((Vector2)top);
            bool isInWall = !_isUpright && _walls.Contains(cell), isAside = isInWall && (IsSideWall(top.x - 1f) || IsSideWall(top.x + 1f));
            if (IsOnRoof(full) || IsOverFlange(isInWall ? new Piece(top, new Vector3(top.x, top.y, CutHeight), radius, _isUpright, pipe) : full, isAside ? aside : Gap)) {
                return true;
            }

            foreach (Piece other in _pieces) {
                if (other.Pipe != null && other.Pipe.Kind != pipe.Kind && (other.IsLying ? flange.Hides(other) : piece.Hides(other, Gap))) {
                    return true;
                }
            }

            return false;

            bool IsSideWall(float x) => _walls.Contains(new Vector2Int(Mathf.RoundToInt(x), cell.y + 1)) && _walls.Contains(new Vector2Int(Mathf.RoundToInt(x), cell.y + 2));
        }

        // Лучше обойти его за клетку
        private float GetOutletCost(in Piece piece) {
            const float height = 0.5f, near = 0.35f, far = 0.9f, farCost = 6f;
            float cost = 0f;
            foreach (Vector2 outlet in _outlets) {
                if (!piece.IsLying && piece.Pipe.Kind != NetworkKind.Sewer && piece.ScreenMin.y < outlet.y && piece.ScreenMax.y > outlet.y - height && piece.ScreenMin.x < outlet.x + far && piece.ScreenMax.x > outlet.x - far) {
                    cost += piece.ScreenMin.x < outlet.x + near && piece.ScreenMax.x > outlet.x - near ? ColumnCost : farCost;
                }
            }

            return cost;
        }

        private bool IsOnRoof(in Piece piece) {
            if (piece.IsLying || piece.Pipe.Kind == NetworkKind.Telecom) {
                return false;
            }

            foreach (Rect roof in _roofs) {
                if (piece.ScreenMin.x < roof.xMax && piece.ScreenMax.x > roof.xMin && piece.ScreenMin.y < roof.yMax && piece.ScreenMax.y > roof.yMin) {
                    return true;
                }
            }

            return false;
        }

        // Лежит ли на экране хоть одна труба поверх предмета на стене
        public bool IsBehindPipes(Rect area, float depth) => _pieces.Any(p => p.Pipe != null && p.Hides(new View(area, depth, 0f), _isUpright));

        // Клетка стены, уже вдоль и поперёк дома
        public void AddWall(Vector2Int cell) {
            _walls.Add(cell);
            _wallMap = null;
        }

        // Попадёт ли место в стену, которая уходит от него в direction или обратно
        public bool IsInSideWall(Vector3 place, Vector3 direction) {
            Vector2Int cell = Vector2Int.RoundToInt((Vector2)place), step = Vector2Int.RoundToInt((Vector2)direction);
            // Одна клетка — это стена поперёк, она не мешает
            bool IsWall(int side) => _walls.Contains(cell + step * side) && _walls.Contains(cell + step * side * 2);
            return IsWall(1) || IsWall(-1);
        }

        public void Add(BasementPipe pipe, ReadOnlySpan<Vector3> way) {
            _isChanged = true;
            for (int i = 1; i < way.Length; i++) {
                _pieces.Add(new Piece(way[i - 1], way[i], GetRadius(pipe.Kind, pipe.Thickness), _isUpright, pipe));
            }
        }

        public void Remove(BasementPipe pipe) {
            _isChanged = true;
            _pieces.RemoveAll(p => p.Pipe == pipe);
        }

        // Какие трубы он задевает. Проём, марш или оборудование — null
        public List<BasementPipe> GetHits(BasementPipe pipe, ReadOnlySpan<Vector3> way) {
            List<BasementPipe> hits = new();
            for (int i = 1; i < way.Length; i++) {
                Piece piece = new(way[i - 1], way[i], GetRadius(pipe.Kind, pipe.Thickness), _isUpright, pipe);
                foreach (Piece other in _pieces) {
                    if (other.Pipe != pipe && piece.Hits(other) && !Piece.IsSame(pipe, other.Pipe) && !hits.Contains(other.Pipe)) {
                        hits.Add(other.Pipe);
                    }
                }

                if (IsForbidden(piece) && !hits.Contains(null)) {
                    hits.Add(null);
                }
            }

            return hits;
        }

        // Дальше будут считать пути только между этими местами вдоль дома: остальное им не помешает
        public void Focus(BasementPipe pipe, float from, float to) {
            // На экране высота сдвигает трубу дома торцом вдоль него же
            float margin = _isUpright ? 7f : 1f;
            // Ту же трубу ищут второй раз, уже дальше: посчитанное годится
            if (_isChanged || _knownPipe != pipe) {
                _known.Clear();
            }

            _isChanged = false;
            _knownPipe = pipe;
            _near = _pieces.Where(p => p.Max.x > from - margin && p.Min.x < to + margin).ToArray();
            FillStripes();
            _nearViews.Clear();
            _nearViews.AddRange(_views.Where(v => (_isUpright ? v.Area.yMax : v.Area.xMax) > from - margin && (_isUpright ? v.Area.yMin : v.Area.xMin) < to + margin));
        }

        // Где кусок лежит вдоль дома на экране, с запасом на толщину соседа
        private (float From, float To) GetSpan(in Piece piece) {
            const float gap = 0.5f;
            return _isUpright ? (piece.ScreenMin.y - gap, piece.ScreenMax.y + gap) : (piece.ScreenMin.x - gap, piece.ScreenMax.x + gap);
        }

        private int GetStripe(float place) => Mathf.Clamp(Mathf.FloorToInt((place - _stripesFrom) / StripeSize), 0, _stripes.Count - 1);

        private void FillStripes() {
            _stripes.ForEach(s => s.Clear());
            float low = float.MaxValue, high = float.MinValue;
            foreach (Piece piece in _near) {
                (float from, float to) = GetSpan(piece);
                (low, high) = (Mathf.Min(low, from), Mathf.Max(high, to));
            }

            _stripesFrom = _near.Length > 0 ? low : 0f;
            int count = _near.Length > 0 ? Mathf.FloorToInt((high - low) / StripeSize) + 1 : 1;
            while (_stripes.Count < count) {
                _stripes.Add(new List<int>());
            }

            _nearStart = _nearStart.Length < _near.Length ? new int[_near.Length * 2] : _nearStart;
            for (int i = 0; i < _near.Length; i++) {
                (float from, float to) = GetSpan(_near[i]);
                int last = GetStripe(to);
                _nearStart[i] = GetStripe(from);
                for (int j = _nearStart[i]; j <= last; j++) {
                    _stripes[j].Add(i);
                }
            }
        }

        // Чем путь плох, кроме длины. target и source — трубы, к которым он подключается. Дороже limit не считает
        public float GetCost(BasementPipe pipe, ReadOnlySpan<Vector3> way, BasementPipe target, BasementPipe source, float limit) {
            float cost = IsDrawnOverFlange(pipe, way) ? ColumnCost : 0f;
            for (int i = 1; i < way.Length && cost < limit; i++) {
                Key key = new(way[i - 1], way[i], target);
                if (!_known.TryGetValue(key, out (float Cost, bool IsFull) known) || !known.IsFull && cost + known.Cost < limit) {
                    known.Cost = GetPieceCost(pipe, way, i, target, source, limit - cost, out bool isMeeting);
                    known.IsFull = known.Cost < limit - cost;
                    // Встреча веток зависит от того, где кончается весь путь
                    if (!isMeeting) {
                        _known[key] = known;
                    }
                }

                cost += known.Cost;
            }

            return cost;
        }

        private float GetPieceCost(BasementPipe pipe, ReadOnlySpan<Vector3> way, int index, BasementPipe target, BasementPipe source, float limit, out bool isMeeting) {
            float radius = GetRadius(pipe.Kind, pipe.Thickness), cost = GetWallCells(way[index - 1], way[index], radius) * WallCost;
            Piece piece = new(way[index - 1], way[index], radius, _isUpright, pipe);
            isMeeting = false;
            for (int i = 0; i < _nearViews.Count; i++) {
                cost += piece.Hides(_nearViews[i], _isUpright) ? _nearViews[i].Cost : 0f;
            }

            cost += (IsOnRoof(piece) ? ColumnCost : 0f) + GetOutletCost(piece);
            (float from, float to) = GetSpan(piece);
            int first = GetStripe(from), last = GetStripe(to);
            for (int i = first; i <= last && cost < limit; i++) {
                cost += GetStripeCost(pipe, way, index, piece, target, source, i, first, limit - cost, ref isMeeting);
            }

            return cost;
        }

        private float GetStripeCost(BasementPipe pipe, ReadOnlySpan<Vector3> way, int index, in Piece piece, BasementPipe target, BasementPipe source, int stripe, int first, float limit, ref bool isMeeting) {
            float cost = 0f;
            foreach (int i in _stripes[stripe]) {
                if (cost >= limit) {
                    return cost;
                }

                // Длинный кусок лежит в нескольких полосах, а считается один раз
                if (_nearStart[i] < stripe && stripe != first) {
                    continue;
                }

                ref readonly Piece other = ref _near[i];
                bool isHit = piece.Hits(other);
                if (!isHit && (other.Pipe == null || !piece.Hides(other, piece.IsLying == other.IsLying ? Close : 0f)) || other.Pipe == pipe || other.Pipe != null && (other.Pipe == target || other.Pipe == source)) {
                    continue;
                }

                bool isSame = Piece.IsSame(pipe, other.Pipe);
                if (isHit && isSame) {
                    isMeeting = true;
                    if (Piece.Meet(pipe, way, other.Pipe)) {
                        continue;
                    }
                }

                cost += isHit && !isSame ? HitCost : piece.IsLying != other.IsLying ? EndsOn(way, index, piece, other, isSame, ref isMeeting) || piece.HidesFlange(other) ? HideCost : CrossCost : !piece.Hides(other) ? CloseCost : !piece.IsLying && other.Pipe != null && pipe.Kind != other.Pipe.Kind ? ColumnCost : HideCost;
            }

            return cost;
        }

        // На экране поворачивает ровно на чужой трубе, которая идёт поперёк: читается как врезка. Зависит от соседних кусков
        private bool EndsOn(ReadOnlySpan<Vector3> way, int index, in Piece piece, in Piece other, bool isSame, ref bool dependsOnWay) {
            if (isSame) {
                return false;
            }

            int axis = piece.IsLying ? 0 : 1;
            float start = Piece.GetScreen(way[index - 1], _isUpright)[axis], end = Piece.GetScreen(way[index], _isUpright)[axis], direction = Mathf.Sign(end - start), low = other.ScreenMin[axis], high = other.ScreenMax[axis];
            bool isStartOn = start > low && start < high, isEndOn = end > low && end < high;
            dependsOnWay |= isStartOn || isEndOn;
            return isStartOn && index > 1 && !Continues(way[index - 2], way[index - 1]) || isEndOn && index < way.Length - 1 && !Continues(way[index], way[index + 1]);

            bool Continues(Vector3 from, Vector3 to) => (Piece.GetScreen(to, _isUpright)[axis] - Piece.GetScreen(from, _isUpright)[axis]) * direction > 0f;
        }

        // Сколько клеток подряд труба идёт в толще стены. Насквозь — одна, это не считается
        private int GetWallCells(Vector3 from, Vector3 to, float radius) {
            const float inside = 0.01f;
            if (from.z != to.z) {
                return 0;
            }

            bool isAlong = from.y == to.y;
            float start = isAlong ? Mathf.Min(from.x, to.x) : Mathf.Min(from.y, to.y), end = isAlong ? Mathf.Max(from.x, to.x) : Mathf.Max(from.y, to.y), aside = isAlong ? from.y : from.x;
            int low = Mathf.RoundToInt(aside - radius + inside), high = Mathf.RoundToInt(aside + radius - inside), count = 0;
            for (int i = Mathf.RoundToInt(start); i < Mathf.RoundToInt(end); i++) {
                count += IsWall(i, low) && IsWall(i + 1, low) || IsWall(i, high) && IsWall(i + 1, high) ? 1 : 0;
            }

            return count;

            bool IsWall(int along, int across) => isAlong ? IsWallAt(along, across) : IsWallAt(across, along);
        }

        private bool IsWallAt(int x, int y) {
            if (_wallMap == null) {
                _wallMap = new bool[_walls.Select(w => w.x).DefaultIfEmpty(0).Max() + 1, _walls.Select(w => w.y).DefaultIfEmpty(0).Max() + 1];
                foreach (Vector2Int wall in _walls) {
                    _wallMap[wall.x, wall.y] = true;
                }
            }

            return x >= 0 && y >= 0 && x < _wallMap.GetLength(0) && y < _wallMap.GetLength(1) && _wallMap[x, y];
        }
    }
}

using System;
using System.Collections.Generic;

namespace LevelGen
{
    public struct Vec2
    {
        public float X, Y;
        public Vec2(float x, float y) { X = x; Y = y; }
    }

    public class Obstacle
    {
        public Vec2 Position;
        public float Radius;
    }

    [System.Serializable]
    public class LevelSettings
    {
        // Размер уровня
        public float Width = 60f;
        public float Length = 200f;

        // Проходимость и безопасные зоны
        public float MinPassage = 2f;
        public float StartSafeZone = 15f;
        public float EndSafeZone = 10f;

        // Коридор
        public float GapStart = 6f;
        public float GapEnd = 2.5f;
        public float CellSize = 2f;
        public float PathRoughness = 9f;// 0 = путь почти прямой, больше = сильнее петляет
        public int BlockerCount = 3;

        // Остальное поле
        public int TargetCount = 150;
        public int AttemptsPerObstacle = 40;
        public float MinRadius = 1f;
        public float MaxRadius = 6f;
        public float SizeBias = 2.5f;// >1 => много мелких и мало крупных
        public float FillGap = 0.4f;
        public float DestructibleMaxRadius = 1.5f;
    }

    // Генератор
    // A* ищет самый дешёвый путь снизу вверх по сетке со случайными стоимостями клеток
    // Вокруг найденного пути остаётся свободный коридор
    // На пути ставятся несколько разрушаемых обломков всё остальное поле заполняется обычными

    public static class ObstacleFieldGenerator
    {
        public static List<Obstacle> Generate(LevelSettings s, int? seed = null)
        {
            var rng = seed.HasValue ? new Random(seed.Value) : new Random();

            float minGapAllowed = s.MinPassage * 1.2f;
            float gapStart = Math.Max(s.GapStart, minGapAllowed);
            float gapEnd = Math.Max(s.GapEnd, minGapAllowed);

            float yLo = s.StartSafeZone;
            float yHi = s.Length - s.EndSafeZone;
            var result = new List<Obstacle>();
            if (yHi <= yLo) return result;

            // Путь
            List<Vec2> path = FindPath(s, rng, yLo, yHi, gapStart);

            var grid = new SpatialGrid(s.MaxRadius * 2f + s.FillGap);

            // Разрушаемые обломки
            for (int i = 1; i <= s.BlockerCount; i++)
            {
                Vec2 p = PointAlong(path, (float)i / (s.BlockerCount + 1));
                float w = CorridorWidth(s, gapStart, gapEnd, p.Y);
                float r = Math.Min(Math.Max(w * 0.4f, s.MinRadius), s.DestructibleMaxRadius);
                var b = new Obstacle { Position = p, Radius = r };
                result.Add(b);
                grid.Add(b);
            }

            // Радиусы
            var radii = new List<float>(s.TargetCount);
            for (int i = 0; i < s.TargetCount; i++)
            {
                double t = Math.Pow(rng.NextDouble(), s.SizeBias);
                radii.Add(s.MinRadius + (float)t * (s.MaxRadius - s.MinRadius));
            }
            radii.Sort((a, b) => b.CompareTo(a));

            float reach = s.MaxRadius + gapStart * 0.5f;

            foreach (float r in radii)
            {
                float yMin = yLo + r;
                float yMax = yHi - r;
                float xMin = r;
                float xMax = s.Width - r;
                if (yMax <= yMin || xMax <= xMin) continue;

                for (int attempt = 0; attempt < s.AttemptsPerObstacle; attempt++)
                {
                    float x = Lerp(xMin, xMax, (float)rng.NextDouble());
                    float y = Lerp(yMin, yMax, (float)rng.NextDouble());

                    
                    float need = r + CorridorWidth(s, gapStart, gapEnd, y) * 0.5f;
                    if (DistanceToPath(path, x, y, reach) < need) continue;

                    if (!grid.IsFree(x, y, r, s.FillGap)) continue;

                    var o = new Obstacle { Position = new Vec2(x, y), Radius = r };
                    result.Add(o);
                    grid.Add(o);
                    break;
                }
            }

            result.Sort((a, b) => a.Position.Y.CompareTo(b.Position.Y));
            return result;
        }

        // A*

        static List<Vec2> FindPath(LevelSettings s, Random rng, float yLo, float yHi, float gapStart)
        {
            float cellSize = Math.Max(s.CellSize, 0.5f);
            int cols = Math.Max(3, (int)Math.Ceiling(s.Width / cellSize));
            int rows = Math.Max(2, (int)Math.Ceiling((yHi - yLo) / cellSize));
            float cw = s.Width / cols;
            float ch = (yHi - yLo) / rows;
            float startX = s.Width * 0.5f;

            // колонки
            float margin = gapStart * 0.5f + 0.25f;
            var allowed = new bool[cols];
            bool any = false;
            for (int c = 0; c < cols; c++)
            {
                float cx = (c + 0.5f) * cw;
                allowed[c] = cx >= margin && cx <= s.Width - margin;
                any |= allowed[c];
            }
            if (!any) for (int c = 0; c < cols; c++) allowed[c] = true;

            int startCol = 0;
            float bestDist = float.MaxValue;
            for (int c = 0; c < cols; c++)
            {
                if (!allowed[c]) continue;
                float d = Math.Abs((c + 0.5f) * cw - startX);
                if (d < bestDist) { bestDist = d; startCol = c; }
            }

            float[] cost = BuildCostField(rows, cols, s.PathRoughness, rng);

            int total = rows * cols;
            var g = new float[total];
            var parent = new int[total];
            var closed = new bool[total];
            for (int i = 0; i < total; i++) { g[i] = float.MaxValue; parent[i] = -1; }

            int[] dcs = { -1, 1, 0, -1, 1 };
            int[] drs = { 0, 0, 1, 1, 1 };

            int start = startCol;
            g[start] = 0f;
            var open = new MinHeap();
            open.Push((rows - 1) * ch, start);

            int goal = -1;
            while (open.Count > 0)
            {
                int cur = open.Pop();
                if (closed[cur]) continue;
                closed[cur] = true;

                int row = cur / cols, col = cur % cols;
                if (row == rows - 1) { goal = cur; break; }

                for (int k = 0; k < 5; k++)
                {
                    int nc = col + dcs[k], nr = row + drs[k];
                    if (nc < 0 || nc >= cols || nr >= rows || !allowed[nc]) continue;
                    int next = nr * cols + nc;
                    if (closed[next]) continue;

                    float step = (float)Math.Sqrt((dcs[k] * cw) * (dcs[k] * cw) + (drs[k] * ch) * (drs[k] * ch));
                    float ng = g[cur] + cost[next] * step;
                    if (ng < g[next])
                    {
                        g[next] = ng;
                        parent[next] = cur;
                        float h = (rows - 1 - nr) * ch;// минимальная стоимость до финиша
                        open.Push(ng + h, next);
                    }
                }
            }

            var path = new List<Vec2>();
            path.Add(new Vec2(startX, yLo));
            if (goal >= 0)
            {
                var cells = new List<int>();
                for (int n = goal; n != -1; n = parent[n]) cells.Add(n);
                cells.Reverse();
                foreach (int n in cells)
                    path.Add(new Vec2((n % cols + 0.5f) * cw, yLo + (n / cols + 0.5f) * ch));
            }
            else
            {
                path.Add(new Vec2(startX, yLo + (rows - 0.5f) * ch));
            }
            path.Add(new Vec2(path[path.Count - 1].X, yHi));
            return path;
        }

        // Случайный рельеф
        static float[] BuildCostField(int rows, int cols, float roughness, Random rng)
        {
            const int Lattice = 4;
            int lr = rows / Lattice + 2, lc = cols / Lattice + 2;
            var v = new float[lr * lc];
            for (int i = 0; i < v.Length; i++) v[i] = (float)rng.NextDouble();

            var cost = new float[rows * cols];
            float rough = Math.Max(0f, roughness);
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                float fr = (float)r / Lattice, fc = (float)c / Lattice;
                int r0 = (int)fr, c0 = (int)fc;
                float tr = Smooth(fr - r0), tc = Smooth(fc - c0);
                float a = Lerp(v[r0 * lc + c0], v[r0 * lc + c0 + 1], tc);
                float b = Lerp(v[(r0 + 1) * lc + c0], v[(r0 + 1) * lc + c0 + 1], tc);
                cost[r * cols + c] = 1f + rough * Lerp(a, b, tr);// минимум 1
            }
            return cost;
        }

        // Минимальная очередь с приоритетом
        class MinHeap
        {
            readonly List<float> keys = new List<float>();
            readonly List<int> vals = new List<int>();
            public int Count { get { return keys.Count; } }

            public void Push(float key, int val)
            {
                keys.Add(key); vals.Add(val);
                int i = keys.Count - 1;
                while (i > 0)
                {
                    int p = (i - 1) / 2;
                    if (keys[p] <= keys[i]) break;
                    Swap(i, p); i = p;
                }
            }

            public int Pop()
            {
                int top = vals[0];
                int last = keys.Count - 1;
                keys[0] = keys[last]; vals[0] = vals[last];
                keys.RemoveAt(last); vals.RemoveAt(last);
                int i = 0;
                while (true)
                {
                    int l = 2 * i + 1, r = l + 1, m = i;
                    if (l < keys.Count && keys[l] < keys[m]) m = l;
                    if (r < keys.Count && keys[r] < keys[m]) m = r;
                    if (m == i) break;
                    Swap(i, m); i = m;
                }
                return top;
            }

            void Swap(int a, int b)
            {
                float k = keys[a]; keys[a] = keys[b]; keys[b] = k;
                int v = vals[a]; vals[a] = vals[b]; vals[b] = v;
            }
        }

        // Другое

        static float CorridorWidth(LevelSettings s, float gapStart, float gapEnd, float y)
        {
            return Lerp(gapStart, gapEnd, Clamp01(y / s.Length));// чем выше, тем теснее
        }

        static Vec2 PointAlong(List<Vec2> path, float t)
        {
            float total = 0f;
            for (int i = 0; i + 1 < path.Count; i++) total += Dist(path[i], path[i + 1]);
            float target = total * Clamp01(t);
            for (int i = 0; i + 1 < path.Count; i++)
            {
                float d = Dist(path[i], path[i + 1]);
                if (target <= d && d > 0f)
                {
                    float k = target / d;
                    return new Vec2(Lerp(path[i].X, path[i + 1].X, k), Lerp(path[i].Y, path[i + 1].Y, k));
                }
                target -= d;
            }
            return path[path.Count - 1];
        }

        static float DistanceToPath(List<Vec2> path, float x, float y, float reach)
        {
            float best = float.MaxValue;
            for (int i = 0; i + 1 < path.Count; i++)
            {
                Vec2 a = path[i], b = path[i + 1];
                if (Math.Min(a.Y, b.Y) > y + reach || Math.Max(a.Y, b.Y) < y - reach) continue;
                float d = DistToSegment(x, y, a, b);
                if (d < best) best = d;
            }
            return best;
        }

        static float DistToSegment(float px, float py, Vec2 a, Vec2 b)
        {
            float abx = b.X - a.X, aby = b.Y - a.Y;
            float len2 = abx * abx + aby * aby;
            float t = len2 > 0f ? ((px - a.X) * abx + (py - a.Y) * aby) / len2 : 0f;
            t = Clamp01(t);
            float dx = px - (a.X + abx * t), dy = py - (a.Y + aby * t);
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        static float Dist(Vec2 a, Vec2 b)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
        static float Clamp01(float t) { return t < 0 ? 0 : (t > 1 ? 1 : t); }
        static float Smooth(float t) { return t * t * (3f - 2f * t); }

        // Сетка для поиска соседей
        class SpatialGrid
        {
            readonly float cell;
            readonly Dictionary<long, List<Obstacle>> cells = new Dictionary<long, List<Obstacle>>();

            public SpatialGrid(float cellSize) { cell = Math.Max(cellSize, 0.001f); }

            static long Key(int cx, int cy) { return ((long)cx << 32) ^ (uint)cy; }

            public void Add(Obstacle o)
            {
                int cx = (int)Math.Floor(o.Position.X / cell);
                int cy = (int)Math.Floor(o.Position.Y / cell);
                long k = Key(cx, cy);
                List<Obstacle> list;
                if (!cells.TryGetValue(k, out list)) cells[k] = list = new List<Obstacle>();
                list.Add(o);
            }

            public bool IsFree(float x, float y, float r, float gap)
            {
                int cx = (int)Math.Floor(x / cell);
                int cy = (int)Math.Floor(y / cell);
                for (int dx = -2; dx <= 2; dx++)
                for (int dy = -2; dy <= 2; dy++)
                {
                    List<Obstacle> list;
                    if (!cells.TryGetValue(Key(cx + dx, cy + dy), out list)) continue;
                    foreach (var o in list)
                    {
                        float ddx = o.Position.X - x, ddy = o.Position.Y - y;
                        float min = o.Radius + r + gap;
                        if (ddx * ddx + ddy * ddy < min * min) return false;
                    }
                }
                return true;
            }
        }
    }
}

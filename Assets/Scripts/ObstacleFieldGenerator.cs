using System;
using System.Collections.Generic;

namespace LevelGen
{
    //point on the field and obstacle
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
        //size of the field
        public float Width = 60f;
        public float Length = 200f;

        //passability and safe zones
        public float MinPassage = 2f;
        public float StartSafeZone = 15f;
        public float EndSafeZone = 10f;

        //corridor
        public float GapStart = 6f;
        public float GapEnd = 2.5f;
        public float CellSize = 2f; //cell size for A*
        public float PathRoughness = 9f;//how not straight the path is
        public int BlockerCount = 3;

        //about obstacles
        public int TargetCount = 150;
        public int AttemptsPerObstacle = 40;
        public float MinRadius = 1f;
        public float MaxRadius = 6f;
        public float SizeBias = 2.5f;//>1 => many small and few large
        public float FillGap = 0.4f;
        public float DestructibleMaxRadius = 1.5f;
    }

    //Generator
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
            var result = new List<Obstacle>(); //where obstacles are
            if (yHi <= yLo) return result; //if the field is too short, return empty

            //Path
            List<Vec2> path = FindPath(s, rng, yLo, yHi, gapStart); //вызывает findpath ---------------------------------------------

            var grid = new SpatialGrid(s.MaxRadius * 2f + s.FillGap); // looking for neighbors

            //destructible obstacles
            for (int i = 1; i <= s.BlockerCount; i++)
            {
                Vec2 p = PointAlong(path, (float)i / (s.BlockerCount + 1)); // point at 1/4, 2/4, 3/4
                float w = CorridorWidth(s, gapStart, gapEnd, p.Y);
                float r = Math.Min(Math.Max(w * 0.4f, s.MinRadius), s.DestructibleMaxRadius);
                var b = new Obstacle { Position = p, Radius = r };
                result.Add(b);
                grid.Add(b);
            }

            //Radiuses ------------------------ обломки
            var radii = new List<float>(s.TargetCount);
            for (int i = 0; i < s.TargetCount; i++)
            {
                double t = Math.Pow(rng.NextDouble(), s.SizeBias); // more smaller ones
                radii.Add(s.MinRadius + (float)t * (s.MaxRadius - s.MinRadius));
            }
            radii.Sort((a, b) => b.CompareTo(a)); //big first

            float reach = s.MaxRadius + gapStart * 0.5f;

            foreach (float r in radii) //putting obstacles on the field ----------------------- рандомно раставляет обломки если место свободно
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

            result.Sort((a, b) => a.Position.Y.CompareTo(b.Position.Y)); // from bottom to top
            return result;
        }

        //A*
        static List<Vec2> FindPath(LevelSettings s, Random rng, float yLo, float yHi, float gapStart)
        {
            float cellSize = Math.Max(s.CellSize, 0.5f); //желаемый размер клетки -------------------------
            int cols = Math.Max(3, (int)Math.Ceiling(s.Width / cellSize)); //размер клеток и сетка, количество рядов и столбцов ----------------------
            int rows = Math.Max(2, (int)Math.Ceiling((yHi - yLo) / cellSize)); //сетка не может быть меньше этого
            float cw = s.Width / cols; //width
            float ch = (yHi - yLo) / rows; //height
            float startX = s.Width * 0.5f;

            //collumns where you path can go
            float margin = gapStart * 0.5f + 0.25f;
            var allowed = new bool[cols];
            bool any = false;
            for (int c = 0; c < cols; c++)
            {
                float cx = (c + 0.5f) * cw; //center of the column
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

            float[] cost = BuildCostField(rows, cols, s.PathRoughness, rng); //вызов ----------------------------------------

            int total = rows * cols;
            var g = new float[total]; //cost of the best
            var parent = new int[total];//where came from
            var closed = new bool[total];//already processed
            for (int i = 0; i < total; i++) { g[i] = float.MaxValue; parent[i] = -1; }

            int[] dcs = { -1, 1, 0, -1, 1 };
            int[] drs = { 0, 0, 1, 1, 1 };

            int start = startCol;
            g[start] = 0f;
            var open = new MinHeap(); //cells queue for checking
            open.Push((rows - 1) * ch, start);
            int goal = -1; //finish in not found

            while (open.Count > 0)
            {
                int cur = open.Pop(); //cheapest cell ---------------------- находит самую дешёвую клетку в очереди
                if (closed[cur]) continue;
                closed[cur] = true;

                int row = cur / cols, col = cur % cols;
                if (row == rows - 1) { goal = cur; break; }

                for (int k = 0; k < 5; k++) //checking 5 neoghbours -------------- проверяет соседей клетки
                {
                    int nc = col + dcs[k], nr = row + drs[k];
                    if (nc < 0 || nc >= cols || nr >= rows || !allowed[nc]) continue;
                    int next = nr * cols + nc; //neighbour number
                    if (closed[next]) continue;

                    float step = (float)Math.Sqrt((dcs[k] * cw) * (dcs[k] * cw) + (drs[k] * ch) * (drs[k] * ch)); //lenght of the step
                    float ng = g[cur] + cost[next] * step; //cost of the path
                    if (ng < g[next]) //checking of its cheaper if before
                    {
                        g[next] = ng;
                        parent[next] = cur;
                        float h = (rows - 1 - nr) * ch;//checking how far to the finish
                        open.Push(ng + h, next);//f = g + h
                    }
                }
            }

            var path = new List<Vec2>();
            path.Add(new Vec2(startX, yLo)); //first point ----------------------------- первая точка пути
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

        //random generation of the cell costs
        static float[] BuildCostField(int rows, int cols, float roughness, Random rng)
        {
            const int Lattice = 4; //random cost every 4 cells --------------------------------------
            int lr = rows / Lattice + 2, lc = cols / Lattice + 2;
            var v = new float[lr * lc];
            for (int i = 0; i < v.Length; i++) v[i] = (float)rng.NextDouble();

            var cost = new float[rows * cols];
            float rough = Math.Max(0f, roughness); //no negatives
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                float fr = (float)r / Lattice, fc = (float)c / Lattice; //place in the lattice
                    int r0 = (int)fr, c0 = (int)fc;
                float tr = Smooth(fr - r0), tc = Smooth(fc - c0); //how far
                float a = Lerp(v[r0 * lc + c0], v[r0 * lc + c0 + 1], tc); //bottom
                float b = Lerp(v[(r0 + 1) * lc + c0], v[(r0 + 1) * lc + c0 + 1], tc); //top
                cost[r * cols + c] = 1f + rough * Lerp(a, b, tr);//cost min 1, max 1+roughness
                }
            return cost;
        }

        //List min first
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

            public int Pop() //take first element put last el in its place and swap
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

        //changing corridor width
        static float CorridorWidth(LevelSettings s, float gapStart, float gapEnd, float y)
        {
            return Lerp(gapStart, gapEnd, Clamp01(y / s.Length));// чем выше, тем теснее
        }

        //counting length of the path ------------------------------- стоимость пути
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

        //finding smallest distance from point to path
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

        //finds closest distance to the center of circle
        static float DistToSegment(float px, float py, Vec2 a, Vec2 b)
        {
            float abx = b.X - a.X, aby = b.Y - a.Y;
            float len2 = abx * abx + aby * aby;
            float t = len2 > 0f ? ((px - a.X) * abx + (py - a.Y) * aby) / len2 : 0f;
            t = Clamp01(t);
            float dx = px - (a.X + abx * t), dy = py - (a.Y + aby * t);
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        //distance between two points pifagor
        static float Dist(Vec2 a, Vec2 b)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
        static float Clamp01(float t) { return t < 0 ? 0 : (t > 1 ? 1 : t); }
        static float Smooth(float t) { return t * t * (3f - 2f * t); }

        //making grid
        class SpatialGrid
        {
            readonly float cell;
            readonly Dictionary<long, List<Obstacle>> cells = new Dictionary<long, List<Obstacle>>();

            public SpatialGrid(float cellSize) { cell = Math.Max(cellSize, 0.001f); }

            static long Key(int cx, int cy) { return ((long)cx << 32) ^ (uint)cy; }

            //adding obstacle to the grid -------------------------------------------
            public void Add(Obstacle o)
            {
                int cx = (int)Math.Floor(o.Position.X / cell);
                int cy = (int)Math.Floor(o.Position.Y / cell);
                long k = Key(cx, cy);
                List<Obstacle> list;
                if (!cells.TryGetValue(k, out list)) cells[k] = list = new List<Obstacle>();
                list.Add(o);
            }

            //checking for free space ------------------------------------------------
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

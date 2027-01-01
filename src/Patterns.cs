using System;
using System.Linq;
using System.Numerics;

namespace MimesisColors
{
    /// <summary>
    /// A pattern painted over the body. Lengths are fractions of body height: feet at y = 0, top of the hood at y = 1,
    /// x to the side, +z to the front.
    /// </summary>
    public sealed class Pattern
    {
        public readonly string Id, Name;
        /// <summary>Pattern color until the player picks another.</summary>
        public readonly int Color;
        /// <summary>It belongs at one place on the body. A single piece gets it fitted to its own size, or it could miss the piece.</summary>
        public readonly bool Placed;
        private readonly Func<Vector3, Vector2, float> _paint;

        private Pattern(string id, string name, int color, Func<Vector3, Vector2, float> paint, bool placed = false) { Id = id; Name = name; Color = color; Placed = placed; _paint = paint; }

        public static Pattern? Find(string id) => All.FirstOrDefault(p => p.Id == id);

        /// <summary>How much pattern color (0 to 1) a point of the body gets.</summary>
        public float At(Vector3 p, Vector3 normal)
        {
            // Look at the surface straight on, from whichever side it faces most.
            Vector3 n = Vector3.Abs(normal);
            Vector2 flat = n.Y > n.X * 1.3f && n.Y > n.Z * 1.3f ? new Vector2(p.X, p.Z + 0.5f)
                : n.X > n.Z ? new Vector2(p.Z, p.Y) : new Vector2(p.X, p.Y);
            return Math.Max(0f, Math.Min(1f, _paint(p, flat)));
        }

        /// <summary>Dirt and wear for hats, 0 to 1, in head units.</summary>
        public static float Grime(Vector3 p) => Ramp(Cloud(p * 2.3f) * 0.65f + Cloud(p * 11f) * 0.35f, 0.3f, 0.7f);

        public static readonly Pattern[] All =
        {
            new Pattern("hazard", "Hazard tape", 0xE0A21B, (p, q) => Stripe(q.X + q.Y, 0.11f, 0.5f)),
            new Pattern("convict", "Work stripes", 0xD8CDB4, (p, q) => Stripe(p.Y, 0.085f, 0.45f)),
            new Pattern("pinstripe", "Pinstripe", 0xC9B98F, (p, q) => Stripe(q.X, 0.035f, 0.16f)),
            new Pattern("checker", "Checkers", 0xD8CDB4, (p, q) => { float a = Stripe(q.X, 0.13f, 0.5f), b = Stripe(q.Y, 0.13f, 0.5f); return a * (1 - b) + b * (1 - a); }),
            new Pattern("flannel", "Flannel", 0xB5402A, (p, q) => 0.5f * Stripe(q.X, 0.12f, 0.45f) + 0.5f * Stripe(q.Y, 0.12f, 0.45f)
                + 0.35f * Math.Max(Stripe(q.X + 0.06f, 0.12f, 0.07f), Stripe(q.Y + 0.06f, 0.12f, 0.07f))),
            new Pattern("camo", "Scrapyard camo", 0x59663A, (p, q) => Math.Max(Edge(Cloud(p * 9f) - 0.54f, 0.01f), 0.45f * Edge(Cloud(p * 9f + new Vector3(31, 7, 3)) - 0.55f, 0.01f))),
            new Pattern("rust", "Rust", 0xA4501E, (p, q) => Ramp(Cloud(p * 7f) * 0.7f + Cloud(p * 34f) * 0.3f, 0.47f, 0.6f)),
            new Pattern("feathers", "Crow feathers", 0x2A2E3C, (p, q) => Feather(q)),
            new Pattern("patches", "Patched up", 0xB07A45, (p, q) => Patch(q)),
            new Pattern("gears", "Gears", 0xC48A35, (p, q) => Tile(q, 0.17f, (c, id) => Gear(Turn(c, id * 6f), 0.36f + 0.09f * id))),
            new Pattern("tracks", "Tram tracks", 0xB9AE98, (p, q) =>
            {
                float x = Wrap(q.X, 0.2f);
                float rails = Line(Math.Abs(x) - 0.034f, 0.005f), ties = Math.Abs(x) < 0.056f ? Stripe(q.Y, 0.038f, 0.3f) * 0.65f : 0f;
                return Math.Max(rails, ties);
            }),
            new Pattern("circuit", "Circuit board", 0x4FB38A, (p, q) => Circuit(q)),
            new Pattern("biohazard", "Biohazard", 0xE0A21B, (p, q) => Tile(q, 0.21f, (c, id) => Biohazard(c / 0.42f))),
            new Pattern("eyes", "Watching eyes", 0xF2C31C, (p, q) => Tile(q, 0.125f, (c, id) => id < 0.25f ? 0f : Eye(Turn(c, (id - 0.6f) * 1.4f)))),
            new Pattern("teeth", "Mimic maw", 0xE6DCC2, (p, q) => Teeth(q)),
            new Pattern("ribs", "Bones", 0xDDD3BC, (p, q) => Bones(p), true),
            new Pattern("cracks", "Cracked", 0x7FD04B, (p, q) => 1f - Edge(Cells(p * 11f) - 0.055f, 0.03f)),
            new Pattern("ooze", "Acid drip", 0x86C534, (p, q) => Drip(new Vector2(q.X, p.Y)), true),
            new Pattern("splat", "Paint splats", 0xD0456B, (p, q) => Math.Max(Splat(q, 0.19f, 0f), Splat(q, 0.11f, 40f))),
            new Pattern("dots", "Dots", 0xD8CDB4, (p, q) => { var c = new Vector2(Wrap(q.X + (Floor(q.Y / 0.07f) % 2 == 0 ? 0 : 0.04f), 0.08f), Wrap(q.Y - 0.035f, 0.07f)); return Disc(c, 0.018f, 0.002f); }),
            new Pattern("static", "Bad signal", 0x9FC4C9, (p, q) =>
            {
                float row = Floor(q.Y / 0.012f), band = Hash(Floor(q.Y / 0.07f), 5);
                return band < 0.35f ? 0f : Hash(Floor((q.X + 0.2f * Hash(row, 1)) / 0.04f), row) < 0.45f ? 1f : 0f;
            }),
            new Pattern("tally", "Tally marks", 0xD8CDB4, (p, q) => Tile(q, 0.13f, (c, id) => Tally(Turn(c, (id - 0.5f) * 0.5f)))),
            new Pattern("twoface", "Two-faced", 0x8C2F39, (p, q) => Edge(p.X + 0.018f * (Cloud(p * 22f) - 0.5f) * 4f, 0.002f), true),
            new Pattern("dipped", "Dipped", 0x4B2E5E, (p, q) => 1f - Edge(p.Y - 0.42f - 0.1f * (Cloud(p * 12f) - 0.5f), 0.004f), true),
        };

        // Small drawing tools. "Edge" softens a border by w so it does not look jagged.
        private static float Floor(float v) => (float)Math.Floor(v);
        private static float Ramp(float v, float from, float to) { float t = Math.Max(0f, Math.Min(1f, (v - from) / (to - from))); return t * t * (3 - 2 * t); }
        private static float Edge(float v, float w) => Ramp(v, -w, w);
        private static float Line(float v, float half) => 1f - Edge(Math.Abs(v) - half, 0.0015f);
        private static float Disc(Vector2 c, float r, float w) => 1f - Edge(c.Length() - r, w);
        private static float Wrap(float v, float size) => v - size * Floor(v / size + 0.5f);
        private static float Stripe(float v, float size, float share) => 1f - Edge(Math.Abs(Wrap(v, size)) - size * share / 2, 0.0018f);

        private static Vector2 Turn(Vector2 c, float angle)
        {
            float s = (float)Math.Sin(angle), k = (float)Math.Cos(angle);
            return new Vector2(c.X * k - c.Y * s, c.X * s + c.Y * k);
        }

        internal static float Hash(float x, float y, float z = 0f)
        {
            unchecked
            {
                uint h = (uint)(int)x * 374761393u + (uint)(int)y * 668265263u + (uint)(int)z * 2147483647u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777216f;
            }
        }

        /// <summary>Smooth random clouds, 0 to 1 and mostly near 0.5.</summary>
        internal static float Cloud(Vector3 p) => Noise(p) * 0.6f + Noise(p * 2.1f + new Vector3(9.2f)) * 0.27f + Noise(p * 4.3f + new Vector3(3.7f)) * 0.13f;

        private static float Noise(Vector3 p)
        {
            float x = Floor(p.X), y = Floor(p.Y), z = Floor(p.Z);
            float u = Ramp(p.X - x, 0, 1), v = Ramp(p.Y - y, 0, 1), w = Ramp(p.Z - z, 0, 1);
            float Mix(float a, float b, float t) => a + (b - a) * t;
            float Side(float k) => Mix(Mix(Hash(x, y, k), Hash(x + 1, y, k), u), Mix(Hash(x, y + 1, k), Hash(x + 1, y + 1, k), u), v);
            return Mix(Side(z), Side(z + 1), w);
        }

        /// <summary>Distance to the border between random cells.</summary>
        private static float Cells(Vector3 p)
        {
            float x = Floor(p.X), y = Floor(p.Y), z = Floor(p.Z), first = 9f, second = 9f;
            for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) for (int k = -1; k <= 1; k++)
            {
                float a = x + i, b = y + j, c = z + k;
                float d = (new Vector3(a + Hash(a, b, c), b + Hash(b, c, a + 57), c + Hash(c, a, b + 113)) - p).Length();
                if (d < first) { second = first; first = d; } else if (d < second) second = d;
            }
            return second - first;
        }

        /// <summary>Repeats a motif on a staggered grid. The motif gets a position from -0.5 to 0.5 and a random number.</summary>
        private static float Tile(Vector2 q, float size, Func<Vector2, float, float> motif)
        {
            float row = Floor(q.Y / size), x = q.X / size + ((int)row & 1) * 0.5f, column = Floor(x);
            return motif(new Vector2(x - column - 0.5f, q.Y / size - row - 0.5f), Hash(column, row, 11));
        }

        private static float Gear(Vector2 c, float r)
        {
            float d = c.Length(), a = (float)Math.Atan2(c.Y, c.X);
            float rim = r * (0.86f + 0.14f * Edge((float)Math.Sin(a * 9), 0.35f));
            return (1f - Edge(d - rim, 0.015f)) * Edge(d - r * 0.36f, 0.015f);
        }

        private static float Biohazard(Vector2 c)
        {
            float ink = 0f, cut = 0f;
            for (int i = 0; i < 3; i++)
            {
                double a = Math.PI / 2 + i * Math.PI * 2 / 3;
                var way = new Vector2((float)Math.Cos(a), (float)Math.Sin(a));
                ink = Math.Max(ink, Disc(c - way * 0.46f, 0.47f, 0.03f));
                cut = Math.Max(cut, Disc(c - way * 0.58f, 0.36f, 0.03f));
                cut = Math.Max(cut, Vector2.Dot(c, way) > 0.55f ? 1f - Edge(Math.Abs(c.X * way.Y - c.Y * way.X) - 0.13f, 0.03f) : 0f);
            }
            float ring = 1f - Edge(Math.Abs(c.Length() - 0.52f) - 0.06f, 0.03f);
            return Math.Max(Math.Max(0f, ink - cut), ring * (ink > 0.5f && cut < 0.5f ? 0f : 1f)) * Edge(c.Length() - 0.12f, 0.03f);
        }

        private static float Eye(Vector2 c)
        {
            float lid = 0.2f * (1f - (c.X / 0.42f) * (c.X / 0.42f));
            float open = 1f - Edge(Math.Abs(c.Y) - lid, 0.02f);
            return open * Edge(c.Length() - 0.12f, 0.02f) + Disc(c - new Vector2(0.05f, 0.05f), 0.035f, 0.015f);
        }

        private static float Teeth(Vector2 q)
        {
            float y = q.Y - 0.26f * Floor(q.Y / 0.26f) - 0.13f, column = Floor(q.X / 0.045f);
            float x = Math.Abs(q.X / 0.045f - column - 0.5f) * 2f, length = 0.055f + 0.03f * Hash(column, Floor(q.Y / 0.26f), y > 0 ? 1 : 2);
            float bite = y > 0 ? 0.078f - y : y + 0.078f; // distance from the gum line towards the middle
            return bite < 0f ? 0f : 1f - Edge(x * length * 1.05f + bite - length, 0.003f);
        }

        private static float Bones(Vector3 p)
        {
            float side = Math.Abs(p.X), spine = Line(p.X, 0.012f) * (p.Y > 0.3f && p.Y < 0.7f ? 1f : 0f);
            float y = p.Y + side * 0.35f;
            float rib = y > 0.42f && y < 0.68f && side < 0.17f ? Stripe(y, 0.052f, 0.42f) : 0f;
            float limb = side > 0.2f ? 1f - Edge(Math.Abs(Wrap(side, 0.1f)) - 0.04f, 0.003f) : p.Y < 0.28f ? 1f - Edge(Math.Abs(Wrap(p.Y, 0.12f)) - 0.05f, 0.003f) : 0f;
            return Math.Max(Math.Max(spine, rib), limb * 0.9f);
        }

        private static float Feather(Vector2 q)
        {
            const float w = 0.075f, h = 0.045f;
            for (int i = 0; i < 3; i++)
            {
                // Upper rows overlap lower ones, like roof tiles.
                float row = Floor(q.Y / h) + 2 - i, x = q.X / w + ((int)row & 1) * 0.5f, cx = (x - Floor(x) - 0.5f) * 2f, cy = (row * h - q.Y) / (h * 2f);
                float tip = 1f - cx * cx * 0.75f;
                if (cy < 0f || cy > tip) continue;
                float quill = 1f - Edge(Math.Abs(cx) - 0.07f, 0.05f);
                return Math.Max(Ramp(tip - cy, 0.32f, 0.05f), quill * 0.7f);
            }
            return 0f;
        }

        private static float Patch(Vector2 q) => Tile(q, 0.19f, (c, id) =>
        {
            if (id < 0.3f) return 0f;
            c = Turn(c, (id - 0.65f) * 1.2f);
            float edge = Math.Max(Math.Abs(c.X) - 0.2f - 0.12f * id, Math.Abs(c.Y) - 0.33f + 0.12f * id);
            float cloth = 1f - Edge(edge, 0.01f);
            bool stitch = edge > -0.075f && edge < -0.045f && Wrap(c.X + c.Y, 0.09f) > -0.018f;
            return stitch ? 0.1f : cloth;
        });

        private static float Circuit(Vector2 q)
        {
            const float size = 0.05f;
            float x = Floor(q.X / size), y = Floor(q.Y / size);
            var c = new Vector2(q.X / size - x - 0.5f, q.Y / size - y - 0.5f);
            bool Right(float a, float b) => Hash(a, b, 21) < 0.45f;
            bool Up(float a, float b) => Hash(a, b, 22) < 0.45f;
            bool r = Right(x, y), l = Right(x - 1, y), u = Up(x, y), d = Up(x, y - 1);
            float Wire(bool on, float along, float across) => on && along > 0f ? 1f - Edge(Math.Abs(across) - 0.07f, 0.03f) : 0f;
            float wires = Math.Max(Math.Max(Wire(r, c.X, c.Y), Wire(l, -c.X, c.Y)), Math.Max(Wire(u, c.Y, c.X), Wire(d, -c.Y, c.X)));
            int count = (r ? 1 : 0) + (l ? 1 : 0) + (u ? 1 : 0) + (d ? 1 : 0);
            return count == 1 ? Math.Max(wires * Edge(c.Length() - 0.2f, 0.03f), 1f - Edge(Math.Abs(c.Length() - 0.22f) - 0.07f, 0.03f)) : wires;
        }

        private static float Drip(Vector2 q)
        {
            const float w = 0.045f;
            float column = Floor(q.X / w), x = (q.X / w - column - 0.5f) * 2f;
            float low = 0.68f - 0.34f * Hash(column, 3) * Hash(column, 4), round = 0.022f * (float)Math.Sqrt(Math.Max(0f, 1f - x * x / 0.6f));
            float drop = Math.Abs(x) < 0.77f ? Edge(q.Y - low + round, 0.002f) : 0f;
            return Math.Max(Edge(q.Y - 0.71f - 0.012f * x * x, 0.002f), drop);
        }

        private static float Splat(Vector2 q, float size, float seed)
        {
            float best = 0f, x = Floor(q.X / size), y = Floor(q.Y / size);
            for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++)
            {
                float a = x + i + seed, b = y + j;
                if (Hash(a, b, 31) < 0.4f) continue;
                var c = q / size - new Vector2(x + i + Hash(a, b, 32), b + Hash(a, b, 33));
                float angle = (float)Math.Atan2(c.Y, c.X), turn = Hash(a, b, 34) * 6f;
                float r = 0.27f + 0.05f * (float)Math.Sin(angle * 5 + turn) + 0.07f * (float)Math.Pow(Math.Max(0, Math.Sin(angle * 4 - turn * 2)), 5);
                best = Math.Max(best, 1f - Edge(c.Length() - r, 0.012f));
            }
            return best;
        }

        private static float Tally(Vector2 c)
        {
            float ink = 0f;
            if (Math.Abs(c.Y) < 0.3f) for (int i = 0; i < 4; i++) ink = Math.Max(ink, 1f - Edge(Math.Abs(c.X - (i - 1.5f) * 0.14f + c.Y * 0.05f) - 0.022f, 0.012f));
            return Math.Abs(c.X) < 0.36f ? Math.Max(ink, 1f - Edge(Math.Abs(c.Y - c.X * 0.6f) - 0.024f, 0.012f)) : ink;
        }
    }
}

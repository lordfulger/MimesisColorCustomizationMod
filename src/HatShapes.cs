using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MimesisColors
{
    /// <summary>A hat mesh, one triangle list per color. Unit = head radius, y = 0 is where a hat band sits, +z is the face.</summary>
    public sealed class HatMesh
    {
        /// <summary>Marks the parts that take the player's hat color.</summary>
        public const int Main = -1;

        /// <summary>Added to a color for lamps, eyes and other parts that shine in the dark.</summary>
        public const int Glow = 1 << 24;

        /// <summary>Fades a color to the game's dusty, sun-bleached look. Players' own colors are left alone.</summary>
        public static int Worn(int color)
        {
            if (color < 0 || color >= Glow) return color;
            int r = (color >> 16) & 255, g = (color >> 8) & 255, b = color & 255, gray = (r * 3 + g * 6 + b) / 10;
            int Fade(int c, int dust) => (int)((c * 0.66f + gray * 0.34f) * 0.84f + dust);
            return (Fade(r, 12) << 16) | (Fade(g, 9) << 8) | Fade(b, 6);
        }

        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly SortedDictionary<int, List<int>> Triangles = new SortedDictionary<int, List<int>>();
        public Matrix4x4 At = Matrix4x4.Identity;
        public Func<Vector3, Vector3>? Bend;
        /// <summary>Set for hats that stand on the head although parts of them reach further down.</summary>
        public bool OnTop;

        /// <summary>Spins an outline of (radius, height) points around the y axis. Sharp corners stay sharp.</summary>
        public void Lathe(int color, params (float r, float y)[] outline)
        {
            const int around = 32;
            var run = new List<Vector2> { new Vector2(outline[0].r, outline[0].y) };
            for (int i = 1; i < outline.Length; i++)
            {
                var p = new Vector2(outline[i].r, outline[i].y);
                run.Add(p);
                bool last = i == outline.Length - 1;
                if (!last)
                {
                    var a = Vector2.Normalize(p - run[run.Count - 2]);
                    var b = Vector2.Normalize(new Vector2(outline[i + 1].r, outline[i + 1].y) - p);
                    if (Vector2.Dot(a, b) > 0.7f) continue;
                }
                var ring = run;
                Grid(color, ring.Count, around, true, (u, v) =>
                {
                    double t = v * Math.PI * 2 / around;
                    return new Vector3(ring[u].X * (float)Math.Sin(t), ring[u].Y, ring[u].X * (float)Math.Cos(t));
                });
                run = new List<Vector2> { p };
            }
        }

        public void Ball(int color, Vector3 center, Vector3 radii)
        {
            bool small = Math.Max(radii.X, Math.Max(radii.Y, radii.Z)) < 0.2f;
            int down = small ? 6 : 12, around = small ? 10 : 20;
            Grid(color, down + 1, around, true, (u, v) =>
            {
                double a = u * Math.PI / down, t = v * Math.PI * 2 / around;
                return center + radii * new Vector3((float)(Math.Sin(a) * Math.Sin(t)), (float)Math.Cos(a), (float)(Math.Sin(a) * Math.Cos(t)));
            });
        }

        public void Ball(int color, float x, float y, float z, float r) => Ball(color, new Vector3(x, y, z), new Vector3(r));

        /// <summary>A round tube through (x, y, z, radius) points.</summary>
        public void Tube(int color, params Vector4[] path)
        {
            var points = Smooth(path);
            Grid(color, points.Count, 14, true, (u, v) =>
            {
                Vector3 P(int i) { Vector4 q = points[Math.Max(0, Math.Min(points.Count - 1, i))]; return new Vector3(q.X, q.Y, q.Z); }
                Vector3 along = Vector3.Normalize(P(u + 1) - P(u - 1));
                Vector3 side = Vector3.Normalize(Vector3.Cross(along, Math.Abs(along.Z) < 0.9f ? Vector3.UnitZ : Vector3.UnitX));
                Vector3 up = Vector3.Cross(side, along);
                double t = v * Math.PI * 2 / 14;
                return P(u) + (side * (float)Math.Cos(t) + up * (float)Math.Sin(t)) * points[u].W;
            });
        }

        public void Box(int color, float x, float y, float z, float w, float h, float d)
        {
            var c = new Vector3(x, y, z);
            var half = new Vector3(w, h, d) / 2;
            foreach (var n in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ })
                foreach (float sign in new[] { 1f, -1f })
                {
                    var a = new Vector3(n.Y, n.Z, n.X);
                    var b = new Vector3(n.Z, n.X, n.Y);
                    Grid(color, 2, 2, false, (u, v) => c + (n * sign + a * (u * 2 - 1) + b * (v * 2 - 1)) * half);
                }
        }

        /// <summary>A flat plate through the given corners, listed around the edge (convex or star-shaped).</summary>
        public void Plate(int color, float thickness, params Vector3[] corners)
        {
            Vector3 middle = corners.Aggregate((p, q) => p + q) / corners.Length;
            Vector3 n = Vector3.Normalize(Vector3.Cross(corners[0] - middle, corners[1] - middle)) * thickness / 2;
            Vector3 C(int i) => corners[i % corners.Length];
            Grid(color, 2, corners.Length, true, (u, v) => (u == 0 ? middle : C(v)) + n);
            Grid(color, 2, corners.Length, true, (u, v) => (u == 0 ? middle : C(v)) - n);
            Grid(color, 2, corners.Length, true, (u, v) => C(v) + (u == 0 ? n : -n));
        }

        private static List<Vector4> Smooth(Vector4[] p)
        {
            var result = new List<Vector4>();
            for (int i = 0; i < p.Length - 1; i++)
            {
                Vector4 a = p[Math.Max(0, i - 1)], b = p[i], c = p[i + 1], d = p[Math.Min(p.Length - 1, i + 2)];
                for (int s = 0; s < 6; s++)
                {
                    float t = s / 6f;
                    Vector4 q = 0.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t);
                    q.W = Math.Max(0.001f, q.W);
                    result.Add(q);
                }
            }
            result.Add(p[p.Length - 1]);
            return result;
        }

        private void Grid(int color, int rows, int columns, bool closed, Func<int, int, Vector3> point)
        {
            color = Worn(color);
            int start = Vertices.Count, size = rows * columns;
            for (int u = 0; u < rows; u++)
                for (int v = 0; v < columns; v++)
                {
                    Vector3 p = point(u, v);
                    if (Bend != null) p = Bend(p);
                    Vertices.Add(Vector3.Transform(p, At));
                    Normals.Add(Vector3.Zero);
                }

            var faces = new List<int>();
            for (int u = 0; u < rows - 1; u++)
                for (int v = 0; v < (closed ? columns : columns - 1); v++)
                {
                    int a = start + u * columns + v, b = start + u * columns + (v + 1) % columns, c = a + columns, d = b + columns;
                    Face(a, c, b);
                    Face(b, c, d);
                }

            void Face(int a, int b, int c)
            {
                Vector3 n = Vector3.Cross(Vertices[b] - Vertices[a], Vertices[c] - Vertices[a]);
                if (n.LengthSquared() < 1e-14f) return;
                Normals[a] += n; Normals[b] += n; Normals[c] += n;
                faces.Add(a); faces.Add(b); faces.Add(c);
            }

            for (int i = start; i < start + size; i++)
                Normals[i] = Normals[i].LengthSquared() > 1e-14f ? Vector3.Normalize(Normals[i]) : Vector3.UnitY;

            // Both sides are drawn, because you can look up inside a hat.
            for (int i = 0; i < size; i++) { Vertices.Add(Vertices[start + i]); Normals.Add(-Normals[start + i]); }
            if (!Triangles.TryGetValue(color, out var list)) Triangles[color] = list = new List<int>();
            list.AddRange(faces);
            for (int i = 0; i < faces.Count; i += 3) { list.Add(faces[i] + size); list.Add(faces[i + 2] + size); list.Add(faces[i + 1] + size); }
        }
    }

    public sealed partial class Hat
    {
        public readonly string Id, Name;
        /// <summary>Color of the main part until the player picks another.</summary>
        public readonly int Color;
        private readonly Action<HatMesh> _build;

        private Hat(string id, string name, int color, Action<HatMesh> build) { Id = id; Name = name; Color = HatMesh.Worn(color); _build = build; }

        public HatMesh Build()
        {
            var mesh = new HatMesh();
            _build(mesh);
            // Things that stand on the head, rather than being pulled over it, touch down at y = 0.95 when drawn.
            if (mesh.OnTop || mesh.Vertices.Min(v => v.Y) > 0.17f)
                for (int i = 0; i < mesh.Vertices.Count; i++) mesh.Vertices[i] -= new Vector3(0f, 0.95f - HeadFit.Depth, 0f);
            return mesh;
        }

        public static Hat? Find(string id) => All.FirstOrDefault(h => h.Id == id);

        private const int M = HatMesh.Main;
        private static Vector4 T(float x, float y, float z, float r) => new Vector4(x, y, z, r);
        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        private static float Sin(double a) => (float)Math.Sin(a);
        private static float Cos(double a) => (float)Math.Cos(a);

        /// <summary>Half-dome outline from the band up to the top.</summary>
        private static (float, float)[] Dome(float r, float height, float bottom = 0f) =>
            Enumerable.Range(0, 10).Select(i => (r * Cos(i * Math.PI / 18), bottom + height * Sin(i * Math.PI / 18))).ToArray();

        private static void Both(Action<float> side) { side(1f); side(-1f); }

        public static readonly Hat[] All = Themed().Concat(Classic()).ToArray();

        private static Hat[] Classic() => new[]
        {
            new Hat("tophat", "Top hat", 0x22222A, m =>
            {
                m.Lathe(M, (1.0f, 0f), (1.65f, 0f), (1.7f, 0.05f), (1.65f, 0.1f), (1.08f, 0.1f), (1.02f, 0.9f), (1.14f, 1.75f), (0f, 1.75f));
                m.Lathe(0xB3202A, (1.10f, 0.1f), (1.075f, 0.42f), (1.0f, 0.42f));
            }),
            new Hat("bowler", "Bowler", 0x3B2A20, m =>
            {
                m.Bend = p => p + V(0, 0.16f * Math.Max(0, Math.Abs(p.X) - 1f), 0);
                m.Lathe(M, (1.0f, 0f), (1.45f, 0.02f), (1.52f, 0.1f), (1.45f, 0.1f), (1.08f, 0.08f));
                m.Bend = null;
                m.Lathe(M, Dome(1.08f, 1.12f, 0.08f));
                m.Lathe(0x15110F, (1.1f, 0.08f), (1.1f, 0.3f), (1.03f, 0.3f));
            }),
            new Hat("cap", "Baseball cap", 0x1E63C8, m =>
            {
                m.Lathe(M, Dome(1.07f, 1.05f, -0.05f));
                m.Ball(M, 0, 1.01f, 0, 0.09f);
                m.Bend = p => V(p.X, p.Y - 0.22f * p.X * p.X, p.Z);
                m.Plate(0xF2F2F2, 0.07f, Enumerable.Range(0, 24).Select(i => i * Math.PI / 12).Select(a => V(0.92f * Cos(a), 0.1f, 1.12f + 0.78f * Sin(a))).ToArray());
            }),
            new Hat("beanie", "Beanie", 0xC0392B, m =>
            {
                m.Lathe(M, Dome(1.08f, 1.2f, 0f));
                m.Lathe(0xEDEDED, (1.06f, -0.1f), (1.17f, -0.06f), (1.2f, 0.1f), (1.17f, 0.26f), (1.06f, 0.3f));
                m.Ball(0xEDEDED, 0, 1.36f, 0, 0.27f);
            }),
            new Hat("bucket", "Bucket hat", 0x7A8450, m =>
                m.Lathe(M, (1.6f, -0.12f), (1.12f, 0.2f), (0.98f, 0.96f), (0.85f, 1.06f), (0f, 1.08f))),
            new Hat("cowboy", "Cowboy hat", 0x8A5A2B, m =>
            {
                m.Bend = p => p + V(0, 0.42f * (float)Math.Pow(Math.Max(0, Math.Abs(p.X) - 1f), 1.5), 0) * 1.6f - V(0, 0.12f * Math.Max(0, Math.Abs(p.Z) - 1f), 0);
                m.Lathe(M, (1.0f, 0f), (1.4f, 0f), (1.7f, 0f), (2.0f, 0f), (2.03f, 0.04f), (2.0f, 0.08f), (1.7f, 0.08f), (1.4f, 0.08f), (1.08f, 0.08f));
                m.Bend = p => V(p.X, p.Y - (p.Y > 0.9f ? 0.3f * Math.Max(0, 1 - Math.Abs(p.X) * 2.4f) : 0), p.Z);
                m.Lathe(M, (1.08f, 0.08f), (1.02f, 0.6f), (0.92f, 1.08f), (0.8f, 1.22f), (0.6f, 1.26f), (0.4f, 1.27f), (0.2f, 1.27f), (0f, 1.27f));
                m.Bend = null;
                m.Lathe(0x2C1A0E, (1.1f, 0.08f), (1.08f, 0.28f), (1.0f, 0.28f));
            }),
            new Hat("sombrero", "Sombrero", 0xE3B04B, m =>
            {
                m.Lathe(M, (1.0f, 0f), (1.9f, 0.02f), (2.35f, 0.18f), (2.5f, 0.45f), (2.42f, 0.45f), (2.3f, 0.26f), (1.88f, 0.1f), (1.08f, 0.08f), (0.8f, 0.9f), (0.45f, 1.45f), (0f, 1.6f));
                m.Lathe(0xC62828, (1.1f, 0.08f), (1.0f, 0.4f), (0.9f, 0.4f));
                for (int i = 0; i < 16; i++) m.Ball(0xC62828, 2.46f * Sin(i * Math.PI / 8), 0.4f, 2.46f * Cos(i * Math.PI / 8), 0.09f);
            }),
            new Hat("wizard", "Wizard hat", 0x3F2B96, m =>
            {
                m.Lathe(M, (1.0f, 0f), (1.95f, -0.06f), (2.0f, 0f), (1.95f, 0.05f), (1.08f, 0.1f));
                m.Tube(M, T(0, 0.02f, 0, 1.08f), T(0, 0.8f, 0, 0.8f), T(0, 1.6f, -0.08f, 0.5f), T(0.05f, 2.3f, -0.35f, 0.26f), T(0.1f, 2.65f, -0.85f, 0.02f));
                m.Lathe(0xE6B422, (1.12f, 0.08f), (1.0f, 0.36f), (0.9f, 0.36f));
                m.Box(0xFFF2B0, 0, 0.22f, 1.07f, 0.34f, 0.34f, 0.08f);
            }),
            new Hat("witch", "Witch hat", 0x1B1B1F, m =>
            {
                m.Lathe(M, (1.0f, 0f), (2.05f, 0f), (2.1f, 0.04f), (2.05f, 0.08f), (1.08f, 0.1f));
                m.Tube(M, T(0, 0.02f, 0, 1.08f), T(0, 0.9f, 0, 0.72f), T(0.05f, 1.6f, 0, 0.42f), T(0.35f, 2.15f, 0, 0.24f), T(0.85f, 2.2f, 0, 0.02f));
                m.Lathe(0x6A1B9A, (1.12f, 0.08f), (0.98f, 0.38f), (0.88f, 0.38f));
                m.Box(0x2ECC40, 0, 0.23f, 1.07f, 0.4f, 0.34f, 0.08f);
            }),
            new Hat("party", "Party hat", 0xFF4FA3, m =>
            {
                m.Lathe(M, (0.72f, 0.45f), (0.03f, 2.1f));
                for (int k = 0; k < 14; k++)
                {
                    float y = 0.62f + k * 0.095f, r = 0.72f * (2.17f - y) / 1.72f;
                    m.Ball(k % 2 == 0 ? 0xFFE14D : 0x4DD8FF, r * Sin(k * 2.4), y, r * Cos(k * 2.4), 0.075f);
                }
                m.Ball(0xFFE14D, 0, 2.12f, 0, 0.17f);
            }),
            new Hat("crown", "Crown", 0xF2C230, m =>
            {
                m.Lathe(M, (1.0f, 0.1f), (1.1f, 0.1f), (1.12f, 0.5f), (1.02f, 0.5f), (1.0f, 0.1f));
                for (int i = 0; i < 8; i++)
                {
                    double a = i * Math.PI / 4, w = Math.PI / 8;
                    m.Plate(M, 0.09f, V(1.07f * Sin(a - w), 0.48f, 1.07f * Cos(a - w)), V(1.07f * Sin(a + w), 0.48f, 1.07f * Cos(a + w)), V(1.16f * Sin(a), 1.02f, 1.16f * Cos(a)));
                    m.Ball(M, 1.16f * Sin(a), 1.05f, 1.16f * Cos(a), 0.09f);
                    m.Ball(i % 2 == 0 ? 0xD32F2F : 0x1E88E5, 1.12f * Sin(a), 0.3f, 1.12f * Cos(a), 0.1f);
                }
            }),
            new Hat("chef", "Chef hat", 0xF5F5F5, m =>
            {
                m.Lathe(M, (1.05f, 0f), (1.08f, 0.75f));
                for (int i = 0; i < 7; i++) m.Ball(M, 0.72f * Sin(i * Math.PI * 2 / 7), 1.05f, 0.72f * Cos(i * Math.PI * 2 / 7), 0.58f);
                m.Ball(M, 0, 1.3f, 0, 0.72f);
            }),
            new Hat("cone", "Traffic cone", 0xFF6A13, m =>
            {
                m.Box(M, 0, 0.42f, 0, 2.3f, 0.12f, 2.3f);
                m.Lathe(M, (0.95f, 0.45f), (0.16f, 2.5f), (0f, 2.5f));
                m.Lathe(0xF5F5F5, (0.80f, 0.9f), (0.63f, 1.35f));
                m.Lathe(0xF5F5F5, (0.51f, 1.65f), (0.37f, 2.0f));
            }),
            new Hat("propeller", "Propeller cap", 0xE53935, m =>
            {
                m.Lathe(M, Dome(1.07f, 1.0f, 0f));
                for (int i = 0; i < 4; i++)
                {
                    double a = i * Math.PI / 2 + Math.PI / 4;
                    m.Tube(i % 2 == 0 ? 0xFFD600 : 0x1E88E5, Enumerable.Range(0, 7).Select(k => k * Math.PI / 12).Select(e =>
                        T(1.0f * Cos(e) * Sin(a), 0.94f * Sin(e), 1.0f * Cos(e) * Cos(a), 0.12f)).ToArray());
                }
                m.Tube(0x9E9E9E, T(0, 0.95f, 0, 0.05f), T(0, 1.35f, 0, 0.05f));
                Both(s =>
                {
                    m.At = Matrix4x4.CreateRotationX(0.35f * s) * Matrix4x4.CreateTranslation(0, 1.35f, 0);
                    m.Ball(s > 0 ? 0xFFD600 : 0x1E88E5, V(0.48f * s, 0, 0), V(0.5f, 0.035f, 0.17f));
                });
                m.At = Matrix4x4.Identity;
                m.Ball(0xE0E0E0, 0, 1.37f, 0, 0.1f);
            }),
            new Hat("halo", "Halo", 0xFFE680, m =>
                m.Lathe(M, Enumerable.Range(0, 13).Select(i => i * Math.PI / 6).Select(a => (0.95f + 0.11f * Cos(a), 1.55f + 0.11f * Sin(a))).ToArray())),
            new Hat("horns", "Devil horns", 0xC21807, m => Both(s =>
                m.Tube(M, T(0.5f * s, 0.5f, 0.3f, 0.26f), T(0.78f * s, 1.0f, 0.38f, 0.2f), T(0.85f * s, 1.45f, 0.3f, 0.11f), T(0.68f * s, 1.8f, 0.2f, 0.01f)))),
            new Hat("viking", "Viking helmet", 0x9AA3AB, m =>
            {
                m.Lathe(M, Dome(1.1f, 1.1f, 0f));
                m.Lathe(0xB08D57, (1.1f, -0.06f), (1.17f, -0.06f), (1.17f, 0.2f), (1.08f, 0.2f));
                m.Tube(0xB08D57, Enumerable.Range(0, 13).Select(k => k * Math.PI / 12).Select(e => T(0, 1.1f * Sin(e), 1.1f * Cos(e), 0.09f)).ToArray());
                Both(s => m.Tube(0xEFE6D0, T(0.95f * s, 0.4f, 0, 0.27f), T(1.5f * s, 0.55f, 0, 0.22f), T(1.85f * s, 1.05f, 0, 0.13f), T(1.8f * s, 1.65f, 0, 0.01f)));
            }),
            new Hat("santa", "Santa hat", 0xC8102E, m =>
            {
                m.Tube(M, T(0, 0.05f, 0, 1.06f), T(0, 0.75f, 0, 0.85f), T(0.15f, 1.35f, 0, 0.55f), T(0.7f, 1.6f, 0, 0.32f), T(1.2f, 1.2f, 0, 0.16f), T(1.35f, 0.8f, 0, 0.08f));
                m.Lathe(0xFAFAFA, Enumerable.Range(0, 13).Select(i => i * Math.PI / 6).Select(a => (1.07f + 0.17f * Cos(a), 0.08f + 0.2f * Sin(a))).ToArray());
                m.Ball(0xFAFAFA, 1.36f, 0.68f, 0, 0.23f);
            }),
            new Hat("bunny", "Bunny ears", 0xF7F3EE, m =>
            {
                Band(m);
                Both(s =>
                {
                    m.At = Matrix4x4.CreateRotationZ(-0.16f * s) * Matrix4x4.CreateTranslation(0.42f * s, 0.95f, 0);
                    m.Ball(M, V(0, 0.8f, 0), V(0.27f, 0.95f, 0.12f));
                    m.Ball(0xF5A6B8, V(0, 0.78f, 0.07f), V(0.16f, 0.74f, 0.08f));
                });
                m.At = Matrix4x4.Identity;
            }),
            new Hat("cat", "Cat ears", 0x2B2B2B, m =>
            {
                Band(m);
                Both(s =>
                {
                    m.At = Matrix4x4.CreateScale(1f, 1f, 0.45f) * Matrix4x4.CreateRotationZ(-0.4f * s) * Matrix4x4.CreateTranslation(0.62f * s, 0.8f, 0);
                    m.Lathe(M, (0.42f, 0f), (0.26f, 0.42f), (0.02f, 0.85f));
                    m.At = Matrix4x4.CreateScale(0.62f, 0.72f, 0.4f) * Matrix4x4.CreateRotationZ(-0.4f * s) * Matrix4x4.CreateTranslation(0.62f * s, 0.86f, 0.1f);
                    m.Lathe(0xF5A6B8, (0.42f, 0f), (0.26f, 0.42f), (0.02f, 0.85f));
                });
                m.At = Matrix4x4.Identity;
            }),
            new Hat("grad", "Graduation cap", 0x1C1C22, m =>
            {
                m.Lathe(M, (1.07f, -0.05f), (1.04f, 1.0f));
                m.At = Matrix4x4.CreateRotationY((float)Math.PI / 4);
                m.Box(M, 0, 1.04f, 0, 2.3f, 0.08f, 2.3f);
                m.At = Matrix4x4.Identity;
                m.Ball(0xE6B422, 0, 1.1f, 0, 0.09f);
                m.Tube(0xE6B422, T(0, 1.11f, 0, 0.035f), T(1.0f, 1.11f, 0.35f, 0.035f), T(1.24f, 1.0f, 0.44f, 0.035f), T(1.26f, 0.6f, 0.45f, 0.035f));
                m.Lathe2(0xE6B422, V(1.26f, 0.2f, 0.45f), (0.13f, 0f), (0.05f, 0.42f));
            }),
            new Hat("fez", "Fez", 0xA31621, m =>
            {
                m.Lathe(M, (1.0f, 0.15f), (0.78f, 1.25f), (0f, 1.25f));
                m.Tube(0x1A1A1A, T(0, 1.28f, 0, 0.04f), T(0.6f, 1.3f, 0, 0.04f), T(0.88f, 1.15f, 0, 0.04f), T(0.95f, 0.8f, 0, 0.04f));
                m.Lathe2(0x1A1A1A, V(0.96f, 0.45f, 0), (0.11f, 0f), (0.04f, 0.38f));
            }),
            new Hat("pumpkin", "Pumpkin", 0xF07818, m =>
            {
                m.Bend = p => { double a = Math.Atan2(p.X, p.Z); float k = 1f - 0.07f * (float)Math.Pow(Math.Abs(Cos(a * 5)), 6); return V(p.X * k, p.Y, p.Z * k); };
                m.Lathe(M, (1.02f, 0.02f), (1.3f, 0.25f), (1.38f, 0.6f), (1.2f, 1.0f), (0.8f, 1.22f), (0.35f, 1.24f), (0f, 1.18f));
                m.Bend = null;
                m.Tube(0x4F7A28, T(0, 1.15f, 0, 0.17f), T(0.03f, 1.45f, 0, 0.11f), T(0.18f, 1.65f, 0, 0.1f));
            }),
            new Hat("headphones", "Headphones", 0x22252B, m =>
            {
                m.OnTop = true;
                m.Tube(M, Enumerable.Range(0, 13).Select(k => k * Math.PI / 12).Select(e => T(1.22f * Cos(e), -0.35f + 1.48f * Sin(e), 0, 0.1f)).ToArray());
                Both(s =>
                {
                    m.Ball(0x3C4048, V(1.13f * s, -0.4f, 0), V(0.2f, 0.5f, 0.45f));
                    m.Ball(0x29B6F6, V(1.27f * s, -0.4f, 0), V(0.12f, 0.33f, 0.3f));
                });
            }),
            new Hat("mushroom", "Mushroom", 0xD62828, m =>
            {
                m.Lathe(M, (1.0f, 0.1f), (1.62f, 0.05f), (1.72f, 0.25f), (1.6f, 0.7f), (1.2f, 1.15f), (0.65f, 1.4f), (0f, 1.48f));
                (float a, float r, float y, float s)[] spots = { (0f, 1.5f, 0.72f, 0.3f), (1.3f, 1.6f, 0.5f, 0.24f), (2.5f, 1.45f, 0.8f, 0.28f), (3.8f, 1.6f, 0.52f, 0.26f), (5.0f, 1.45f, 0.8f, 0.24f), (0.7f, 0.75f, 1.32f, 0.26f), (3.2f, 0.7f, 1.34f, 0.24f) };
                foreach (var p in spots) m.Ball(0xFAF3E7, V(p.r * Sin(p.a), p.y, p.r * Cos(p.a)), V(p.s, p.s * 0.6f, p.s));
            }),
            new Hat("ufo", "UFO", 0xA7B0BA, m =>
            {
                m.Lathe(M, (0f, 1.35f), (0.7f, 1.35f), (1.7f, 1.62f), (1.75f, 1.68f), (1.7f, 1.74f), (0.72f, 1.95f));
                m.Lathe(0x7CF0D2, Dome(0.72f, 0.62f, 1.93f));
                for (int i = 0; i < 10; i++) m.Ball(i % 2 == 0 ? 0xFFE14D : 0xFF4FA3, 1.4f * Sin(i * Math.PI / 5), 1.8f, 1.4f * Cos(i * Math.PI / 5), 0.1f);
            }),
        };

        private static void Band(HatMesh m)
        {
            m.OnTop = true;
            m.Tube(0x3A3A3A, Enumerable.Range(0, 13).Select(k => k * Math.PI / 12).Select(e => T(1.08f * Cos(e), -0.1f + 1.13f * Sin(e), 0, 0.06f)).ToArray());
        }
    }

    internal static class HatMeshExtras
    {
        /// <summary>Lathe standing at a position.</summary>
        internal static void Lathe2(this HatMesh m, int color, Vector3 at, params (float, float)[] outline)
        {
            Matrix4x4 old = m.At;
            m.At = Matrix4x4.CreateTranslation(at) * old;
            m.Lathe(color, outline);
            m.At = old;
        }
    }
}

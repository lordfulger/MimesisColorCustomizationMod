using System;
using System.Linq;
using System.Numerics;

namespace MimesisColors
{
    // Hats made from the game's own world: the tram, the station, scrap, crows and mimics.
    public sealed partial class Hat
    {
        private const int Brass = 0xC08A34, Iron = 0x62676B, Dark = 0x2B2A2D, Rust = 0x95502A, Leather = 0x553A26, Bone = 0xE4D8BC,
            Plum = 0x5F5058, Orange = 0xC8651F, Olive = 0x6F7234, Wood = 0x7D5B3A, Cream = 0xE2D7BE, Red = 0xB03325,
            Amber = 0xFFC21F | HatMesh.Glow, GlowRed = 0xFF3A22 | HatMesh.Glow, GlowGreen = 0x8CFF3A | HatMesh.Glow, GlowBlue = 0x6FE3FF | HatMesh.Glow;

        private static Matrix4x4 Move(float x, float y, float z) => Matrix4x4.CreateTranslation(x, y, z);
        private static Matrix4x4 Pitch(float a) => Matrix4x4.CreateRotationX(a); // positive tips the top towards the face
        private static Matrix4x4 Roll(float a) => Matrix4x4.CreateRotationZ(a);
        private static Matrix4x4 Yaw(float a) => Matrix4x4.CreateRotationY(a);
        private const float Quarter = (float)Math.PI / 2;

        /// <summary>Builds something moved or turned as a whole.</summary>
        private static void Put(HatMesh m, Matrix4x4 where, Action build)
        {
            Matrix4x4 old = m.At;
            m.At = where * old;
            build();
            m.At = old;
        }

        private static void Ring(HatMesh m, int color, float r, float y, float thick) =>
            m.Lathe(color, Enumerable.Range(0, 13).Select(i => i * Math.PI / 6).Select(a => (r + thick * Cos(a), y + thick * Sin(a))).ToArray());

        private static void Disc(HatMesh m, int color, float r, float height) => m.Lathe(color, (0f, 0f), (r, 0f), (r, height), (0f, height));
        private static void Rod(HatMesh m, int color, Vector3 a, Vector3 b, float r) => m.Tube(color, new Vector4(a, r), new Vector4(b, r));

        private static void Around(int count, Action<float, int> build) { for (int i = 0; i < count; i++) build((float)(i * Math.PI * 2 / count), i); }

        /// <summary>A lens facing forward, in the style of the crew's goggles.</summary>
        private static void Lens(HatMesh m, int rim, int glass, float x, float y, float z, float r) => Put(m, Pitch(Quarter) * Move(x, y, z), () =>
        {
            m.Lathe(rim, (r * 1.05f, -0.25f), (r * 1.25f, 0f), (r * 1.25f, 0.14f), (r, 0.14f));
            m.Ball(glass, V(0, 0.08f, 0), V(r, 0.13f, r));
        });

        private static void Peak(HatMesh m, int color, float width = 0.9f, float length = 0.62f)
        {
            m.Bend = p => V(p.X, p.Y - 0.25f * p.X * p.X - 0.12f * Math.Max(0, p.Z - 1f), p.Z);
            m.Plate(color, 0.07f, Enumerable.Range(0, 24).Select(i => i * Math.PI / 12).Select(a => V(width * Cos(a), 0.06f, 1.02f + length * Sin(a))).ToArray());
            m.Bend = null;
        }

        private static void Gear(HatMesh m, int color, float r, float thick, int teeth)
        {
            m.Lathe(color, (r * 0.55f, 0f), (r, 0f), (r, thick), (r * 0.55f, thick), (r * 0.55f, 0f));
            Around(teeth, (a, _) => Put(m, Move(0, thick / 2, r * 1.06f) * Yaw(a), () => m.Box(color, 0, 0, 0, r * 0.28f, thick, r * 0.26f)));
        }

        private static void Flame(HatMesh m, float x, float y, float z, float s)
        {
            m.Ball(Amber, V(x, y + 0.13f * s, z), V(0.07f, 0.14f, 0.07f) * s);
            m.Tube(Amber, T(x, y + 0.18f * s, z, 0.055f * s), T(x, y + 0.38f * s, z, 0.002f));
        }

        private static Hat[] Themed() => new[]
        {
            // The crew and the tram
            new Hat("plague", "Plague doctor hat", 0x2A2628, m =>
            {
                m.Bend = p => p + V(0, 0.1f * Math.Max(0, Math.Abs(p.X) - 1.1f) - 0.06f * Math.Max(0, Math.Abs(p.Z) - 1.1f), 0);
                m.Lathe(M, (1.0f, 0f), (1.5f, 0f), (2.05f, 0f), (2.1f, 0.05f), (2.05f, 0.1f), (1.5f, 0.1f), (1.08f, 0.1f));
                m.Bend = null;
                m.Lathe(M, (1.07f, 0.08f), (1.02f, 0.75f), (0.92f, 0.86f), (0f, 0.9f));
                m.Lathe(Leather, (1.1f, 0.1f), (1.08f, 0.36f), (1.0f, 0.36f));
                m.Box(Brass, 0, 0.23f, 1.09f, 0.42f, 0.3f, 0.07f);
                m.Box(Leather, 0, 0.23f, 1.11f, 0.24f, 0.14f, 0.07f);
            }),
            new Hat("conductor", "Conductor's cap", 0x39404F, m =>
            {
                m.Lathe(M, (1.04f, -0.02f), (1.08f, 0.38f), (1.36f, 0.72f), (1.3f, 0.86f), (0.7f, 0.95f), (0f, 0.96f));
                m.Lathe(Orange, (1.1f, 0.05f), (1.12f, 0.24f), (1.05f, 0.24f));
                Peak(m, Dark);
                Put(m, Pitch(Quarter - 0.35f) * Move(0, 0.52f, 1.2f), () => { Gear(m, Brass, 0.2f, 0.08f, 8); Disc(m, Amber, 0.11f, 0.07f); });
            }),
            new Hat("driver", "Engine driver", 0x5D6E86, m =>
            {
                m.Lathe(M, (1.05f, -0.02f), (1.12f, 0.3f), (1.24f, 0.62f), (1.18f, 0.85f), (0.6f, 0.93f), (0f, 0.93f));
                Around(16, (a, _) => m.Tube(Cream, T(1.07f * Sin(a), 0.02f, 1.07f * Cos(a), 0.028f), T(1.125f * Sin(a), 0.3f, 1.125f * Cos(a), 0.028f), T(1.24f * Sin(a), 0.62f, 1.24f * Cos(a), 0.028f), T(1.16f * Sin(a), 0.86f, 1.16f * Cos(a), 0.028f)));
                Peak(m, 0x46546A);
            }),
            new Hat("goggles", "Spare goggles", Leather, m =>
            {
                m.Lathe(M, (1.1f, 0.0f), (1.13f, 0.03f), (1.1f, 0.3f), (1.05f, 0.32f));
                Both(s => Lens(m, Iron, Amber, 0.42f * s, 0.24f, 1.12f, 0.31f));
                m.Box(Iron, 0, 0.24f, 1.18f, 0.2f, 0.1f, 0.1f);
            }),
            new Hat("aviator", "Aviator cap", 0x6B4526, m =>
            {
                m.Lathe(M, Dome(1.09f, 1.08f, -0.05f));
                Both(s => m.Ball(M, V(1.06f * s, -0.4f, -0.05f), V(0.14f, 0.55f, 0.42f)));
                m.Tube(Leather, Enumerable.Range(0, 13).Select(k => k * Math.PI / 12).Select(e => T(0, 1.08f * Sin(e) - 0.02f, 1.1f * Cos(e), 0.05f)).ToArray());
                m.Lathe(Dark, (1.12f, 0.3f), (1.07f, 0.48f), (1.0f, 0.48f));
                Both(s => Lens(m, Brass, 0x8FB9B4, 0.4f * s, 0.46f, 0.96f, 0.28f));
            }),
            new Hat("gearcrown", "Cog crown", Brass, m =>
            {
                m.Lathe(M, (1.03f, 0f), (1.12f, 0f), (1.12f, 0.36f), (1.03f, 0.36f), (1.03f, 0f));
                Around(12, (a, i) => Put(m, Move(0, 0.5f, 1.08f) * Yaw(a), () => m.Box(M, 0, 0, 0, 0.27f, i % 2 == 0 ? 0.5f : 0.3f, 0.09f)));
                Around(6, (a, _) => m.Ball(Amber, 1.12f * Sin(a), 0.18f, 1.12f * Cos(a), 0.09f));
            }),
            new Hat("bigcog", "Stuck cog", Rust, m =>
            {
                Put(m, Roll(0.22f) * Move(0, 0.42f, 0), () => Gear(m, M, 1.5f, 0.28f, 12));
            }),
            new Hat("emblem", "Crew emblem", Brass, m =>
            {
                Band(m);
                Put(m, Pitch(Quarter) * Move(0, 1.75f, -0.05f), () => Gear(m, M, 0.62f, 0.14f, 10));
                m.Ball(Plum, V(0, 1.75f, 0), V(0.36f, 0.42f, 0.12f));
                Both(s => m.Ball(Amber, V(0.13f * s, 1.82f, 0.12f), V(0.1f, 0.1f, 0.05f)));
                m.Tube(Bone, T(0, 1.74f, 0.1f, 0.1f), T(0, 1.6f, 0.22f, 0.05f), T(0, 1.46f, 0.26f, 0.005f));
                Both(s => Rod(m, Iron, V(0.45f * s, 1.25f, -0.02f), V(0.95f * s, 2.35f, -0.02f), 0.06f));
                Both(s => Put(m, Pitch(Quarter) * Move(1.0f * s, 2.45f, -0.02f), () => Ring(m, Iron, 0.13f, 0, 0.055f)));
            }),
            new Hat("tram", "Little tram", 0x7C8B7A, m =>
            {
                m.Box(Dark, 0, 0.98f, 0, 1.0f, 0.16f, 1.9f);
                m.Box(M, 0, 1.38f, 0, 1.12f, 0.66f, 2.1f);
                m.Box(Rust, 0, 1.2f, 0, 1.16f, 0.12f, 2.14f);
                m.Box(Iron, 0, 1.75f, 0, 1.0f, 0.12f, 1.95f);
                for (int i = -1; i <= 1; i++) m.Box(Amber, 0, 1.5f, i * 0.6f, 1.15f, 0.28f, 0.4f);
                m.Box(GlowBlue, 0, 1.5f, 0, 0.8f, 0.28f, 2.13f);
                Both(s => m.Ball(Amber, 0.36f * s, 1.12f, 1.07f, 0.1f));
                Both(s => { foreach (float z in new[] { -0.62f, 0.62f }) Put(m, Roll(Quarter) * Move(0.56f * s, 0.92f, z), () => Disc(m, Iron, 0.2f, 0.08f)); });
                Rod(m, Dark, V(0, 1.8f, -0.4f), V(0, 2.25f, 0.1f), 0.035f);
                Rod(m, Dark, V(-0.35f, 2.25f, 0.1f), V(0.35f, 2.25f, 0.1f), 0.035f);
            }),
            new Hat("tramhorn", "Tram horn", Brass, m =>
            {
                Band(m);
                m.Tube(M, T(0, 1.0f, -0.35f, 0.12f), T(0, 1.4f, -0.5f, 0.12f), T(0, 1.65f, -0.15f, 0.14f), T(0, 1.68f, 0.3f, 0.2f), T(0, 1.72f, 0.7f, 0.36f), T(0, 1.75f, 0.95f, 0.62f));
                m.Ball(Red, 0, 1.35f, -0.85f, 0.28f);
            }),

            // The station
            new Hat("stationlamp", "Station lamp", 0x3A3D3F, m =>
            {
                m.Lathe(M, (1.55f, 0.18f), (1.6f, 0.26f), (1.15f, 0.62f), (0.5f, 0.86f), (0.3f, 1.2f), (0.12f, 1.28f), (0f, 1.28f));
                m.Tube(M, T(0, 1.2f, 0, 0.07f), T(0, 1.75f, 0, 0.07f), T(0, 2.05f, -0.35f, 0.07f), T(0, 1.8f, -0.7f, 0.07f));
                Around(6, (a, _) => m.Ball(Amber, 1.33f * Sin(a), 0.24f, 1.33f * Cos(a), 0.12f));
            }),
            new Hat("cagelamp", "Cage lamp", Iron, m =>
            {
                m.Lathe(M, (0.72f, 0.72f), (0.78f, 0.98f), (0.5f, 1.08f), (0.42f, 1.2f), (0f, 1.2f));
                m.Lathe(Amber, (0.24f, 1.18f), (0.3f, 1.4f), (0.38f, 1.65f), (0.32f, 1.92f), (0.15f, 2.05f), (0f, 2.07f));
                Around(6, (a, _) => m.Tube(M, T(0.46f * Sin(a), 1.1f, 0.46f * Cos(a), 0.035f), T(0.55f * Sin(a), 1.6f, 0.55f * Cos(a), 0.035f), T(0.36f * Sin(a), 2.1f, 0.36f * Cos(a), 0.035f), T(0, 2.25f, 0, 0.035f)));
                Ring(m, M, 0.55f, 1.6f, 0.035f);
            }),
            new Hat("trafficlight", "Broken traffic light", 0x3C4034, m =>
            {
                m.Box(M, 0, 1.75f, 0, 0.72f, 1.75f, 0.55f);
                m.Box(Rust, 0, 0.92f, 0, 0.42f, 0.2f, 0.42f);
                int[] lamps = { 0x4E6B2E, 0x6D5520, GlowRed };
                for (int i = 0; i < 3; i++)
                {
                    float y = 1.22f + i * 0.53f;
                    m.Ball(lamps[i], V(0, y, 0.27f), V(0.2f, 0.2f, 0.08f));
                    m.Tube(M, Enumerable.Range(0, 7).Select(k => k * Math.PI / 6).Select(e => T(0.23f * Cos(e), y + 0.23f * Sin(e), 0.36f, 0.045f)).ToArray());
                    m.Bend = null;
                }
            }),
            new Hat("beacon", "Warning beacon", 0x4A4C4E, m =>
            {
                m.Lathe(M, (0.62f, 0.75f), (0.66f, 1.05f), (0.5f, 1.12f), (0f, 1.12f));
                m.Lathe(GlowRed, (0.46f, 1.1f), (0.46f, 1.5f), (0.4f, 1.72f), (0.22f, 1.86f), (0f, 1.9f));
                Ring(m, M, 0.48f, 1.32f, 0.045f);
            }),
            new Hat("signpost", "Station sign", 0x3F6275, m =>
            {
                Rod(m, Wood, V(0, 0.85f, 0), V(0, 1.7f, 0), 0.09f);
                Put(m, Pitch(Quarter) * Move(0, 2.1f, -0.05f), () =>
                {
                    Disc(m, M, 0.62f, 0.1f);
                    m.Lathe(Cream, (0.38f, 0.115f), (0.5f, 0.115f));
                    m.Lathe(Cream, (0f, 0.12f), (0.2f, 0.115f));
                    Ring(m, Rust, 0.62f, 0.05f, 0.06f);
                });
            }),
            new Hat("arcade", "Arcade cabinet", 0x3F4A86, m =>
            {
                m.Box(M, 0, 1.3f, -0.15f, 1.0f, 1.0f, 0.75f);
                m.Box(M, 0, 1.0f, 0.3f, 1.0f, 0.4f, 0.5f);
                m.Box(M, 0, 2.0f, -0.05f, 1.0f, 0.42f, 0.95f);
                m.Box(GlowRed, 0, 2.02f, 0.43f, 0.84f, 0.2f, 0.04f);
                m.Box(GlowBlue, 0, 1.5f, 0.22f, 0.76f, 0.5f, 0.06f);
                Both(s => { Rod(m, Dark, V(0.25f * s, 1.18f, 0.4f), V(0.25f * s, 1.36f, 0.42f), 0.025f); m.Ball(Red, 0.25f * s, 1.38f, 0.42f, 0.06f); });
            }),
            new Hat("vending", "Juice machine", 0x7A3B2A, m =>
            {
                m.Box(M, 0, 1.6f, 0, 0.95f, 1.6f, 0.75f);
                m.Box(0x7FA3AE, 0, 2.42f, 0, 1.02f, 0.14f, 0.82f);
                m.Box(GlowBlue, -0.1f, 1.8f, 0.37f, 0.56f, 0.8f, 0.05f);
                m.Box(Dark, 0, 1.05f, 0.37f, 0.6f, 0.2f, 0.05f);
                for (int i = 0; i < 4; i++) m.Box(Amber, 0.34f, 1.55f + i * 0.17f, 0.38f, 0.1f, 0.09f, 0.05f);
            }),

            // Work gear
            new Hat("miner", "Miner's helmet", 0xB08A2E, m =>
            {
                m.Lathe(M, (1.36f, -0.02f), (1.4f, 0.04f), (1.12f, 0.1f), (1.1f, 0.4f), (0.98f, 0.75f), (0.7f, 1.02f), (0.35f, 1.14f), (0f, 1.17f));
                m.Tube(M, Enumerable.Range(1, 11).Select(k => k * Math.PI / 12).Select(e => T(0, 1.14f * Sin(e) + 0.02f, 1.1f * Cos(e), 0.08f)).ToArray());
                m.Box(Dark, 0, 0.5f, 1.05f, 0.4f, 0.36f, 0.2f);
                Lens(m, Iron, Amber, 0, 0.52f, 1.22f, 0.24f);
            }),
            new Hat("hardhat", "Hard hat", 0xD6791F, m =>
            {
                m.Lathe(M, (1.25f, 0f), (1.28f, 0.06f), (1.12f, 0.1f), (1.09f, 0.45f), (0.92f, 0.83f), (0.6f, 1.05f), (0f, 1.13f));
                Peak(m, M, 0.95f, 0.5f);
                foreach (float x in new[] { -0.3f, 0f, 0.3f }) m.Tube(M, Enumerable.Range(2, 9).Select(k => k * Math.PI / 12).Select(e => T(x, (1.13f - x * x * 0.5f) * Sin(e) + 0.03f, 1.06f * Cos(e), 0.07f)).ToArray());
            }),
            new Hat("welder", "Welding mask", 0x4A5154, m =>
            {
                m.Lathe(Leather, (1.08f, 0.05f), (1.12f, 0.08f), (1.1f, 0.28f), (1.05f, 0.3f));
                Put(m, Pitch(-1.05f) * Move(0, 1.0f, 0.7f), () =>
                {
                    m.Bend = p => V(p.X, p.Y, p.Z - 0.45f * p.X * p.X);
                    m.Plate(M, 0.1f, V(-0.8f, 0.6f, 0.2f), V(-0.45f, 0.85f, 0.2f), V(0.45f, 0.85f, 0.2f), V(0.8f, 0.6f, 0.2f), V(0.75f, -0.35f, 0.2f), V(0.4f, -0.8f, 0.2f), V(-0.4f, -0.8f, 0.2f), V(-0.75f, -0.35f, 0.2f));
                    m.Box(Dark, 0, 0.3f, 0.26f, 0.85f, 0.4f, 0.08f);
                    m.Box(GlowGreen, 0, 0.3f, 0.29f, 0.68f, 0.24f, 0.08f);
                    m.Bend = null;
                });
                Both(s => m.Ball(Brass, 1.08f * s, 0.2f, 0.1f, 0.14f));
            }),
            new Hat("trench", "Trench helmet", 0x5E6338, m =>
            {
                m.Lathe(M, (1.05f, 0f), (1.62f, -0.12f), (1.66f, -0.08f), (1.12f, 0.18f), (1.02f, 0.5f), (0.78f, 0.75f), (0.4f, 0.88f), (0f, 0.92f));
                m.Lathe(Leather, (1.14f, 0.16f), (1.06f, 0.36f), (1.0f, 0.36f));
                m.Ball(Rust, V(0.7f, 0.68f, 0.45f), V(0.16f, 0.1f, 0.16f));
            }),
            new Hat("ushanka", "Winter ushanka", 0x6A5644, m =>
            {
                m.Lathe(M, (1.08f, 0f), (1.12f, 0.6f), (0.98f, 0.95f), (0f, 1.05f));
                m.Lathe(0x9A8A74, (1.08f, -0.08f), (1.26f, -0.02f), (1.3f, 0.3f), (1.2f, 0.52f), (1.08f, 0.55f));
                Both(s => m.Ball(0x9A8A74, V(1.14f * s, -0.35f, -0.05f), V(0.2f, 0.62f, 0.45f)));
                Put(m, Pitch(Quarter) * Move(0, 0.28f, 1.27f), () => { Gear(m, Brass, 0.2f, 0.08f, 8); Disc(m, Red, 0.12f, 0.07f); });
            }),
            new Hat("diver", "Diver's dome", Brass, m =>
            {
                m.Lathe(M, (1.24f, -0.05f), (1.3f, 0.04f), (1.24f, 0.14f), (1.2f, 0.5f), (1.0f, 0.95f), (0.6f, 1.25f), (0f, 1.34f));
                Around(10, (a, _) => m.Ball(Iron, 1.28f * Sin(a), 0.05f, 1.28f * Cos(a), 0.07f));
                Lens(m, Iron, GlowBlue, 0, 0.62f, 1.14f, 0.3f);
                Both(s => Put(m, Yaw(1.25f * s), () => Lens(m, Iron, GlowBlue, 0, 0.55f, 1.17f, 0.22f)));
                m.Lathe2(Iron, V(0, 1.3f, 0), (0.16f, 0f), (0.16f, 0.2f), (0f, 0.2f));
            }),

            // Scrap from the runs
            new Hat("fryingpan", "Frying pan", 0x37383B, m => Put(m, Roll(0.12f) * Move(0, 0.72f, 0), () =>
            {
                m.Lathe(M, (1.25f, -0.28f), (1.3f, -0.24f), (1.08f, 0.16f), (0f, 0.18f));
                m.Tube(M, T(1.2f, -0.12f, 0, 0.09f), T(1.8f, 0.02f, 0, 0.09f), T(2.6f, 0.06f, 0, 0.12f));
                m.Ball(Rust, V(0.3f, 0.18f, 0.35f), V(0.35f, 0.02f, 0.25f));
            })),
            new Hat("toiletseat", "Toilet seat", Cream, m => Put(m, Pitch(0.1f) * Move(0, 0.2f, 0.1f), () =>
            {
                m.Bend = p => V(p.X, p.Y, p.Z * 1.12f);
                m.Lathe(M, (1.02f, 0f), (1.1f, 0.1f), (1.35f, 0.12f), (1.55f, 0.05f), (1.52f, -0.04f), (1.05f, -0.04f), (1.02f, 0f));
                m.Bend = null;
                Both(s => m.Box(Brass, 0.32f * s, 0.05f, -1.72f, 0.2f, 0.16f, 0.2f));
            })),
            new Hat("plunger", "Plunger", 0xA23A28, m => Put(m, Roll(-0.14f), () =>
            {
                m.Lathe(M, (0.86f, 0.55f), (0.92f, 0.62f), (0.82f, 0.95f), (0.5f, 1.2f), (0.2f, 1.28f), (0.17f, 1.45f), (0f, 1.45f));
                m.Tube(Wood, T(0, 1.4f, 0, 0.09f), T(0, 3.0f, 0, 0.09f));
                m.Ball(Wood, 0, 3.0f, 0, 0.11f);
            })),
            new Hat("ducky", "Rubber ducky", 0xE3B21F, m =>
            {
                m.Ball(M, V(0, 1.3f, -0.05f), V(0.56f, 0.4f, 0.7f));
                m.Tube(M, T(0, 1.4f, -0.5f, 0.28f), T(0, 1.68f, -0.8f, 0.03f));
                m.Ball(M, 0, 1.92f, 0.28f, 0.37f);
                m.Ball(Orange, V(0, 1.86f, 0.68f), V(0.17f, 0.06f, 0.17f));
                Both(s => { m.Ball(M, V(0.5f * s, 1.36f, -0.1f), V(0.12f, 0.22f, 0.36f)); m.Ball(Dark, 0.18f * s, 2.02f, 0.58f, 0.055f); });
            }),
            new Hat("umbrella", "Torn umbrella", 0x4F5F55, m =>
            {
                Rod(m, Wood, V(0, 0.9f, 0), V(0, 2.75f, 0), 0.05f);
                for (int i = 0; i < 8; i++)
                {
                    if (i == 5) continue; // the torn panel
                    double a = i * Math.PI / 4, b = a + Math.PI / 4;
                    Vector3 Rim(double t, float r, float y) => V(r * Sin(t), y, r * Cos(t));
                    m.Plate(M, 0.03f, V(0, 2.62f, 0), Rim(a, 1.05f, 2.38f), Rim(a, 1.75f, 1.8f), Rim((a + b) / 2, 1.5f, 1.86f), Rim(b, 1.75f, 1.8f), Rim(b, 1.05f, 2.38f));
                }
                Around(8, (a, _) => m.Tube(Iron, T(0, 2.6f, 0, 0.022f), T(1.05f * Sin(a), 2.36f, 1.05f * Cos(a), 0.022f), T(1.78f * Sin(a), 1.76f, 1.78f * Cos(a), 0.022f)));
            }),
            new Hat("pail", "Rusty pail", 0x8B8E8C, m => Put(m, Roll(0.1f), () =>
            {
                m.Lathe(M, (1.2f, 0.02f), (1.24f, 0.08f), (1.18f, 0.12f), (0.92f, 1.35f), (0f, 1.35f));
                m.Lathe(Rust, (1.09f, 0.62f), (1.055f, 0.8f));
                m.Tube(Iron, Enumerable.Range(0, 9).Select(k => k * Math.PI / 8).Select(e => T(1.24f * Cos(e), 0.1f - 0.12f * Sin(e), -1.34f * Sin(e), 0.035f)).ToArray());
            })),
            new Hat("toxicdrum", "Toxic drum", Olive, m =>
            {
                m.Lathe(M, (0.8f, 0.7f), (0.8f, 1.9f), (0.7f, 1.9f), (0.7f, 1.75f));
                foreach (float y in new[] { 0.72f, 1.3f, 1.88f }) Ring(m, Iron, 0.8f, y, 0.05f);
                m.Lathe(GlowGreen, (0.72f, 1.8f), (0f, 1.84f));
                m.Tube(GlowGreen, T(0.3f, 1.86f, 0.66f, 0.1f), T(0.32f, 1.9f, 0.82f, 0.1f), T(0.33f, 1.55f, 0.86f, 0.09f), T(0.33f, 1.2f, 0.85f, 0.11f));
                m.Plate(Amber, 0.03f, V(-0.42f, 1.42f, 0.72f), V(-0.04f, 1.42f, 0.83f), V(-0.23f, 1.75f, 0.79f));
            }),
            new Hat("tire", "Old tire", 0x2F2E30, m => Put(m, Roll(-0.1f) * Move(0, 0.3f, 0), () =>
            {
                m.Lathe(M, (0.98f, -0.2f), (1.2f, -0.3f), (1.5f, -0.28f), (1.66f, -0.15f), (1.66f, 0.15f), (1.5f, 0.28f), (1.2f, 0.3f), (0.98f, 0.2f));
                Around(20, (a, _) => Put(m, Move(0, 0, 1.66f) * Yaw(a), () => m.Box(M, 0, 0, 0, 0.26f, 0.4f, 0.09f)));
            })),
            new Hat("scrapcrown", "Scrap king", Rust, m =>
            {
                m.Lathe(M, (1.03f, 0f), (1.1f, 0f), (1.1f, 0.3f), (1.03f, 0.3f), (1.03f, 0f));
                Around(9, (a, i) => Put(m, Move(0, 0, 1.07f) * Yaw(a), () =>
                {
                    if (i % 3 == 0) { Rod(m, Iron, V(0, 0.2f, 0), V(0, 0.95f, 0.08f), 0.05f); Put(m, Pitch(Quarter) * Move(0, 1.05f, 0.05f), () => Ring(m, Iron, 0.11f, 0, 0.05f)); }
                    else if (i % 3 == 1) { m.Lathe(Brass, (0.09f, 0.2f), (0.09f, 0.72f), (0.15f, 0.74f), (0.15f, 0.86f), (0f, 0.88f)); }
                    else { m.Tube(Iron, T(0, 0.2f, 0, 0.045f), T(0, 0.75f, 0.04f, 0.045f)); for (int k = -1; k <= 1; k++) Rod(m, Iron, V(k * 0.08f, 0.72f, 0.04f), V(k * 0.09f, 1.0f, 0.06f), 0.025f); }
                }));
                Lens(m, Iron, GlowRed, 0, 0.16f, 1.12f, 0.13f);
            }),
            new Hat("oldtv", "Old TV", 0x74543A, m =>
            {
                m.Box(M, 0, 1.4f, 0, 1.6f, 1.15f, 1.05f);
                m.Box(Dark, -0.17f, 1.42f, 0.52f, 1.12f, 0.92f, 0.06f);
                m.Ball(GlowBlue, V(-0.17f, 1.42f, 0.52f), V(0.48f, 0.38f, 0.1f));
                foreach (float y in new[] { 1.68f, 1.4f }) Put(m, Pitch(Quarter) * Move(0.6f, y, 0.52f), () => Disc(m, Brass, 0.1f, 0.08f));
                Both(s => { Rod(m, Iron, V(0, 1.96f, -0.1f), V(0.6f * s, 2.75f, -0.15f), 0.025f); m.Ball(Iron, 0.6f * s, 2.75f, -0.15f, 0.06f); });
            }),
            new Hat("boombox", "Boombox", 0x4C5157, m =>
            {
                m.Box(M, 0, 1.3f, 0, 1.9f, 0.9f, 0.5f);
                Both(s => Lens(m, Iron, Dark, 0.6f * s, 1.24f, 0.26f, 0.24f));
                m.Box(Orange, 0, 1.18f, 0.25f, 0.5f, 0.34f, 0.05f);
                m.Box(Amber, 0, 1.56f, 0.25f, 1.5f, 0.12f, 0.05f);
                m.Tube(Iron, T(-0.8f, 1.7f, 0, 0.05f), T(-0.75f, 2.0f, 0, 0.05f), T(0.75f, 2.0f, 0, 0.05f), T(0.8f, 1.7f, 0, 0.05f));
                Rod(m, Iron, V(0.85f, 1.7f, -0.15f), V(1.25f, 2.55f, -0.2f), 0.02f);
            }),
            new Hat("cuckoo", "Cuckoo clock", 0x6E4A2C, m =>
            {
                m.Box(M, 0, 1.4f, 0, 1.0f, 1.0f, 0.6f);
                Both(s => Put(m, Roll(0.75f * -s) * Move(0.33f * s, 2.08f, 0.03f), () => m.Box(Rust, 0, 0, 0, 0.98f, 0.12f, 0.82f)));
                m.Plate(M, 0.58f, V(-0.5f, 1.88f, 0), V(0.5f, 1.88f, 0), V(0, 2.3f, 0));
                Put(m, Pitch(Quarter) * Move(0, 1.38f, 0.29f), () => { Disc(m, Cream, 0.36f, 0.05f); Ring(m, Brass, 0.36f, 0.04f, 0.045f); });
                Rod(m, Dark, V(0, 1.38f, 0.36f), V(0, 1.63f, 0.36f), 0.025f);
                Rod(m, Dark, V(0, 1.38f, 0.36f), V(0.16f, 1.3f, 0.36f), 0.025f);
                Rod(m, Brass, V(0, 1.98f, 0.25f), V(0, 1.98f, 0.62f), 0.03f);
                m.Ball(Dark, 0, 2.03f, 0.68f, 0.13f);
                m.Tube(Orange, T(0, 2.03f, 0.78f, 0.045f), T(0, 2.0f, 0.93f, 0.003f));
            }),
            new Hat("discoball", "Disco ball", 0xA9B4BC, m =>
            {
                Rod(m, Iron, V(0, 0.9f, 0), V(0, 1.2f, 0), 0.06f);
                for (int row = 0; row < 9; row++)
                {
                    double up = (row - 4) * 0.36;
                    int count = Math.Max(5, (int)(16 * Math.Cos(up)));
                    Around(count, (a, i) => Put(m, Move(0, 0, 0.62f) * Pitch((float)-up) * Yaw(a) * Move(0, 1.78f, 0),
                        () => m.Box((i * 7 + row * 3) % 11 == 0 ? Amber : (i * 5 + row) % 13 == 0 ? GlowBlue : M, 0, 0, 0, 0.21f, 0.2f, 0.05f)));
                }
                m.Ball(Dark, 0, 1.78f, 0, 0.6f);
            }),
            new Hat("timebomb", "Defective bomb", 0xA8402C, m =>
            {
                for (int i = -1; i <= 1; i++) Put(m, Roll(Quarter) * Move(0.62f, 1.05f + (i == 0 ? 0.28f : 0), i * 0.3f), () => Disc(m, M, 0.17f, 1.24f));
                foreach (float x in new[] { -0.38f, 0.38f }) m.Box(Dark, x, 1.12f, 0, 0.1f, 0.6f, 0.95f);
                m.Box(Dark, 0, 1.28f, 0.4f, 0.56f, 0.32f, 0.18f);
                m.Box(GlowRed, 0, 1.28f, 0.48f, 0.42f, 0.18f, 0.05f);
                m.Tube(Brass, T(-0.62f, 1.3f, 0, 0.025f), T(-0.8f, 1.7f, 0.1f, 0.025f), T(-0.3f, 1.75f, 0.3f, 0.025f), T(-0.15f, 1.44f, 0.4f, 0.025f));
            }),
            new Hat("crowbar", "Crowbar accident", Red, m => Put(m, Roll(0.28f) * Move(0, 0.45f, 0.1f), () =>
            {
                m.Tube(M, T(-2.1f, -0.05f, 0, 0.09f), T(-1.5f, 0, 0, 0.09f), T(1.6f, 0, 0, 0.09f), T(1.95f, 0.1f, 0, 0.09f), T(2.05f, 0.42f, 0, 0.09f), T(1.8f, 0.62f, 0, 0.05f));
                Both(s => Put(m, Roll(Quarter) * Move(1.08f * s, 0, 0), () => Ring(m, Dark, 0.14f, 0, 0.06f)));
            })),
            new Hat("deadbattery", "Dead battery", 0x34373A, m =>
            {
                m.Box(M, 0, 1.2f, 0, 1.5f, 0.8f, 0.85f);
                m.Box(Orange, 0, 1.62f, 0, 1.54f, 0.12f, 0.89f);
                Both(s => m.Lathe2(s > 0 ? Red : Iron, V(0.5f * s, 1.66f, 0), (0.13f, 0f), (0.11f, 0.2f), (0f, 0.2f)));
                m.Tube(GlowBlue, T(-0.5f, 1.88f, 0, 0.03f), T(-0.3f, 2.15f, 0.08f, 0.03f), T(-0.12f, 1.98f, -0.06f, 0.03f), T(0.1f, 2.22f, 0.05f, 0.03f), T(0.28f, 2.02f, -0.05f, 0.03f), T(0.5f, 1.88f, 0, 0.03f));
            }),
            new Hat("billybass", "Singing bass", 0x5B7350, m =>
            {
                m.Box(Wood, 0, 0.98f, 0, 1.9f, 0.14f, 0.8f);
                m.Tube(M, T(-0.95f, 1.25f, 0, 0.1f), T(-0.5f, 1.35f, 0, 0.27f), T(0.05f, 1.42f, 0, 0.36f), T(0.5f, 1.55f, 0.12f, 0.32f), T(0.82f, 1.7f, 0.3f, 0.2f));
                m.Plate(M, 0.06f, V(-0.85f, 1.25f, 0), V(-1.4f, 1.62f, 0), V(-1.22f, 1.25f, 0), V(-1.4f, 0.98f, 0));
                m.Plate(M, 0.05f, V(-0.3f, 1.6f, 0), V(-0.15f, 2.0f, 0), V(0.35f, 1.75f, 0));
                Put(m, Pitch(Quarter) * Yaw(1.0f) * Move(0.88f, 1.72f, 0.34f), () => { Ring(m, 0xC98A7A, 0.17f, 0.02f, 0.05f); Disc(m, 0x3A1512, 0.15f, 0.02f); });
                Both(s => { m.Ball(Cream, 0.56f - 0.1f * s, 1.76f, 0.2f + 0.2f * s, 0.1f); m.Ball(Dark, 0.58f - 0.1f * s, 1.78f, 0.22f + 0.27f * s, 0.055f); });
            }),
            new Hat("cardboard", "Cardboard box", 0x9C7448, m => Put(m, Yaw(0.12f), () =>
            {
                m.Box(M, 0, 0.72f, 0, 2.1f, 1.35f, 2.1f);
                m.Box(0xC2AA7C, 0, 1.4f, 0, 0.3f, 0.03f, 2.13f);
                Both(s => Put(m, Roll(-0.5f * s) * Move(1.05f * s, 0.05f, 0), () => m.Box(M, 0.3f * s, 0, 0, 0.6f, 0.05f, 2.05f)));
                Both(s => m.Box(Dark, 0.42f * s, 0.85f, 1.04f, 0.3f, 0.3f, 0.05f));
                m.Box(Dark, 0, 0.42f, 1.04f, 0.8f, 0.1f, 0.05f);
            })),
            new Hat("paintcan", "Spilled paint", 0xC2417A, m => Put(m, Roll(0.08f), () =>
            {
                m.Lathe(Iron, (0.72f, 0.95f), (0.7f, 1.9f), (0f, 1.9f));
                Ring(m, 0x8C9296, 0.72f, 0.98f, 0.05f);
                Ring(m, 0x8C9296, 0.7f, 1.88f, 0.045f);
                m.Lathe(M, (1.12f, 0.05f), (1.1f, 0.45f), (0.95f, 0.8f), (0.7f, 1.02f), (0f, 1.05f));
                Around(9, (a, i) => m.Tube(M, T(1.09f * Sin(a), 0.25f, 1.09f * Cos(a), 0.15f), T(1.13f * Sin(a), -0.1f - 0.09f * (i * 5 % 4), 1.13f * Cos(a), 0.13f), T(1.13f * Sin(a), -0.2f - 0.1f * (i * 5 % 4), 1.13f * Cos(a), 0.04f)));
            })),
            new Hat("stovepipe", "Smokestack", 0x45474A, m =>
            {
                m.Lathe(M, (1.2f, 0.12f), (1.22f, 0.2f), (0.55f, 0.75f), (0.5f, 1.7f), (0.62f, 1.72f), (0.62f, 1.86f), (0.45f, 1.86f));
                m.Lathe(Rust, (0.54f, 1.05f), (0.53f, 1.2f));
                m.Lathe(M, (0.85f, 2.05f), (0.5f, 2.25f), (0f, 2.35f));
                Around(4, (a, _) => Rod(m, M, V(0.5f * Sin(a), 1.8f, 0.5f * Cos(a)), V(0.55f * Sin(a), 2.12f, 0.55f * Cos(a)), 0.03f));
                m.Lathe(GlowRed, (0.44f, 1.8f), (0f, 1.84f));
            }),
            new Hat("valve", "Pipe and valve", 0xA23A28, m =>
            {
                m.Lathe(Iron, (0.6f, 0.75f), (0.62f, 0.95f), (0.3f, 0.98f), (0.28f, 1.45f), (0.42f, 1.47f), (0.42f, 1.6f), (0f, 1.62f));
                Both(s => { m.Tube(Iron, T(0, 1.22f, 0, 0.2f), T(0.55f * s, 1.22f, 0, 0.2f), T(0.95f * s, 1.05f, 0, 0.2f), T(1.12f * s, 0.6f, 0, 0.2f)); Put(m, Roll(Quarter) * Move(0.55f * s, 1.22f, 0), () => Ring(m, Rust, 0.22f, 0, 0.07f)); });
                Rod(m, Brass, V(0, 1.6f, 0), V(0, 1.95f, 0), 0.06f);
                Put(m, Move(0, 1.95f, 0), () => { Ring(m, M, 0.5f, 0, 0.08f); for (int i = 0; i < 3; i++) { double a = i * Math.PI / 3; Rod(m, M, V(0.5f * Sin(a), 0, 0.5f * Cos(a)), V(-0.5f * Sin(a), 0, -0.5f * Cos(a)), 0.05f); } });
            }),
            new Hat("satdish", "Satellite dish", 0xC9C2B0, m =>
            {
                Rod(m, Iron, V(0, 0.9f, -0.1f), V(0, 1.6f, -0.1f), 0.08f);
                Put(m, Pitch(0.95f) * Yaw(0.35f) * Move(0, 1.75f, 0), () =>
                {
                    m.Lathe(M, (0f, 0f), (0.45f, 0.06f), (0.85f, 0.25f), (1.1f, 0.48f));
                    Around(3, (a, _) => Rod(m, Iron, V(0.8f * Sin(a), 0.25f, 0.8f * Cos(a)), V(0, 0.95f, 0), 0.025f));
                    m.Ball(GlowRed, 0, 0.95f, 0, 0.1f);
                });
            }),
            new Hat("lampshade", "Lampshade", 0xB98F4C, m =>
            {
                m.Lathe(M, (1.45f, -0.05f), (0.78f, 1.35f));
                m.Lathe(Rust, (1.47f, -0.07f), (1.39f, 0.09f));
                m.Lathe(Rust, (0.82f, 1.27f), (0.77f, 1.39f));
                Around(20, (a, _) => Rod(m, Brass, V(1.45f * Sin(a), -0.05f, 1.45f * Cos(a)), V(1.45f * Sin(a), -0.24f, 1.45f * Cos(a)), 0.03f));
                m.Lathe(Amber, (0.74f, 1.3f), (0f, 1.34f));
            }),
            new Hat("fan", "Whirling fan", 0x6F8C90, m =>
            {
                m.Lathe(Iron, (0.5f, 0.85f), (0.42f, 1.0f), (0.08f, 1.05f), (0.08f, 1.4f));
                Put(m, Pitch(Quarter) * Move(0, 1.95f, 0), () =>
                {
                    foreach (float y in new[] { -0.16f, 0.2f }) { Ring(m, Iron, 0.72f, y, 0.035f); Ring(m, Iron, 0.4f, y, 0.02f); }
                    Around(12, (a, _) => m.Tube(Iron, T(0.72f * Sin(a), -0.16f, 0.72f * Cos(a), 0.02f), T(0.78f * Sin(a), 0.02f, 0.78f * Cos(a), 0.02f), T(0.72f * Sin(a), 0.2f, 0.72f * Cos(a), 0.02f), T(0.1f * Sin(a), 0.24f, 0.1f * Cos(a), 0.02f)));
                    Around(4, (a, _) => Put(m, Roll(0.45f) * Move(0, 0.02f, 0.34f) * Yaw(a), () => m.Ball(M, V(0, 0, 0), V(0.2f, 0.03f, 0.3f))));
                    m.Ball(Orange, 0, 0.1f, 0, 0.14f);
                });
            }),

            // Crows, curses and mimics
            new Hat("crow", "Perched crow", 0x2A2B33, m =>
            {
                m.Tube(M, T(0, 1.42f, -1.0f, 0.06f), T(0, 1.4f, -0.55f, 0.24f), T(0, 1.42f, -0.1f, 0.38f), T(0, 1.65f, 0.25f, 0.33f), T(0, 1.95f, 0.42f, 0.25f));
                m.Ball(M, 0, 2.05f, 0.45f, 0.29f);
                m.Tube(0x6B6F78, T(0, 2.03f, 0.68f, 0.12f), T(0, 1.98f, 0.95f, 0.07f), T(0, 1.88f, 1.15f, 0.005f));
                Both(s =>
                {
                    m.Ball(Amber, 0.2f * s, 2.12f, 0.62f, 0.09f);
                    m.Ball(M, V(0.34f * s, 1.45f, -0.25f), V(0.1f, 0.26f, 0.62f));
                    m.Tube(Orange, T(0.15f * s, 1.15f, 0.08f, 0.04f), T(0.15f * s, 0.98f, 0.1f, 0.04f), T(0.17f * s, 0.95f, 0.34f, 0.03f));
                });
            }),
            new Hat("nest", "Crow's nest", 0x6B4D31, m =>
            {
                for (int i = 0; i < 34; i++)
                {
                    float a = i * 2.4f, y = 0.42f + 0.5f * (i % 7) / 7f, r = 0.95f + 0.13f * (i % 5) / 5f;
                    Rod(m, i % 6 == 0 ? Iron : M, V(r * Sin(a), y, r * Cos(a)), V(r * Sin(a + 1.05f), y + 0.12f * (i % 3 - 1), r * Cos(a + 1.05f)), 0.055f);
                }
                m.Lathe(0x4E3723, (1.0f, 0.55f), (0.6f, 0.95f), (0f, 1.0f));
                m.Ball(0x8FA8A0, V(0.25f, 1.15f, 0.2f), V(0.2f, 0.27f, 0.2f));
                m.Ball(0x8FA8A0, V(-0.28f, 1.13f, 0.12f), V(0.2f, 0.27f, 0.2f));
                m.Ball(Amber, V(0f, 1.14f, -0.25f), V(0.2f, 0.27f, 0.2f));
            }),
            new Hat("feathers", "Feather crest", 0x35384A, m =>
            {
                m.Lathe(Leather, (1.08f, 0.05f), (1.12f, 0.08f), (1.1f, 0.26f), (1.05f, 0.28f));
                for (int i = 0; i < 7; i++)
                {
                    float a = (i - 3) * 0.36f;
                    Put(m, Pitch(-0.25f) * Roll(-a) * Move(0.55f * Sin(a), 0.55f, -0.35f), () =>
                    {
                        float tall = 1.0f - 0.07f * Math.Abs(i - 3);
                        m.Ball(i % 2 == 0 ? M : Orange, V(0, tall * 0.9f, 0), V(0.17f, 0.75f * tall, 0.03f));
                        Rod(m, Bone, V(0, 0, 0), V(0, 1.55f * tall, 0), 0.025f);
                    });
                }
                Lens(m, Iron, Amber, 0, 0.17f, 1.08f, 0.15f);
            }),
            new Hat("skull", "Crow skull", Bone, m =>
            {
                m.Ball(M, V(0, 0.72f, -0.05f), V(1.0f, 0.75f, 1.05f));
                m.Tube(M, T(0, 0.72f, 0.75f, 0.48f), T(0, 0.68f, 1.3f, 0.3f), T(0, 0.55f, 1.85f, 0.15f), T(0, 0.3f, 2.15f, 0.01f));
                Both(s => { m.Ball(Dark, V(0.62f * s, 0.86f, 0.62f), V(0.27f, 0.26f, 0.25f)); m.Ball(GlowRed, 0.72f * s, 0.88f, 0.8f, 0.09f); m.Ball(Dark, V(0.2f * s, 0.86f, 1.25f), V(0.05f, 0.05f, 0.14f)); });
                m.Tube(0x7A6B52, T(0.15f, 1.46f, -0.2f, 0.02f), T(0.28f, 1.42f, 0.1f, 0.02f), T(0.12f, 1.38f, 0.3f, 0.02f), T(0.25f, 1.27f, 0.52f, 0.02f));
            }),
            new Hat("maw", "Mimic maw", 0x6A3B2E, m =>
            {
                m.Box(M, 0, 0.45f, -0.05f, 1.9f, 0.5f, 1.8f);
                foreach (float x in new[] { -0.7f, 0.7f }) m.Box(Brass, x, 0.45f, -0.05f, 0.18f, 0.54f, 1.86f);
                m.Box(0x7C2F38, 0, 0.72f, -0.05f, 1.7f, 0.06f, 1.6f);
                Put(m, Move(0, 0, 0.9f) * Pitch(-0.62f) * Move(0, 0.75f, -0.95f), () =>
                {
                    m.Bend = p => p.Y > 0.3f ? V(p.X, 0.3f + (p.Y - 0.3f) * (1 - p.Z * p.Z * 0.5f), p.Z) : p;
                    m.Box(M, 0, 0.3f, 0, 1.9f, 0.42f, 1.8f);
                    m.Bend = null;
                    foreach (float x in new[] { -0.7f, 0.7f }) m.Box(Brass, x, 0.31f, 0, 0.18f, 0.46f, 1.86f);
                    for (int i = 0; i < 7; i++) m.Tube(Bone, T((i - 3) * 0.27f, 0.12f, 0.82f, 0.11f), T((i - 3) * 0.27f, -0.24f, 0.84f, 0.002f));
                    Both(s => m.Ball(Amber, V(0.38f * s, 0.36f, 0.9f), V(0.15f, 0.12f, 0.06f)));
                });
                for (int i = 0; i < 6; i++) m.Tube(Bone, T((i - 2.5f) * 0.28f, 0.68f, 0.78f, 0.1f), T((i - 2.5f) * 0.28f, 0.98f, 0.8f, 0.002f));
                m.Bend = p => V(p.X * 1.9f, p.Y, p.Z);
                m.Tube(0xB5485A, T(0.1f, 0.78f, 0.1f, 0.13f), T(0.1f, 0.86f, 0.7f, 0.13f), T(0.12f, 0.72f, 1.15f, 0.12f), T(0.14f, 0.3f, 1.28f, 0.06f));
                m.Bend = null;
            }),
            new Hat("eyestalk", "Watching eye", 0x7A4A5C, m =>
            {
                m.Tube(M, T(0, 0.7f, -0.1f, 0.5f), T(0, 1.1f, -0.15f, 0.25f), T(0.12f, 1.5f, -0.1f, 0.17f), T(0, 1.85f, 0, 0.2f));
                m.Ball(Bone, 0, 2.2f, 0.05f, 0.47f);
                m.Ball(Amber, V(0, 2.2f, 0.42f), V(0.26f, 0.26f, 0.12f));
                m.Ball(0x0A0808, V(0, 2.2f, 0.52f), V(0.07f, 0.2f, 0.05f));
                Put(m, Pitch(-0.5f) * Move(0, 2.2f, 0.05f), () => m.Lathe(M, Dome(0.52f, 0.52f, 0.04f)));
                Around(5, (a, i) => m.Tube(M, T(0.4f * Sin(a), 0.85f, 0.4f * Cos(a), 0.14f), T(0.9f * Sin(a), 0.72f, 0.9f * Cos(a), 0.1f), T(1.15f * Sin(a + 0.2f), 0.35f, 1.15f * Cos(a + 0.2f), 0.02f)));
            }),
            new Hat("tentacles", "Something inside", 0x5D3B57, m =>
            {
                m.Lathe(M, Dome(1.02f, 1.0f, 0f));
                Around(7, (a, i) =>
                {
                    float reach = i % 2 == 0 ? 1.45f : 1.15f, top = i % 2 == 0 ? 1.95f : 1.45f, twist = i % 2 == 0 ? 0.5f : -0.4f;
                    m.Tube(M, T(0.55f * Sin(a), 0.7f, 0.55f * Cos(a), 0.27f), T(0.95f * Sin(a), 1.2f, 0.95f * Cos(a), 0.2f), T(reach * Sin(a + twist * 0.5f), top, reach * Cos(a + twist * 0.5f), 0.13f), T(0.95f * Sin(a + twist), top + 0.22f, 0.95f * Cos(a + twist), 0.02f));
                    m.Ball(0xC98A9A, 1.1f * Sin(a), 1.17f, 1.1f * Cos(a), 0.08f);
                });
                foreach (var e in new[] { V(0.3f, 0.75f, 0.68f), V(-0.35f, 0.6f, 0.76f), V(0.02f, 0.98f, 0.4f) }) m.Ball(Amber, e.X, e.Y, e.Z, 0.12f);
            }),
            new Hat("candles", "Ritual candles", Bone, m =>
            {
                m.Lathe(M, (1.12f, 0.12f), (1.08f, 0.5f), (0.85f, 0.85f), (0.4f, 1.02f), (0f, 1.05f));
                (float x, float z, float top, float r)[] sticks = { (0, 0, 2.0f, 0.2f), (0.48f, 0.2f, 1.6f, 0.17f), (-0.45f, 0.28f, 1.75f, 0.17f), (0.25f, -0.5f, 1.8f, 0.16f), (-0.4f, -0.4f, 1.45f, 0.18f) };
                foreach (var c in sticks) { m.Tube(M, T(c.x, 0.7f, c.z, c.r * 1.25f), T(c.x, 1.1f, c.z, c.r), T(c.x, c.top, c.z, c.r)); m.Ball(M, V(c.x, c.top, c.z), V(c.r, 0.05f, c.r)); Flame(m, c.x, c.top, c.z, 1.1f); }
                Around(8, (a, i) => m.Tube(M, T(1.06f * Sin(a), 0.4f, 1.06f * Cos(a), 0.12f), T(1.13f * Sin(a), 0.02f - 0.07f * (i % 3), 1.13f * Cos(a), 0.09f)));
            }),
            new Hat("raincloud", "Acid raincloud", 0x6B7470, m =>
            {
                (float x, float y, float z, float r)[] puffs = { (0, 2.1f, 0, 0.55f), (0.6f, 2.0f, 0.05f, 0.42f), (-0.62f, 2.02f, 0, 0.44f), (0.25f, 2.3f, -0.1f, 0.4f), (-0.3f, 2.32f, 0.05f, 0.38f), (1.0f, 1.92f, 0, 0.27f), (-1.02f, 1.94f, 0, 0.27f), (0.1f, 1.98f, 0.38f, 0.36f), (-0.1f, 1.98f, -0.4f, 0.36f) };
                foreach (var p in puffs) m.Ball(M, p.x, p.y, p.z, p.r);
                for (int i = 0; i < 9; i++) { float x = (i - 4) * 0.23f, y = 1.45f - 0.17f * (i * 5 % 4), z = 0.3f * Sin(i * 2.1f); m.Ball(GlowGreen, x, y, z, 0.055f); m.Tube(GlowGreen, T(x, y + 0.02f, z, 0.045f), T(x, y + 0.18f, z, 0.002f)); }
            }),
            new Hat("antlers", "Wired antlers", 0x9A7D57, m =>
            {
                Band(m);
                Both(s =>
                {
                    m.Tube(M, T(0.45f * s, 0.85f, 0, 0.13f), T(0.85f * s, 1.35f, -0.1f, 0.11f), T(1.25f * s, 1.75f, 0, 0.09f), T(1.35f * s, 2.35f, 0.15f, 0.02f));
                    m.Tube(M, T(0.8f * s, 1.3f, -0.1f, 0.09f), T(0.72f * s, 1.75f, 0.1f, 0.07f), T(0.78f * s, 2.1f, 0.2f, 0.015f));
                    m.Tube(M, T(1.2f * s, 1.7f, 0, 0.08f), T(1.65f * s, 1.95f, 0.05f, 0.05f), T(1.85f * s, 2.2f, 0.1f, 0.012f));
                });
                m.Tube(Dark, T(-1.3f, 2.0f, 0.05f, 0.02f), T(-0.7f, 1.5f, 0.15f, 0.02f), T(0, 1.4f, 0.2f, 0.02f), T(0.7f, 1.5f, 0.15f, 0.02f), T(1.3f, 2.0f, 0.05f, 0.02f));
                int[] bulbs = { Amber, GlowRed, GlowGreen, Amber, GlowBlue };
                for (int i = 0; i < 5; i++) { float x = (i - 2) * 0.45f; m.Ball(bulbs[i], x, 1.32f + 0.28f * x * x, 0.17f, 0.085f); }
            }),
            new Hat("jester", "Cursed jester", 0x7A2F4A, m =>
            {
                m.Lathe(M, Dome(1.08f, 0.95f, 0f));
                m.Tube(M, T(0.35f, 0.6f, 0, 0.6f), T(1.0f, 1.25f, 0, 0.4f), T(1.6f, 1.15f, 0, 0.2f), T(1.8f, 0.65f, 0, 0.05f));
                m.Tube(Olive, T(-0.35f, 0.6f, 0, 0.6f), T(-1.0f, 1.25f, 0, 0.4f), T(-1.6f, 1.15f, 0, 0.2f), T(-1.8f, 0.65f, 0, 0.05f));
                m.Tube(Orange, T(0, 0.65f, 0.1f, 0.55f), T(0, 1.4f, 0.05f, 0.38f), T(0, 1.8f, 0.5f, 0.18f), T(0, 1.65f, 0.95f, 0.05f));
                foreach (var b in new[] { V(1.81f, 0.55f, 0), V(-1.81f, 0.55f, 0), V(0, 1.55f, 1.0f) }) m.Ball(Brass, b.X, b.Y, b.Z, 0.15f);
                m.Lathe(Dark, (1.08f, -0.05f), (1.14f, -0.03f), (1.14f, 0.16f), (1.05f, 0.18f));
            }),
            new Hat("tricorn", "Ghost captain", 0x3B3540, m =>
            {
                m.Bend = p => { double a = Math.Atan2(p.X, p.Z); float r = V(p.X, 0, p.Z).Length(); float lift = Math.Max(0, r - 1.05f); float k = 1f - 0.32f * lift * (1f - Cos(a * 3)) / 2f; return V(p.X * k, p.Y + lift * (0.25f + 0.75f * (1f - Cos(a * 3)) / 2f), p.Z * k); };
                m.Lathe(M, (1.0f, 0f), (1.3f, 0f), (1.6f, 0f), (1.95f, 0f), (2.0f, 0.04f), (1.95f, 0.08f), (1.6f, 0.08f), (1.3f, 0.08f), (1.07f, 0.08f));
                m.Bend = null;
                m.Lathe(M, Dome(1.07f, 0.95f, 0.05f));
                m.Ball(Bone, V(0, 0.5f, 1.22f), V(0.2f, 0.2f, 0.08f));
                m.Box(Bone, 0, 0.32f, 1.22f, 0.2f, 0.14f, 0.1f);
                Both(s => m.Ball(GlowGreen, 0.08f * s, 0.5f, 1.3f, 0.05f));
            }),
            new Hat("teddy", "Clingy teddy", 0x8A6238, m =>
            {
                m.Ball(M, V(0, 1.25f, 0), V(0.42f, 0.42f, 0.36f));
                m.Ball(M, 0, 1.88f, 0.05f, 0.37f);
                m.Ball(0xC2A274, V(0, 1.79f, 0.36f), V(0.17f, 0.13f, 0.12f));
                m.Ball(Dark, 0, 1.84f, 0.47f, 0.05f);
                m.Ball(Dark, 0.14f, 1.98f, 0.36f, 0.055f);
                m.Ball(Amber, -0.14f, 1.98f, 0.35f, 0.07f);
                Both(s => { m.Ball(M, 0.28f * s, 2.18f, 0, 0.14f); m.Tube(M, T(0.35f * s, 1.42f, 0.1f, 0.13f), T(0.6f * s, 1.2f, 0.35f, 0.12f), T(0.62f * s, 0.95f, 0.6f, 0.12f)); m.Tube(M, T(0.2f * s, 1.05f, 0.2f, 0.16f), T(0.32f * s, 0.95f, 0.6f, 0.15f), T(0.34f * s, 0.98f, 0.75f, 0.13f)); });
                m.Box(Red, 0, 1.55f, 0.3f, 0.32f, 0.12f, 0.08f);
            }),
        };
    }
}

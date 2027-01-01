using System;
using System.Collections.Generic;

namespace MimesisColors
{
    public static class Palette
    {
        public const int Columns = 12;

        /// <summary>Six shades of twelve hues, then a row of grays and a row of extras.</summary>
        public static readonly int[] Colors = Build();

        private static int[] Build()
        {
            var list = new List<int>();
            (float s, float v)[] shades = { (0.30f, 1f), (0.60f, 1f), (0.95f, 1f), (0.85f, 0.75f), (0.80f, 0.50f), (0.45f, 0.62f) };
            foreach (var (s, v) in shades)
                for (int h = 0; h < Columns; h++) list.Add(Hsv(h * 30f, s, v));
            for (int i = 0; i < Columns; i++) { int g = 255 - i * 20; list.Add(g << 16 | g << 8 | g); }
            // skin, wood, leather, gold, brass, olive, khaki, mint, navy, plum, wine, rust
            list.AddRange(new[] { 0xF1C27D, 0xA9713D, 0x5C3A21, 0xE6B422, 0xB08D57, 0x6B7336, 0xC3B091, 0x9FE8C5, 0x14213D, 0x5B2A5E, 0x6E1423, 0xB7410E });
            return list.ToArray();
        }

        public static int Hsv(float h, float s, float v)
        {
            int Channel(float n)
            {
                float k = (n + h / 60f) % 6f;
                return (int)Math.Round(255f * (v - v * s * Math.Max(0f, Math.Min(Math.Min(k, 4f - k), 1f))));
            }
            return Channel(5) << 16 | Channel(3) << 8 | Channel(1);
        }
    }
}

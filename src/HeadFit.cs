using System;
using System.Collections.Generic;
using System.Numerics;

namespace MimesisColors
{
    /// <summary>Where a hat goes: the height of its band, how wide the head is there, and how far the head reaches front to back.</summary>
    public readonly struct HeadFit
    {
        /// <summary>How far the band sits below the top of the head, in head radiuses.</summary>
        public const float Depth = 0.62f;

        public readonly float Band, Radius, Forward, Length;
        private HeadFit(float band, float radius, float forward, float length) { Band = band; Radius = radius; Forward = forward; Length = length; }

        /// <summary>Measures the body's own points. The head joint is at zero, y is up, +z is the face.</summary>
        public static HeadFit? Measure(IEnumerable<Vector3> body)
        {
            var points = new List<Vector3>();
            foreach (Vector3 p in body) if (p.Y > 0f) points.Add(p);
            if (points.Count < 12) return null;
            float top = 0f;
            foreach (Vector3 p in points) top = Math.Max(top, p.Y);

            // Going down from the top, the head gets wider. The band goes where the way down is Depth times the half width,
            // which on the crew's hoods is just above the goggles. Models have few points, so follow the outline between them.
            var narrow = new List<Vector2>();
            var wideEnough = new List<Vector2>(); // both as (way down, half width)
            foreach (Vector3 p in points)
            {
                var q = new Vector2(top - p.Y, Math.Abs(p.X));
                (q.Y * Depth > q.X ? wideEnough : narrow).Add(q);
            }
            float down = 0f;
            foreach (Vector2 a in wideEnough)
                foreach (Vector2 b in narrow)
                {
                    float above = a.Y * Depth - a.X, below = b.X - b.Y * Depth;
                    if (b.X > a.X && above + below > 0f) down = Math.Max(down, a.X + (b.X - a.X) * above / (above + below));
                }
            float wide = down / Depth;
            if (!(wide > top * 0.1f) || wide > top * 1.5f) return null;

            // The beak and goggles are below the band, so this only sees the hood.
            float front = float.MinValue, back = float.MaxValue, side = 0f;
            foreach (Vector3 p in points)
            {
                if (top - p.Y > down) continue;
                front = Math.Max(front, p.Z);
                back = Math.Min(back, p.Z);
                side = Math.Max(side, Math.Abs(p.X));
            }
            if (!(side > 0f)) return null;
            float length = Math.Max(0.9f, Math.Min(1.3f, (front - back) / 2f / side));
            return new HeadFit(top - down, wide, (front + back) / 2f, length);
        }

        /// <summary>A guess for when only the size of the body is known.</summary>
        public static HeadFit? Guess(float top, float height)
        {
            if (!(height > 0f) || top < height * 0.03f) return null;
            float radius = Math.Max(height * 0.035f, Math.Min(height * 0.13f, top * 0.45f));
            return new HeadFit(top - radius * Depth, radius, radius * 0.1f, 1.1f);
        }
    }
}

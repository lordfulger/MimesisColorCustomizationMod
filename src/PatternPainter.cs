using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;

namespace MimesisColors
{
    /// <summary>The triangles that use one texture. Positions are fractions of body height, see <see cref="Pattern"/>.</summary>
    public sealed class BodyShape
    {
        public Vector3[] Positions = Array.Empty<Vector3>();
        public Vector2[] Uvs = Array.Empty<Vector2>();
        public int[] Triangles = Array.Empty<int>();
    }

    /// <summary>One texture, ready to be colored: which piece of the outfit each pixel is, and its painted light and shade.</summary>
    public sealed class PaintBase
    {
        public readonly int Width, Height;
        public readonly byte[] Original, Gray, Pieces;

        public PaintBase(byte[] rgba, int width, int height, byte[]? pieces)
        {
            Width = width;
            Height = height;
            Original = rgba;
            Pieces = pieces ?? new byte[width * height];
            if (pieces == null) Array.Fill(Pieces, (byte)Piece.None); // all of it is just "outfit"
            Gray = PatternPainter.Grayscale(rgba, Pieces);
        }
    }

    /// <summary>Paints a pattern into a texture so that it runs over the body in 3D instead of following texture seams.</summary>
    public static class PatternPainter
    {
        /// <summary>Pattern strength per pixel. Without a shape the pattern is laid flat over the texture.</summary>
        public static byte[] Mask(Pattern pattern, BodyShape? shape, int width, int height, int workers = 1) =>
            Fill(shape, width, height, workers, (p, normal) => ToByte(pattern.At(p, normal)));

        private static byte[] Fill(BodyShape? shape, int width, int height, int workers, Func<Vector3, Vector3, byte> at)
        {
            var mask = new byte[width * height];
            workers = Math.Max(1, Math.Min(workers, height));
            // Workers share out thin bands of rows, because most of the painting may be in one corner of the texture.
            int bands = workers == 1 ? 1 : Math.Min(height, workers * 4);
            var inside = new bool[mask.Length];
            if (workers == 1) Paint(at, shape, width, height, 0, height, mask, inside);
            else Parallel.For(0, bands, new ParallelOptions { MaxDegreeOfParallelism = workers },
                i => Paint(at, shape, width, height, height * i / bands, height * (i + 1) / bands, mask, inside));
            return mask;
        }

        private static void Paint(Func<Vector3, Vector3, byte> value, BodyShape? shape, int width, int height, int from, int to, byte[] mask, bool[] inside)
        {
            if (shape == null)
            {
                for (int y = from; y < to; y++)
                    for (int x = 0; x < width; x++)
                        mask[y * width + x] = value(new Vector3((x + 0.5f) / width - 0.5f, (y + 0.5f) / height, 0.1f), Vector3.UnitZ);
                return;
            }

            // Triangles are painted slightly too large, so that no seam shows between them. Real area always wins over that margin.
            const float margin = 2.5f;
            for (int i = 0; i + 2 < shape.Triangles.Length; i += 3)
            {
                int ia = shape.Triangles[i], ib = shape.Triangles[i + 1], ic = shape.Triangles[i + 2];
                Vector2 a = shape.Uvs[ia], b = shape.Uvs[ib], c = shape.Uvs[ic];
                var tile = new Vector2((float)Math.Floor((a.X + b.X + c.X) / 3), (float)Math.Floor((a.Y + b.Y + c.Y) / 3)); // textures repeat
                var size = new Vector2(width, height);
                a = (a - tile) * size; b = (b - tile) * size; c = (c - tile) * size;
                float area = Cross(b - a, c - a);
                if (!(Math.Abs(area) > 1e-4f)) continue;

                Vector3 pa = shape.Positions[ia], pb = shape.Positions[ib], pc = shape.Positions[ic];
                Vector3 normal = Vector3.Cross(pb - pa, pc - pa);
                // How far a corner's share may drop below zero before the pixel is outside the margin.
                float la = margin * (c - b).Length() / Math.Abs(area), lb = margin * (a - c).Length() / Math.Abs(area), lc = margin * (b - a).Length() / Math.Abs(area);
                int x0 = Limit(Math.Min(a.X, Math.Min(b.X, c.X)) - margin, width), x1 = Limit(Math.Max(a.X, Math.Max(b.X, c.X)) + margin, width);
                int y0 = Limit(Math.Min(a.Y, Math.Min(b.Y, c.Y)) - margin, height), y1 = Limit(Math.Max(a.Y, Math.Max(b.Y, c.Y)) + margin, height);
                for (int y = Math.Max(y0, from); y <= y1 && y < to; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        int at = y * width + x;
                        if (inside[at]) continue;
                        var p = new Vector2(x + 0.5f, y + 0.5f);
                        float wa = Cross(b - p, c - p) / area, wb = Cross(c - p, a - p) / area, wc = 1f - wa - wb;
                        if (wa < -la || wb < -lb || wc < -lc) continue;
                        inside[at] = wa >= 0f && wb >= 0f && wc >= 0f;
                        mask[at] = value(pa * wa + pb * wb + pc * wc, normal);
                    }
            }
        }

        /// <summary>Which mask a piece needs. Only a pattern with a place of its own looks different from piece to piece.</summary>
        public static (string Pattern, int Piece) MaskFor(Pattern pattern, int source) => (pattern.Id, pattern.Placed ? source : -1);

        /// <summary>The masks a look needs.</summary>
        public static List<(string Pattern, int Piece)> MasksOf(Look look)
        {
            var needed = new List<(string, int)>();
            for (int i = 0; i <= BodyParts.Count; i++)
                if (BodyParts.PatternOf(look, i, out int source) is PiecePattern worn && MaskFor(Pattern.Find(worn.Id)!, source) is var mask && !needed.Contains(mask)) needed.Add(mask);
            return needed;
        }

        /// <summary>The body moved and stretched so that one piece, with the small ones that belong to it, reaches from 0 to 1.</summary>
        public static BodyShape Fit(BodyShape shape, PaintBase paint, int piece)
        {
            Vector3 low = new Vector3(float.MaxValue), high = new Vector3(float.MinValue);
            for (int i = 0; i + 2 < shape.Triangles.Length; i += 3)
            {
                Vector2 uv = (shape.Uvs[shape.Triangles[i]] + shape.Uvs[shape.Triangles[i + 1]] + shape.Uvs[shape.Triangles[i + 2]]) / 3;
                int x = Limit((uv.X - (float)Math.Floor(uv.X)) * paint.Width, paint.Width), y = Limit((uv.Y - (float)Math.Floor(uv.Y)) * paint.Height, paint.Height);
                int found = paint.Pieces[y * paint.Width + x];
                if (found != piece && (int)BodyParts.Parent(found) != piece) continue;
                for (int c = 0; c < 3; c++)
                {
                    low = Vector3.Min(low, shape.Positions[shape.Triangles[i + c]]);
                    high = Vector3.Max(high, shape.Positions[shape.Triangles[i + c]]);
                }
            }
            if (!(high.Y - low.Y > 0.001f)) return shape;
            float middle = (low.X + high.X) / 2;
            return new BodyShape
            {
                Positions = Array.ConvertAll(shape.Positions, p => new Vector3(p.X - middle, (p.Y - low.Y) / (high.Y - low.Y), p.Z)),
                Uvs = shape.Uvs,
                Triangles = shape.Triangles,
            };
        }

        /// <summary>
        /// The texture's RGBA pixels in the colors and patterns of a look, keeping the painted light and shade.
        /// Pieces without a color of their own take the outfit's, or stay as they are.
        /// </summary>
        public static byte[] Colorize(PaintBase paint, IReadOnlyDictionary<(string, int), byte[]>? masks, Look look)
        {
            byte[] original = paint.Original, gray = paint.Gray, pieces = paint.Pieces;
            var result = (byte[])original.Clone(); // keeps the alpha
            const int kinds = BodyParts.Count + 1;
            var colors = new int?[kinds];
            var inks = new int[kinds];
            var opacities = new int[kinds];
            var maskOf = new byte[]?[kinds];
            for (int i = 0; i < kinds; i++)
            {
                colors[i] = BodyParts.ColorOf(look, i);
                if (masks == null || !(BodyParts.PatternOf(look, i, out int source) is PiecePattern worn)) continue;
                Pattern pattern = Pattern.Find(worn.Id)!;
                maskOf[i] = masks[MaskFor(pattern, source)];
                inks[i] = worn.Color ?? pattern.Color;
                opacities[i] = Math.Max(0, Math.Min(100, worn.Opacity));
            }
            for (int channel = 0; channel < 3; channel++)
            {
                int shift = 16 - channel * 8;
                var unders = new int[kinds * 256]; // -1: as it was
                var ink = new int[kinds];
                for (int i = 0; i < kinds; i++)
                {
                    ink[i] = Bright(inks[i] >> shift);
                    for (int light = 0; light < 256; light++) unders[i * 256 + light] = colors[i] is int c ? light * Bright(c >> shift) / 255 : -1;
                }
                for (int i = 0, at = channel; i < gray.Length; i++, at += 4)
                {
                    int piece = pieces[i], under = unders[piece * 256 + gray[i]];
                    if (under < 0) under = original[at];
                    byte[]? mask = maskOf[piece];
                    if (mask != null && mask[i] != 0) under += (gray[i] * ink[piece] / 255 - under) * mask[i] * opacities[piece] / 25500;
                    result[at] = (byte)under;
                }
            }
            return result;
        }

        /// <summary>The painted light and shade of RGBA pixels. Each piece is brightened so that its light areas show a chosen color at nearly full strength.</summary>
        public static byte[] Grayscale(byte[] rgba, byte[] pieces)
        {
            const int kinds = BodyParts.Count + 1;
            var gray = new byte[rgba.Length / 4];
            var histogram = new int[kinds * 256];
            var counted = new int[kinds];
            for (int i = 0; i < gray.Length; i++)
            {
                byte light = gray[i] = (byte)((rgba[i * 4] * 77 + rgba[i * 4 + 1] * 150 + rgba[i * 4 + 2] * 29) >> 8);
                if (light < 8) continue; // unused texture space is usually black
                histogram[pieces[i] * 256 + light]++;
                counted[pieces[i]]++;
            }
            var brighter = new byte[kinds * 256];
            for (int kind = 0; kind < kinds; kind++)
            {
                int bright = 255;
                for (int seen = 0; bright > 1; bright--)
                {
                    seen += histogram[kind * 256 + bright];
                    if (seen * 20 > counted[kind]) break;
                }
                float gain = Math.Max(1f, Math.Min(4f, 235f / bright));
                for (int light = 0; light < 256; light++) brighter[kind * 256 + light] = (byte)Math.Min(255f, light * gain);
            }
            for (int i = 0; i < gray.Length; i++) gray[i] = brighter[pieces[i] * 256 + gray[i]];
            return gray;
        }

        // Pure black would make a player almost invisible in the dark, so keep a little light.
        private static int Bright(int channel) => Math.Max(20, channel & 255);
        private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
        private static int Limit(float v, int size) => Math.Max(0, Math.Min(size - 1, (int)v));
        private static byte ToByte(float v) => (byte)(v * 255f + 0.5f);
    }
}

using System;
using System.IO;
using System.IO.Compression;

namespace MimesisColors
{
    /// <summary>The pieces of the crew outfit. Order matters: it is shared and saved, and the map uses the same numbers.</summary>
    public enum Piece : byte
    {
        Hood, Coat, Tunic, Strap, Bag, Gloves, Trousers, Boots, Beak, Eyes, Buckles,
        Mask, Sleeves, Cuffs, Skirt, Pockets, ArmGuards, Belt, Cords, Brooch, None
    }

    /// <summary>
    /// Which piece of the outfit each spot of the crew texture is. The map was made by hand from the real model. Players, your
    /// own first-person body and mimics all wear that one texture, so it fits them all. Free of Unity.
    /// </summary>
    public static class BodyParts
    {
        public const int Count = (int)Piece.None;
        private const int MapSize = 1024, Cells = 16;
        private static readonly Lazy<byte[]> Data = new Lazy<byte[]>(Load);

        /// <summary>Clothes take the outfit color and patterns. The others only change when asked to.</summary>
        public static bool IsCloth(int piece) => piece != (int)Piece.Beak && piece != (int)Piece.Eyes && piece != (int)Piece.Buckles && piece != (int)Piece.Brooch;

        /// <summary>The eyes always keep their own color.</summary>
        public static bool IsEditable(int piece) => piece >= 0 && piece < Count && piece != (int)Piece.Eyes;

        /// <summary>The bigger piece whose color a small one shares until it has its own.</summary>
        public static Piece Parent(int piece) => (Piece)piece switch
        {
            Piece.Sleeves => Piece.Coat, Piece.Pockets => Piece.Coat,
            Piece.Skirt => Piece.Tunic, Piece.Cuffs => Piece.Tunic,
            Piece.Mask => Piece.Hood, Piece.ArmGuards => Piece.Gloves, Piece.Belt => Piece.Strap, Piece.Cords => Piece.Bag, Piece.Brooch => Piece.Buckles,
            _ => Piece.None,
        };

        /// <summary>What color a piece shows in a look, or null for its original one.</summary>
        public static int? ColorOf(Look look, int piece)
        {
            if (piece == (int)Piece.Eyes) return null;
            return look.PartColor(piece) ?? (Parent(piece) != Piece.None ? look.PartColor((int)Parent(piece)) : null) ?? (IsCloth(piece) ? look.Body : null);
        }

        /// <summary>
        /// The pattern a piece shows in a look, or null for none. It comes from the piece itself, the bigger piece it
        /// belongs to or the outfit; the source is that piece, or -1 for the outfit.
        /// </summary>
        public static PiecePattern? PatternOf(Look look, int piece, out int source)
        {
            source = piece;
            if (piece == (int)Piece.Eyes) return null;
            PiecePattern? pattern = look.PatternAt(piece);
            if (pattern == null && Parent(piece) != Piece.None) pattern = look.PatternAt(source = (int)Parent(piece));
            if (pattern == null && IsCloth(piece))
            {
                source = -1;
                pattern = new PiecePattern(look.Pattern, look.PatternColor, look.PatternOpacity);
            }
            return pattern is PiecePattern p && Pattern.Find(p.Id) != null ? pattern : null;
        }

        /// <summary>The piece of each pixel, or null if this is not the texture the map was made for, such as after a game update.</summary>
        public static byte[]? Map(byte[] rgba, int width, int height)
        {
            if (width < Cells || height < Cells) return null;
            byte[] data = Data.Value;
            var sums = new long[Cells * Cells * 3];
            var counts = new int[Cells * Cells];
            var map = new byte[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int cell = y * Cells / height * Cells + x * Cells / width, at = y * width + x;
                    for (int c = 0; c < 3; c++) sums[cell * 3 + c] += rgba[at * 4 + c];
                    counts[cell]++;
                    map[at] = data[sums.Length + (2 * y + 1) * MapSize / (2 * height) * MapSize + (2 * x + 1) * MapSize / (2 * width)];
                }
            double off = 0;
            for (int i = 0; i < sums.Length; i++) off += Math.Abs((double)sums[i] / counts[i / 3] - data[i]);
            return off / sums.Length < 12 ? map : null;
        }

        /// <summary>The average colors of the known texture in 16 x 16 cells of RGB, bottom row first.</summary>
        public static byte[] KnownColors()
        {
            var colors = new byte[Cells * Cells * 3];
            Array.Copy(Data.Value, colors, colors.Length);
            return colors;
        }

        private static byte[] Load()
        {
            using Stream packed = typeof(BodyParts).Assembly.GetManifestResourceStream("pieces.bin.gz")!;
            using var unpacked = new GZipStream(packed, CompressionMode.Decompress);
            var all = new MemoryStream();
            unpacked.CopyTo(all);
            if (all.Length != Cells * Cells * 3 + MapSize * MapSize) throw new InvalidDataException("pieces.bin.gz has the wrong size");
            return all.ToArray();
        }
    }
}

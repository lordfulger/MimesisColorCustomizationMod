using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MimesisColors
{
    /// <summary>Everything a player can customize. Colors are 0xRRGGBB; null means "original colors".</summary>
    public record struct Look(int? Body, string Pattern, int? PatternColor, string Hat, int? HatColor, int HatUp, int HatForward, int HatSize, string Parts = "", int PatternOpacity = 100, string Patterns = "")
    {
        public const int FitRange = 10;
        public static readonly Look Original = new Look(null, "", null, "", null, 0, 0, 0);

        /// <summary>The color of one piece of the outfit, or null if it has none of its own. Kept as text: "FF0000--00FF00-...".</summary>
        public int? PartColor(int piece)
        {
            if (Parts.Length == 0) return null;
            string[] colors = Parts.Split('-');
            return piece < colors.Length ? LookCodec.ParseHex(colors[piece]) : null;
        }

        public Look WithPart(int piece, int? color)
        {
            string[] old = Parts.Split('-');
            var colors = new string[BodyParts.Count];
            for (int i = 0; i < colors.Length; i++) colors[i] = i == piece ? LookCodec.ToHex(color) : i < old.Length ? old[i] : "";
            string text = string.Join("-", colors);
            return this with { Parts = text.Length == BodyParts.Count - 1 ? "" : text };
        }

        /// <summary>The pattern one piece of the outfit was given, or null if it has none of its own. Kept as text: "p1_hazard_FF0000_50-p7_none__".</summary>
        public PiecePattern? PatternAt(int piece)
        {
            if (Patterns.Length == 0) return null;
            foreach (string entry in Patterns.Split('-'))
                if (LookCodec.ParsePiecePattern(entry, out int at) is PiecePattern found && at == piece) return found;
            return null;
        }

        public Look WithPattern(int piece, PiecePattern? pattern)
        {
            var entries = new List<string>();
            for (int i = 0; i < BodyParts.Count; i++)
                if ((i == piece ? pattern : PatternAt(i)) is PiecePattern p) entries.Add(LookCodec.PiecePatternText(i, p));
            return this with { Patterns = string.Join("-", entries) };
        }
    }

    /// <summary>A pattern as worn. Without a color it has the pattern's own.</summary>
    public record struct PiecePattern(string Id, int? Color = null, int Opacity = 100)
    {
        /// <summary>For a piece that stays plain although the rest of the outfit has a pattern.</summary>
        public static readonly PiecePattern None = new PiecePattern("none");
    }

    /// <summary>Text formats shared over the Steam lobby. That text comes from other players, so it is checked strictly.</summary>
    public static class LookCodec
    {
        private const string LookPrefix = "v4.", OldLookPrefix = "v3.";
        private const string MimicPrefix = "v4|", OldMimicPrefix = "v3|";
        private const int MaxMimicText = 8000; // Steam allows 8192 bytes per value

        public static string ToHex(int? rgb) => rgb.HasValue ? (rgb.Value & 0xFFFFFF).ToString("X6") : "";

        public static int? ParseHex(string? text)
        {
            if (text == null) return null;
            text = text.Trim().TrimStart('#');
            return text.Length == 6 && int.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int rgb)
                ? rgb : (int?)null;
        }

        public static string Encode(Look l) =>
            FormattableString.Invariant($"{LookPrefix}{ToHex(l.Body)}.{l.Pattern}.{ToHex(l.PatternColor)}.{l.Hat}.{ToHex(l.HatColor)}.{l.HatUp}.{l.HatForward}.{l.HatSize}.{l.Parts}{(l.Patterns.Length > 0 ? "-" : "")}{l.Patterns}{Opacity(l)}");

        // Patterns of single pieces and "-o50" go after the clothing colors. Older versions skip what is no color there.
        private static string Opacity(Look l) => l.PatternOpacity < 100 ? "-o" + l.PatternOpacity.ToString(CultureInfo.InvariantCulture) : "";

        public static Look Decode(string? text)
        {
            if (text == null) return Look.Original;
            bool old = text.StartsWith(OldLookPrefix, StringComparison.Ordinal);
            if (!old && !text.StartsWith(LookPrefix, StringComparison.Ordinal)) return Look.Original;
            string[] p = text.Substring(LookPrefix.Length).Split('.');
            if (p.Length != (old ? 8 : 9)) return Look.Original;
            return new Look(ParseHex(p[0]), Id(p[1]), ParseHex(p[2]), Id(p[3]), ParseHex(p[4]), Fit(p[5]), Fit(p[6]), Fit(p[7]), old ? "" : Parts(p[8]), old ? 100 : Opacity(p[8]), old ? "" : Patterns(p[8]));
        }

        private static int Opacity(string parts)
        {
            int at = parts.LastIndexOf("-o", StringComparison.Ordinal);
            return at >= 0 && int.TryParse(parts.Substring(at + 2), NumberStyles.None, CultureInfo.InvariantCulture, out int v) ? Math.Min(100, v) : 100;
        }

        internal static string PiecePatternText(int piece, PiecePattern p) => p.Id == PiecePattern.None.Id
            ? FormattableString.Invariant($"p{piece}_{p.Id}__")
            : FormattableString.Invariant($"p{piece}_{p.Id}_{ToHex(p.Color)}_{(p.Opacity < 100 ? p.Opacity.ToString(CultureInfo.InvariantCulture) : "")}");

        internal static PiecePattern? ParsePiecePattern(string text, out int piece)
        {
            piece = -1;
            string[] p = text.StartsWith("p", StringComparison.Ordinal) ? text.Substring(1).Split('_') : Array.Empty<string>();
            if (p.Length != 4 || !int.TryParse(p[0], NumberStyles.None, CultureInfo.InvariantCulture, out piece) || !BodyParts.IsEditable(piece)) return null;
            string id = Id(p[1]);
            if (id.Length == 0) return null;
            if (id == PiecePattern.None.Id) return PiecePattern.None;
            return new PiecePattern(id, ParseHex(p[2]), int.TryParse(p[3], NumberStyles.None, CultureInfo.InvariantCulture, out int v) ? Math.Min(100, v) : 100);
        }

        private static string Patterns(string text)
        {
            Look look = Look.Original;
            foreach (string entry in text.Split('-'))
                if (ParsePiecePattern(entry, out int piece) is PiecePattern pattern) look = look.WithPattern(piece, pattern);
            return look.Patterns;
        }

        private static string Parts(string text)
        {
            string[] colors = text.Split('-');
            Look look = Look.Original;
            for (int i = 0; i < colors.Length && i < BodyParts.Count; i++)
                if (BodyParts.IsEditable(i) && ParseHex(colors[i]) is int color) look = look.WithPart(i, color);
            return look.Parts;
        }

        public static string EncodeMimics(IEnumerable<KeyValuePair<int, Look>> mimics)
        {
            var sorted = new List<KeyValuePair<int, Look>>(mimics);
            sorted.Sort((a, b) => a.Key.CompareTo(b.Key));
            var sb = new StringBuilder(MimicPrefix);
            foreach (var m in sorted)
            {
                string entry = m.Key.ToString(CultureInfo.InvariantCulture) + ":" + Encode(m.Value);
                if (sb.Length + entry.Length + 1 > MaxMimicText) break;
                if (sb.Length > MimicPrefix.Length) sb.Append(',');
                sb.Append(entry);
            }
            return sb.ToString();
        }

        /// <summary>False when the host has not published anything, i.e. it does not run the mod.</summary>
        public static bool TryDecodeMimics(string? text, Dictionary<int, Look> result)
        {
            result.Clear();
            if (text == null || !(text.StartsWith(MimicPrefix, StringComparison.Ordinal) || text.StartsWith(OldMimicPrefix, StringComparison.Ordinal))) return false;
            foreach (string part in text.Substring(MimicPrefix.Length).Split(','))
            {
                int colon = part.IndexOf(':');
                if (colon > 0 && int.TryParse(part.Substring(0, colon), NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                    result[id] = Decode(part.Substring(colon + 1));
            }
            return true;
        }

        private static string Id(string text)
        {
            if (text.Length > 16) return "";
            foreach (char c in text) if (c < 'a' || c > 'z') return "";
            return text;
        }

        private static int Fit(string text) =>
            int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int v)
                ? Math.Max(-Look.FitRange, Math.Min(Look.FitRange, v)) : 0;
    }
}

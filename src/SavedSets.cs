using System;
using System.Collections.Generic;
using System.Linq;

namespace MimesisColors
{
    /// <summary>Whole looks saved under a name. Kept as one text in the settings: "name:look|name:look".</summary>
    public sealed class SavedSets
    {
        public const int Limit = 50, NameLength = 24;
        private readonly List<(string Name, Look Look)> _all = new List<(string, Look)>();

        public IReadOnlyList<(string Name, Look Look)> All => _all;

        /// <summary>Saves under this name, replacing a set that already has it. Without a name it gets the next free "Set 1".</summary>
        public bool Save(string name, Look look)
        {
            name = name.Trim();
            if (name.Length > NameLength) name = name.Substring(0, NameLength).Trim();
            for (int i = 1; name.Length == 0; i++) if (IndexOf("Set " + i) < 0) name = "Set " + i;
            int at = IndexOf(name);
            if (at >= 0) _all[at] = (_all[at].Name, look);
            else if (_all.Count >= Limit) return false;
            else _all.Add((name, look));
            return true;
        }

        public bool Has(string name) => IndexOf(name.Trim()) >= 0;

        public void Delete(string name)
        {
            int at = IndexOf(name);
            if (at >= 0) _all.RemoveAt(at);
        }

        private int IndexOf(string name) => _all.FindIndex(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));

        public string Encode() => string.Join("|", _all.Select(s => Uri.EscapeDataString(s.Name) + ":" + LookCodec.Encode(s.Look)));

        public void Load(string? text)
        {
            _all.Clear();
            foreach (string part in (text ?? "").Split('|'))
            {
                int colon = part.IndexOf(':');
                if (colon > 0) Save(Uri.UnescapeDataString(part.Substring(0, colon)), LookCodec.Decode(part.Substring(colon + 1)));
            }
        }
    }
}

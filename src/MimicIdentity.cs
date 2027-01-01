using System;
using System.Collections.Generic;
using System.Linq;

namespace MimesisColors
{
    /// <summary>Remembers which player one mimic is impersonating.</summary>
    public sealed class MimicIdentity
    {
        public enum Source { None, Fallback, Voice, Inventory, Persona }

        public ulong SteamId { get; private set; }
        public Source Evidence { get; private set; }

        /// <summary>Feeds in what the game currently says (0 = nothing). Returns true when the identity changed.</summary>
        public bool Update(ulong persona, ulong inventory, ulong voice, int actorId, IReadOnlyList<ulong> sortedPlayers)
        {
            if (persona != 0) return Set(persona, Source.Persona);
            if (inventory != 0 && Evidence <= Source.Inventory) return Set(inventory, Source.Inventory);
            // Voices can change from line to line, so only the first one counts.
            if (voice != 0 && Evidence < Source.Voice) return Set(voice, Source.Voice);
            // Until the game says more, a real player's look from the first moment: never one that nobody wears.
            if (Evidence == Source.None && sortedPlayers.Count > 0)
                return Set(FallbackPlayer(actorId, sortedPlayers), Source.Fallback);
            return false;
        }

        /// <summary>
        /// The look a player really wears, given what the host says this mimic wears. A host with an older version
        /// leaves out what it does not know, which would give a look that nobody has.
        /// </summary>
        public static Look PlayersLook(Look published, IReadOnlyCollection<Look> players, Look fallback)
        {
            if (players.Contains(published)) return published;
            foreach (Look look in players)
                if (look with { Parts = "", PatternOpacity = 100, Patterns = "" } == published with { Parts = "", PatternOpacity = 100, Patterns = "" }
                    && (published.PatternOpacity == 100 || published.PatternOpacity == look.PatternOpacity) && (published.Patterns == "" || published.Patterns == look.Patterns)
                    && Enumerable.Range(0, BodyParts.Count).All(p => published.PartColor(p) == null || published.PartColor(p) == look.PartColor(p))) return look;
            return published == Look.Original ? fallback : published; // otherwise from a player who left before we joined
        }

        /// <summary>Same answer on every machine, without any networking.</summary>
        public static ulong FallbackPlayer(int actorId, IReadOnlyList<ulong> sortedPlayers)
        {
            uint h = unchecked((uint)actorId * 2654435761u);
            h ^= h >> 15;
            return sortedPlayers[(int)(h % (uint)sortedPlayers.Count)];
        }

        private bool Set(ulong steamId, Source source)
        {
            bool changed = steamId != SteamId;
            SteamId = steamId;
            Evidence = source;
            return changed;
        }
    }
}

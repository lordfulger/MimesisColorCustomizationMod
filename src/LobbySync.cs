using System.Collections.Generic;
using Steamworks;

namespace MimesisColors
{
    /// <summary>Shares looks through the Steam lobby the game already uses.</summary>
    internal sealed class LobbySync
    {
        private const string PlayerKey = "mimesiscolors";
        private const string MimicKey = "mimesiscolors.mimics";

        private readonly Dictionary<ulong, Look> _players = new Dictionary<ulong, Look>();
        private readonly Dictionary<int, Look> _hostMimics = new Dictionary<int, Look>();
        private CSteamID _lobby = CSteamID.Nil;
        private string? _sentLook;
        private string? _sentMimics;
        private string? _readMimics;

        internal List<ulong> Members { get; } = new List<ulong>();
        internal bool HostHasMod { get; private set; }

        internal Look LookOf(ulong steamId) => _players.TryGetValue(steamId, out Look look) ? look : Look.Original;
        internal bool Knows(ulong steamId) => _players.ContainsKey(steamId);
        internal IReadOnlyCollection<Look> Looks => _players.Values;
        internal bool TryGetHostMimic(int actorId, out Look look) => _hostMimics.TryGetValue(actorId, out look);

        internal void Refresh(CSteamID lobby, ulong myId, Look myLook, bool publishLook)
        {
            if (lobby != _lobby)
            {
                _lobby = lobby;
                _players.Clear();
                _hostMimics.Clear();
                _sentLook = _sentMimics = _readMimics = null;
                HostHasMod = false;
            }

            Members.Clear();
            if (lobby != CSteamID.Nil)
            {
                string mine = LookCodec.Encode(myLook);
                if (publishLook && mine != _sentLook)
                {
                    SteamMatchmaking.SetLobbyMemberData(lobby, PlayerKey, mine);
                    _sentLook = mine;
                }

                // Players who left keep their last look, so a mimic wearing it does not suddenly change.
                int count = SteamMatchmaking.GetNumLobbyMembers(lobby);
                for (int i = 0; i < count; i++)
                {
                    CSteamID member = SteamMatchmaking.GetLobbyMemberByIndex(lobby, i);
                    Members.Add(member.m_SteamID);
                    _players[member.m_SteamID] = LookCodec.Decode(SteamMatchmaking.GetLobbyMemberData(lobby, member, PlayerKey));
                }

                string published = SteamMatchmaking.GetLobbyData(lobby, MimicKey);
                if (published != _readMimics)
                {
                    _readMimics = published;
                    HostHasMod = LookCodec.TryDecodeMimics(published, _hostMimics);
                }
            }

            if (myId == 0) return;
            if (!Members.Contains(myId)) Members.Add(myId);
            _players[myId] = myLook;
            Members.Sort();
        }

        internal void PublishMimics(IEnumerable<KeyValuePair<int, Look>> mimics)
        {
            if (_lobby == CSteamID.Nil) return;
            string text = LookCodec.EncodeMimics(mimics);
            if (text != _sentMimics && SteamMatchmaking.SetLobbyData(_lobby, MimicKey, text)) _sentMimics = text;
        }
    }
}

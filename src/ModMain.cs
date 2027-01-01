using System;
using System.Collections.Generic;
using System.Linq;
using MelonLoader;
using MimesisColors;
using Mimic.Actors;
using ReluNetwork.ConstEnum;
using ReluProtocol.Enum;
using Steamworks;
using UnityEngine;
using UnityEngine.InputSystem;

[assembly: MelonInfo(typeof(ModMain), "Mimesis Color Customization", "0.10.1", "Lordfulger")]
[assembly: MelonGame("ReLUGames", "MIMESIS")]

namespace MimesisColors
{
    public sealed class ModMain : MelonMod
    {
        private const float ActorInterval = 0.1f;
        private const float LobbyInterval = 0.25f;

        internal static MelonLogger.Instance Log = null!;

        private readonly LobbySync _lobby = new LobbySync();
        private readonly PanelHost _panel = new PanelHost();
        private readonly Dictionary<int, ActorLook> _actors = new Dictionary<int, ActorLook>();
        private readonly List<int> _gone = new List<int>();
        private readonly Dictionary<int, Look> _mimicLooks = new Dictionary<int, Look>();
        private readonly HashSet<string> _reported = new HashSet<string>();

        private MelonPreferences_Category _prefs = null!;
        private MelonPreferences_Entry<string> _colorPref = null!;
        private MelonPreferences_Entry<string> _hatPref = null!, _hatColorPref = null!, _hatFitPref = null!, _partsPref = null!, _piecePatternsPref = null!;
        private MelonPreferences_Entry<string> _patternPref = null!, _patternColorPref = null!;
        private MelonPreferences_Entry<int> _opacityPref = null!;
        private MelonPreferences_Entry<string> _keyPref = null!, _setsPref = null!;
        private Key _key = Key.F8;
        private Look _look = Look.Original;
        private bool _unsaved;
        private float _changedAt, _nextActors, _nextLobby;

        public override void OnInitializeMelon()
        {
            Log = LoggerInstance;
            // The section keeps the mod's first name, so that nobody loses their saved look.
            _prefs = MelonPreferences.CreateCategory("MimesisColors", "Mimesis Color Customization");
            _colorPref = _prefs.CreateEntry("Color", "", "Your color", "Six-digit color code such as FF8800. Empty = original look.");
            _keyPref = _prefs.CreateEntry("PanelKey", "F8", "Panel key", "Key that opens the color panel.");
            _hatPref = _prefs.CreateEntry("Hat", "", "Your hat", "Hat name such as tophat. Empty = no hat.");
            _hatColorPref = _prefs.CreateEntry("HatColor", "", "Hat color", "Six-digit color code. Empty = the hat's own color.");
            _hatFitPref = _prefs.CreateEntry("HatFit", "0.0.0", "Hat fit", "Height, forward and size, each -10 to 10.");
            _patternPref = _prefs.CreateEntry("Pattern", "", "Your pattern", "Pattern name such as hazard. Empty = no pattern.");
            _patternColorPref = _prefs.CreateEntry("PatternColor", "", "Pattern color", "Six-digit color code. Empty = the pattern's own color.");
            _opacityPref = _prefs.CreateEntry("PatternOpacity", 100, "Pattern opacity", "0 to 100. Lower lets more of the clothes show through.");
            _partsPref = _prefs.CreateEntry("PartColors", "", "Clothing colors", "Color codes of the pieces of clothing, with - between them. Easier to change in the panel.");
            _piecePatternsPref = _prefs.CreateEntry("PiecePatterns", "", "Clothing patterns", "Patterns of single pieces of clothing. Easier to change in the panel.");
            _setsPref = _prefs.CreateEntry("Sets", "", "Saved sets", "Looks saved in the panel.", true);
            _panel.Sets.Load(_setsPref.Value);
            _look = LookCodec.Decode($"v4.{_colorPref.Value}.{_patternPref.Value}.{_patternColorPref.Value}.{_hatPref.Value}.{_hatColorPref.Value}.{_hatFitPref.Value}.{_partsPref.Value}-{_piecePatternsPref.Value}-o{_opacityPref.Value}");
            if (!Enum.TryParse(_keyPref.Value, true, out _key) || _key == Key.None) _key = Key.F8;
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += (_, camera) => Try("hiding hats from their wearers", () => HatOnHead.HideFrom(camera));
            Log.Msg($"Press {_key} in game to customize your look.");
        }

        /// <summary>This mod used to have other names. With an old one installed too, only this one may run.</summary>
        public override void OnLateInitializeMelon()
        {
            foreach (string name in new[] { "MimesisColors", "MimesisCustomisation" })
            {
                MelonBase old = FindMelon(name, "Lordfulger");
                if (old != null && old != this) old.Unregister($"Mimesis Color Customization has replaced it. You can uninstall {name}.");
            }
            Try("joining the Mods list", JoinModsList);
        }

        /// <summary>Clicking this mod in the Esc menu's Mods list opens the panel. Without MimesisMenuLib there is still the key.</summary>
        private void JoinModsList()
        {
            MelonBase lib = FindMelon("MimesisMenuLib", "Lordfulger");
            if (lib == null) { Log.Msg("MimesisMenuLib is not installed, so there is no Mods button in the Esc menu."); return; }
            lib.MelonAssembly.Assembly.GetType("MimesisMenuLib.ModMenu", true).GetMethod("SetMenu")!.Invoke(null, new object[] { this, (Action)ToggleLook, true });
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName) => GrayTextures.DropUnloaded();

        public override void OnUpdate()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard[_key].wasPressedThisFrame)
                ToggleLook();
            if (InRound && _panel.IsOpen) _panel.Toggle(); // a round started meanwhile
            Try("updating the panel", _panel.Update);

            // You see every change at once. Only saving and telling Steam wait until a slider settles.
            bool settled = Time.unscaledTime - _changedAt > 0.15f;
            if (_unsaved && settled)
            {
                Save();
                _nextLobby = 0f; // tell friends right away
            }

            if (Hub.s == null) return;
            if (Time.unscaledTime >= _nextLobby)
            {
                _nextLobby = Time.unscaledTime + LobbyInterval;
                Try("lobby sync", () => RefreshLobby(settled));
            }
            if (Time.unscaledTime >= _nextActors)
            {
                _nextActors = Time.unscaledTime + ActorInterval;
                Try("dressing characters", DressActors);
            }
        }

        private void ToggleLook()
        {
            if (InRound && !_panel.IsOpen) _panel.Notify("You can change your look between rounds.");
            else _panel.Toggle();
        }

        public override void OnLateUpdate()
        {
            Try("updating the preview", () => _panel.LateUpdate(_look));
        }

        public override void OnApplicationQuit()
        {
            if (_unsaved) Save();
        }

        public override void OnGUI()
        {
            if (!_panel.IsOpen) { Try("drawing a notice", _panel.DrawNotice); return; }
            Look picked = _look;
            Try("drawing the panel", () => picked = _panel.Draw(_look, _key.ToString()));
            if (_panel.TakeSetsChanged())
            {
                _setsPref.Value = _panel.Sets.Encode();
                _prefs.SaveToFile(false);
            }
            if (picked == _look) return;
            _look = picked;
            _unsaved = true;
            _changedAt = Time.unscaledTime;
            _nextActors = 0f; // dress everyone in the next frame
        }

        private void Save()
        {
            _unsaved = false;
            _colorPref.Value = LookCodec.ToHex(_look.Body);
            _patternPref.Value = _look.Pattern;
            _patternColorPref.Value = LookCodec.ToHex(_look.PatternColor);
            _opacityPref.Value = _look.PatternOpacity;
            _hatPref.Value = _look.Hat;
            _hatColorPref.Value = LookCodec.ToHex(_look.HatColor);
            _hatFitPref.Value = $"{_look.HatUp}.{_look.HatForward}.{_look.HatSize}";
            _partsPref.Value = _look.Parts;
            _piecePatternsPref.Value = _look.Patterns;
            _prefs.SaveToFile(false);
        }

        private void RefreshLobby(bool publishLook)
        {
            if (!SteamManager.Initialized) return;
            CSteamID lobby = Hub.s.steamInviteDispatcher != null ? Hub.s.steamInviteDispatcher.joinedLobbyID : CSteamID.Nil;
            _lobby.Refresh(lobby, SteamUser.GetSteamID().m_SteamID, _look, publishLook);
            if (IsHost) _lobby.PublishMimics(_mimicLooks);
        }

        /// <summary>Looks are for telling friend from mimic, so they stay the same for a whole round.</summary>
        private static bool InRound => Hub.s != null && Hub.s.pdata != null && (Hub.s.pdata.main is GamePlayScene || Hub.s.pdata.main is DeathMatchScene);

        private static bool IsHost => Hub.s.vworld != null && Hub.s.pdata != null && Hub.s.pdata.ClientMode == NetworkClientMode.Host;

        private void DressActors()
        {
            PatternTextures.DropUnused();
            _mimicLooks.Clear();
            GameMainBase? main = Hub.s.pdata?.main;
            if (main == null)
            {
                foreach (ActorLook old in _actors.Values) old.Remove();
                _actors.Clear();
                return;
            }

            Dictionary<int, ProtoActor> map = main.GetProtoActorMap();
            foreach (var pair in map)
            {
                ProtoActor actor = pair.Value;
                if (actor == null || actor.puppet == null) continue;
                if (actor.ActorType != ActorType.Player && actor.ActorType != ActorType.Monster) continue;
                if (!_actors.TryGetValue(pair.Key, out ActorLook dressed) || dressed.Actor != actor)
                {
                    dressed?.Remove();
                    _actors[pair.Key] = dressed = new ActorLook(actor);
                }

                if (actor.ActorType == ActorType.Player)
                    Dress(dressed, actor.AmIAvatar() ? _look : _lobby.LookOf(actor.steamID));
                else if (dressed.IsMimic)
                    Dress(dressed, _mimicLooks[pair.Key] = MimicLook(pair.Key, dressed));
            }

            _gone.Clear();
            foreach (int id in _actors.Keys) if (!map.ContainsKey(id)) _gone.Add(id);
            foreach (int id in _gone) { _actors[id].Remove(); _actors.Remove(id); }
        }

        /// <summary>One odd character must not keep the others from being dressed.</summary>
        private void Dress(ActorLook actor, Look look) => Try("dressing a character", () => actor.Apply(look));

        private Look MimicLook(int actorId, ActorLook dressed)
        {
            ulong persona = 0, inventory = 0, voice = 0;
            if (IsHost) Try("reading mimic identity", () => ReadIdentity(actorId, out persona, out inventory, out voice));
            if (dressed.Identity.Update(Known(persona), Known(inventory), Known(voice), actorId, _lobby.Members))
                Log.Msg($"Mimic {actorId} now wears a player's look (from {dressed.Identity.Evidence}).");
            Look own = _lobby.LookOf(dressed.Identity.SteamId);
            return !IsHost && _lobby.HostHasMod && _lobby.TryGetHostMimic(actorId, out Look published)
                ? MimicIdentity.PlayersLook(published, _lobby.Looks, own) : own;

            // Someone who was never in this lobby has no look to copy.
            ulong Known(ulong steamId) => _lobby.Knows(steamId) ? steamId : 0;
        }

        /// <summary>Asks the host's game which player this mimic is impersonating. Read-only.</summary>
        private static void ReadIdentity(int actorId, out ulong persona, out ulong inventory, out ulong voice)
        {
            inventory = voice = 0;
            VWorld world = Hub.s.vworld!;
            if (world.PersonaManager.TryGetBoundSteamID(actorId, out persona) && persona != 0) return;

            IVroom? room = world._vRoomManager?.FindRoomByActorObjectID(actorId);
            if (room?.FindActorByObjectID(actorId) is VCreature creature && creature.AIControlUnit?.LastCopyInventoryTarget is VPlayer player)
                inventory = player.SteamID;

            var spawner = Hub.s.voiceman != null ? Hub.s.voiceman.mimicVoiceSpawner : null;
            if (spawner != null && spawner.actorIdToMimicContextDict.TryGetValue(actorId, out var context))
                voice = context.MimickingPlayerSteamIdByVoiceRule != 0 ? context.MimickingPlayerSteamIdByVoiceRule : context.MimickingPlayerSteamId;
        }

        /// <summary>A cosmetic mod must never break the game: log each kind of failure once and carry on.</summary>
        private void Try(string what, Action action)
        {
            try { action(); }
            catch (Exception e)
            {
                if (_reported.Add(what + e.GetType().Name)) Log.Error($"Problem while {what}: {e}");
            }
        }
    }
}

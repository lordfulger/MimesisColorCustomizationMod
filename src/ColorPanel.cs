using System;
using MimesisUi;

namespace MimesisColors
{
    /// <summary>The panel: your character on the left, choices on the right. Free of Unity, see <see cref="PanelUi"/>.</summary>
    internal sealed class ColorPanel
    {
        public const float Width = 780f, Height = 870f;
        private const int PickerColumns = 6;
        private static readonly string[] Tabs = { "Color", "Pattern", "Hat", "Sets" };

        // From head to foot, clothes next to what belongs to them. The outfit is everything but beak, buckles and brooch. Eyes stay as they are.
        private static readonly (string Name, int Piece)[] Pieces =
        {
            ("Outfit", -1), ("Hood", (int)Piece.Hood), ("Mask", (int)Piece.Mask), ("Beak", (int)Piece.Beak),
            ("Coat", (int)Piece.Coat), ("Sleeves", (int)Piece.Sleeves), ("Cuffs", (int)Piece.Cuffs), ("Pockets", (int)Piece.Pockets),
            ("Tunic", (int)Piece.Tunic), ("Skirt", (int)Piece.Skirt), ("Belt", (int)Piece.Belt), ("Brooch", (int)Piece.Brooch),
            ("Gloves", (int)Piece.Gloves), ("Arm guards", (int)Piece.ArmGuards), ("Trousers", (int)Piece.Trousers), ("Boots", (int)Piece.Boots),
            ("Strap", (int)Piece.Strap), ("Bag", (int)Piece.Bag), ("Cords", (int)Piece.Cords), ("Buckles", (int)Piece.Buckles),
        };

        private readonly PanelUi _ui = new PanelUi();
        private readonly Random _random = new Random();
        private float _x = 40f, _y = 60f, _grabX, _grabY, _turnFrom;
        private float _hatScroll, _patternScroll;
        private string _hexText = "";
        private int? _hexFor = -1;
        private int _tab, _piece = -1, _patternPiece = -1;
        private bool _moving, _turning;
        private float _setScroll;
        private string _setName = "";
        private string? _deleting; // the set whose Delete was clicked once
        private bool _setsChanged;

        public readonly SavedSets Sets = new SavedSets();

        /// <summary>True once after a set was saved or deleted.</summary>
        public bool TakeSetsChanged()
        {
            bool changed = _setsChanged;
            _setsChanged = false;
            return changed;
        }

        /// <summary>How the character in the preview is turned (degrees) and how close it is (0 to 1).</summary>
        public float Turn { get; private set; } = 20f;
        public float Zoom { get; private set; }
        private bool _close;

        /// <summary>True once after the X was clicked.</summary>
        public bool TakeCloseRequest()
        {
            bool close = _close;
            _close = false;
            return close;
        }

        public Look Draw(ICanvas canvas, PanelInput input, Look look, string keyName, bool previewReady)
        {
            _ui.Begin(canvas, input);

            bool moving = _ui.Dragged("move", new Box(_x, _y, Width - 40, 34));
            if (moving)
            {
                if (!_moving) { _grabX = input.X - _x; _grabY = input.Y - _y; }
                _x = input.X - _grabX;
                _y = input.Y - _grabY;
            }
            _moving = moving;
            _x = Math.Max(0f, Math.Min(Math.Max(0f, input.ScreenWidth - Width), _x));
            _y = Math.Max(0f, Math.Min(Math.Max(0f, input.ScreenHeight - Height), _y));

            canvas.Fill(new Box(_x - 2, _y - 2, Width + 4, Height + 4), PanelUi.Accent);
            canvas.Fill(new Box(_x, _y, Width, Height), PanelUi.Back);
            canvas.Fill(new Box(_x, _y, Width, 34), PanelUi.Raised);
            canvas.Text(new Box(_x + 14, _y, 500, 34), $"Your look  ({keyName} to close)", 16, PanelUi.Ink);
            if (_ui.Button(new Box(_x + Width - 36, _y + 4, 30, 26), "X")) _close = true;

            DrawPreview(new Box(_x + 14, _y + 46, 330, Height - 88), previewReady);

            float x = _x + 360, y = _y + 46;
            const float w = Width - 360 - 14;
            for (int i = 0; i < Tabs.Length; i++)
                if (_ui.Button(new Box(x + i * (w / 4), y, w / 4 - 4, 30), Tabs[i], _tab == i) && _tab != i) { _tab = i; _hexFor = -1; _deleting = null; }
            y += 40;

            if (_tab == 0)
            {
                PieceButtons(ref _piece, x, w, ref y, 4, 34, piece => piece < 0 ? look.Body : look.PartColor(piece));
                if (_piece < 0) look.Body = ColorPicker(look.Body, 0xFFFFFF, "Original colors", x, ref y, 33);
                else
                {
                    string none = SameAs(_piece) ?? "Original color";
                    look = look.WithPart(_piece, ColorPicker(look.PartColor(_piece), BodyParts.ColorOf(look.WithPart(_piece, null), _piece) ?? 0xFFFFFF, none, x, ref y, 33));
                }
            }
            else if (_tab == 1) look = DrawPattern(look, x, y, w);
            else if (_tab == 3) look = DrawSets(look, x, y, w);
            else
            {
                Label("Hat: " + (Hat.Find(look.Hat)?.Name ?? "none"), x, ref y);
                int chosen = Picker("hats", ref _hatScroll, Array.FindIndex(Hat.All, h => h.Id == look.Hat), Hat.All.Length, i => Hat.All[i].Name,
                    (box, i) => canvas.Picture(box, "hats.png", i, Hat.All.Length, 0xFFFFFF), x, w, ref y);
                look.Hat = chosen < 0 ? "" : Hat.All[chosen].Id;
                Hat? hat = Hat.Find(look.Hat);
                _ui.Enabled = hat != null;
                Label("Hat color", x, ref y);
                look.HatColor = ColorPicker(look.HatColor, hat?.Color ?? 0xFFFFFF, "Hat's own color", x, ref y, 18);
                look.HatUp = Slider("Height", look.HatUp, -Look.FitRange, Look.FitRange, x, ref y);
                look.HatForward = Slider("Forward", look.HatForward, -Look.FitRange, Look.FitRange, x, ref y);
                look.HatSize = Slider("Size", look.HatSize, -Look.FitRange, Look.FitRange, x, ref y);
                _ui.Enabled = true;
            }

            y = _y + Height - 66;
            if (_ui.Button(new Box(x, y, w / 2 - 4, 30), "Surprise me"))
            {
                look.Body = Any(Palette.Colors);
                look.Parts = "";
                if (_random.NextDouble() < 0.6)
                    for (int i = 0; i < BodyParts.Count; i++) if (BodyParts.IsEditable(i) && _random.NextDouble() < 0.35) look = look.WithPart(i, Any(Palette.Colors));
                look.Pattern = _random.NextDouble() < 0.3 ? "" : Any(Pattern.All).Id;
                look.PatternColor = _random.NextDouble() < 0.5 ? (int?)null : Any(Palette.Colors);
                look.PatternOpacity = _random.NextDouble() < 0.6 ? 100 : _random.Next(4, 10) * 10;
                look.Patterns = "";
                if (_random.NextDouble() < 0.5)
                    for (int i = 0; i < BodyParts.Count; i++)
                        if (BodyParts.IsEditable(i) && _random.NextDouble() < 0.2) look = look.WithPattern(i, new PiecePattern(Any(Pattern.All).Id, _random.NextDouble() < 0.5 ? (int?)null : Any(Palette.Colors)));
                look.Hat = Any(Hat.All).Id;
                look.HatColor = _random.NextDouble() < 0.7 ? (int?)null : Any(Palette.Colors);
            }
            if (_ui.Button(new Box(x + w / 2, y, w / 2 - 4, 30), "Reset everything")) look = Look.Original;
            canvas.Text(new Box(x, y + 34, w, 22), "Friends need this mod to see your look.", 12, PanelUi.Dim);
            return look;
        }

        /// <summary>Picks what the tab changes: the whole outfit or one piece. A bar shows what already has something of its own.</summary>
        private void PieceButtons(ref int selected, float x, float w, ref float y, int columns, float height, Func<int, int?> own)
        {
            for (int i = 0; i < Pieces.Length; i++)
            {
                var box = new Box(x + i % columns * (w / columns), y + i / columns * height, w / columns - 4, height - 4);
                (string name, int piece) = Pieces[i];
                if (_ui.Button(box, name, selected == piece, columns > 4 ? 12 : 13) && selected != piece) { selected = piece; _hexFor = -1; }
                if (own(piece) is int color) _ui.Canvas.Fill(new Box(box.X, box.Y + box.H - 4, box.W, 4), color);
            }
            y += (Pieces.Length + columns - 1) / columns * height + 6;
        }

        /// <summary>What a piece looks like while it has nothing of its own, or null for the original.</summary>
        private static string? SameAs(int piece) => BodyParts.Parent(piece) != Piece.None ? "Same as " + BodyParts.Parent(piece).ToString().ToLowerInvariant()
            : BodyParts.IsCloth(piece) ? "Same as outfit" : null;

        private Look DrawPattern(Look look, float x, float y, float w)
        {
            PieceButtons(ref _patternPiece, x, w, ref y, 5, 26, i => (i < 0 ? new PiecePattern(look.Pattern, look.PatternColor) : look.PatternAt(i)) is PiecePattern p && p.Id.Length > 0
                ? p.Color ?? Pattern.Find(p.Id)?.Color ?? PanelUi.Dim : (int?)null);
            int piece = _patternPiece;
            PiecePattern worn = piece < 0 ? new PiecePattern(look.Pattern, look.PatternColor, look.PatternOpacity) : BodyParts.PatternOf(look, piece, out _) ?? new PiecePattern("");
            PiecePattern picked = worn;
            string? same = piece < 0 ? null : SameAs(piece);
            if (same != null && _ui.Button(new Box(x + w - 154, y, 150, 22), same, look.PatternAt(piece) == null, 12)) return look.WithPattern(piece, null);
            Label("Pattern: " + (Pattern.Find(worn.Id)?.Name ?? "none"), x, ref y);

            int under = (piece < 0 ? look.Body : BodyParts.ColorOf(look, piece)) ?? 0x5F5058;
            int chosen = Picker("patterns", ref _patternScroll, Array.FindIndex(Pattern.All, p => p.Id == worn.Id), Pattern.All.Length, i => Pattern.All[i].Name, (box, i) =>
            {
                _ui.Canvas.Fill(box, under);
                _ui.Canvas.Picture(box, "patterns.png", i, Pattern.All.Length, worn.Color ?? Pattern.All[i].Color);
            }, x, w, ref y, 234);
            picked.Id = chosen < 0 ? "" : Pattern.All[chosen].Id;
            Pattern? pattern = Pattern.Find(picked.Id);
            _ui.Enabled = pattern != null;
            Label("Pattern color (the color under it is on the Color tab)", x, ref y);
            picked.Color = ColorPicker(worn.Color, pattern?.Color ?? 0xFFFFFF, "Pattern's own color", x, ref y, 18);
            picked.Opacity = Slider("Opacity", worn.Opacity, 0, 100, x, ref y);
            _ui.Enabled = true;

            if (picked == worn) return look;
            if (piece < 0) return look with { Pattern = picked.Id, PatternColor = picked.Color, PatternOpacity = picked.Opacity };
            return look.WithPattern(piece, picked.Id.Length > 0 ? picked : same != null ? PiecePattern.None : (PiecePattern?)null);
        }

        private Look DrawSets(Look look, float x, float y, float w)
        {
            Label("Save what you are wearing now. A name is optional.", x, ref y);
            bool typing = _ui.TextField("setname", new Box(x, y, 262, 30), ref _setName, SavedSets.NameLength);
            bool replaces = _setName.Trim().Length > 0 && Sets.Has(_setName), full = Sets.All.Count >= SavedSets.Limit && !replaces;
            _ui.Enabled = !full;
            if (_ui.Button(new Box(x + 268, y, w - 272, 30), replaces ? "Replace set" : "Save set") || typing && _ui.Input.Enter && !full)
            {
                if (Sets.Save(_setName, look)) _setsChanged = true;
                _setName = "";
                _ui.Unfocus();
            }
            _ui.Enabled = true;
            y += 40;
            Label(full ? "That is as many sets as fit. Delete one to save another." : Sets.All.Count == 0 ? "No sets saved yet." : "Click a set to wear it.", x, ref y);

            string? delete = null;
            Look result = look;
            _ui.Grid("sets", new Box(x, y, w - 4, _y + Height - 78 - y), ref _setScroll, Sets.All.Count, 1, 68, (row, i) =>
            {
                (string name, Look set) = Sets.All[i];
                bool worn = set == look;
                if (_ui.Button(new Box(row.X, row.Y, row.W - 78, row.H), "", worn)) { result = set; _deleting = null; }
                var picture = new Box(row.X + 6, row.Y + 7, 50, 50);
                _ui.Canvas.Fill(picture, set.Body ?? 0x5F5058);
                PiecePattern front = new PiecePattern(set.Pattern, set.PatternColor);
                for (int p = 0; p < BodyParts.Count && front.Id.Length == 0; p++) if (set.PatternAt(p) is PiecePattern own && Pattern.Find(own.Id) != null) front = own;
                int pattern = Array.FindIndex(Pattern.All, p => p.Id == front.Id), hat = Array.FindIndex(Hat.All, h => h.Id == set.Hat);
                if (pattern >= 0) _ui.Canvas.Picture(picture, "patterns.png", pattern, Pattern.All.Length, front.Color ?? Pattern.All[pattern].Color);
                if (hat >= 0) _ui.Canvas.Picture(picture with { X = picture.X + 54 }, "hats.png", hat, Hat.All.Length, 0xFFFFFF);
                _ui.Canvas.Text(new Box(row.X + 118, row.Y + 6, row.W - 200, 34), name, 14, worn ? PanelUi.Back : PanelUi.Ink);
                for (int p = 0, shown = 0; p < BodyParts.Count && shown < 11; p++) // the clothes' own colors
                    if (set.PartColor(p) is int color) _ui.Canvas.Fill(new Box(row.X + 126 + shown++ * 15, row.Y + 44, 13, 10), color);
                bool sure = _deleting == name;
                if (!_ui.Button(new Box(row.X + row.W - 72, row.Y, 72, row.H), sure ? "Sure?" : "Delete", sure, 13)) return;
                if (sure) delete = name; else _deleting = name;
            });
            if (delete != null) { Sets.Delete(delete); _deleting = null; _setsChanged = true; }
            return result;
        }

        private void DrawPreview(Box box, bool ready)
        {
            bool turning = _ui.Dragged("turn", box);
            if (turning)
            {
                if (_turning) Turn = (Turn - (_ui.Input.X - _turnFrom) * 0.6f) % 360f;
                _turnFrom = _ui.Input.X;
            }
            _turning = turning;
            if (_ui.Over(box)) Zoom = Math.Max(0f, Math.Min(1f, Zoom + _ui.Input.Scroll * 0.2f));

            _ui.Canvas.Fill(box, 0x151217);
            _ui.Canvas.Preview(box, ready);
            if (!ready) _ui.Canvas.Text(box, "Your character shows up here\nonce the game has loaded.", 14, PanelUi.Dim, true);
            _ui.Canvas.Text(new Box(box.X, box.Y + box.H + 6, box.W, 22), "Drag to turn, scroll to zoom", 12, PanelUi.Dim, true);
        }

        private T Any<T>(T[] list) => list[_random.Next(list.Length)];

        private void Label(string text, float x, ref float y)
        {
            _ui.Canvas.Text(new Box(x, y, 400, 22), text, 13, PanelUi.Ink);
            y += 24;
        }

        private int Slider(string label, int value, int min, int max, float x, ref float y)
        {
            int result = _ui.Slider(label, new Box(x, y, 396, 22), value, min, max);
            y += 25;
            return result;
        }

        /// <summary>A scrolling grid of pictures with "None" first. Returns the chosen number, or -1 for none.</summary>
        private int Picker(string id, ref float scroll, int current, int count, Func<int, string> name, Action<Box, int> draw, float x, float w, ref float y, float height = 312)
        {
            int result = current;
            _ui.Grid(id, new Box(x, y, w - 4, height), ref scroll, count + 1, PickerColumns, 78, (cell, n) =>
            {
                int i = n - 1;
                if (_ui.Button(cell, i < 0 ? "None" : "", i == current)) result = i;
                if (i < 0) return;
                draw(new Box(cell.X + (cell.W - 50) / 2, cell.Y + 3, 50, 50), i);
                _ui.Canvas.Text(new Box(cell.X, cell.Y + 53, cell.W, 21), name(i), 9, i == current ? PanelUi.Back : PanelUi.Ink, true);
            });
            y += height + 8;
            return result;
        }

        private int? ColorPicker(int? color, int whenNone, string noneLabel, float x, ref float y, float cellHeight)
        {
            int? result = color;
            for (int i = 0; i < Palette.Colors.Length; i++)
            {
                var cell = new Box(x + i % Palette.Columns * 33, y + i / Palette.Columns * cellHeight, 33, cellHeight);
                int preset = Palette.Colors[i];
                if (preset == color || _ui.Over(cell)) _ui.Canvas.Fill(cell, preset == color ? 0xFFFFFF : PanelUi.Dim);
                _ui.Canvas.Fill(cell.Inset(preset == color ? 3 : 1), preset, _ui.Enabled ? 1f : 0.35f);
                if (_ui.Clicked(cell)) result = preset;
            }
            y += Palette.Colors.Length / Palette.Columns * cellHeight + 8;

            int shown = result ?? whenNone;
            int r = Slider("Red", (shown >> 16) & 255, 0, 255, x, ref y), g = Slider("Green", (shown >> 8) & 255, 0, 255, x, ref y), b = Slider("Blue", shown & 255, 0, 255, x, ref y);
            int edited = (r << 16) | (g << 8) | b;
            if (edited != shown) result = edited;

            if (_hexFor != result) { _hexText = LookCodec.ToHex(result); _hexFor = result; }
            _ui.Canvas.Text(new Box(x, y, 64, 26), "Code #", 13, _ui.Enabled ? PanelUi.Ink : PanelUi.Dim);
            if (_ui.TextField("hex", new Box(x + 64, y, 90, 26), ref _hexText, 7) && LookCodec.ParseHex(_hexText) is int parsed && parsed != result)
                result = _hexFor = parsed;
            _ui.Canvas.Fill(new Box(x + 162, y, 60, 26), result ?? whenNone, _ui.Enabled ? 1f : 0.35f);
            if (_ui.Button(new Box(x + 236, y, 160, 26), noneLabel, false, 13)) result = null;
            y += 34;
            return result;
        }
    }
}

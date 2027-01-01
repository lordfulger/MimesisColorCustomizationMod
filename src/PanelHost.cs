using System.Collections.Generic;
using System.IO;
using MimesisUi;
using UnityEngine;

namespace MimesisColors
{
    /// <summary>Opens, closes and draws the look panel.</summary>
    internal sealed class PanelHost : PanelCanvas
    {
        private const int SheetColumns = 8;

        private readonly ColorPanel _panel = new ColorPanel();
        private readonly CharacterPreview _preview = new CharacterPreview();
        private readonly Dictionary<string, Texture2D> _sheets = new Dictionary<string, Texture2D>();
        private bool _wasLocked;
        private string _notice = "";
        private float _noticeUntil;

        internal bool IsOpen { get; private set; }
        internal SavedSets Sets => _panel.Sets;
        internal bool TakeSetsChanged() => _panel.TakeSetsChanged();

        // Not whether it is visible: it fades out for a moment after it was closed.
        private static bool EscMenuShown => Hub.s != null && Hub.s.uiman != null && Hub.s.uiman.isGameMenuOpen;

        internal void Notify(string text)
        {
            _notice = text;
            _noticeUntil = Time.unscaledTime + 3f;
        }

        internal void DrawNotice()
        {
            if (Time.unscaledTime > _noticeUntil) return;
            Draw(input =>
            {
                var box = new Box((input.ScreenWidth - 420) / 2, 120, 420, 40);
                Fill(new Box(box.X - 2, box.Y - 2, box.W + 4, box.H + 4), PanelUi.Accent, 1f);
                Fill(box, PanelUi.Back, 1f);
                Text(box, _notice, 16, PanelUi.Ink, true);
            });
        }

        internal void Toggle()
        {
            IsOpen = !IsOpen;
            Listen(IsOpen);
            if (IsOpen)
            {
                GameMenus.Close();
                _wasLocked = Cursor.lockState == CursorLockMode.Locked;
                return;
            }
            _preview.Close();
            if (_wasLocked && Hub.s != null && Hub.s.inputman != null && (Hub.s.uiman == null || !Hub.s.uiman.isGameMenuOpen))
                Hub.s.inputman.SetCapturing(true);
        }

        internal void Update()
        {
            if (!IsOpen) return;
            if (_panel.TakeCloseRequest() || EscMenuShown) Toggle();
            else ReadInput();
        }

        internal void LateUpdate(Look look)
        {
            if (!IsOpen) return;
            KeepCursorFree();
            _preview.Update(look, _panel.Turn, _panel.Zoom);
        }

        internal Look Draw(Look look, string keyName)
        {
            Draw(input => look = _panel.Draw(this, input, look, keyName, _preview.Texture != null));
            return look;
        }

        public override void Picture(Box box, string sheet, int index, int count, int tint)
        {
            if (!_sheets.TryGetValue(sheet, out Texture2D picture) || picture == null)
            {
                _sheets[sheet] = picture = new Texture2D(2, 2) { hideFlags = HideFlags.HideAndDontSave };
                using Stream stream = typeof(PanelHost).Assembly.GetManifestResourceStream(sheet)!;
                using var bytes = new MemoryStream();
                stream.CopyTo(bytes);
                picture.LoadImage(bytes.ToArray());
            }
            int rows = (count + SheetColumns - 1) / SheetColumns;
            float w = 1f / SheetColumns, h = 1f / rows;
            GUI.color = ActorLook.ToColor(tint);
            GUI.DrawTextureWithTexCoords(ToRect(box), picture, new Rect(index % SheetColumns * w, 1f - (index / SheetColumns + 1) * h, w, h));
            GUI.color = Color.white;
        }

        public override void Preview(Box box, bool drawable)
        {
            if (drawable && _preview.Texture != null) GUI.DrawTexture(ToRect(box), _preview.Texture, ScaleMode.ScaleAndCrop, false);
        }
    }
}

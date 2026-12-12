using System.Collections.Generic;
using GoblinRevenge.Core;
using GoblinRevenge.Data;
using UnityEngine;

namespace GoblinRevenge.UI
{
    /// <summary>
    /// Bộ hàm vẽ IMGUI dùng chung (cùng hướng với BoardHud: không cần Canvas / package UI).
    /// Mọi toạ độ tính trên khung tham chiếu 1920x1080, tự co giãn theo màn hình.
    /// Chỉ gọi trong OnGUI.
    /// </summary>
    public static class ImGuiKit
    {
        public const float RefWidth = 1920f;
        public const float RefHeight = 1080f;

        public static readonly Color Ink = new Color(0.12f, 0.07f, 0.12f, 1f);
        public static readonly Color Cream = new Color(1f, 0.95f, 0.82f, 1f);
        public static readonly Color Gold = new Color(1f, 0.83f, 0.35f, 1f);
        public static readonly Color DarkBrown = new Color(0.23f, 0.14f, 0.08f, 1f);

        private static readonly Dictionary<Texture2D, GUIStyle> nineSliceStyles = new Dictionary<Texture2D, GUIStyle>();
        private static GUIStyle textStyle;
        private static readonly GUIContent tempContent = new GUIContent();

#if UNITY_EDITOR
        private const string EditorThemePath = "Assets/_Project/Data/UI/SO_UiTheme.asset";
        private static UiThemeSO editorTheme;
#endif

        // ---------------------------------------------------------------- Theme

        /// <summary>
        /// Theme của GameUi. Khi chạy thẳng scene phòng trong Editor (chưa qua StartMenu/Board nên chưa có GameUi)
        /// thì lấy SO_UiTheme trong project (kèm thư viện SFX) để UI vẫn đúng giao diện game. Bản build không đổi.
        /// </summary>
        public static UiThemeSO ResolveTheme()
        {
            if (GameUi.Instance != null && GameUi.Instance.Theme != null)
            {
                UiThemeSO runtimeTheme = GameUi.Instance.Theme;
                Music.SetLibrary(runtimeTheme.BoardMusic, runtimeTheme.CombatMusic, runtimeTheme.MainMenuMusic);
                return runtimeTheme;
            }

#if UNITY_EDITOR
            if (editorTheme == null)
            {
                editorTheme = UnityEditor.AssetDatabase.LoadAssetAtPath<UiThemeSO>(EditorThemePath);
            }

            if (editorTheme != null)
            {
                if (Sfx.Library == null && editorTheme.SfxLibrary != null)
                {
                    Sfx.Library = editorTheme.SfxLibrary;
                }

                if (Music.BoardClip == null && Music.CombatClip == null && Music.MainMenuClip == null)
                {
                    Music.SetLibrary(editorTheme.BoardMusic, editorTheme.CombatMusic, editorTheme.MainMenuMusic);
                }
            }

            return editorTheme;
#else
            return null;
#endif
        }

        // ---------------------------------------------------------------- Reference space

        /// <summary>Scale + căn giữa khung 1920x1080 (letterbox). Trả về matrix cũ để PopMatrix.</summary>
        public static Matrix4x4 PushCentered()
        {
            Matrix4x4 previous = GUI.matrix;
            float scale = Mathf.Min(Screen.width / RefWidth, Screen.height / RefHeight);
            float ox = (Screen.width - RefWidth * scale) * 0.5f;
            float oy = (Screen.height - RefHeight * scale) * 0.5f;
            GUI.matrix = Matrix4x4.TRS(new Vector3(ox, oy, 0f), Quaternion.identity, new Vector3(scale, scale, 1f));
            return previous;
        }

        public static void PopMatrix(Matrix4x4 previous)
        {
            GUI.matrix = previous;
        }

        /// <summary>Phủ màu toàn màn hình (gọi khi chưa push matrix).</summary>
        public static void DimScreen(float alpha)
        {
            if (Event.current.type != EventType.Repaint || alpha <= 0.001f)
            {
                return;
            }

            Color old = GUI.color;
            GUI.color = new Color(0.04f, 0.02f, 0.07f, alpha);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// <summary>Chặn click xuyên qua vùng (vd. modal) xuống các control IMGUI bên dưới.</summary>
        public static void BlockInput(Rect rect)
        {
            Event e = Event.current;
            if ((e.type == EventType.MouseDown || e.type == EventType.MouseUp) && rect.Contains(e.mousePosition))
            {
                e.Use();
            }
        }

        // ---------------------------------------------------------------- Textures

        public static void Tex(Rect rect, Texture texture, float alpha = 1f, ScaleMode mode = ScaleMode.ScaleToFit)
        {
            if (texture == null || Event.current.type != EventType.Repaint)
            {
                return;
            }

            Color old = GUI.color;
            if (alpha < 1f)
            {
                GUI.color = new Color(old.r, old.g, old.b, old.a * alpha);
            }

            GUI.DrawTexture(rect, texture, mode, true);
            GUI.color = old;
        }

        public static void Tint(Rect rect, Texture texture, Color tint)
        {
            if (texture == null || Event.current.type != EventType.Repaint)
            {
                return;
            }

            Color old = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(rect, texture, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }

        public static void DrawSprite(Rect rect, Sprite sprite, float alpha = 1f)
        {
            if (sprite != null)
            {
                Tex(rect, sprite.texture, alpha);
            }
        }

        /// <summary>Vẽ texture kéo giãn kiểu 9-slice (giữ nguyên góc).</summary>
        public static void NineSlice(Rect rect, Texture2D texture, int border)
        {
            if (texture == null || Event.current.type != EventType.Repaint)
            {
                return;
            }

            if (!nineSliceStyles.TryGetValue(texture, out GUIStyle style) || style == null)
            {
                style = new GUIStyle { border = new RectOffset(border, border, border, border) };
                style.normal.background = texture;
                nineSliceStyles[texture] = style;
            }

            style.Draw(rect, GUIContent.none, false, false, false, false);
        }

        /// <summary>Panel 9-slice: border vẽ ra theo <paramref name="drawBorder"/> px (texture được scale tương ứng).</summary>
        public static void Panel(Rect rect, Texture2D texture, int sourceBorder, float drawBorder)
        {
            if (texture == null)
            {
                return;
            }

            // GUIStyle 9-slice vẽ góc đúng kích thước pixel nguồn → scale cục bộ để góc to/nhỏ theo drawBorder.
            float k = Mathf.Max(0.05f, drawBorder / Mathf.Max(1, sourceBorder));
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = previous * Matrix4x4.TRS(new Vector3(rect.x, rect.y, 0f), Quaternion.identity, new Vector3(k, k, 1f));
            NineSlice(new Rect(0f, 0f, rect.width / k, rect.height / k), texture, sourceBorder);
            GUI.matrix = previous;
        }

        // ---------------------------------------------------------------- Text

        private static GUIStyle TextStyle
        {
            get
            {
                if (textStyle == null)
                {
                    textStyle = new GUIStyle(GUI.skin.label) { richText = true, clipping = TextClipping.Overflow };
                    textStyle.padding = new RectOffset(0, 0, 0, 0);
                    textStyle.margin = new RectOffset(0, 0, 0, 0);
                }

                return textStyle;
            }
        }

        public static void Text(Rect rect, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter,
            bool bold = true, bool shadow = true, bool wrap = false)
        {
            if (string.IsNullOrEmpty(text) || Event.current.type != EventType.Repaint)
            {
                return;
            }

            GUIStyle style = TextStyle;
            style.fontSize = size;
            style.alignment = anchor;
            style.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            style.wordWrap = wrap;
            tempContent.text = text;

            if (shadow)
            {
                float o = Mathf.Max(1.5f, size * 0.08f);
                style.normal.textColor = new Color(Ink.r, Ink.g, Ink.b, color.a * 0.9f);
                style.Draw(new Rect(rect.x + o, rect.y + o, rect.width, rect.height), tempContent, false, false, false, false);
            }

            style.normal.textColor = color;
            style.Draw(rect, tempContent, false, false, false, false);
        }

        /// <summary>Chữ có viền đậm (vẽ 8 hướng) cho tiêu đề trên banner.</summary>
        public static void OutlinedText(Rect rect, string text, int size, Color color, float outline = 2.5f,
            TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            if (string.IsNullOrEmpty(text) || Event.current.type != EventType.Repaint)
            {
                return;
            }

            GUIStyle style = TextStyle;
            style.fontSize = size;
            style.alignment = anchor;
            style.fontStyle = FontStyle.Bold;
            style.wordWrap = false;
            tempContent.text = text;

            while (style.fontSize > 16 && style.CalcSize(tempContent).x + outline * 2f > rect.width)
            {
                style.fontSize--;
            }

            style.normal.textColor = Ink;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                var r = new Rect(rect.x + Mathf.Cos(a) * outline, rect.y + Mathf.Sin(a) * outline, rect.width, rect.height);
                style.Draw(r, tempContent, false, false, false, false);
            }

            style.normal.textColor = color;
            style.Draw(rect, tempContent, false, false, false, false);
        }

        // ---------------------------------------------------------------- Buttons

        public static bool IsHover(Rect rect)
        {
            return rect.Contains(Event.current.mousePosition);
        }

        public static Rect Grow(Rect rect, float amount)
        {
            return new Rect(rect.x - amount, rect.y - amount, rect.width + amount * 2f, rect.height + amount * 2f);
        }

        /// <summary>Vùng bấm trong suốt (không vẽ gì). Trả về true khi click.</summary>
        public static bool HitArea(Rect rect)
        {
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        /// <summary>Nút dùng texture của game (gold / green / red...). Hover phóng nhẹ, giữ chuột đổi sang texture "pressed".</summary>
        public static bool Button(Rect rect, string label, Texture2D normal, Texture2D pressed, int fontSize,
            Color textColor, bool enabled = true, Texture2D disabled = null)
        {
            bool hover = enabled && IsHover(rect);
            bool down = hover && PointerState.IsLeftDown();
            Rect drawRect = hover && !down ? Grow(rect, 3f) : rect;

            Texture2D tex = !enabled ? (disabled != null ? disabled : normal) : (down && pressed != null ? pressed : normal);
            Tex(drawRect, tex, 1f, ScaleMode.StretchToFill);
            float labelOffset = down ? 3f : 0f;
            var labelRect = new Rect(drawRect.x, drawRect.y - drawRect.height * 0.05f + labelOffset, drawRect.width, drawRect.height);
            Text(labelRect, label, fontSize, enabled ? textColor : new Color(0.85f, 0.85f, 0.85f, 1f));

            bool wasEnabled = GUI.enabled;
            GUI.enabled = enabled;
            bool clicked = HitArea(rect);
            GUI.enabled = wasEnabled;
            if (clicked && enabled)
            {
                Sfx.Play(SfxId.UiClick, 0.8f);
            }

            return clicked && enabled;
        }

        /// <summary>Nút chỉ là 1 icon (túi đồ, nút đóng...).</summary>
        public static bool IconButton(Rect rect, Texture icon)
        {
            bool hover = IsHover(rect);
            Tex(hover ? Grow(rect, rect.width * 0.06f) : rect, icon);
            bool clicked = HitArea(rect);
            if (clicked)
            {
                Sfx.Play(SfxId.UiClick, 0.8f);
            }

            return clicked;
        }

        // ---------------------------------------------------------------- Game items

        /// <summary>
        /// Vẽ lá Card đầy đủ: ảnh Card (khung + art) rồi điền tên vào băng tiêu đề và mô tả vào ô chữ trống phía dưới.
        /// Toạ độ băng chữ đo theo ảnh Card 384x512 trong Art/Items/Cards/Full.
        /// </summary>
        public static void Card(Rect rect, CardDataSO card, bool showDescription, Texture2D fallbackBack = null)
        {
            if (card == null)
            {
                Tex(rect, fallbackBack);
                return;
            }

            if (card.CardSprite != null)
            {
                DrawSprite(rect, card.CardSprite);
            }
            else
            {
                Tex(rect, fallbackBack);
                DrawSprite(new Rect(rect.x + rect.width * 0.15f, rect.y + rect.height * 0.2f, rect.width * 0.7f, rect.height * 0.4f), card.Artwork);
            }

            float w = rect.width;
            float h = rect.height;
            var titleRect = new Rect(rect.x + w * 0.19f, rect.y + h * 0.078f, w * 0.68f, h * 0.07f);
            Text(titleRect, card.DisplayName, Mathf.Max(10, Mathf.RoundToInt(h * 0.052f)), DarkBrown, TextAnchor.MiddleCenter, true, false);

            if (showDescription)
            {
                var descRect = new Rect(rect.x + w * 0.14f, rect.y + h * 0.705f, w * 0.72f, h * 0.215f);
                Text(descRect, card.Description, Mathf.Max(9, Mathf.RoundToInt(h * 0.036f)), DarkBrown,
                    TextAnchor.MiddleCenter, false, false, true);
            }
        }

        /// <summary>Icon Stone ở đúng cấp + huy hiệu cấp (Lv1–Lv3) ở góc.</summary>
        public static void Stone(Rect rect, StoneDataSO stone, int level, UiThemeSO theme, bool showBadge = true)
        {
            if (stone == null)
            {
                return;
            }

            Sprite icon = stone.GetLevelStats(Mathf.Max(1, level)).Icon;
            if (icon == null)
            {
                icon = stone.GetLevelStats(1).Icon;
            }

            DrawSprite(rect, icon);

            if (showBadge && theme != null && level > 0)
            {
                float b = rect.width * 0.36f;
                Tex(new Rect(rect.xMax - b * 0.85f, rect.yMax - b * 0.95f, b, b), theme.GetStoneBadge(level));
            }
        }
    }

    /// <summary>Trạng thái chuột trái qua Input System (project chỉ bật Input System mới).</summary>
    internal static class PointerState
    {
        public static bool IsLeftDown()
        {
            UnityEngine.InputSystem.Mouse mouse = UnityEngine.InputSystem.Mouse.current;
            return mouse != null && mouse.leftButton.isPressed;
        }
    }
}

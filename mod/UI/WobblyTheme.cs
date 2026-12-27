using System;
using System.Collections.Generic;
using FMODUnity;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace WobblyLifeDecrypted.UI
{
    public enum WobblyButtonVariant
    {
        Amber,
        PrimaryGreen,
        DangerRed,
        SubtleDark,
        Tab
    }

    /// <summary>
    /// Authentic Wobbly Life golden-amber UI theme, procedural 9-sliced cartoon sprites,
    /// native game TMP font discovery, and FMOD UI audio helpers.
    /// </summary>
    internal static class WobblyTheme
    {
        // Authentic Wobbly Life Pause & Options palette
        public static readonly Color OutlineDark = Hex(0x140D05);
        public static readonly Color FrameTop = Hex(0xF0B62A);
        public static readonly Color FrameBottom = Hex(0xD69312);
        public static readonly Color FrameHighlight = Hex(0xF7D552);
        public static readonly Color FrameShadow = Hex(0xB6760D);

        public static readonly Color HeaderTop = Hex(0xD49218);
        public static readonly Color HeaderBottom = Hex(0xB0700E);

        public static readonly Color WellTop = Hex(0x9E6313);
        public static readonly Color WellBottom = Hex(0x834E0C);
        public static readonly Color WellCardTop = Hex(0xBD7C1A);
        public static readonly Color WellCardBottom = Hex(0xA66914);

        public static readonly Color BtnAmberTop = Hex(0xF2B92C);
        public static readonly Color BtnAmberBottom = Hex(0xDC9814);
        public static readonly Color BtnAmberHi = Hex(0xF8DA5C);
        public static readonly Color BtnAmberLo = Hex(0xB7770D);

        public static readonly Color BtnHoverTop = Hex(0xFFC126);
        public static readonly Color BtnHoverBottom = Hex(0xFA9A00);
        public static readonly Color SelectionHalo = Hex(0xFAF089);

        public static readonly Color BtnGreenTop = Hex(0x5BD05E);
        public static readonly Color BtnGreenBottom = Hex(0x3B9E3E);
        public static readonly Color BtnGreenHi = Hex(0x8BE889);
        public static readonly Color BtnGreenLo = Hex(0x28732B);
        public static readonly Color BtnGreenHoverTop = Hex(0x6DE070);
        public static readonly Color BtnGreenHoverBottom = Hex(0x47B54B);

        public static readonly Color BtnRedTop = Hex(0xEA5D50);
        public static readonly Color BtnRedBottom = Hex(0xC9392C);
        public static readonly Color BtnRedHi = Hex(0xF88A7E);
        public static readonly Color BtnRedLo = Hex(0x96241B);
        public static readonly Color BtnRedHoverTop = Hex(0xF56E61);
        public static readonly Color BtnRedHoverBottom = Hex(0xDC4538);

        public static readonly Color BtnDarkTop = Hex(0x7E4B0E);
        public static readonly Color BtnDarkBottom = Hex(0x633909);
        public static readonly Color BtnDarkHi = Hex(0x9C6219);
        public static readonly Color BtnDarkLo = Hex(0x4A2906);

        public static readonly Color InputBgTop = Hex(0xFFF8E3);
        public static readonly Color InputBgBottom = Hex(0xF5E7BE);

        public static readonly Color HudBgTop = new Color(0.18f, 0.11f, 0.04f, 0.92f);
        public static readonly Color HudBgBottom = new Color(0.12f, 0.07f, 0.02f, 0.94f);
        public static readonly Color HudRimGold = Hex(0xE8AA1E);

        public static readonly Color TextLight = Color.white;
        public static readonly Color TextCream = Hex(0xFFF6D6);
        public static readonly Color TextGold = Hex(0xFFE57F);
        public static readonly Color TextDark = Hex(0x2A1704);
        public static readonly Color TextMutedDark = Hex(0x73522B);

        public static readonly Color StatusConnected = Hex(0x52D65B);
        public static readonly Color StatusDisconnected = Hex(0xF0685A);
        public static readonly Color AccentSky = Hex(0x6CD8FF);

        // Cached procedural 9-sliced sprites
        private static bool _spritesInitialized;
        public static Sprite PanelOuterSprite { get; private set; }
        public static Sprite HeaderBarSprite { get; private set; }
        public static Sprite WellSprite { get; private set; }
        public static Sprite CardSprite { get; private set; }
        public static Sprite InputSprite { get; private set; }
        public static Sprite ProgressTrackSprite { get; private set; }
        public static Sprite ProgressFillBlueSprite { get; private set; }
        public static Sprite ProgressFillGreenSprite { get; private set; }
        public static Sprite HudPillSprite { get; private set; }
        public static Sprite CircleDotSprite { get; private set; }
        public static Sprite ScrollHandleSprite { get; private set; }

        public static Sprite BtnAmberNormal { get; private set; }
        public static Sprite BtnAmberHover { get; private set; }
        public static Sprite BtnGreenNormal { get; private set; }
        public static Sprite BtnGreenHover { get; private set; }
        public static Sprite BtnRedNormal { get; private set; }
        public static Sprite BtnRedHover { get; private set; }
        public static Sprite BtnDarkNormal { get; private set; }
        public static Sprite BtnDarkHover { get; private set; }
        public static Sprite TabActiveSprite { get; private set; }
        public static Sprite TabInactiveSprite { get; private set; }

        // Native game font cache
        private static TMP_FontAsset _cachedFont;
        private static Material _outlinedLightMaterial;
        private static bool _foundNativeNonDefaultFont;
        private static float _nextFontScanTime;

        public static TMP_FontAsset Font => _cachedFont ?? ResolveGameFont(force: true);
        public static Material OutlinedLightMaterial => _outlinedLightMaterial;

        public static void EnsureInitialized()
        {
            if (!_spritesInitialized)
            {
                _spritesInitialized = true;
                BuildSprites();
            }
            ResolveGameFont(force: false);
        }

        /// <summary>
        /// Locates Wobbly Life's loaded TMP_FontAsset at runtime so our UI matches the native font.
        /// Never mutates any game-owned material; clones a dedicated outlined material for crisp headers.
        /// </summary>
        public static TMP_FontAsset ResolveGameFont(bool force)
        {
            if (!force && _foundNativeNonDefaultFont && _cachedFont != null)
            {
                return _cachedFont;
            }
            if (!force && Time.unscaledTime < _nextFontScanTime && _cachedFont != null)
            {
                return _cachedFont;
            }
            _nextFontScanTime = Time.unscaledTime + 2f;

            TMP_FontAsset candidate = null;

            // 1. Prefer a font currently used by Wobbly Life's own TMP texts in the scene
            try
            {
                var sceneTexts = UnityEngine.Object.FindObjectsOfType<TextMeshProUGUI>();
                foreach (var t in sceneTexts)
                {
                    if (t == null || t.font == null) continue;
                    if (t.transform.root != null && t.transform.root.name.StartsWith("WobblyLifeDecrypted", StringComparison.Ordinal))
                    {
                        continue;
                    }
                    if (!IsFallbackUnityFont(t.font))
                    {
                        candidate = t.font;
                        _foundNativeNonDefaultFont = true;
                        break;
                    }
                    if (candidate == null)
                    {
                        candidate = t.font;
                    }
                }
            }
            catch
            {
                // Ignore if scene is transitioning
            }

            // 2. Check TMP_Settings fallback/default fonts (populated by FontSelectorScriptableObject)
            if (!_foundNativeNonDefaultFont && TMP_Settings.instance != null)
            {
                if (TMP_Settings.fallbackFontAssets != null)
                {
                    foreach (var fb in TMP_Settings.fallbackFontAssets)
                    {
                        if (fb != null && !IsFallbackUnityFont(fb))
                        {
                            candidate = fb;
                            _foundNativeNonDefaultFont = true;
                            break;
                        }
                    }
                }
                if (candidate == null && TMP_Settings.defaultFontAsset != null)
                {
                    candidate = TMP_Settings.defaultFontAsset;
                    if (!IsFallbackUnityFont(candidate))
                    {
                        _foundNativeNonDefaultFont = true;
                    }
                }
            }

            // 3. Fallback to any loaded TMP_FontAsset in memory
            if (!_foundNativeNonDefaultFont)
            {
                var allFonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
                foreach (var f in allFonts)
                {
                    if (f == null) continue;
                    if (!IsFallbackUnityFont(f))
                    {
                        candidate = f;
                        _foundNativeNonDefaultFont = true;
                        break;
                    }
                    if (candidate == null)
                    {
                        candidate = f;
                    }
                }
            }

            if (candidate != null && candidate != _cachedFont)
            {
                _cachedFont = candidate;
                BuildOutlinedMaterial(candidate);
            }

            return _cachedFont;
        }

        /// <summary>
        /// Refreshes all TMP text components under root if a better native game font has loaded.
        /// </summary>
        public static void TryRefreshFontsUnder(Transform root)
        {
            if (root == null || _foundNativeNonDefaultFont)
            {
                return;
            }
            var prev = _cachedFont;
            var resolved = ResolveGameFont(force: false);
            if (resolved != null && resolved != prev)
            {
                foreach (var tmp in root.GetComponentsInChildren<TextMeshProUGUI>(includeInactive: true))
                {
                    if (tmp == null) continue;
                    bool isDarkText = tmp.color == TextDark || tmp.color == TextMutedDark;
                    bool wantsOutline = !isDarkText && (tmp.fontStyle & FontStyles.Bold) != 0;
                    tmp.font = resolved;
                    if (wantsOutline && _outlinedLightMaterial != null)
                    {
                        tmp.fontSharedMaterial = _outlinedLightMaterial;
                    }
                }
                foreach (var field in root.GetComponentsInChildren<TMP_InputField>(includeInactive: true))
                {
                    if (field != null)
                    {
                        field.fontAsset = resolved;
                    }
                }
            }
        }

        private static bool IsFallbackUnityFont(TMP_FontAsset font)
        {
            if (font == null || string.IsNullOrEmpty(font.name)) return true;
            return font.name.IndexOf("LiberationSans", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void BuildOutlinedMaterial(TMP_FontAsset font)
        {
            if (_outlinedLightMaterial != null)
            {
                UnityEngine.Object.Destroy(_outlinedLightMaterial);
                _outlinedLightMaterial = null;
            }
            if (font == null || font.material == null)
            {
                return;
            }
            try
            {
                var mat = new Material(font.material);
                mat.name = "WobblyDecrypted_TMP_Outlined";
                mat.hideFlags = HideFlags.HideAndDontSave;
                if (mat.HasProperty(ShaderUtilities.ID_OutlineWidth))
                {
                    mat.EnableKeyword("OUTLINE_ON");
                    mat.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0.08f, 0.05f, 0.02f, 0.95f));
                    mat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.14f);
                }
                if (mat.HasProperty(ShaderUtilities.ID_UnderlayColor))
                {
                    mat.EnableKeyword("UNDERLAY_ON");
                    mat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0.07f, 0.04f, 0.01f, 0.78f));
                    mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
                    mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.55f);
                    mat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.18f);
                    mat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.12f);
                }
                _outlinedLightMaterial = mat;
            }
            catch
            {
                _outlinedLightMaterial = null;
            }
        }

        public static void PlayClick()
        {
            try
            {
                RuntimeManager.PlayOneShot("event:/UI/UI_ButtonClick");
            }
            catch
            {
                // FMOD bank not loaded yet or audio disabled
            }
        }

        public static void PlayHover()
        {
            try
            {
                RuntimeManager.PlayOneShot("event:/UI/UI_ButtonHover");
            }
            catch
            {
                // Ignore
            }
        }

        private static void BuildSprites()
        {
            PanelOuterSprite = CreateBeveledSprite(64, 16f, 3.5f, 0f, OutlineDark, FrameTop, FrameBottom, FrameHighlight, FrameShadow, Color.clear, recessed: false);
            HeaderBarSprite = CreateBeveledSprite(64, 12f, 2.5f, 0f, OutlineDark, HeaderTop, HeaderBottom, FrameHighlight, FrameShadow, Color.clear, recessed: false);
            WellSprite = CreateBeveledSprite(64, 12f, 2.5f, 0f, OutlineDark, WellTop, WellBottom, Hex(0x6D3F08), Hex(0xB8781C), Color.clear, recessed: true);
            CardSprite = CreateBeveledSprite(64, 11f, 2.2f, 0f, OutlineDark, WellCardTop, WellCardBottom, Hex(0xDF9C2B), Hex(0x88510D), Color.clear, recessed: false);
            InputSprite = CreateBeveledSprite(64, 10f, 2.5f, 0f, OutlineDark, InputBgTop, InputBgBottom, Hex(0xE8D6A4), Color.white, Color.clear, recessed: true);

            ProgressTrackSprite = CreateBeveledSprite(48, 12f, 2.2f, 0f, OutlineDark, Hex(0x5A3509), Hex(0x472806), Hex(0x3B2004), Hex(0x7D4D12), Color.clear, recessed: true);
            ProgressFillBlueSprite = CreateBeveledSprite(48, 10f, 0f, 0f, Color.clear, Hex(0x4AC8FF), Hex(0x1D8FD6), Hex(0x9EE5FF), Hex(0x146AA3), Color.clear, recessed: false);
            ProgressFillGreenSprite = CreateBeveledSprite(48, 10f, 0f, 0f, Color.clear, Hex(0x6BE06E), Hex(0x36A83A), Hex(0xB1F5B2), Hex(0x257A28), Color.clear, recessed: false);

            HudPillSprite = CreateBeveledSprite(64, 14f, 2.5f, 2.2f, OutlineDark, HudBgTop, HudBgBottom, new Color(1f, 0.85f, 0.38f, 0.25f), new Color(0f, 0f, 0f, 0.4f), HudRimGold, recessed: false);
            ScrollHandleSprite = CreateBeveledSprite(32, 8f, 1.5f, 0f, OutlineDark, BtnAmberTop, BtnAmberBottom, BtnAmberHi, BtnAmberLo, Color.clear, recessed: false);
            CircleDotSprite = CreateCircleSprite(32);

            BtnAmberNormal = CreateBeveledSprite(64, 12f, 2.8f, 0f, OutlineDark, BtnAmberTop, BtnAmberBottom, BtnAmberHi, BtnAmberLo, Color.clear, recessed: false);
            BtnAmberHover = CreateBeveledSprite(64, 12f, 2.6f, 2.8f, OutlineDark, BtnHoverTop, BtnHoverBottom, SelectionHalo, BtnAmberLo, SelectionHalo, recessed: false);

            BtnGreenNormal = CreateBeveledSprite(64, 12f, 2.8f, 0f, OutlineDark, BtnGreenTop, BtnGreenBottom, BtnGreenHi, BtnGreenLo, Color.clear, recessed: false);
            BtnGreenHover = CreateBeveledSprite(64, 12f, 2.6f, 2.8f, OutlineDark, BtnGreenHoverTop, BtnGreenHoverBottom, BtnGreenHi, BtnGreenLo, SelectionHalo, recessed: false);

            BtnRedNormal = CreateBeveledSprite(64, 12f, 2.8f, 0f, OutlineDark, BtnRedTop, BtnRedBottom, BtnRedHi, BtnRedLo, Color.clear, recessed: false);
            BtnRedHover = CreateBeveledSprite(64, 12f, 2.6f, 2.8f, OutlineDark, BtnRedHoverTop, BtnRedHoverBottom, BtnRedHi, BtnRedLo, SelectionHalo, recessed: false);

            BtnDarkNormal = CreateBeveledSprite(64, 10f, 2.4f, 0f, OutlineDark, BtnDarkTop, BtnDarkBottom, BtnDarkHi, BtnDarkLo, Color.clear, recessed: false);
            BtnDarkHover = CreateBeveledSprite(64, 10f, 2.4f, 2.4f, OutlineDark, WellCardTop, WellCardBottom, FrameHighlight, BtnDarkLo, SelectionHalo, recessed: false);

            TabActiveSprite = CreateBeveledSprite(64, 11f, 2.6f, 2.2f, OutlineDark, BtnHoverTop, BtnHoverBottom, SelectionHalo, BtnAmberLo, SelectionHalo, recessed: false);
            TabInactiveSprite = CreateBeveledSprite(64, 11f, 2.4f, 0f, OutlineDark, Hex(0xB87818), Hex(0x9A5E10), Hex(0xD39228), Hex(0x7B480A), Color.clear, recessed: false);
        }

        private static Sprite CreateBeveledSprite(
            int size,
            float radius,
            float outlineWidth,
            float haloWidth,
            Color outlineColor,
            Color topColor,
            Color bottomColor,
            Color topLipColor,
            Color bottomLipColor,
            Color haloColor,
            bool recessed)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            float inset = haloWidth + 1f;
            float innerHalf = half - inset;
            float r = Mathf.Min(radius, innerHalf - 1f);

            for (int y = 0; y < size; y++)
            {
                float py = y + 0.5f - half;
                float tVert = Mathf.Clamp01((y - inset) / Mathf.Max(1f, size - inset * 2f));
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f - half;
                    float sdf = RoundedBoxSdf(px, py, innerHalf, innerHalf, r);

                    // Outside halo
                    float outerEdge = haloWidth;
                    if (sdf > outerEdge + 1f)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    Color col = Color.Lerp(bottomColor, topColor, tVert);

                    // Top highlight / bottom bevel inside the fill
                    float fillInset = -outlineWidth;
                    float distFromTop = (innerHalf - outlineWidth) - py;
                    float distFromBottom = py - (-innerHalf + outlineWidth);
                    if (sdf < fillInset)
                    {
                        if (distFromTop >= 0f && distFromTop < 3.5f)
                        {
                            float lip = 1f - distFromTop / 3.5f;
                            col = Color.Lerp(col, topLipColor, lip * (recessed ? 0.55f : 0.72f));
                        }
                        else if (distFromBottom >= 0f && distFromBottom < 3.5f)
                        {
                            float lip = 1f - distFromBottom / 3.5f;
                            col = Color.Lerp(col, bottomLipColor, lip * (recessed ? 0.35f : 0.65f));
                        }
                    }

                    // Cartoon outline band: [-outlineWidth, 0]
                    if (outlineWidth > 0.01f)
                    {
                        float outlineBlend = Mathf.Clamp01((sdf - fillInset) + 0.5f);
                        col = Color.Lerp(col, outlineColor, outlineBlend);
                    }

                    // Optional selection halo / golden rim outside outline: [0, haloWidth]
                    if (haloWidth > 0.01f && sdf > -0.5f)
                    {
                        float haloBlend = Mathf.Clamp01(sdf + 0.5f);
                        col = Color.Lerp(col, haloColor, haloBlend);
                    }

                    // Anti-aliased outer alpha
                    float alpha = Mathf.Clamp01(outerEdge + 0.5f - sdf);
                    col.a *= alpha;
                    pixels[y * size + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);

            int border = Mathf.Clamp(Mathf.CeilToInt(radius + outlineWidth + haloWidth + 2f), 8, size / 2 - 2);
            var sprite = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(border, border, border, border)
            );
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        private static Sprite CreateCircleSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            float r = half - 1.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - half;
                    float dy = y + 0.5f - half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(r + 0.5f - d);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        private static float RoundedBoxSdf(float px, float py, float bx, float by, float r)
        {
            float qx = Mathf.Abs(px) - (bx - r);
            float qy = Mathf.Abs(py) - (by - r);
            float outX = Mathf.Max(qx, 0f);
            float outY = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(outX * outX + outY * outY) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        public static Color Hex(int rgb, float alpha = 1f)
        {
            return new Color(
                ((rgb >> 16) & 0xFF) / 255f,
                ((rgb >> 8) & 0xFF) / 255f,
                (rgb & 0xFF) / 255f,
                alpha
            );
        }

        // ---------------- uGUI Factory Helpers ----------------

        public static GameObject CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, worldPositionStays: false);
            return go;
        }

        public static Image CreateSlicedImage(string name, Transform parent, Sprite sprite, Color? tint = null)
        {
            var go = CreateRect(name, parent);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = tint ?? Color.white;
            return img;
        }

        public static TextMeshProUGUI CreateLabel(
            string name,
            Transform parent,
            string text,
            float fontSize = 15f,
            Color? color = null,
            TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft,
            bool bold = true,
            bool outlined = true)
        {
            var go = CreateRect(name, parent);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            var font = Font;
            if (font != null)
            {
                tmp.font = font;
                if (outlined && _outlinedLightMaterial != null)
                {
                    tmp.fontSharedMaterial = _outlinedLightMaterial;
                }
            }
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color ?? TextLight;
            tmp.alignment = alignment;
            tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            tmp.enableWordWrapping = true;
            tmp.raycastTarget = false;
            return tmp;
        }

        public static Button CreateButton(
            string name,
            Transform parent,
            string label,
            WobblyButtonVariant variant,
            UnityAction onClick,
            float height = 36f,
            float fontSize = 15f,
            float? fixedWidth = null)
        {
            GetButtonSprites(variant, out var normalSprite, out var hoverSprite);

            var img = CreateSlicedImage(name, parent, normalSprite);
            var le = img.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            if (fixedWidth.HasValue)
            {
                le.preferredWidth = fixedWidth.Value;
                le.minWidth = fixedWidth.Value;
                le.flexibleWidth = 0f;
            }
            else
            {
                le.flexibleWidth = 1f;
            }

            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;
            if (onClick != null)
            {
                btn.onClick.AddListener(onClick);
            }

            var fx = img.gameObject.AddComponent<WobblyButtonFx>();
            fx.Configure(img, normalSprite, hoverSprite);

            var tmp = CreateLabel("Label", img.transform, label, fontSize, TextLight, TextAlignmentOptions.Center, bold: true, outlined: true);
            StretchFill(tmp.rectTransform, 8f, 4f, 8f, 4f);

            return btn;
        }

        public static void GetButtonSprites(WobblyButtonVariant variant, out Sprite normal, out Sprite hover)
        {
            switch (variant)
            {
                case WobblyButtonVariant.PrimaryGreen:
                    normal = BtnGreenNormal;
                    hover = BtnGreenHover;
                    break;
                case WobblyButtonVariant.DangerRed:
                    normal = BtnRedNormal;
                    hover = BtnRedHover;
                    break;
                case WobblyButtonVariant.SubtleDark:
                    normal = BtnDarkNormal;
                    hover = BtnDarkHover;
                    break;
                case WobblyButtonVariant.Tab:
                    normal = TabInactiveSprite;
                    hover = TabActiveSprite;
                    break;
                default:
                    normal = BtnAmberNormal;
                    hover = BtnAmberHover;
                    break;
            }
        }

        public static TMP_InputField CreateInputField(
            string name,
            Transform parent,
            string placeholder,
            string initialValue = "",
            bool isPassword = false,
            float height = 34f,
            float fontSize = 14f)
        {
            var bg = CreateSlicedImage(name, parent, InputSprite);
            var le = bg.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            le.flexibleWidth = 1f;

            var viewport = CreateRect("TextArea", bg.transform);
            viewport.AddComponent<RectMask2D>();
            StretchFill(viewport.GetComponent<RectTransform>(), 10f, 4f, 10f, 4f);

            var phTmp = CreateLabel("Placeholder", viewport.transform, placeholder, fontSize, TextMutedDark, TextAlignmentOptions.MidlineLeft, bold: false, outlined: false);
            phTmp.fontStyle = FontStyles.Italic;
            phTmp.enableWordWrapping = false;
            StretchFill(phTmp.rectTransform);

            var textTmp = CreateLabel("Text", viewport.transform, "", fontSize, TextDark, TextAlignmentOptions.MidlineLeft, bold: true, outlined: false);
            textTmp.enableWordWrapping = false;
            StretchFill(textTmp.rectTransform);

            var input = bg.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = bg;
            input.textViewport = viewport.GetComponent<RectTransform>();
            input.textComponent = textTmp;
            input.placeholder = phTmp;
            input.fontAsset = Font;
            input.pointSize = fontSize;
            input.caretColor = TextDark;
            input.selectionColor = new Color(0.95f, 0.72f, 0.16f, 0.45f);
            input.contentType = isPassword ? TMP_InputField.ContentType.Password : TMP_InputField.ContentType.Standard;
            input.text = initialValue ?? "";

            return input;
        }

        public static ScrollRect CreateScrollView(string name, Transform parent, out RectTransform content, float minHeight = 140f)
        {
            var well = CreateSlicedImage(name, parent, WellSprite);
            var le = well.gameObject.AddComponent<LayoutElement>();
            le.minHeight = minHeight;
            le.flexibleHeight = 1f;
            le.flexibleWidth = 1f;

            var scroll = well.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 32f;

            var viewport = CreateRect("Viewport", well.transform);
            viewport.AddComponent<RectMask2D>();
            var vpImg = viewport.AddComponent<Image>();
            vpImg.color = Color.clear;
            var vpRt = viewport.GetComponent<RectTransform>();
            StretchFill(vpRt, 8f, 8f, 20f, 8f);
            scroll.viewport = vpRt;

            var contentGo = CreateRect("Content", viewport.transform);
            content = contentGo.GetComponent<RectTransform>();
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;

            var vlg = contentGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(4, 4, 4, 4);
            vlg.spacing = 5f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = contentGo.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;

            // Vertical scrollbar
            var sbGo = CreateRect("Scrollbar", well.transform);
            var sbRt = sbGo.GetComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(1f, 0f);
            sbRt.anchorMax = new Vector2(1f, 1f);
            sbRt.pivot = new Vector2(1f, 0.5f);
            sbRt.offsetMin = new Vector2(-16f, 8f);
            sbRt.offsetMax = new Vector2(-5f, -8f);

            var sbBg = sbGo.AddComponent<Image>();
            sbBg.sprite = ProgressTrackSprite;
            sbBg.type = Image.Type.Sliced;

            var slidingArea = CreateRect("SlidingArea", sbGo.transform);
            StretchFill(slidingArea.GetComponent<RectTransform>(), 2f, 2f, 2f, 2f);

            var handle = CreateSlicedImage("Handle", slidingArea.transform, ScrollHandleSprite);
            StretchFill(handle.rectTransform);

            var scrollbar = sbGo.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.handleRect = handle.rectTransform;
            scrollbar.targetGraphic = handle;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
            scroll.verticalScrollbarSpacing = 4f;

            return scroll;
        }

        public static void StretchFill(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }
    }
}

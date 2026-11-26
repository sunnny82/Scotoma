using TMPro;
using UnityEngine;
using Scotoma.Core;

namespace Scotoma.UI
{
    /// <summary>
    /// 스코토마 전역 공포 톤 UI 테마, 번들 내장 다국어(KO/EN/JA/ZH) 폰트(SIL OFL 1.1),
    /// TMP SDF 폰트 에셋 및 커스텀 호러 커서 단일 공급원 (G3-01, G3-07).
    /// OS 동적 폰트(Malgun Gothic) 의존과 평면 단색 AI/프로토타입 박스 인상을 제거하고,
    /// 에이징 임상 서류·CRT 격리 단말·산업용 부식 철제 패널 텍스처를 1회 생성 후 정적 캐싱합니다.
    /// </summary>
    public static class ScotomaUiTheme
    {
        public const string CustomCursorResourcePath = "UI/Scotoma_HorrorCursor";
        public const string TmpPrimaryFontResourcePath = "Fonts/ScotomaUI_Sans_SDF";
        public const string TmpCjkFallbackFontResourcePath = "Fonts/ScotomaUI_CJK_SDF";
        public static readonly Vector2 CustomCursorHotspot = new Vector2(6.0f, 6.0f);
        // 저채도 생존 공포 팔레트 (Main.unity 격리 감시 단말 톤 통일)
        public static readonly Color VoidBackdrop = new Color(0.02f, 0.028f, 0.032f, 0.88f);
        public static readonly Color BoneWhiteText = new Color(0.88f, 0.89f, 0.84f, 1.0f);
        public static readonly Color MutedAshText = new Color(0.58f, 0.63f, 0.61f, 1.0f);
        public static readonly Color OxidizedTeal = new Color(0.38f, 0.69f, 0.64f, 1.0f);
        public static readonly Color DriedCrimson = new Color(0.76f, 0.18f, 0.16f, 1.0f);
        public static readonly Color AmberWarning = new Color(0.84f, 0.62f, 0.28f, 1.0f);
        public static readonly Color InkCharcoal = new Color(0.11f, 0.11f, 0.10f, 1.0f);
        public static readonly Color InkMuted = new Color(0.30f, 0.29f, 0.26f, 1.0f);
        public static readonly Color StampCrimson = new Color(0.56f, 0.10f, 0.09f, 0.94f);

        private static Font cachedSansRegular;
        private static Font cachedSansBold;
        private static Font cachedSerifRegular;
        private static Font cachedSerifBold;
        private static Font cachedCjkRegular;
        private static Font cachedFallbackFont;
        private static TMP_FontAsset cachedTmpPrimaryFont;
        private static TMP_FontAsset cachedTmpCjkFallbackFont;
        private static Texture2D cachedHorrorCursorTexture;
        private static bool customCursorApplied;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplyCursorOnStartup()
        {
            ApplyCustomHorrorCursor();
        }

        public static Font GetCjkFont()
        {
            if (cachedCjkRegular == null)
            {
                cachedCjkRegular = Resources.Load<Font>("Fonts/ScotomaUI_CJK_Regular");
            }
            return cachedCjkRegular;
        }

        public static Font GetTerminalFont(bool bold = false)
        {
            if (ScotomaLocalization.RequiresExtendedCjkFont(ScotomaLocalization.CurrentLanguage))
            {
                Font cjk = GetCjkFont();
                if (cjk != null) return cjk;
            }

            if (bold)
            {
                if (cachedSansBold == null)
                {
                    cachedSansBold = Resources.Load<Font>("Fonts/ScotomaUI_Sans_Bold");
                }
                if (cachedSansBold != null) return cachedSansBold;
            }

            if (cachedSansRegular == null)
            {
                cachedSansRegular = Resources.Load<Font>("Fonts/ScotomaUI_Sans_Regular");
            }
            return cachedSansRegular != null ? cachedSansRegular : GetFallbackFont();
        }

        public static Font GetDocumentFont(bool bold = false)
        {
            if (ScotomaLocalization.RequiresExtendedCjkFont(ScotomaLocalization.CurrentLanguage))
            {
                Font cjk = GetCjkFont();
                if (cjk != null) return cjk;
            }

            if (bold)
            {
                if (cachedSerifBold == null)
                {
                    cachedSerifBold = Resources.Load<Font>("Fonts/ScotomaDoc_Serif_Bold");
                }
                if (cachedSerifBold != null) return cachedSerifBold;
            }

            if (cachedSerifRegular == null)
            {
                cachedSerifRegular = Resources.Load<Font>("Fonts/ScotomaDoc_Serif_Regular");
            }
            return cachedSerifRegular != null ? cachedSerifRegular : GetTerminalFont(bold);
        }

        /// <summary>
        /// G3-07: 직렬화된 TMP SDF 주 폰트 에셋(ScotomaUI_Sans_SDF)을 반환하며, CJK(JP/ZH) 폴백 체인을 보장합니다.
        /// </summary>
        public static TMP_FontAsset GetTmpTerminalFont()
        {
            if (cachedTmpPrimaryFont == null)
            {
                cachedTmpPrimaryFont = Resources.Load<TMP_FontAsset>(TmpPrimaryFontResourcePath);
            }
            if (cachedTmpPrimaryFont == null)
            {
                Font src = GetTerminalFont(false);
                if (src != null)
                {
                    cachedTmpPrimaryFont = TMP_FontAsset.CreateFontAsset(src);
                }
            }
            TMP_FontAsset cjk = GetTmpCjkFallbackFont();
            if (cachedTmpPrimaryFont != null && cjk != null)
            {
                if (cachedTmpPrimaryFont.fallbackFontAssetTable == null)
                {
                    cachedTmpPrimaryFont.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset>();
                }
                if (!cachedTmpPrimaryFont.fallbackFontAssetTable.Contains(cjk))
                {
                    cachedTmpPrimaryFont.fallbackFontAssetTable.Add(cjk);
                }
            }
            return cachedTmpPrimaryFont;
        }

        public static TMP_FontAsset GetTmpCjkFallbackFont()
        {
            if (cachedTmpCjkFallbackFont == null)
            {
                cachedTmpCjkFallbackFont = Resources.Load<TMP_FontAsset>(TmpCjkFallbackFontResourcePath);
            }
            if (cachedTmpCjkFallbackFont == null)
            {
                Font cjk = GetCjkFont();
                if (cjk != null)
                {
                    cachedTmpCjkFallbackFont = TMP_FontAsset.CreateFontAsset(cjk);
                }
            }
            return cachedTmpCjkFallbackFont;
        }

        public static Texture2D GetCustomHorrorCursorTexture()
        {
            if (cachedHorrorCursorTexture == null)
            {
                cachedHorrorCursorTexture = Resources.Load<Texture2D>(CustomCursorResourcePath);
            }
            return cachedHorrorCursorTexture;
        }

        public static bool IsCustomCursorApplied => customCursorApplied;

        public static bool ApplyCustomHorrorCursor()
        {
            Texture2D tex = GetCustomHorrorCursorTexture();
            if (tex == null) return false;
            Cursor.SetCursor(tex, CustomCursorHotspot, CursorMode.Auto);
            customCursorApplied = true;
            return true;
        }

        private static Sprite cachedAgedPaperSprite;
        private static Sprite cachedTerminalPanelSprite;
        private static Sprite cachedIndustrialPanelSprite;
        private static Sprite cachedHorrorButtonSprite;
        private static Sprite cachedVignetteBackdropSprite;

        private static Font GetFallbackFont()
        {
            if (cachedFallbackFont == null)
            {
                cachedFallbackFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return cachedFallbackFont;
        }

        public static Sprite GetAgedDossierPaperSprite()
        {
            if (cachedAgedPaperSprite != null) return cachedAgedPaperSprite;

            const int w = 512;
            const int h = 512;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Scotoma_UI_AgedPaper_Tex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                float edgeY = Mathf.Min(ny, 1.0f - ny);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float edgeX = Mathf.Min(nx, 1.0f - nx);

                    // 기본 에이징 임상 서류 톤 + 다층 종이 섬유 노이즈
                    float grain = ValueNoise(nx * 96.0f, ny * 96.0f) * 0.055f
                                + ValueNoise(nx * 24.0f + 13.7f, ny * 24.0f + 7.1f) * 0.045f
                                + ValueNoise(nx * 7.5f + 3.1f, ny * 7.5f + 19.4f) * 0.055f;

                    float r = 0.77f + grain;
                    float g = 0.73f + grain * 0.94f;
                    float b = 0.64f + grain * 0.82f;

                    // 모서리 습기·얼룩 패티나
                    float stain1 = Mathf.Exp(-((nx - 0.86f) * (nx - 0.86f) + (ny - 0.14f) * (ny - 0.14f)) * 28.0f);
                    float stain2 = Mathf.Exp(-((nx - 0.12f) * (nx - 0.12f) + (ny - 0.88f) * (ny - 0.88f)) * 34.0f);
                    float stainMask = Mathf.Clamp01((stain1 * 0.45f + stain2 * 0.35f) * (0.65f + ValueNoise(nx * 18.0f, ny * 18.0f) * 0.7f));
                    r = Mathf.Lerp(r, 0.44f, stainMask * 0.48f);
                    g = Mathf.Lerp(g, 0.37f, stainMask * 0.52f);
                    b = Mathf.Lerp(b, 0.27f, stainMask * 0.58f);

                    // 미세 임상 차트 횡선 및 좌측 붉은 여백선
                    if (ny > 0.12f && ny < 0.82f && (y % 26 == 0))
                    {
                        r -= 0.040f;
                        g -= 0.036f;
                        b -= 0.024f;
                    }
                    if (Mathf.Abs(nx - 0.065f) < 0.0022f && ny > 0.05f && ny < 0.95f)
                    {
                        r = Mathf.Lerp(r, 0.54f, 0.42f);
                        g = Mathf.Lerp(g, 0.22f, 0.42f);
                        b = Mathf.Lerp(b, 0.20f, 0.42f);
                    }

                    // 중앙 수평 접힘 자국
                    float foldDist = Mathf.Abs(ny - 0.50f);
                    if (foldDist < 0.008f)
                    {
                        float foldShadow = (1.0f - foldDist / 0.008f) * 0.09f;
                        r -= foldShadow;
                        g -= foldShadow;
                        b -= foldShadow;
                    }

                    // 4면 가장자리 노후 비네트 및 얇은 먹선 테두리
                    float edgeMin = Mathf.Min(edgeX, edgeY);
                    float edgeDarken = 1.0f - Mathf.SmoothStep(0.0f, 0.09f, edgeMin);
                    r *= (1.0f - edgeDarken * 0.26f);
                    g *= (1.0f - edgeDarken * 0.28f);
                    b *= (1.0f - edgeDarken * 0.32f);

                    if (x <= 2 || x >= w - 3 || y <= 2 || y >= h - 3)
                    {
                        r *= 0.36f;
                        g *= 0.36f;
                        b *= 0.34f;
                    }

                    px[y * w + x] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(r) * 255.0f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(g) * 255.0f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(b) * 255.0f),
                        252);
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            cachedAgedPaperSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100.0f);
            return cachedAgedPaperSprite;
        }

        public static Sprite GetTerminalPanelSprite()
        {
            if (cachedTerminalPanelSprite != null) return cachedTerminalPanelSprite;

            const int w = 256;
            const int h = 256;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Scotoma_UI_TerminalPanel_Tex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                bool scanline = (y % 4) == 0;
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float grain = ValueNoise(nx * 64.0f, ny * 64.0f) * 0.018f;
                    float dx = nx - 0.5f;
                    float dy = ny - 0.5f;
                    float rad = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) * 1.45f);

                    float r = 0.052f - rad * 0.022f + grain;
                    float g = 0.068f - rad * 0.025f + grain;
                    float b = 0.072f - rad * 0.024f + grain;
                    if (scanline)
                    {
                        r *= 0.88f;
                        g *= 0.88f;
                        b *= 0.88f;
                    }

                    // 외곽 미세 테두리 + L자형 감시 단말 코너 브래킷
                    bool outerLine = x == 0 || x == w - 1 || y == 0 || y == h - 1;
                    bool innerLine = x == 5 || x == w - 6 || y == 5 || y == h - 6;
                    bool cornerX = x < 18 || x >= w - 18;
                    bool cornerY = y < 18 || y >= h - 18;
                    bool bracket = (cornerX && (y <= 2 || y >= h - 3)) || (cornerY && (x <= 2 || x >= w - 3));

                    if (bracket)
                    {
                        r = 0.56f;
                        g = 0.74f;
                        b = 0.70f;
                    }
                    else if (outerLine)
                    {
                        r = 0.18f;
                        g = 0.25f;
                        b = 0.26f;
                    }
                    else if (innerLine)
                    {
                        r += 0.025f;
                        g += 0.036f;
                        b += 0.036f;
                    }

                    px[y * w + x] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(r) * 255.0f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(g) * 255.0f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(b) * 255.0f),
                        246);
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            cachedTerminalPanelSprite = Sprite.Create(
                tex,
                new Rect(0, 0, w, h),
                new Vector2(0.5f, 0.5f),
                100.0f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(24, 24, 24, 24));
            return cachedTerminalPanelSprite;
        }

        public static Sprite GetIndustrialPanelSprite()
        {
            if (cachedIndustrialPanelSprite != null) return cachedIndustrialPanelSprite;

            const int w = 256;
            const int h = 256;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Scotoma_UI_IndustrialPanel_Tex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float brush = ValueNoise(nx * 14.0f, ny * 88.0f) * 0.032f;
                    float grime = ValueNoise(nx * 10.0f + 5.2f, ny * 10.0f + 9.8f);
                    float edge = Mathf.Min(Mathf.Min(nx, 1.0f - nx), Mathf.Min(ny, 1.0f - ny));
                    float rust = Mathf.Clamp01((1.0f - edge * 7.5f) * grime * 0.75f);

                    float r = 0.085f + brush + rust * 0.14f;
                    float g = 0.102f + brush + rust * 0.06f;
                    float b = 0.105f + brush + rust * 0.02f;

                    // 4코너 리벳 볼트
                    bool rivet = IsNear(x, y, 13, 13, 4.2f) || IsNear(x, y, w - 14, 13, 4.2f) ||
                                 IsNear(x, y, 13, h - 14, 4.2f) || IsNear(x, y, w - 14, h - 14, 4.2f);
                    if (rivet)
                    {
                        r = 0.24f;
                        g = 0.26f;
                        b = 0.25f;
                    }
                    else if (x <= 2 || x >= w - 3 || y <= 2 || y >= h - 3)
                    {
                        r = 0.22f;
                        g = 0.24f;
                        b = 0.23f;
                    }

                    px[y * w + x] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(r) * 255.0f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(g) * 255.0f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(b) * 255.0f),
                        250);
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            cachedIndustrialPanelSprite = Sprite.Create(
                tex,
                new Rect(0, 0, w, h),
                new Vector2(0.5f, 0.5f),
                100.0f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(24, 24, 24, 24));
            return cachedIndustrialPanelSprite;
        }

        public static Sprite GetHorrorButtonSprite()
        {
            if (cachedHorrorButtonSprite != null) return cachedHorrorButtonSprite;

            const int w = 128;
            const int h = 48;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Scotoma_UI_Button_Tex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                float grad = Mathf.Lerp(0.82f, 1.0f, ny);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float noise = ValueNoise(nx * 40.0f, ny * 20.0f) * 0.05f;
                    float v = Mathf.Clamp01(grad - 0.03f + noise);

                    if (x < 4)
                    {
                        // 좌측 촉각 강조 스트립
                        v = 1.0f;
                    }
                    else if (x == w - 1 || y == 0 || y == h - 1)
                    {
                        v *= 0.62f;
                    }
                    else if (y == h - 2)
                    {
                        v = Mathf.Min(1.0f, v + 0.10f);
                    }

                    byte c = (byte)Mathf.RoundToInt(v * 255.0f);
                    px[y * w + x] = new Color32(c, c, c, 255);
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            cachedHorrorButtonSprite = Sprite.Create(
                tex,
                new Rect(0, 0, w, h),
                new Vector2(0.5f, 0.5f),
                100.0f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(10, 8, 8, 8));
            return cachedHorrorButtonSprite;
        }

        public static Sprite GetVignetteBackdropSprite()
        {
            if (cachedVignetteBackdropSprite != null) return cachedVignetteBackdropSprite;

            const int w = 256;
            const int h = 256;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Scotoma_UI_VignetteBackdrop_Tex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float dy = (y / (float)(h - 1) - 0.5f) * 2.0f;
                bool scan = (y % 3) == 0;
                for (int x = 0; x < w; x++)
                {
                    float dx = (x / (float)(w - 1) - 0.5f) * 2.0f;
                    float dist = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    float alpha = Mathf.Lerp(0.68f, 0.94f, dist * dist);
                    if (scan) alpha = Mathf.Min(0.96f, alpha + 0.03f);
                    px[y * w + x] = new Color32(5, 8, 10, (byte)Mathf.RoundToInt(alpha * 255.0f));
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            cachedVignetteBackdropSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100.0f);
            return cachedVignetteBackdropSprite;
        }

        private static bool IsNear(int x, int y, float cx, float cy, float r)
        {
            float dx = x - cx;
            float dy = y - cy;
            return (dx * dx + dy * dy) <= (r * r);
        }

        private static float ValueNoise(float x, float y)
        {
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float fx = x - ix;
            float fy = y - iy;
            float u = fx * fx * (3.0f - 2.0f * fx);
            float v = fy * fy * (3.0f - 2.0f * fy);

            float a = Hash01(ix, iy);
            float b = Hash01(ix + 1, iy);
            float c = Hash01(ix, iy + 1);
            float d = Hash01(ix + 1, iy + 1);

            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        private static float Hash01(int x, int y)
        {
            unchecked
            {
                int n = x * 374761393 + y * 668265263;
                n = (n ^ (n >> 13)) * 1274126177;
                n ^= (n >> 16);
                return (n & 0x7fffffff) / (float)0x7fffffff;
            }
        }
    }
}

using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Scotoma.Core;

namespace Scotoma.UI
{
    /// <summary>
    /// 스코토마 전역 "임상 암실 & 시야검사 아카이브(Clinical Darkroom & Perimetry Archive)" 테마,
    /// 번들 내장 다국어(KO/EN/JA/ZH) 폰트(SIL OFL 1.1), TMP SDF 폰트 에셋 및 커스텀 호러 커서 단일 공급원.
    /// 기존 청록 슬레이트/L자 SF 코너 브래킷/리벳/균일 스캔라인을 배제하고,
    /// 건조한 암흑·백골지·텅스텐 포커스·마른 혈흔 적색과 1px 헤어라인 중심의 절제된 공포 UI 자산을 제공합니다.
    /// </summary>
    public static class ScotomaUiTheme
    {
        public const string CustomCursorResourcePath = "UI/Scotoma_HorrorCursor";
        public const string TmpPrimaryFontResourcePath = "Fonts/ScotomaUI_Sans_SDF";
        public const string TmpCjkFallbackFontResourcePath = "Fonts/ScotomaUI_CJK_SDF";
        public static readonly Vector2 CustomCursorHotspot = new Vector2(6.0f, 6.0f);

        // Scotopic Clinical Palette (건조한 임상 암실 팔레트 — 네온 청록/남청 슬레이트 전면 배제)
        public static readonly Color VoidUmberBlack     = new Color(0.027f, 0.031f, 0.027f, 0.95f); // #070807
        public static readonly Color DarkroomCharcoal   = new Color(0.063f, 0.067f, 0.059f, 0.94f); // #10110F
        public static readonly Color DarkroomSurface    = new Color(0.094f, 0.098f, 0.090f, 0.88f); // #181917
        public static readonly Color BoneIvory          = new Color(0.867f, 0.847f, 0.800f, 1.00f); // #DDD8CC
        public static readonly Color AshInk             = new Color(0.549f, 0.529f, 0.494f, 1.00f); // #8C877E (>=5.5:1)
        public static readonly Color FadedInk           = new Color(0.412f, 0.396f, 0.369f, 1.00f); // #69655E
        public static readonly Color HairlineRule       = new Color(0.867f, 0.847f, 0.800f, 0.14f); // 1px 규칙선
        public static readonly Color HairlineRuleStrong = new Color(0.867f, 0.847f, 0.800f, 0.30f);
        public static readonly Color PaleTungsten       = new Color(0.831f, 0.745f, 0.580f, 1.00f); // #D4BE94 포커스
        public static readonly Color PaleTungstenWash   = new Color(0.831f, 0.745f, 0.580f, 0.075f);
        public static readonly Color ClinicalOchre      = new Color(0.769f, 0.545f, 0.247f, 1.00f); // #C48B3F 경고/전력
        public static readonly Color ArterialCrimson    = new Color(0.620f, 0.149f, 0.133f, 1.00f); // #9E2622 선/도장
        public static readonly Color CrimsonText        = new Color(0.816f, 0.314f, 0.286f, 1.00f); // #D05049 가독 적색
        public static readonly Color CrimsonWash        = new Color(0.620f, 0.149f, 0.133f, 0.11f);
        public static readonly Color PaperWarmInk       = new Color(0.110f, 0.106f, 0.094f, 1.00f); // #1C1B18 문서 본문
        public static readonly Color PaperMutedInk      = new Color(0.322f, 0.302f, 0.271f, 1.00f); // #524D45 문서 보조

        // 기존 공용 상수 하위 호환 별칭 (전부 Scotopic Clinical Palette로 통일)
        public static readonly Color VoidBackdrop  = VoidUmberBlack;
        public static readonly Color BoneWhiteText = BoneIvory;
        public static readonly Color MutedAshText  = AshInk;
        public static readonly Color OxidizedTeal  = PaleTungsten;
        public static readonly Color DriedCrimson  = ArterialCrimson;
        public static readonly Color AmberWarning  = ClinicalOchre;
        public static readonly Color InkCharcoal   = PaperWarmInk;
        public static readonly Color InkMuted      = PaperMutedInk;
        public static readonly Color StampCrimson  = new Color(0.56f, 0.11f, 0.10f, 0.94f);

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

        private static Sprite cachedAgedPaperSprite;
        private static Sprite cachedTerminalPanelSprite;
        private static Sprite cachedIndustrialPanelSprite;
        private static Sprite cachedHorrorButtonSprite;
        private static Sprite cachedVignetteBackdropSprite;
        private static Sprite cachedLeftDarkroomScrimSprite;
        private static Sprite cachedWhitePixelSprite;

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

        private static Font GetFallbackFont()
        {
            if (cachedFallbackFont == null)
            {
                cachedFallbackFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return cachedFallbackFont;
        }

        /// <summary>
        /// 1px 헤어라인·슬라이더 트랙·포커스 인디케이터용 선명한 무테 흰색 픽셀 스프라이트.
        /// </summary>
        public static Sprite GetWhitePixelSprite()
        {
            if (cachedWhitePixelSprite != null) return cachedWhitePixelSprite;

            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                name = "Scotoma_UI_WhitePixel_Tex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point
            };
            Color32 w = new Color32(255, 255, 255, 255);
            tex.SetPixels32(new[] { w, w, w, w });
            tex.Apply(false, true);
            cachedWhitePixelSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 100.0f);
            return cachedWhitePixelSprite;
        }

        /// <summary>
        /// 레이아웃 그룹 내부에 1px 수평 헤어라인 구분선을 생성합니다.
        /// </summary>
        public static UnityEngine.UI.Image CreateHairline(Transform parent, Color color, float thickness = 1.0f, string name = "Hairline")
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            UnityEngine.UI.Image img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = GetWhitePixelSprite();
            img.color = color;
            img.raycastTarget = false;

            LayoutElement le = go.AddComponent<LayoutElement>();
            le.minHeight = thickness;
            le.preferredHeight = thickness;
            le.flexibleHeight = 0.0f;
            return img;
        }

        /// <summary>
        /// 에이징 임상 기밀 서류 용지 (편철 2공 음영·습기 얼룩·중앙 접힘·따뜻한 종이 섬유 노이즈).
        /// </summary>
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

                    float grain = ValueNoise(nx * 110.0f, ny * 110.0f) * 0.048f
                                + ValueNoise(nx * 26.0f + 13.7f, ny * 26.0f + 7.1f) * 0.042f
                                + ValueNoise(nx * 7.5f + 3.1f, ny * 7.5f + 19.4f) * 0.050f;

                    float r = 0.78f + grain;
                    float g = 0.74f + grain * 0.94f;
                    float b = 0.65f + grain * 0.82f;

                    // 모서리 습기·산화 얼룩 패티나
                    float stain1 = Mathf.Exp(-((nx - 0.87f) * (nx - 0.87f) + (ny - 0.13f) * (ny - 0.13f)) * 26.0f);
                    float stain2 = Mathf.Exp(-((nx - 0.11f) * (nx - 0.11f) + (ny - 0.89f) * (ny - 0.89f)) * 32.0f);
                    float stainMask = Mathf.Clamp01((stain1 * 0.44f + stain2 * 0.34f) * (0.65f + ValueNoise(nx * 18.0f, ny * 18.0f) * 0.7f));
                    r = Mathf.Lerp(r, 0.45f, stainMask * 0.46f);
                    g = Mathf.Lerp(g, 0.38f, stainMask * 0.50f);
                    b = Mathf.Lerp(b, 0.28f, stainMask * 0.55f);

                    // 미세 임상 차트 횡선 및 좌측 붉은 여백선
                    if (ny > 0.12f && ny < 0.84f && (y % 28 == 0))
                    {
                        r -= 0.032f;
                        g -= 0.029f;
                        b -= 0.022f;
                    }
                    if (Mathf.Abs(nx - 0.072f) < 0.0020f && ny > 0.04f && ny < 0.96f)
                    {
                        r = Mathf.Lerp(r, 0.54f, 0.34f);
                        g = Mathf.Lerp(g, 0.21f, 0.34f);
                        b = Mathf.Lerp(b, 0.19f, 0.34f);
                    }

                    // 좌측 2공 편철 펀치 음영
                    float punchDist1 = Mathf.Sqrt((nx - 0.034f) * (nx - 0.034f) + (ny - 0.32f) * (ny - 0.32f));
                    float punchDist2 = Mathf.Sqrt((nx - 0.034f) * (nx - 0.034f) + (ny - 0.68f) * (ny - 0.68f));
                    float punchMin = Mathf.Min(punchDist1, punchDist2);
                    if (punchMin < 0.015f)
                    {
                        float holeShade = 1.0f - Mathf.SmoothStep(0.008f, 0.015f, punchMin);
                        r = Mathf.Lerp(r, 0.14f, holeShade * 0.78f);
                        g = Mathf.Lerp(g, 0.13f, holeShade * 0.78f);
                        b = Mathf.Lerp(b, 0.11f, holeShade * 0.78f);
                    }

                    // 중앙 수평 접힘 자국
                    float foldDist = Mathf.Abs(ny - 0.50f);
                    if (foldDist < 0.007f)
                    {
                        float foldShadow = (1.0f - foldDist / 0.007f) * 0.075f;
                        r -= foldShadow;
                        g -= foldShadow;
                        b -= foldShadow;
                    }

                    // 4면 가장자리 노후 비네트 및 얇은 먹선 테두리
                    float edgeMin = Mathf.Min(edgeX, edgeY);
                    float edgeDarken = 1.0f - Mathf.SmoothStep(0.0f, 0.085f, edgeMin);
                    r *= (1.0f - edgeDarken * 0.24f);
                    g *= (1.0f - edgeDarken * 0.26f);
                    b *= (1.0f - edgeDarken * 0.29f);

                    if (x <= 1 || x >= w - 2 || y <= 1 || y >= h - 2)
                    {
                        r *= 0.42f;
                        g *= 0.41f;
                        b *= 0.39f;
                    }

                    px[y * w + x] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(r) * 255.0f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(g) * 255.0f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(b) * 255.0f),
                        253);
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            cachedAgedPaperSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100.0f);
            return cachedAgedPaperSprite;
        }

        /// <summary>
        /// 암실 차콜 시트 패널 (L자 SF 코너 브래킷·4px 스캔라인 전면 제거, 1px 백골 헤어라인 + 미세 필름 그레인).
        /// </summary>
        public static Sprite GetTerminalPanelSprite()
        {
            if (cachedTerminalPanelSprite != null) return cachedTerminalPanelSprite;

            const int w = 128;
            const int h = 128;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Scotoma_UI_DarkroomSheet_Tex",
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
                    float grain = (ValueNoise(nx * 64.0f, ny * 64.0f) - 0.5f) * 0.012f;
                    float topLift = (1.0f - ny) * 0.008f;

                    float r = 0.056f + topLift + grain;
                    float g = 0.059f + topLift + grain;
                    float b = 0.054f + topLift + grain;
                    byte alpha = 242;

                    // 단 1px 외곽 백골 헤어라인만 유지 (L-브래킷 없음)
                    bool outerLine = x == 0 || x == w - 1 || y == 0 || y == h - 1;
                    if (outerLine)
                    {
                        r = 0.23f;
                        g = 0.22f;
                        b = 0.20f;
                        alpha = 248;
                    }

                    px[y * w + x] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(r) * 255.0f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(g) * 255.0f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(b) * 255.0f),
                        alpha);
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
                new Vector4(8, 8, 8, 8));
            return cachedTerminalPanelSprite;
        }

        /// <summary>
        /// 산업용 부식 철판 외함 패널 (4코너 장식 리벳 제거, 수직 헤어라인 연마 + 비대칭 산화 녹 + 음각 이음새).
        /// </summary>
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
                    float brush = (ValueNoise(nx * 18.0f, ny * 96.0f) - 0.5f) * 0.024f;
                    float grime = ValueNoise(nx * 9.0f + 4.3f, ny * 9.0f + 11.2f);
                    float edge = Mathf.Min(Mathf.Min(nx, 1.0f - nx), Mathf.Min(ny, 1.0f - ny));
                    float wearBias = Mathf.Clamp01(0.55f + (nx - 0.4f) * 0.6f + (0.6f - ny) * 0.5f);
                    float rust = Mathf.Clamp01((1.0f - edge * 8.0f) * grime * wearBias * 0.62f);

                    float r = 0.074f + brush + rust * 0.13f;
                    float g = 0.076f + brush + rust * 0.055f;
                    float b = 0.070f + brush + rust * 0.018f;

                    // 미세 경사 베벨 이음새 (장식 리벳 없음)
                    if (x == 0 || y == h - 1)
                    {
                        r += 0.055f;
                        g += 0.052f;
                        b += 0.045f;
                    }
                    else if (x == w - 1 || y == 0)
                    {
                        r *= 0.45f;
                        g *= 0.45f;
                        b *= 0.45f;
                    }
                    else if (x == 6 || x == w - 7 || y == 6 || y == h - 7)
                    {
                        r *= 0.72f;
                        g *= 0.72f;
                        b *= 0.72f;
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
            cachedIndustrialPanelSprite = Sprite.Create(
                tex,
                new Rect(0, 0, w, h),
                new Vector2(0.5f, 0.5f),
                100.0f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(14, 14, 14, 14));
            return cachedIndustrialPanelSprite;
        }

        /// <summary>
        /// 촉각적 컨트롤(분전함 액션 버튼 등)용 절제된 무광 금속 버튼 텍스처 (좌측 4px 스트립 제거).
        /// </summary>
        public static Sprite GetHorrorButtonSprite()
        {
            if (cachedHorrorButtonSprite != null) return cachedHorrorButtonSprite;

            const int w = 64;
            const int h = 32;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Scotoma_UI_MatteControl_Tex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                float grad = Mathf.Lerp(0.88f, 1.0f, ny);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float noise = (ValueNoise(nx * 32.0f, ny * 16.0f) - 0.5f) * 0.03f;
                    float v = Mathf.Clamp01(grad + noise);

                    if (x == 0 || x == w - 1 || y == 0 || y == h - 1)
                    {
                        v *= 0.72f;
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
                new Vector4(4, 4, 4, 4));
            return cachedHorrorButtonSprite;
        }

        /// <summary>
        /// 풀스크린 암실 방사형 비네트 백드롭 (기계적 3px 스캔라인 제거, 깊은 무채 암흑 + 미세 필름 그레인).
        /// </summary>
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
                for (int x = 0; x < w; x++)
                {
                    float dx = (x / (float)(w - 1) - 0.5f) * 2.0f;
                    float dist = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    float grain = (ValueNoise(x * 0.55f, y * 0.55f) - 0.5f) * 0.015f;
                    float alpha = Mathf.Clamp01(Mathf.Lerp(0.76f, 0.97f, dist * dist) + grain);
                    px[y * w + x] = new Color32(7, 8, 7, (byte)Mathf.RoundToInt(alpha * 255.0f));
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            cachedVignetteBackdropSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100.0f);
            return cachedVignetteBackdropSprite;
        }

        /// <summary>
        /// 좌측 비대칭 암실 에디토리얼(일시정지·타이틀 등) 전용 좌→우 그라데이션 스크림.
        /// 좌측 텍스트 가독성을 확보하면서 우측 3D 공간의 어둠과 깊이감을 자연스럽게 살립니다.
        /// </summary>
        public static Sprite GetLeftDarkroomScrimSprite()
        {
            if (cachedLeftDarkroomScrimSprite != null) return cachedLeftDarkroomScrimSprite;

            const int w = 256;
            const int h = 64;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Scotoma_UI_LeftDarkroomScrim_Tex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float dy = Mathf.Abs((y / (float)(h - 1) - 0.5f) * 2.0f);
                float edgeVignette = dy * dy * 0.14f;
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float leftFade;
                    if (nx < 0.28f)
                    {
                        leftFade = 0.94f;
                    }
                    else
                    {
                        float t = Mathf.SmoothStep(0.0f, 1.0f, (nx - 0.28f) / 0.72f);
                        leftFade = Mathf.Lerp(0.94f, 0.28f, t);
                    }

                    float alpha = Mathf.Clamp01(leftFade + edgeVignette);
                    px[y * w + x] = new Color32(7, 8, 7, (byte)Mathf.RoundToInt(alpha * 255.0f));
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            cachedLeftDarkroomScrimSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100.0f);
            return cachedLeftDarkroomScrimSprite;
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

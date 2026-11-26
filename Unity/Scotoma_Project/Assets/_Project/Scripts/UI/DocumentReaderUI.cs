using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.Interaction;
using Scotoma.Player;

namespace Scotoma.UI
{
    /// <summary>
    /// No-HUD 몰입감을 유지하면서 E키로 연구소 기밀 문서·임상 차트·괴물 시야각 도식(Scotoma Diagram)을
    /// 열람할 수 있는 런타임 오버레이 UI. 열람 중 게임 시간(Time.timeScale)을 안전하게 일시정지하여
    /// 텍스트를 읽는 도중 괴물에게 불공정하게 피격당하는 사고를 차단합니다.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class DocumentReaderUI : MonoBehaviour
    {
        private static DocumentReaderUI instance;
        public static DocumentReaderUI Instance => instance;

        private static bool isReading = false;
        private static int lastClosedFrame = -1;

        public static bool IsReading => isReading;
        public static int LastClosedFrame => lastClosedFrame;

        private CanvasGroup rootCanvasGroup;
        private Canvas rootCanvas;
        private GameObject panelRoot;
        private RectTransform cardRectTransform;
        private bool documentHasDiagram;
        private Vector2 documentCanvasSize;
        private ScrollRect bodyScrollRect;
        private Text stampText;
        private Text titleText;
        private Text metaText;
        private Text bodyText;
        private Text footerText;
        private GameObject diagramSectionRoot;
        private RawImage diagramImage;
        private Text diagramCaptionText;

        private Font runtimeTitleFont;
        private Font runtimeBodyFont;
        private Texture2D scotomaDiagramTexture;

        private float targetAlpha = 0.0f;
        private float previousTimeScale = 1.0f;
        private int openedFrame = -1;
        private bool openedFromPauseMenu = false;
        private PlayerController cachedPlayer;
        private bool restorePlayerMoveOnClose = true;

        private readonly HashSet<string> readDocumentIds = new HashSet<string>();
        private readonly List<ClueDocumentData> collectedClues = new List<ClueDocumentData>(12);

        public int ReadDocumentCount => readDocumentIds.Count;
        public IReadOnlyList<ClueDocumentData> CollectedClues => collectedClues;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BootstrapBeforeSceneLoad()
        {
            EnsureInstance();
        }

        public static DocumentReaderUI EnsureInstance()
        {
            if (instance != null) return instance;

            DocumentReaderUI existing = FindAnyObjectByType<DocumentReaderUI>();
            if (existing != null)
            {
                instance = existing;
                return instance;
            }

            GameObject host = new GameObject("Scotoma_DocumentReaderUI");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<DocumentReaderUI>();
            return instance;
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            DontDestroyOnLoad(gameObject);
            BuildRuntimeReaderCanvas();
        }

        private void OnDestroy()
        {
            if (isReading)
            {
                Time.timeScale = 1.0f;
                isReading = false;
            }

            if (instance == this)
            {
                instance = null;
            }

            if (scotomaDiagramTexture != null)
            {
                Destroy(scotomaDiagramTexture);
                scotomaDiagramTexture = null;
            }

            runtimeTitleFont = null;
            runtimeBodyFont = null;
        }

        private void Update()
        {
            if (rootCanvasGroup == null) return;

            float dt = Time.unscaledDeltaTime;
            if (Mathf.Abs(rootCanvasGroup.alpha - targetAlpha) > 0.005f)
            {
                rootCanvasGroup.alpha = Mathf.MoveTowards(rootCanvasGroup.alpha, targetAlpha, dt * 8.5f);
            }
            else
            {
                rootCanvasGroup.alpha = targetAlpha;
                if (!isReading && panelRoot != null && panelRoot.activeSelf && targetAlpha <= 0.001f)
                {
                    panelRoot.SetActive(false);
                }
            }

            if (!isReading) return;
            if (Time.frameCount <= openedFrame) return;

            RefreshDocumentLayout(false);
            HandleDocumentScrollInput();

            if (ScotomaInput.InteractPressedThisFrame() ||
                ScotomaInput.SecondaryCancelPressedThisFrame())
            {
                CloseDocument();
            }
        }

        public bool HasReadDocument(string documentId)
        {
            return !string.IsNullOrEmpty(documentId) && readDocumentIds.Contains(documentId);
        }

        public void ResetReadHistory()
        {
            readDocumentIds.Clear();
            collectedClues.Clear();
            ForceCloseImmediate();
        }

        /// <summary>
        /// 세이브 파일에서 현재 런의 단서 열람 이력을 복원합니다(G4-01 이어하기 연동).
        /// </summary>
        public void RestoreReadHistory(IReadOnlyList<ClueDocumentData> savedClues)
        {
            readDocumentIds.Clear();
            collectedClues.Clear();
            if (savedClues == null) return;

            for (int i = 0; i < savedClues.Count; i++)
            {
                ClueDocumentData clue = savedClues[i];
                if (string.IsNullOrEmpty(clue.DocumentId)) continue;
                if (readDocumentIds.Add(clue.DocumentId))
                {
                    collectedClues.Add(clue);
                }
            }
        }

        public void OpenDocument(ClueDocumentData data)
        {
            if (panelRoot == null)
            {
                BuildRuntimeReaderCanvas();
            }

            bool isNewlyDiscovered = !string.IsNullOrEmpty(data.DocumentId) && readDocumentIds.Add(data.DocumentId);
            if (isNewlyDiscovered)
            {
                collectedClues.Add(data);
                ScotomaSaveSystem.SaveGlobalClueArchive(collectedClues);
                if (SceneManager.GetActiveScene().name != "Main")
                {
                    FloorTransitionManager.Instance?.SaveCurrentCheckpoint();
                }
            }

            if (stampText != null)
            {
                stampText.text = string.IsNullOrEmpty(data.ClassificationStamp)
                    ? "CONFIDENTIAL // SCOTOMA RESEARCH FACILITY"
                    : data.ClassificationStamp;
            }

            if (titleText != null)
            {
                titleText.text = data.Title ?? string.Empty;
            }

            if (metaText != null)
            {
                metaText.text = data.MetadataLine ?? string.Empty;
            }

            if (bodyText != null)
            {
                bodyText.text = data.BodyText ?? string.Empty;
            }

            bool showDiagram = data.DiagramType == ClueDiagramType.ScotomaVisionDiagram;
            if (diagramSectionRoot != null)
            {
                diagramSectionRoot.SetActive(showDiagram);
                if (showDiagram && diagramImage != null)
                {
                    if (scotomaDiagramTexture == null)
                    {
                        scotomaDiagramTexture = CreateScotomaDiagramTexture();
                    }
                    diagramImage.texture = scotomaDiagramTexture;
                }
                if (showDiagram && diagramCaptionText != null)
                {
                    diagramCaptionText.text = string.IsNullOrEmpty(data.DiagramCaption)
                        ? "[도식] 좌우 돌출 안구 측면 시야(±20°~160° 위험) / 정면 중앙 맹점(±20° 안전)"
                        : data.DiagramCaption;
                }
            }

            documentHasDiagram = showDiagram;

            if (footerText != null)
            {
                footerText.text = "휠 / Page Up·Down · 스크롤    [E / ESC / 우클릭] 닫기";
            }

            openedFromPauseMenu = PauseAndOptionsUI.IsOpen;
            if (!openedFromPauseMenu)
            {
                cachedPlayer = FindAnyObjectByType<PlayerController>();
                if (cachedPlayer != null)
                {
                    restorePlayerMoveOnClose = cachedPlayer.CanMove;
                    cachedPlayer.CanMove = false;
                }
                else
                {
                    restorePlayerMoveOnClose = true;
                }

                if (!isReading)
                {
                    previousTimeScale = Time.timeScale > 0.001f ? Time.timeScale : 1.0f;
                    Time.timeScale = 0.0f;
                }
            }
            else
            {
                cachedPlayer = null;
                restorePlayerMoveOnClose = false;
            }

            isReading = true;
            openedFrame = Time.frameCount;
            panelRoot.SetActive(true);
            RefreshDocumentLayout(true);
            rootCanvasGroup.blocksRaycasts = true;
            rootCanvasGroup.interactable = true;
            targetAlpha = 1.0f;
            rootCanvasGroup.alpha = 0.05f;

            ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.PaperRustle, 0.78f, 0.94f, 1.04f);
        }

        private void RefreshDocumentLayout(bool resetScroll)
        {
            if (rootCanvas == null || cardRectTransform == null || bodyScrollRect == null) return;

            Vector2 canvasSize = rootCanvas.pixelRect.size / Mathf.Max(0.01f, rootCanvas.scaleFactor);
            if (!resetScroll && (canvasSize - documentCanvasSize).sqrMagnitude < 0.25f) return;
            documentCanvasSize = canvasSize;

            float normalizedPosition = resetScroll ? 1.0f : bodyScrollRect.verticalNormalizedPosition;
            float width = Mathf.Min(880.0f, Mathf.Max(1.0f, canvasSize.x - 64.0f));
            float height = Mathf.Min(documentHasDiagram ? 880.0f : 660.0f, Mathf.Max(1.0f, canvasSize.y - 64.0f));
            cardRectTransform.sizeDelta = new Vector2(width, height);
            if (documentHasDiagram && diagramImage != null)
            {
                LayoutElement imageLayout = diagramImage.GetComponent<LayoutElement>();
                float diagramWidth = Mathf.Min(560.0f, Mathf.Max(1.0f, width - 150.0f));
                imageLayout.preferredWidth = diagramWidth;
                imageLayout.preferredHeight = diagramWidth * 260.0f / 560.0f;
            }

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(bodyScrollRect.content);
            Canvas.ForceUpdateCanvases();
            bodyScrollRect.StopMovement();
            bodyScrollRect.verticalNormalizedPosition = Mathf.Clamp01(normalizedPosition);
        }

        private void HandleDocumentScrollInput()
        {
            if (bodyScrollRect == null) return;

            float overflow = bodyScrollRect.content.rect.height - bodyScrollRect.viewport.rect.height;
            if (overflow <= 1.0f) return;

            float scrollPixels = 0.0f;
            if (Cursor.lockState == CursorLockMode.Locked && Mouse.current != null)
            {
                float wheel = Mouse.current.scroll.ReadValue().y;
                scrollPixels = Mathf.Abs(wheel) <= 4.0f ? wheel * 90.0f : Mathf.Clamp(wheel, -360.0f, 360.0f) * 0.75f;
            }
            if (Keyboard.current != null)
            {
                if (Keyboard.current.pageUpKey.wasPressedThisFrame) scrollPixels += bodyScrollRect.viewport.rect.height * 0.85f;
                if (Keyboard.current.pageDownKey.wasPressedThisFrame) scrollPixels -= bodyScrollRect.viewport.rect.height * 0.85f;
            }
            if (Mathf.Abs(scrollPixels) > 0.001f)
            {
                bodyScrollRect.StopMovement();
                bodyScrollRect.verticalNormalizedPosition = Mathf.Clamp01(bodyScrollRect.verticalNormalizedPosition + scrollPixels / overflow);
            }
        }

        public void CloseDocument()
        {
            if (!isReading) return;

            isReading = false;
            lastClosedFrame = Time.frameCount;
            targetAlpha = 0.0f;
            if (rootCanvasGroup != null)
            {
                rootCanvasGroup.blocksRaycasts = false;
                rootCanvasGroup.interactable = false;
            }

            // 일시정지 아카이브에서 열어본 경우 일시정지(Time.timeScale = 0) 상태를 그대로 유지하고 아카이브로 복귀
            if (!openedFromPauseMenu && !PauseAndOptionsUI.IsOpen)
            {
                Time.timeScale = previousTimeScale > 0.001f ? previousTimeScale : 1.0f;

                if (cachedPlayer != null && restorePlayerMoveOnClose)
                {
                    cachedPlayer.CanMove = Cursor.lockState == CursorLockMode.Locked;
                }
            }
            openedFromPauseMenu = false;

            ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.PaperRustle, 0.60f, 1.06f, 1.16f);
        }

        public void ForceCloseImmediate()
        {
            if (isReading)
            {
                isReading = false;
                lastClosedFrame = Time.frameCount;
                Time.timeScale = 1.0f;
            }

            targetAlpha = 0.0f;
            if (rootCanvasGroup != null)
            {
                rootCanvasGroup.alpha = 0.0f;
                rootCanvasGroup.blocksRaycasts = false;
                rootCanvasGroup.interactable = false;
            }
            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
        }

        private void BuildRuntimeReaderCanvas()
        {
            rootCanvas = gameObject.AddComponent<Canvas>();
            rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            rootCanvas.sortingOrder = 650;

            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920.0f, 1080.0f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            gameObject.AddComponent<GraphicRaycaster>();

            runtimeTitleFont = ScotomaUiTheme.GetDocumentFont(true);
            runtimeBodyFont = ScotomaUiTheme.GetDocumentFont(false);
            Font stampMetaFont = ScotomaUiTheme.GetTerminalFont(true);

            Font titleFont = runtimeTitleFont;
            Font bodyFont = runtimeBodyFont;

            panelRoot = new GameObject("DocumentReader_Backdrop");
            panelRoot.transform.SetParent(transform, false);
            RectTransform backdropRt = panelRoot.AddComponent<RectTransform>();
            backdropRt.anchorMin = Vector2.zero;
            backdropRt.anchorMax = Vector2.one;
            backdropRt.offsetMin = Vector2.zero;
            backdropRt.offsetMax = Vector2.zero;

            rootCanvasGroup = panelRoot.AddComponent<CanvasGroup>();
            rootCanvasGroup.alpha = 0.0f;
            rootCanvasGroup.blocksRaycasts = false;
            rootCanvasGroup.interactable = false;

            Image dimImg = panelRoot.AddComponent<Image>();
            dimImg.sprite = ScotomaUiTheme.GetVignetteBackdropSprite();
            dimImg.color = Color.white;
            dimImg.raycastTarget = true;

            // 에이징 임상 기밀 서류 카드 (종이 질감·습기 얼룩·접힘선·여백선 적용)
            GameObject cardObj = new GameObject("Dossier_PaperCard");
            cardObj.transform.SetParent(panelRoot.transform, false);
            cardRectTransform = cardObj.AddComponent<RectTransform>();
            cardRectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            cardRectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            cardRectTransform.pivot = new Vector2(0.5f, 0.5f);
            cardRectTransform.anchoredPosition = Vector2.zero;
            cardRectTransform.sizeDelta = new Vector2(880.0f, 620.0f);

            Image cardBg = cardObj.AddComponent<Image>();
            cardBg.sprite = ScotomaUiTheme.GetAgedDossierPaperSprite();
            cardBg.color = Color.white;
            cardBg.raycastTarget = false;

            Shadow cardShadow = cardObj.AddComponent<Shadow>();
            cardShadow.effectColor = new Color(0.0f, 0.0f, 0.0f, 0.72f);
            cardShadow.effectDistance = new Vector2(10.0f, -12.0f);

            VerticalLayoutGroup layout = cardObj.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(68, 54, 42, 34);
            layout.spacing = 12.0f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            // 제목, 도식과 본문을 하나의 스크롤 영역에 넣고 닫기 안내는 카드 하단에 고정한다.
            GameObject scrollObj = new GameObject("DocumentScrollViewport");
            scrollObj.transform.SetParent(cardObj.transform, false);
            RectTransform scrollRt = scrollObj.AddComponent<RectTransform>();
            scrollObj.AddComponent<RectMask2D>();
            Image scrollBg = scrollObj.AddComponent<Image>();
            scrollBg.color = new Color(0.0f, 0.0f, 0.0f, 0.001f);
            scrollBg.raycastTarget = true;
            LayoutElement scrollLayout = scrollObj.AddComponent<LayoutElement>();
            scrollLayout.minHeight = 1.0f;
            scrollLayout.flexibleHeight = 1.0f;

            GameObject contentObj = new GameObject("DocumentScrollContent");
            contentObj.transform.SetParent(scrollObj.transform, false);
            RectTransform contentRt = contentObj.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0.0f, 1.0f);
            contentRt.anchorMax = new Vector2(1.0f, 1.0f);
            contentRt.pivot = new Vector2(0.5f, 1.0f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = Vector2.zero;

            VerticalLayoutGroup contentLayout = contentObj.AddComponent<VerticalLayoutGroup>();
            contentLayout.padding = new RectOffset(0, 8, 0, 10);
            contentLayout.spacing = 12.0f;
            contentLayout.childAlignment = TextAnchor.UpperLeft;
            contentLayout.childControlWidth = true;
            contentLayout.childControlHeight = true;
            contentLayout.childForceExpandWidth = true;
            contentLayout.childForceExpandHeight = false;
            ContentSizeFitter contentFitter = contentObj.AddComponent<ContentSizeFitter>();
            contentFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            contentFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            bodyScrollRect = scrollObj.AddComponent<ScrollRect>();
            bodyScrollRect.viewport = scrollRt;
            bodyScrollRect.content = contentRt;
            bodyScrollRect.horizontal = false;
            bodyScrollRect.vertical = true;
            bodyScrollRect.movementType = ScrollRect.MovementType.Clamped;
            bodyScrollRect.scrollSensitivity = 28.0f;

            // 1. 기밀 스탬프 헤더 (붉은 도장 테두리 배지)
            GameObject stampBox = new GameObject("ClassifiedStampBox");
            stampBox.transform.SetParent(contentObj.transform, false);
            Image stampBoxBg = stampBox.AddComponent<Image>();
            stampBoxBg.color = new Color(0.52f, 0.10f, 0.09f, 0.10f);
            stampBoxBg.raycastTarget = false;
            Outline stampOutline = stampBox.AddComponent<Outline>();
            stampOutline.effectColor = ScotomaUiTheme.StampCrimson;
            stampOutline.effectDistance = new Vector2(1.5f, -1.5f);
            HorizontalLayoutGroup stampHl = stampBox.AddComponent<HorizontalLayoutGroup>();
            stampHl.padding = new RectOffset(12, 12, 4, 4);
            stampHl.childControlWidth = true;
            stampHl.childControlHeight = true;
            stampHl.childForceExpandWidth = true;
            LayoutElement stampBoxLe = stampBox.AddComponent<LayoutElement>();
            stampBoxLe.preferredHeight = 32.0f;

            stampText = CreateStyledText(stampBox.transform, "StampText", stampMetaFont, 15, FontStyle.Bold, ScotomaUiTheme.StampCrimson, TextAnchor.MiddleLeft, 24.0f);

            // 2. 문서 제목 (명조체)
            titleText = CreateStyledText(contentObj.transform, "TitleText", titleFont, 28, FontStyle.Bold, ScotomaUiTheme.InkCharcoal, TextAnchor.MiddleLeft, 44.0f);

            // 3. 메타데이터(문서번호·작성자·구역)
            metaText = CreateStyledText(contentObj.transform, "MetaText", stampMetaFont, 15, FontStyle.Normal, ScotomaUiTheme.InkMuted, TextAnchor.MiddleLeft, 24.0f);

            // 4. 구분선 (잉크 먹선)
            GameObject divider = new GameObject("HeaderDivider");
            divider.transform.SetParent(contentObj.transform, false);
            Image divImg = divider.AddComponent<Image>();
            divImg.color = new Color(0.18f, 0.16f, 0.14f, 0.58f);
            divImg.raycastTarget = false;
            LayoutElement divLe = divider.AddComponent<LayoutElement>();
            divLe.minHeight = 2.0f;
            divLe.preferredHeight = 2.0f;

            // 5. 임상 도식 영역 (Scotoma Vision Diagram 전용 — 도식 없는 문서는 자동 숨김)
            diagramSectionRoot = new GameObject("DiagramSection");
            diagramSectionRoot.transform.SetParent(contentObj.transform, false);
            VerticalLayoutGroup diagLayout = diagramSectionRoot.AddComponent<VerticalLayoutGroup>();
            diagLayout.padding = new RectOffset(0, 0, 4, 14);
            diagLayout.spacing = 8.0f;
            diagLayout.childAlignment = TextAnchor.MiddleCenter;
            diagLayout.childControlWidth = true;
            diagLayout.childControlHeight = true;
            diagLayout.childForceExpandWidth = false;
            diagLayout.childForceExpandHeight = false;

            GameObject rawObj = new GameObject("ScotomaDiagram_RawImage");
            rawObj.transform.SetParent(diagramSectionRoot.transform, false);
            diagramImage = rawObj.AddComponent<RawImage>();
            diagramImage.raycastTarget = false;
            LayoutElement rawLe = rawObj.AddComponent<LayoutElement>();
            rawLe.preferredWidth = 560.0f;
            rawLe.preferredHeight = 260.0f;

            diagramCaptionText = CreateStyledText(diagramSectionRoot.transform, "DiagramCaption", bodyFont, 16, FontStyle.Bold, new Color(0.20f, 0.26f, 0.30f, 1.0f), TextAnchor.MiddleCenter, 28.0f);
            diagramSectionRoot.SetActive(false);

            // 6. 본문은 실제 텍스트의 선호 높이만큼 스크롤 콘텐츠 안에서 확장한다.
            GameObject bodyObj = new GameObject("BodyText");
            bodyObj.transform.SetParent(contentObj.transform, false);
            bodyText = bodyObj.AddComponent<Text>();
            bodyText.font = bodyFont;
            bodyText.fontSize = 21;
            bodyText.fontStyle = FontStyle.Normal;
            bodyText.color = new Color(0.12f, 0.14f, 0.17f, 1.0f);
            bodyText.alignment = TextAnchor.UpperLeft;
            bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            bodyText.verticalOverflow = VerticalWrapMode.Overflow;
            bodyText.lineSpacing = 1.32f;
            bodyText.raycastTarget = false;

            // 7. 하단 닫기 안내 바
            footerText = CreateStyledText(cardObj.transform, "FooterHint", bodyFont, 18, FontStyle.Bold, new Color(0.30f, 0.34f, 0.38f, 0.92f), TextAnchor.MiddleRight, 30.0f);

            panelRoot.SetActive(false);
        }

        private static Text CreateStyledText(Transform parent, string name, Font font, int fontSize, FontStyle style, Color color, TextAnchor alignment, float preferredHeight)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);

            Text txt = go.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = alignment;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;

            LayoutElement le = go.AddComponent<LayoutElement>();
            le.minHeight = preferredHeight;
            return txt;
        }

        /// <summary>
        /// 괴물의 양옆 돌출 안구(좌우 측면 ±20°~160° 적색 위험 구역)와
        /// 정면 중앙 사각지대(±20° 시안색 안전 구역) 및 근접 접촉 반경(1.5m)을 직관적으로 보여주는
        /// 고해상도 임상 블루프린트 도식 텍스처를 런타임에 절차적으로 생성합니다.
        /// </summary>
        private static Texture2D CreateScotomaDiagramTexture()
        {
            const int w = 560;
            const int h = 260;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Runtime_Scotoma_VisionDiagram",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] px = new Color32[w * h];
            Color32 bg = new Color32(20, 26, 32, 255);
            Color32 grid = new Color32(34, 44, 52, 255);
            Color32 sideDanger = new Color32(175, 42, 34, 255);
            Color32 sideEdge = new Color32(235, 78, 56, 255);
            Color32 frontSafe = new Color32(36, 148, 152, 255);
            Color32 frontEdge = new Color32(115, 240, 232, 255);
            Color32 rearSafe = new Color32(42, 74, 86, 255);
            Color32 proxRing = new Color32(235, 185, 65, 255);
            Color32 headFill = new Color32(220, 224, 226, 255);
            Color32 eyeFill = new Color32(255, 74, 48, 255);
            Color32 border = new Color32(95, 118, 128, 255);

            float cx = w * 0.5f;
            float cy = h * 0.44f; // 위쪽(+Y)이 괴물 정면(Forward)
            float maxConeR = 118.0f;
            float proxR = 34.0f;
            float headR = 17.0f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (x < 2 || x >= w - 2 || y < 2 || y >= h - 2)
                    {
                        px[y * w + x] = border;
                        continue;
                    }

                    bool isGridLine = (x % 28 == 0) || (y % 28 == 0);
                    Color32 c = isGridLine ? grid : bg;

                    float dx = x - cx;
                    float dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    // 괴물 정면은 +Y 방향: 각도 0° = 정면 위, 90° = 좌/우 측면, 180° = 등 뒤
                    if (dist <= maxConeR && dist >= headR)
                    {
                        float angleFromFront = Mathf.Atan2(Mathf.Abs(dx), dy) * Mathf.Rad2Deg;

                        if (angleFromFront <= 20.0f)
                        {
                            // 정면 사각지대(±20°, Scotoma 안전/주사 접근 축)
                            float blend = 0.58f * (1.0f - (dist / maxConeR) * 0.35f);
                            c = LerpColor(c, frontSafe, blend);
                            if (Mathf.Abs(angleFromFront - 20.0f) < 1.15f || Mathf.Abs(dx) < 1.2f && ((y / 6) % 2 == 0))
                            {
                                c = frontEdge;
                            }
                        }
                        else if (angleFromFront <= 160.0f)
                        {
                            // 좌우 측면 초광각 감지 구역 (±20° ~ ±160°, 적색 위험)
                            bool hatch = ((x + y) % 10) < 2;
                            float blend = (hatch ? 0.62f : 0.42f) * (1.0f - (dist / maxConeR) * 0.30f);
                            c = LerpColor(c, sideDanger, blend);
                            if (Mathf.Abs(angleFromFront - 160.0f) < 1.15f)
                            {
                                c = sideEdge;
                            }
                        }
                        else
                        {
                            // 후방 사각지대 (>160°)
                            c = LerpColor(c, rearSafe, 0.42f);
                        }

                        // 외곽 원호 테두리
                        if (Mathf.Abs(dist - maxConeR) < 1.5f)
                        {
                            c = angleFromFront <= 20.0f ? frontEdge : (angleFromFront <= 160.0f ? sideEdge : border);
                        }
                    }

                    // 근접 접촉 감지 링 (1.5m 경고 점선 원)
                    if (Mathf.Abs(dist - proxR) < 1.4f)
                    {
                        float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                        if (((int)(ang + 360.0f) / 12) % 2 == 0)
                        {
                            c = proxRing;
                        }
                    }

                    // 중앙 괴물 머리 실루엣
                    if (dist <= headR)
                    {
                        c = headFill;
                        // 정면 진행 방향 화살촉 노치
                        if (dy > 6.0f && Mathf.Abs(dx) < (headR - dy) * 0.65f)
                        {
                            c = bg;
                        }
                    }

                    // 좌/우 양옆 돌출 안구 (관자놀이 바깥쪽)
                    float leftEyeDist = Mathf.Sqrt((dx + headR + 2.0f) * (dx + headR + 2.0f) + (dy - 2.0f) * (dy - 2.0f));
                    float rightEyeDist = Mathf.Sqrt((dx - headR - 2.0f) * (dx - headR - 2.0f) + (dy - 2.0f) * (dy - 2.0f));
                    if (leftEyeDist <= 6.2f || rightEyeDist <= 6.2f)
                    {
                        c = eyeFill;
                    }

                    px[y * w + x] = c;
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Color32 LerpColor(Color32 a, Color32 b, float t)
        {
            return new Color32(
                (byte)Mathf.RoundToInt(Mathf.Lerp(a.r, b.r, t)),
                (byte)Mathf.RoundToInt(Mathf.Lerp(a.g, b.g, t)),
                (byte)Mathf.RoundToInt(Mathf.Lerp(a.b, b.b, t)),
                255);
        }
    }
}

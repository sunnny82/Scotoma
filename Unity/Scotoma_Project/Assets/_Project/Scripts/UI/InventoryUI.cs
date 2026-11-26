using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.Interaction;
using Scotoma.Player;

namespace Scotoma.UI
{
    /// <summary>
    /// [Q] 키(리바인딩·게임패드 지원)로 여는 인게임 인벤토리 오버레이 UI.
    /// 보유 아이템, 완성된 단서 문서, 수집 중인 단서 조각을 3개 탭으로 통합 열람하며
    /// 열람 중 게임 시간(Time.timeScale = 0)을 안전하게 일시정지합니다.
    /// </summary>
    [DefaultExecutionOrder(-185)]
    public sealed class InventoryUI : MonoBehaviour
    {
        public enum InventoryTab
        {
            Items = 0,
            CompletedClues = 1,
            Fragments = 2
        }

        private static InventoryUI instance;
        public static InventoryUI Instance => instance;

        private static bool isOpen = false;
        private static int lastClosedFrame = -1;

        public static bool IsOpen => isOpen;
        public static int LastClosedFrame => lastClosedFrame;

        private InventoryTab activeTab = InventoryTab.Items;
        private float previousTimeScale = 1.0f;
        private int openedFrame = -1;
        private bool openedFromPauseMenu = false;
        private Action onClosedReturnCallback;

        private Font titleFont;
        private Font bodyFont;

        private GameObject backdropRoot;
        private Button itemsTabButton;
        private Button cluesTabButton;
        private Button fragmentsTabButton;
        private Button closeButton;
        private Text itemsTabLabel;
        private Text cluesTabLabel;
        private Text fragmentsTabLabel;
        private Text inventoryTitleText;
        private Text closeButtonLabel;
        private Text emptyStateText;
        private Transform listContainer;
        private ScrollRect listScrollRect;
        private readonly List<GameObject> spawnedRowObjects = new List<GameObject>(16);

        public InventoryTab ActiveTab => activeTab;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BootstrapBeforeSceneLoad()
        {
            EnsureInstance();
        }

        public static InventoryUI EnsureInstance()
        {
            if (instance != null) return instance;

            InventoryUI existing = FindAnyObjectByType<InventoryUI>();
            if (existing != null)
            {
                instance = existing;
                return instance;
            }

            GameObject host = new GameObject("Scotoma_InventoryUI");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<InventoryUI>();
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
            BuildOverlayCanvas();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            ScotomaLocalization.OnLanguageChanged += HandleLanguageChanged;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            ScotomaLocalization.OnLanguageChanged -= HandleLanguageChanged;
        }

        private void HandleLanguageChanged(ScotomaLanguage _)
        {
            titleFont = ScotomaUiTheme.GetTerminalFont(true);
            bodyFont = ScotomaUiTheme.GetTerminalFont(false);
            if (backdropRoot != null)
            {
                Text[] texts = backdropRoot.GetComponentsInChildren<Text>(true);
                for (int i = 0; i < texts.Length; i++)
                {
                    if (texts[i] == null) continue;
                    texts[i].font = texts[i].fontSize >= 24 ? titleFont : bodyFont;
                }
            }
            ApplyLocalizedChrome();
            if (isOpen) RefreshTabHeaders();
        }

        private void ApplyLocalizedChrome()
        {
            if (inventoryTitleText != null) inventoryTitleText.text = ScotomaLocalization.Get("inventory.title", "인벤토리 · 단서 보관함");
            if (closeButtonLabel != null) closeButtonLabel.text = ScotomaLocalization.Get("inventory.close", "닫기  [Q / ESC]");
        }

        private void OnDestroy()
        {
            if (isOpen)
            {
                Time.timeScale = 1.0f;
                isOpen = false;
            }
            if (instance == this)
            {
                instance = null;
            }
            titleFont = null;
            bodyFont = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode loadMode)
        {
            if (isOpen)
            {
                ForceCloseImmediate(false);
            }
        }

        private void Update()
        {
            if (DocumentReaderUI.IsReading || Time.frameCount == DocumentReaderUI.LastClosedFrame ||
                BreakerPuzzleUI.IsOpen || Time.frameCount == BreakerPuzzleUI.LastClosedFrame)
            {
                return;
            }

            if (FloorTransitionManager.Instance != null && FloorTransitionManager.Instance.IsTransitioning) return;
            if (RooftopEscapeController.IsEscapeSequenceRunning) return;

            if (isOpen)
            {
                if (Time.frameCount <= openedFrame) return;
                if (ScotomaInput.InventoryPressedThisFrame() ||
                    ScotomaInput.PausePressedThisFrame() ||
                    ScotomaInput.SecondaryCancelPressedThisFrame())
                {
                    CloseInventory();
                }
                return;
            }

            if (PauseAndOptionsUI.IsOpen || Time.frameCount == PauseAndOptionsUI.LastClosedFrame) return;

            if (ScotomaInput.InventoryPressedThisFrame() && IsGameplayScene())
            {
                OpenInventory(InventoryTab.Items);
            }
        }

        private static bool IsGameplayScene()
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.name == "Main") return false;
            return FindAnyObjectByType<PlayerController>() != null;
        }

        public void OpenInventory(InventoryTab initialTab = InventoryTab.Items)
        {
            if (DocumentReaderUI.IsReading || BreakerPuzzleUI.IsOpen) return;
            if (!IsGameplayScene()) return;

            ScotomaInput.EnsureEventSystemInputModule();
            openedFromPauseMenu = false;
            onClosedReturnCallback = null;

            if (!isOpen)
            {
                previousTimeScale = Time.timeScale > 0.001f ? Time.timeScale : 1.0f;
                Time.timeScale = 0.0f;
            }

            isOpen = true;
            openedFrame = Time.frameCount;
            ApplyPlayerAndCursor(true);
            if (backdropRoot != null) backdropRoot.SetActive(true);
            SelectTab(initialTab);
            ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.PaperRustle, 0.60f, 0.96f, 1.04f);
        }

        public void OpenFromPauseMenu(InventoryTab initialTab, Action onClosed)
        {
            ScotomaInput.EnsureEventSystemInputModule();
            openedFromPauseMenu = true;
            onClosedReturnCallback = onClosed;
            isOpen = true;
            openedFrame = Time.frameCount;
            if (backdropRoot != null) backdropRoot.SetActive(true);
            SelectTab(initialTab);
            ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.PaperRustle, 0.60f, 0.96f, 1.04f);
        }

        public void CloseInventory()
        {
            if (!isOpen) return;

            isOpen = false;
            lastClosedFrame = Time.frameCount;
            if (backdropRoot != null) backdropRoot.SetActive(false);

            if (openedFromPauseMenu)
            {
                Action cb = onClosedReturnCallback;
                openedFromPauseMenu = false;
                onClosedReturnCallback = null;
                cb?.Invoke();
                return;
            }

            Time.timeScale = previousTimeScale > 0.001f ? previousTimeScale : 1.0f;
            ApplyPlayerAndCursor(false);
            ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.PaperRustle, 0.50f, 0.88f, 0.96f);
        }

        public void ForceCloseImmediate(bool relockCursor = false)
        {
            if (isOpen)
            {
                isOpen = false;
                lastClosedFrame = Time.frameCount;
                if (!openedFromPauseMenu)
                {
                    Time.timeScale = 1.0f;
                }
            }
            openedFromPauseMenu = false;
            onClosedReturnCallback = null;
            if (backdropRoot != null) backdropRoot.SetActive(false);
            if (relockCursor) ApplyPlayerAndCursor(false);
        }

        public void SelectTab(InventoryTab tab)
        {
            activeTab = tab;
            RefreshTabHeaders();
            RebuildActiveTabRows();
            if (listScrollRect != null) listScrollRect.verticalNormalizedPosition = 1.0f;
            SelectInitialFocus();
        }

        private void SelectInitialFocus()
        {
            if (EventSystem.current == null) return;
            GameObject target = itemsTabButton != null ? itemsTabButton.gameObject : (closeButton != null ? closeButton.gameObject : null);
            if (activeTab == InventoryTab.CompletedClues && cluesTabButton != null) target = cluesTabButton.gameObject;
            else if (activeTab == InventoryTab.Fragments && fragmentsTabButton != null) target = fragmentsTabButton.gameObject;
            if (target != null && target.activeInHierarchy)
            {
                EventSystem.current.SetSelectedGameObject(target);
            }
        }

        private static void ApplyPlayerAndCursor(bool opened)
        {
            Cursor.lockState = opened ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = opened;
            PlayerController player = FindAnyObjectByType<PlayerController>();
            if (player != null)
            {
                BasementMapTraversal traversal = player.GetComponent<BasementMapTraversal>();
                player.CanMove = !opened && (traversal == null || !traversal.IsBusy);
            }
        }

        private void RefreshTabHeaders()
        {
            int itemCount = CountOwnedItems();
            DocumentReaderUI reader = DocumentReaderUI.Instance;
            int clueCount = reader != null ? reader.ReadDocumentCount : 0;
            int fragCount = reader != null ? reader.CollectedFragmentCount : 0;

            if (itemsTabLabel != null) itemsTabLabel.text = $"{ScotomaLocalization.Get("inventory.tab_items", "보유 아이템")} ({itemCount})";
            if (cluesTabLabel != null) cluesTabLabel.text = $"{ScotomaLocalization.Get("inventory.tab_clues", "완성 단서")} ({clueCount}/{ClueDocumentBinder.TotalClueCount})";
            if (fragmentsTabLabel != null) fragmentsTabLabel.text = $"{ScotomaLocalization.Get("inventory.tab_fragments", "단서 조각")} ({fragCount})";

            ApplyTabButtonHighlight(itemsTabButton, activeTab == InventoryTab.Items);
            ApplyTabButtonHighlight(cluesTabButton, activeTab == InventoryTab.CompletedClues);
            ApplyTabButtonHighlight(fragmentsTabButton, activeTab == InventoryTab.Fragments);
        }

        private static void ApplyTabButtonHighlight(Button btn, bool selected)
        {
            if (btn == null) return;
            ColorBlock cb = btn.colors;
            cb.normalColor = selected ? new Color(0.16f, 0.38f, 0.38f, 0.98f) : new Color(0.11f, 0.14f, 0.18f, 0.95f);
            cb.highlightedColor = selected ? new Color(0.22f, 0.48f, 0.48f, 1.0f) : new Color(0.18f, 0.26f, 0.30f, 1.0f);
            cb.selectedColor = cb.highlightedColor;
            btn.colors = cb;
        }

        private void ClearRows()
        {
            for (int i = 0; i < spawnedRowObjects.Count; i++)
            {
                if (spawnedRowObjects[i] != null) Destroy(spawnedRowObjects[i]);
            }
            spawnedRowObjects.Clear();
        }

        private void RebuildActiveTabRows()
        {
            ClearRows();
            if (listContainer == null) return;

            if (activeTab == InventoryTab.Items)
            {
                BuildOwnedItemsRows();
            }
            else if (activeTab == InventoryTab.CompletedClues)
            {
                BuildCompletedCluesRows();
            }
            else
            {
                BuildFragmentsRows();
            }
        }

        private static int CountOwnedItems()
        {
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            if (ftm == null) return 0;
            RunProgressState p = ftm.Progress;
            int c = 0;
            if (p.HasBasementDoorKey) c++;
            if (p.HasLobby1FKeycard) c++;
            if (p.HasFloor2To3FKeycard) c++;
            if (p.HasFloor3To4FKeycard) c++;
            if (p.HasMainEntrancePass) c++;
            if (p.HasNecrosisSyringe) c++;
            if (p.HasRooftopEscapeKey) c++;
            return c;
        }

        private void BuildOwnedItemsRows()
        {
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            RunProgressState p = ftm != null ? ftm.Progress : RunProgressState.CreateInitial();

            AddItemIfOwned(p.HasBasementDoorKey, "지하실 입구 열쇠", "1층 서쪽 지하 전기실 철문 잠금 해제용 물리 열쇠");
            AddItemIfOwned(p.HasLobby1FKeycard, "1층 보안 키카드", "1층 직원 게이트 통과 및 2층행 승강기 호출 권한");
            AddItemIfOwned(p.HasFloor2To3FKeycard, "3층 임상 실험실 키카드", "2층에서 3층 약물 임상 실험실로 이동하는 승강기 키카드");
            AddItemIfOwned(p.HasFloor3To4FKeycard, "4층 피실험자 병동 키카드", "3층에서 4층 피실험자 병동으로 이동하는 승강기 키카드");
            AddItemIfOwned(p.HasMainEntrancePass, "1층 정문 관리자 마스터 패스", "1층 메인 로비 정문 출입 패드 생체·카드 인증용 마스터 패스");
            AddItemIfOwned(p.HasNecrosisSyringe, "변이 세포 괴사 약물 주사기 (NC-7)", "4층 격리실 괴물의 정면 사각지대(±20°)에서 [E] 즉발 주입");
            AddItemIfOwned(p.HasRooftopEscapeKey, "옥상 헬기장 탈출 열쇠", "4층 동쪽 비상계단 방화문을 열고 옥상 헬기장으로 탈출");

            if (emptyStateText != null)
            {
                emptyStateText.gameObject.SetActive(spawnedRowObjects.Count == 0);
                emptyStateText.text = "현재 보유 중인 열쇠·장비가 없습니다.";
            }
        }

        private void AddItemIfOwned(bool owned, string itemName, string desc)
        {
            if (!owned) return;
            GameObject row = new GameObject("ItemRow_" + itemName);
            row.transform.SetParent(listContainer, false);
            Image bg = row.AddComponent<Image>();
            bg.color = new Color(0.09f, 0.13f, 0.16f, 0.94f);
            bg.raycastTarget = false;

            VerticalLayoutGroup vlg = row.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(16, 16, 10, 10);
            vlg.spacing = 4.0f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            LayoutElement le = row.AddComponent<LayoutElement>();
            le.minHeight = 64.0f;
            le.preferredHeight = 68.0f;

            CreateText(row.transform, "ItemTitle", itemName, titleFont, 19, FontStyle.Bold, new Color(0.58f, 0.94f, 0.88f, 1.0f), TextAnchor.MiddleLeft, 24.0f);
            CreateText(row.transform, "ItemDesc", desc, bodyFont, 15, FontStyle.Normal, new Color(0.80f, 0.85f, 0.87f, 1.0f), TextAnchor.MiddleLeft, 22.0f);
            spawnedRowObjects.Add(row);
        }

        private void BuildCompletedCluesRows()
        {
            DocumentReaderUI reader = DocumentReaderUI.Instance;
            IReadOnlyList<ClueDocumentData> clues = reader != null ? reader.CollectedClues : null;
            if (clues != null)
            {
                for (int i = 0; i < clues.Count; i++)
                {
                    ClueDocumentData captured = clues[i];
                    string badge = captured.DiagramType == ClueDiagramType.ScotomaVisionDiagram ? "  [시야각 도식]" : string.Empty;
                    Button btn = CreateRowButton(
                        listContainer,
                        "ClueRow_" + i,
                        $"{i + 1:00}.  {captured.Title}{badge}",
                        () => DocumentReaderUI.EnsureInstance().OpenDocument(captured));
                    spawnedRowObjects.Add(btn.gameObject);
                }
            }

            if (emptyStateText != null)
            {
                emptyStateText.gameObject.SetActive(spawnedRowObjects.Count == 0);
                emptyStateText.text = "아직 완성한 단서 문서가 없습니다.\n연구소 곳곳의 서류와 찢어진 조각을 [E] 키로 확인하세요.";
            }
        }

        private void BuildFragmentsRows()
        {
            DocumentReaderUI reader = DocumentReaderUI.Instance;
            IReadOnlyList<ClueFragmentData> frags = reader != null ? reader.CollectedFragments : null;
            if (frags != null && frags.Count > 0)
            {
                HashSet<string> seenParents = new HashSet<string>();
                for (int i = 0; i < frags.Count; i++)
                {
                    string parentId = frags[i].ParentDocumentId;
                    if (string.IsNullOrEmpty(parentId) || !seenParents.Add(parentId)) continue;
                    int gathered = reader.GetCollectedFragmentCountForDocument(parentId);
                    int total = Mathf.Max(1, frags[i].TotalFragments);
                    string title = string.IsNullOrEmpty(frags[i].ParentDocument.Title) ? parentId : frags[i].ParentDocument.Title;
                    string capturedParentId = parentId;
                    Button btn = CreateRowButton(
                        listContainer,
                        "FragRow_" + parentId,
                        $"[복원 중 {gathered}/{total}]  {title}  —  클릭하여 확보된 내용 보기",
                        () => DocumentReaderUI.EnsureInstance().OpenFragmentPreviewForDocument(capturedParentId));
                    spawnedRowObjects.Add(btn.gameObject);
                }
            }

            if (emptyStateText != null)
            {
                emptyStateText.gameObject.SetActive(spawnedRowObjects.Count == 0);
                emptyStateText.text = "수집 중인 미완성 단서 조각이 없습니다.\n모든 조각을 모은 문서는 [완성 단서] 탭으로 자동 복원됩니다.";
            }
        }

        private void BuildOverlayCanvas()
        {
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 560;

            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920.0f, 1080.0f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            gameObject.AddComponent<GraphicRaycaster>();

            titleFont = ScotomaUiTheme.GetTerminalFont(true);
            bodyFont = ScotomaUiTheme.GetTerminalFont(false);

            backdropRoot = new GameObject("Inventory_Backdrop");
            backdropRoot.transform.SetParent(transform, false);
            RectTransform bgRt = backdropRoot.AddComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;

            Image dim = backdropRoot.AddComponent<Image>();
            dim.sprite = ScotomaUiTheme.GetVignetteBackdropSprite();
            dim.color = Color.white;

            GameObject card = new GameObject("InventoryCard");
            card.transform.SetParent(backdropRoot.transform, false);
            RectTransform cardRt = card.AddComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(780.0f, 680.0f);

            Image cardBg = card.AddComponent<Image>();
            cardBg.sprite = ScotomaUiTheme.GetTerminalPanelSprite();
            cardBg.type = Image.Type.Sliced;
            cardBg.color = Color.white;

            Outline outline = card.AddComponent<Outline>();
            outline.effectColor = new Color(0.32f, 0.72f, 0.68f, 0.55f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            VerticalLayoutGroup layout = card.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(36, 36, 28, 26);
            layout.spacing = 12.0f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            CreateText(card.transform, "InvStamp", "SCOTOMA // FIELD INVENTORY & CLUE LOG", bodyFont, 14, FontStyle.Bold, new Color(0.45f, 0.86f, 0.82f, 1.0f), TextAnchor.MiddleLeft, 20.0f);
            inventoryTitleText = CreateText(card.transform, "InvTitle", ScotomaLocalization.Get("inventory.title", "인벤토리 · 단서 보관함"), titleFont, 28, FontStyle.Bold, new Color(0.95f, 0.97f, 0.97f, 1.0f), TextAnchor.MiddleLeft, 38.0f);

            // 3-Tab bar
            GameObject tabRow = new GameObject("TabRow");
            tabRow.transform.SetParent(card.transform, false);
            HorizontalLayoutGroup tabLayout = tabRow.AddComponent<HorizontalLayoutGroup>();
            tabLayout.spacing = 10.0f;
            tabLayout.childControlWidth = true;
            tabLayout.childControlHeight = true;
            tabLayout.childForceExpandWidth = true;
            tabLayout.childForceExpandHeight = false;
            LayoutElement tabLe = tabRow.AddComponent<LayoutElement>();
            tabLe.preferredHeight = 44.0f;

            itemsTabButton = CreateTabButton(tabRow.transform, "Tab_Items", "보유 아이템", out itemsTabLabel, () => SelectTab(InventoryTab.Items));
            cluesTabButton = CreateTabButton(tabRow.transform, "Tab_Clues", "완성 단서", out cluesTabLabel, () => SelectTab(InventoryTab.CompletedClues));
            fragmentsTabButton = CreateTabButton(tabRow.transform, "Tab_Fragments", "단서 조각", out fragmentsTabLabel, () => SelectTab(InventoryTab.Fragments));

            // Scrollable list area
            GameObject vpObj = new GameObject("InventoryScroll_Viewport");
            vpObj.transform.SetParent(card.transform, false);
            RectTransform vpRt = vpObj.AddComponent<RectTransform>();
            vpObj.AddComponent<RectMask2D>();
            Image vpBg = vpObj.AddComponent<Image>();
            vpBg.color = new Color(0.04f, 0.05f, 0.07f, 0.58f);
            LayoutElement vpLe = vpObj.AddComponent<LayoutElement>();
            vpLe.minHeight = 360.0f;
            vpLe.preferredHeight = 430.0f;
            vpLe.flexibleHeight = 1.0f;

            GameObject contentObj = new GameObject("InventoryScroll_Content");
            contentObj.transform.SetParent(vpObj.transform, false);
            RectTransform contentRt = contentObj.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0.0f, 1.0f);
            contentRt.anchorMax = new Vector2(1.0f, 1.0f);
            contentRt.pivot = new Vector2(0.5f, 1.0f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0.0f, 430.0f);

            VerticalLayoutGroup contentVlg = contentObj.AddComponent<VerticalLayoutGroup>();
            contentVlg.padding = new RectOffset(14, 14, 12, 12);
            contentVlg.spacing = 10.0f;
            contentVlg.childControlWidth = true;
            contentVlg.childControlHeight = true;
            contentVlg.childForceExpandWidth = true;
            contentVlg.childForceExpandHeight = false;

            ContentSizeFitter csf = contentObj.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            listScrollRect = vpObj.AddComponent<ScrollRect>();
            listScrollRect.viewport = vpRt;
            listScrollRect.content = contentRt;
            listScrollRect.horizontal = false;
            listScrollRect.vertical = true;
            listScrollRect.movementType = ScrollRect.MovementType.Clamped;
            listScrollRect.scrollSensitivity = 28.0f;

            emptyStateText = CreateText(contentObj.transform, "EmptyStateText", "", bodyFont, 17, FontStyle.Normal, new Color(0.68f, 0.74f, 0.76f, 1.0f), TextAnchor.MiddleCenter, 96.0f);
            listContainer = contentObj.transform;

            closeButton = CreateRowButton(card.transform, "Btn_CloseInventory", ScotomaLocalization.Get("inventory.close", "닫기  [Q / ESC]"), CloseInventory);
            closeButtonLabel = closeButton.GetComponentInChildren<Text>();
            backdropRoot.SetActive(false);
        }

        private Button CreateTabButton(Transform parent, string name, string label, out Text labelText, UnityEngine.Events.UnityAction onClick)
        {
            Button btn = CreateRowButton(parent, name, label, onClick);
            labelText = btn.GetComponentInChildren<Text>();
            if (labelText != null) labelText.alignment = TextAnchor.MiddleCenter;
            return btn;
        }

        private Button CreateRowButton(Transform parent, string name, string label, UnityEngine.Events.UnityAction onClick)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            Image bg = obj.AddComponent<Image>();
            bg.sprite = ScotomaUiTheme.GetHorrorButtonSprite();
            bg.type = Image.Type.Sliced;
            bg.color = Color.white;

            Button btn = obj.AddComponent<Button>();
            btn.targetGraphic = bg;
            ColorBlock cb = btn.colors;
            cb.normalColor = new Color(0.11f, 0.15f, 0.19f, 0.96f);
            cb.highlightedColor = new Color(0.18f, 0.30f, 0.34f, 1.0f);
            cb.selectedColor = cb.highlightedColor;
            cb.pressedColor = new Color(0.14f, 0.24f, 0.28f, 1.0f);
            btn.colors = cb;
            btn.onClick.AddListener(onClick);

            LayoutElement le = obj.AddComponent<LayoutElement>();
            le.minHeight = 44.0f;
            le.preferredHeight = 44.0f;

            GameObject txtObj = new GameObject("Label");
            txtObj.transform.SetParent(obj.transform, false);
            RectTransform trt = txtObj.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(16.0f, 0.0f);
            trt.offsetMax = new Vector2(-16.0f, 0.0f);

            Text txt = txtObj.AddComponent<Text>();
            txt.text = label;
            txt.font = bodyFont != null ? bodyFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.fontSize = 17;
            txt.fontStyle = FontStyle.Bold;
            txt.color = new Color(0.92f, 0.95f, 0.96f, 1.0f);
            txt.alignment = TextAnchor.MiddleLeft;
            txt.raycastTarget = false;
            return btn;
        }

        private static Text CreateText(Transform parent, string name, string text, Font font, int size, FontStyle style, Color color, TextAnchor align, float height)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Text t = go.AddComponent<Text>();
            t.text = text;
            t.font = font;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;

            LayoutElement le = go.AddComponent<LayoutElement>();
            le.minHeight = height * 0.7f;
            le.preferredHeight = height;
            return t;
        }
    }
}

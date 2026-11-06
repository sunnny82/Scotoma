using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using Scotoma.Core;
using Scotoma.Player;
using Scotoma.UI;
using Scotoma.Interaction;

namespace Scotoma.EditorScripts
{
    /// <summary>
    /// Scotoma Main 씬에 Canvas HUD 및 안구 피로도, 눈 깜빡임 오버레이, 상태 패널을 자동 구성하는 에디터 유틸리티
    /// </summary>
    public static class HUDConfigurator
    {
        [MenuItem("Scotoma/Setup Canvas HUD")]
        public static void SetupCanvasHUD()
        {
            Font defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (defaultFont == null)
            {
                defaultFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            // 1. EventSystem 점검 및 생성
            EventSystem eventSystem = Object.FindFirstObjectByType<EventSystem>();
            if (eventSystem == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                eventSystem = esObj.AddComponent<EventSystem>();
                esObj.AddComponent<InputSystemUIInputModule>();
                Undo.RegisterCreatedObjectUndo(esObj, "Create EventSystem");
            }
            else
            {
                // InputSystemUIInputModule이 부착되어 있는지 확인
                if (eventSystem.GetComponent<InputSystemUIInputModule>() == null)
                {
                    eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
                }
            }

            // 2. 기존 HUD가 있으면 제거 후 재구성
            GameObject existingCanvas = GameObject.Find("Canvas_HUD");
            if (existingCanvas != null)
            {
                Undo.DestroyObjectImmediate(existingCanvas);
            }

            // 3. Canvas 생성
            GameObject canvasObj = new GameObject("Canvas_HUD");
            Undo.RegisterCreatedObjectUndo(canvasObj, "Create Canvas_HUD");

            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();
            HUDController hudController = canvasObj.AddComponent<HUDController>();

            // 4. 눈 깜빡임 암전 오버레이 (BlinkOverlay)
            GameObject blinkObj = CreateUIElement("BlinkOverlay", canvasObj);
            RectTransform blinkRect = blinkObj.GetComponent<RectTransform>();
            SetStretchFull(blinkRect);
            Image blinkImg = blinkObj.AddComponent<Image>();
            blinkImg.color = Color.black;
            blinkImg.raycastTarget = false;
            CanvasGroup blinkGroup = blinkObj.AddComponent<CanvasGroup>();
            blinkGroup.alpha = 0.0f;
            blinkGroup.blocksRaycasts = false;
            blinkGroup.interactable = false;

            // 5. 인게임 HUD 컨테이너 (InGameHUD)
            GameObject inGameHUD = CreateUIElement("InGameHUD", canvasObj);
            SetStretchFull(inGameHUD.GetComponent<RectTransform>());

            // 5.0 좌/우 화면 테두리 위협 인디케이터 (CrossY 연동)
            GameObject leftEdgeObj = CreateUIElement("LeftEdgeIndicator", inGameHUD);
            RectTransform leftEdgeRect = leftEdgeObj.GetComponent<RectTransform>();
            leftEdgeRect.anchorMin = new Vector2(0f, 0f);
            leftEdgeRect.anchorMax = new Vector2(0f, 1f);
            leftEdgeRect.pivot = new Vector2(0f, 0.5f);
            leftEdgeRect.anchoredPosition = Vector2.zero;
            leftEdgeRect.sizeDelta = new Vector2(96f, 0f);
            Image leftEdgeImg = leftEdgeObj.AddComponent<Image>();
            leftEdgeImg.color = new Color(1.0f, 0.2f, 0.2f, 0.0f);
            leftEdgeImg.raycastTarget = false;

            GameObject rightEdgeObj = CreateUIElement("RightEdgeIndicator", inGameHUD);
            RectTransform rightEdgeRect = rightEdgeObj.GetComponent<RectTransform>();
            rightEdgeRect.anchorMin = new Vector2(1f, 0f);
            rightEdgeRect.anchorMax = new Vector2(1f, 1f);
            rightEdgeRect.pivot = new Vector2(1f, 0.5f);
            rightEdgeRect.anchoredPosition = Vector2.zero;
            rightEdgeRect.sizeDelta = new Vector2(96f, 0f);
            Image rightEdgeImg = rightEdgeObj.AddComponent<Image>();
            rightEdgeImg.color = new Color(1.0f, 0.2f, 0.2f, 0.0f);
            rightEdgeImg.raycastTarget = false;

            // 5.1 크로스헤어 조준점
            GameObject crosshairObj = CreateUIElement("Crosshair", inGameHUD);
            RectTransform crosshairRect = crosshairObj.GetComponent<RectTransform>();
            crosshairRect.sizeDelta = new Vector2(6, 6);
            crosshairRect.anchoredPosition = Vector2.zero;
            Image crosshairImg = crosshairObj.AddComponent<Image>();
            crosshairImg.color = new Color(0.2f, 0.8f, 1.0f, 0.8f);
            crosshairImg.raycastTarget = false;

            // 5.2 시선 상태 텍스트
            GameObject gazeTextObj = CreateUIElement("GazeStatusText", inGameHUD);
            RectTransform gazeTextRect = gazeTextObj.GetComponent<RectTransform>();
            gazeTextRect.sizeDelta = new Vector2(500, 30);
            gazeTextRect.anchoredPosition = new Vector2(0, -40);
            Text gazeText = gazeTextObj.AddComponent<Text>();
            gazeText.font = defaultFont;
            gazeText.fontSize = 20;
            gazeText.alignment = TextAnchor.MiddleCenter;
            gazeText.color = new Color(1.0f, 0.8f, 0.2f);
            gazeText.text = "";
            gazeText.raycastTarget = false;

            // 5.2b 상호작용 안내 텍스트 (InteractPromptText)
            GameObject interactPromptObj = CreateUIElement("InteractPromptText", inGameHUD);
            RectTransform interactPromptRect = interactPromptObj.GetComponent<RectTransform>();
            interactPromptRect.sizeDelta = new Vector2(650, 32);
            interactPromptRect.anchoredPosition = new Vector2(0, -78);
            Text interactPromptText = interactPromptObj.AddComponent<Text>();
            interactPromptText.font = defaultFont;
            interactPromptText.fontSize = 19;
            interactPromptText.fontStyle = FontStyle.Bold;
            interactPromptText.alignment = TextAnchor.MiddleCenter;
            interactPromptText.color = new Color(0.2f, 0.8f, 1.0f);
            interactPromptText.text = "";
            interactPromptText.raycastTarget = false;
            interactPromptObj.SetActive(false);

            // 5.2c 홀드형 상호작용 진행 바 (InteractProgressBar)
            GameObject interactBarObj = CreateUIElement("InteractProgressBar", inGameHUD);
            RectTransform interactBarRect = interactBarObj.GetComponent<RectTransform>();
            interactBarRect.sizeDelta = new Vector2(240, 14);
            interactBarRect.anchoredPosition = new Vector2(0, -108);
            Image interactBarBg = interactBarObj.AddComponent<Image>();
            interactBarBg.color = new Color(0.08f, 0.1f, 0.14f, 0.9f);
            Slider interactProgressSlider = interactBarObj.AddComponent<Slider>();
            interactProgressSlider.minValue = 0f;
            interactProgressSlider.maxValue = 1f;
            interactProgressSlider.value = 0f;
            interactProgressSlider.interactable = false;

            GameObject interactFillArea = CreateUIElement("Fill Area", interactBarObj);
            RectTransform interactFillAreaRect = interactFillArea.GetComponent<RectTransform>();
            interactFillAreaRect.anchorMin = Vector2.zero;
            interactFillAreaRect.anchorMax = Vector2.one;
            interactFillAreaRect.offsetMin = new Vector2(2, 2);
            interactFillAreaRect.offsetMax = new Vector2(-2, -2);

            GameObject interactFillObj = CreateUIElement("Fill", interactFillArea);
            RectTransform interactFillRect = interactFillObj.GetComponent<RectTransform>();
            interactFillRect.anchorMin = Vector2.zero;
            interactFillRect.anchorMax = Vector2.one;
            interactFillRect.sizeDelta = Vector2.zero;
            Image interactFillImg = interactFillObj.AddComponent<Image>();
            interactFillImg.color = new Color(0.2f, 1.0f, 0.6f);
            interactProgressSlider.fillRect = interactFillRect;
            interactBarObj.SetActive(false);

            // 5.3 키카드 트래커 텍스트
            GameObject keycardTextObj = CreateUIElement("KeycardTrackerText", inGameHUD);
            RectTransform keycardRect = keycardTextObj.GetComponent<RectTransform>();
            keycardRect.anchorMin = new Vector2(0, 1);
            keycardRect.anchorMax = new Vector2(0, 1);
            keycardRect.pivot = new Vector2(0, 1);
            keycardRect.anchoredPosition = new Vector2(40, -40);
            keycardRect.sizeDelta = new Vector2(650, 40);
            Text keycardText = keycardTextObj.AddComponent<Text>();
            keycardText.font = defaultFont;
            keycardText.fontSize = 24;
            keycardText.fontStyle = FontStyle.Bold;
            keycardText.alignment = TextAnchor.UpperLeft;
            keycardText.color = Color.white;
            keycardText.text = "KEYCARDS: 0 / 3";
            keycardText.raycastTarget = false;

            // 5.4 안구 피로도 바 (EyeStrainBar)
            GameObject strainBarObj = CreateUIElement("EyeStrainBar", inGameHUD);
            RectTransform strainBarRect = strainBarObj.GetComponent<RectTransform>();
            strainBarRect.anchorMin = new Vector2(0.5f, 0f);
            strainBarRect.anchorMax = new Vector2(0.5f, 0f);
            strainBarRect.pivot = new Vector2(0.5f, 0f);
            strainBarRect.anchoredPosition = new Vector2(0, 50);
            strainBarRect.sizeDelta = new Vector2(450, 26);

            Image strainBg = strainBarObj.AddComponent<Image>();
            strainBg.color = new Color(0.1f, 0.12f, 0.15f, 0.85f);

            Slider strainSlider = strainBarObj.AddComponent<Slider>();
            strainSlider.minValue = 0f;
            strainSlider.maxValue = 1f;
            strainSlider.value = 0f;
            strainSlider.interactable = false;

            // Fill Area
            GameObject fillArea = CreateUIElement("Fill Area", strainBarObj);
            RectTransform fillAreaRect = fillArea.GetComponent<RectTransform>();
            fillAreaRect.anchorMin = new Vector2(0, 0);
            fillAreaRect.anchorMax = new Vector2(1, 1);
            fillAreaRect.offsetMin = new Vector2(3, 3);
            fillAreaRect.offsetMax = new Vector2(-3, -3);

            GameObject fillObj = CreateUIElement("Fill", fillArea);
            RectTransform fillRect = fillObj.GetComponent<RectTransform>();
            fillRect.anchorMin = new Vector2(0, 0);
            fillRect.anchorMax = new Vector2(1, 1);
            fillRect.sizeDelta = Vector2.zero;
            Image fillImg = fillObj.AddComponent<Image>();
            fillImg.color = new Color(0.2f, 0.8f, 1.0f);

            strainSlider.fillRect = fillRect;

            // Strain Text
            GameObject strainTextObj = CreateUIElement("StrainText", strainBarObj);
            RectTransform strainTextRect = strainTextObj.GetComponent<RectTransform>();
            SetStretchFull(strainTextRect);
            Text strainText = strainTextObj.AddComponent<Text>();
            strainText.font = defaultFont;
            strainText.fontSize = 18;
            strainText.fontStyle = FontStyle.Bold;
            strainText.alignment = TextAnchor.MiddleCenter;
            strainText.color = Color.white;
            strainText.text = "EYE STRAIN: 0%";
            strainText.raycastTarget = false;

            // 6. 준비 패널 (ReadyPanel)
            GameObject readyPanel = CreateStatePanel("ReadyPanel", canvasObj, new Color(0.04f, 0.05f, 0.08f, 0.92f));
            CreatePanelText(readyPanel, "Title", "SCOTOMA : BLIND ANGLE", 40, FontStyle.Bold, new Color(0.9f, 0.2f, 0.25f), new Vector2(0, 160), new Vector2(700, 60), defaultFont);
            CreatePanelText(readyPanel, "Subtitle", "3D 1인칭 시선 역학 심리 공포 (Scotoma: Blind Angle)", 18, FontStyle.Normal, new Color(0.7f, 0.7f, 0.75f), new Vector2(0, 115), new Vector2(700, 30), defaultFont);

            string guideContent =
                "■ 게임 규칙 및 생존 지침:\n\n" +
                "1. 괴물을 [정면 초점]으로 응시하면 플레이어 등 뒤로 기습 순간이동합니다!\n" +
                "2. 괴물을 [화면 밖]으로 완전히 놓치면 초고속으로 돌진해 옵니다!\n" +
                "3. 괴물을 [화면 구석 주변 시야]에 아슬아슬하게 걸쳐두어 행동을 억제하십시오.\n" +
                "4. 억제 중에는 [안구 피로도]가 누적되며, Spacebar를 눌러 눈을 깜빡여야 해소됩니다.\n" +
                "5. [키카드 3개]를 E 키 홀드로 스캔하여 회수하고 남쪽 방폭 해치로 탈출하십시오.\n" +
                "   (주의: 키카드를 회수할 때마다 괴물의 이동 속도와 기습 반응이 점점 빨라집니다!)\n\n" +
                "[조작법] WASD: 이동 | 마우스: 시선 회전 | E(홀드): 스캔/개방 | Space: 깜빡임 | ESC: 일시정지";
            CreatePanelText(readyPanel, "Guide", guideContent, 16, FontStyle.Normal, Color.white, new Vector2(0, -20), new Vector2(680, 240), defaultFont, TextAnchor.MiddleLeft);

            GameObject startBtn = CreateButton(readyPanel, "StartButton", "[ 마우스 클릭 또는 아무 키를 눌러 플레이 시작 ]", new Vector2(0, -180), new Vector2(500, 50), defaultFont, 20);
            Button sBtnComp = startBtn.GetComponent<Button>();
            UnityEditor.Events.UnityEventTools.AddPersistentListener(sBtnComp.onClick, hudController.OnClickStart);

            // 7. 일시정지 패널 (PausePanel)
            GameObject pausePanel = CreateStatePanel("PausePanel", canvasObj, new Color(0.05f, 0.05f, 0.08f, 0.85f));
            CreatePanelText(pausePanel, "Title", "PAUSED", 36, FontStyle.Bold, Color.white, new Vector2(0, 80), new Vector2(400, 50), defaultFont);
            GameObject resumeBtn = CreateButton(pausePanel, "ResumeButton", "계속하기 (Resume)", new Vector2(0, 10), new Vector2(280, 45), defaultFont, 18);
            GameObject restartPauseBtn = CreateButton(pausePanel, "RestartButton", "처음부터 재시작 (Restart - R)", new Vector2(0, -55), new Vector2(280, 45), defaultFont, 18);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(resumeBtn.GetComponent<Button>().onClick, hudController.OnClickResume);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(restartPauseBtn.GetComponent<Button>().onClick, hudController.OnClickRestart);
            pausePanel.SetActive(false);

            // 8. 게임오버 패널 (GameOverPanel)
            GameObject gameOverPanel = CreateStatePanel("GameOverPanel", canvasObj, new Color(0.18f, 0.02f, 0.03f, 0.94f));
            CreatePanelText(gameOverPanel, "Title", "GAME OVER", 46, FontStyle.Bold, new Color(1.0f, 0.2f, 0.2f), new Vector2(0, 100), new Vector2(500, 60), defaultFont);
            CreatePanelText(gameOverPanel, "Reason", "괴물에게 붙잡혔습니다.", 20, FontStyle.Normal, Color.white, new Vector2(0, 45), new Vector2(500, 30), defaultFont);
            GameObject goSurvivalTextObj = CreatePanelText(gameOverPanel, "SurvivalTime", "생존 시간: 0.0초", 18, FontStyle.Normal, new Color(1.0f, 0.85f, 0.3f), new Vector2(0, 10), new Vector2(500, 30), defaultFont);
            GameObject goRestartBtn = CreateButton(gameOverPanel, "RestartButton", "즉시 재도전 (Restart - R)", new Vector2(0, -60), new Vector2(300, 50), defaultFont, 20);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(goRestartBtn.GetComponent<Button>().onClick, hudController.OnClickRestart);
            gameOverPanel.SetActive(false);

            // 9. 승리/탈출 패널 (ClearPanel)
            GameObject clearPanel = CreateStatePanel("ClearPanel", canvasObj, new Color(0.02f, 0.15f, 0.06f, 0.94f));
            CreatePanelText(clearPanel, "Title", "ESCAPE SUCCESS", 44, FontStyle.Bold, new Color(0.3f, 1.0f, 0.4f), new Vector2(0, 100), new Vector2(500, 60), defaultFont);
            CreatePanelText(clearPanel, "Message", "방폭 해치를 개방하고 시설 탈출에 성공했습니다!", 20, FontStyle.Normal, Color.white, new Vector2(0, 45), new Vector2(500, 30), defaultFont);
            GameObject clearSurvivalTextObj = CreatePanelText(clearPanel, "SurvivalTime", "탈출 소요 시간: 0.0초", 18, FontStyle.Normal, new Color(1.0f, 0.85f, 0.3f), new Vector2(0, 10), new Vector2(500, 30), defaultFont);
            GameObject clearRestartBtn = CreateButton(clearPanel, "RestartButton", "다시 플레이 (Play Again - R)", new Vector2(0, -60), new Vector2(300, 50), defaultFont, 20);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(clearRestartBtn.GetComponent<Button>().onClick, hudController.OnClickRestart);
            clearPanel.SetActive(false);

            // 10. HUDController 및 PlayerController, PlayerInteractor 레퍼런스 연결
            PlayerController player = Object.FindFirstObjectByType<PlayerController>();
            PlayerInteractor playerInteractor = null;
            if (player != null)
            {
                player.BlinkOverlay = blinkGroup;
                playerInteractor = player.GetComponent<PlayerInteractor>();
                if (playerInteractor == null)
                {
                    playerInteractor = player.gameObject.AddComponent<PlayerInteractor>();
                }
                EditorUtility.SetDirty(player);
                EditorUtility.SetDirty(playerInteractor);
            }

            SerializedObject so = new SerializedObject(hudController);
            so.FindProperty("player").objectReferenceValue = player;
            so.FindProperty("playerInteractor").objectReferenceValue = playerInteractor;
            so.FindProperty("eyeStrainSlider").objectReferenceValue = strainSlider;
            so.FindProperty("eyeStrainFill").objectReferenceValue = fillImg;
            so.FindProperty("eyeStrainText").objectReferenceValue = strainText;
            so.FindProperty("gazeStateText").objectReferenceValue = gazeText;
            so.FindProperty("crosshairDot").objectReferenceValue = crosshairImg;
            so.FindProperty("leftEdgeIndicator").objectReferenceValue = leftEdgeImg;
            so.FindProperty("rightEdgeIndicator").objectReferenceValue = rightEdgeImg;
            so.FindProperty("interactPromptText").objectReferenceValue = interactPromptText;
            so.FindProperty("interactProgressSlider").objectReferenceValue = interactProgressSlider;
            so.FindProperty("keycardText").objectReferenceValue = keycardText;
            so.FindProperty("blinkOverlay").objectReferenceValue = blinkGroup;
            so.FindProperty("inGameHUD").objectReferenceValue = inGameHUD;
            so.FindProperty("readyPanel").objectReferenceValue = readyPanel;
            so.FindProperty("pausePanel").objectReferenceValue = pausePanel;
            so.FindProperty("gameOverPanel").objectReferenceValue = gameOverPanel;
            so.FindProperty("clearPanel").objectReferenceValue = clearPanel;
            so.FindProperty("survivalTimeText").objectReferenceValue = goSurvivalTextObj.GetComponent<Text>();
            so.FindProperty("clearSurvivalTimeText").objectReferenceValue = clearSurvivalTextObj.GetComponent<Text>();
            so.ApplyModifiedProperties();

            EditorUtility.SetDirty(hudController);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();

            Debug.Log("[HUDConfigurator] Canvas HUD successfully configured, serialized, and saved to Main scene!");
        }

        [MenuItem("Scotoma/Setup Phase 4 Objectives & HUD")]
        public static void SetupObjectivesAndHUD()
        {
            Shader urpLitShader = Shader.Find("Universal Render Pipeline/Lit");
            string matDir = "Assets/_Project/Materials";
            if (!AssetDatabase.IsValidFolder(matDir))
            {
                AssetDatabase.CreateFolder("Assets/_Project", "Materials");
            }

            Material keycardMat = null;
            Material hatchMat = null;

            if (urpLitShader != null)
            {
                string kcMatPath = matDir + "/M_Keycard.mat";
                keycardMat = AssetDatabase.LoadAssetAtPath<Material>(kcMatPath);
                if (keycardMat == null)
                {
                    keycardMat = new Material(urpLitShader)
                    {
                        color = new Color(0.15f, 0.9f, 1.0f)
                    };
                    keycardMat.EnableKeyword("_EMISSION");
                    keycardMat.SetColor("_EmissionColor", new Color(0.1f, 0.6f, 0.8f));
                    AssetDatabase.CreateAsset(keycardMat, kcMatPath);
                }

                string hatchMatPath = matDir + "/M_BlastHatch.mat";
                hatchMat = AssetDatabase.LoadAssetAtPath<Material>(hatchMatPath);
                if (hatchMat == null)
                {
                    hatchMat = new Material(urpLitShader)
                    {
                        color = new Color(0.18f, 0.55f, 0.32f)
                    };
                    AssetDatabase.CreateAsset(hatchMat, hatchMatPath);
                }
                hatchMat.EnableKeyword("_EMISSION");
                hatchMat.SetColor("_EmissionColor", new Color(0.05f, 0.28f, 0.12f));
                EditorUtility.SetDirty(hatchMat);

                string monsterMatPath = matDir + "/M_Monster.mat";
                Material monsterMat = AssetDatabase.LoadAssetAtPath<Material>(monsterMatPath);
                if (monsterMat != null)
                {
                    monsterMat.EnableKeyword("_EMISSION");
                    monsterMat.SetColor("_EmissionColor", new Color(0.28f, 0.03f, 0.05f));
                    EditorUtility.SetDirty(monsterMat);
                }

                AssetDatabase.SaveAssets();
            }

            Material wallMat = AssetDatabase.LoadAssetAtPath<Material>(matDir + "/M_Wall.mat");
            SetupFourZoneFacility(wallMat);
            SetupFlashlightAndDarkRoom();

            GameObject existingObjectives = GameObject.Find("Objectives");
            if (existingObjectives != null)
            {
                Undo.DestroyObjectImmediate(existingObjectives);
            }

            GameObject objectivesRoot = new GameObject("Objectives");
            Undo.RegisterCreatedObjectUndo(objectivesRoot, "Create Objectives Root");

            // 4개 구역 중 방 3개(서쪽 연구실, 동쪽 전력실, 북쪽 격리실) 내부에 키카드 1개씩 배치
            Vector3[] keycardPositions = new Vector3[]
            {
                new Vector3(-9.5f, 1.45f, 3.5f),
                new Vector3(9.5f, 1.45f, 3.5f),
                new Vector3(0.0f, 1.45f, 11.5f)
            };

            for (int i = 0; i < keycardPositions.Length; i++)
            {
                GameObject kcObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                kcObj.name = $"Keycard_{i + 1}";
                kcObj.transform.SetParent(objectivesRoot.transform, false);
                kcObj.transform.position = keycardPositions[i];
                kcObj.transform.localScale = new Vector3(0.45f, 0.65f, 0.1f);
                kcObj.transform.rotation = Quaternion.Euler(0f, 25f * (i + 1), 15f);

                if (keycardMat != null && kcObj.TryGetComponent<MeshRenderer>(out var rend))
                {
                    rend.sharedMaterial = keycardMat;
                }

                Keycard kcComp = kcObj.AddComponent<Keycard>();
                SerializedObject kcSo = new SerializedObject(kcComp);
                kcSo.FindProperty("keycardId").intValue = i + 1;
                kcSo.FindProperty("holdDuration").floatValue = 1.5f;
                kcSo.ApplyModifiedProperties();
            }

            GameObject hatchObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hatchObj.name = "BlastHatch";
            hatchObj.transform.SetParent(objectivesRoot.transform, false);
            hatchObj.transform.position = new Vector3(0.0f, 1.25f, -13.8f);
            hatchObj.transform.localScale = new Vector3(2.2f, 2.5f, 0.4f);

            if (hatchMat != null && hatchObj.TryGetComponent<MeshRenderer>(out var hatchRend))
            {
                hatchRend.sharedMaterial = hatchMat;
            }

            BlastHatch hatchComp = hatchObj.AddComponent<BlastHatch>();
            SerializedObject hatchSo = new SerializedObject(hatchComp);
            hatchSo.FindProperty("holdDuration").floatValue = 2.0f;
            hatchSo.ApplyModifiedProperties();

            SetupCanvasHUD();
            Debug.Log("[HUDConfigurator] Phase 4 4-Zone Facility, Objectives (3 Keycards + BlastHatch), Flashlight & HUD configured and saved!");
        }

        /// <summary>
        /// 중앙홀 및 3개 방(서쪽 연구실, 동쪽 전력실, 북쪽 격리실) 격벽, 출입구, 시야 차폐 기둥 및 구역 조명을 생성합니다.
        /// </summary>
        private static void SetupFourZoneFacility(Material wallMat)
        {
            GameObject existingZones = GameObject.Find("FacilityZones");
            if (existingZones != null)
            {
                Undo.DestroyObjectImmediate(existingZones);
            }

            GameObject zonesRoot = new GameObject("FacilityZones");
            Undo.RegisterCreatedObjectUndo(zonesRoot, "Create FacilityZones");

            // 1. 중앙홀(Central Hall) 시야 차폐 기둥 2개
            CreateWallBlock("Pillar_West", zonesRoot.transform, new Vector3(-2.5f, 2.0f, -2.5f), new Vector3(1.0f, 4.0f, 1.0f), wallMat);
            CreateWallBlock("Pillar_East", zonesRoot.transform, new Vector3(2.5f, 2.0f, -2.5f), new Vector3(1.0f, 4.0f, 1.0f), wallMat);

            // 2. 서쪽 보안 연구실 (Room A: x = -5.0 격벽, z ∈ [-0.5, 3.5] 4m 출입구)
            CreateWallBlock("Wall_WestRoom_South", zonesRoot.transform, new Vector3(-5.0f, 2.0f, -7.25f), new Vector3(0.4f, 4.0f, 13.5f), wallMat);
            CreateWallBlock("Wall_WestRoom_North", zonesRoot.transform, new Vector3(-5.0f, 2.0f, 5.0f), new Vector3(0.4f, 4.0f, 3.0f), wallMat);
            CreateWallBlock("Header_WestDoorway", zonesRoot.transform, new Vector3(-5.0f, 3.4f, 1.5f), new Vector3(0.45f, 1.2f, 4.0f), wallMat);
            CreateZonePointLight("Light_RoomA_West", zonesRoot.transform, new Vector3(-9.5f, 3.2f, 3.5f), new Color(0.15f, 0.75f, 0.95f), 9.5f, 1.5f);

            // 3. 동쪽 전력 통제실 (Room B: x = +5.0 격벽, z ∈ [-0.5, 3.5] 4m 출입구)
            CreateWallBlock("Wall_EastRoom_South", zonesRoot.transform, new Vector3(5.0f, 2.0f, -7.25f), new Vector3(0.4f, 4.0f, 13.5f), wallMat);
            CreateWallBlock("Wall_EastRoom_North", zonesRoot.transform, new Vector3(5.0f, 2.0f, 5.0f), new Vector3(0.4f, 4.0f, 3.0f), wallMat);
            CreateWallBlock("Header_EastDoorway", zonesRoot.transform, new Vector3(5.0f, 3.4f, 1.5f), new Vector3(0.45f, 1.2f, 4.0f), wallMat);
            CreateZonePointLight("Light_RoomB_East", zonesRoot.transform, new Vector3(9.5f, 3.2f, 3.5f), new Color(0.95f, 0.55f, 0.2f), 9.5f, 1.5f);

            // 4. 북쪽 격리 실험실 (Room C: z = +6.5 격벽, x ∈ [-2.5, +2.5] 5m 출입구)
            CreateWallBlock("Wall_NorthRoom_West", zonesRoot.transform, new Vector3(-8.25f, 2.0f, 6.5f), new Vector3(11.5f, 4.0f, 0.4f), wallMat);
            CreateWallBlock("Wall_NorthRoom_East", zonesRoot.transform, new Vector3(8.25f, 2.0f, 6.5f), new Vector3(11.5f, 4.0f, 0.4f), wallMat);
            CreateWallBlock("Header_NorthDoorway", zonesRoot.transform, new Vector3(0.0f, 3.4f, 6.5f), new Vector3(5.0f, 1.2f, 0.45f), wallMat);
            CreateZonePointLight("Light_RoomC_North", zonesRoot.transform, new Vector3(0.0f, 3.2f, 11.5f), new Color(0.65f, 0.25f, 0.95f), 10.5f, 1.5f);
        }

        private static GameObject CreateWallBlock(string name, Transform parent, Vector3 position, Vector3 scale, Material mat)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(parent, false);
            block.transform.position = position;
            block.transform.localScale = scale;

            if (mat != null && block.TryGetComponent<MeshRenderer>(out var rend))
            {
                rend.sharedMaterial = mat;
            }

            return block;
        }

        private static void CreateZonePointLight(string name, Transform parent, Vector3 position, Color color, float range, float intensity)
        {
            GameObject lightObj = new GameObject(name);
            lightObj.transform.SetParent(parent, false);
            lightObj.transform.position = position;

            Light ptLight = lightObj.AddComponent<Light>();
            ptLight.type = LightType.Point;
            ptLight.color = color;
            ptLight.range = range;
            ptLight.intensity = intensity;
            ptLight.shadows = LightShadows.None;
        }

        private static void SetupFlashlightAndDarkRoom()
        {
            // 1. 전역 Directional Light 어둡게 감쇠 및 암실 앰비언트 설정
            GameObject dirLightObj = GameObject.Find("Directional Light");
            if (dirLightObj != null && dirLightObj.TryGetComponent<Light>(out var dirLight))
            {
                dirLight.intensity = 0.12f;
                dirLight.color = new Color(0.25f, 0.30f, 0.42f);
                EditorUtility.SetDirty(dirLight);
            }

            RenderSettings.ambientLight = new Color(0.06f, 0.07f, 0.10f);

            // 2. Player -> Main Camera 하위에 손전등(SpotLight) 부착
            PlayerController player = Object.FindFirstObjectByType<PlayerController>();
            if (player != null)
            {
                Camera mainCam = player.GetComponentInChildren<Camera>();
                if (mainCam != null)
                {
                    Transform existingFlashlight = mainCam.transform.Find("Flashlight");
                    GameObject flashlightObj;
                    if (existingFlashlight != null)
                    {
                        flashlightObj = existingFlashlight.gameObject;
                    }
                    else
                    {
                        flashlightObj = new GameObject("Flashlight");
                        flashlightObj.transform.SetParent(mainCam.transform, false);
                        Undo.RegisterCreatedObjectUndo(flashlightObj, "Create Flashlight");
                    }

                    flashlightObj.transform.localPosition = new Vector3(0.15f, -0.1f, 0.1f);
                    flashlightObj.transform.localRotation = Quaternion.identity;

                    Light spotLight = flashlightObj.GetComponent<Light>();
                    if (spotLight == null)
                    {
                        spotLight = flashlightObj.AddComponent<Light>();
                    }

                    spotLight.type = LightType.Spot;
                    spotLight.range = 24.0f;
                    spotLight.spotAngle = 92.0f;
                    spotLight.innerSpotAngle = 38.0f;
                    spotLight.intensity = 3.8f;
                    spotLight.color = new Color(0.95f, 0.96f, 1.0f);
                    spotLight.shadows = LightShadows.Soft;
                    EditorUtility.SetDirty(spotLight);
                }
            }
        }

        private static GameObject CreateUIElement(string name, GameObject parent)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent.transform, false);
            return obj;
        }

        private static void SetStretchFull(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static GameObject CreateStatePanel(string name, GameObject canvas, Color bgColor)
        {
            GameObject panel = CreateUIElement(name, canvas);
            SetStretchFull(panel.GetComponent<RectTransform>());

            Image bg = panel.AddComponent<Image>();
            bg.color = bgColor;

            return panel;
        }

        private static GameObject CreatePanelText(GameObject parent, string name, string content, int fontSize, FontStyle style, Color color, Vector2 pos, Vector2 size, Font font, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            GameObject textObj = CreateUIElement(name, parent);
            RectTransform rect = textObj.GetComponent<RectTransform>();
            rect.sizeDelta = size;
            rect.anchoredPosition = pos;

            Text text = textObj.AddComponent<Text>();
            text.font = font;
            text.text = content;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.color = color;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;

            return textObj;
        }

        private static GameObject CreateButton(GameObject parent, string name, string label, Vector2 pos, Vector2 size, Font font, int fontSize)
        {
            GameObject btnObj = CreateUIElement(name, parent);
            RectTransform rect = btnObj.GetComponent<RectTransform>();
            rect.sizeDelta = size;
            rect.anchoredPosition = pos;

            Image img = btnObj.AddComponent<Image>();
            img.color = new Color(0.2f, 0.22f, 0.28f, 0.95f);

            Button btn = btnObj.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.highlightedColor = new Color(0.35f, 0.38f, 0.48f);
            cb.pressedColor = new Color(0.15f, 0.16f, 0.2f);
            btn.colors = cb;

            GameObject textObj = CreateUIElement("Text", btnObj);
            RectTransform textRect = textObj.GetComponent<RectTransform>();
            SetStretchFull(textRect);

            Text text = textObj.AddComponent<Text>();
            text.font = font;
            text.text = label;
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;

            return btnObj;
        }
    }
}

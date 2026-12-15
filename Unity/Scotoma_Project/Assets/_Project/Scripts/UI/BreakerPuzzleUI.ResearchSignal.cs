using System;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.Interaction;
using Scotoma.Player;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Scotoma.UI
{
    public sealed partial class BreakerPuzzleUI
    {
        private const int MazeWidth = 19;
        private const int MazeHeight = 11;
        private const int TrailLength = 8;
        private const float SignalTile = 40f;
        private const float WallContact = 0.47f;

        private static readonly Vector2Int[] SignalDirections =
        {
            Vector2Int.right, Vector2Int.down, Vector2Int.left, Vector2Int.up
        };

        private static readonly string[][] ArchiveMazes =
        {
            new[]
            {
                "###################",
                "#........##.......#",
                "#......1.##.......#",
                "#...##...##...##..#",
                "#...##...##...##.X#",
                "#S..##........##..#",
                "#...##..####..##..#",
                "#...##........##..#",
                "#......#....2.....#",
                "#......#..........#",
                "###################",
            },
            new[]
            {
                "###################",
                "#...##.......##...#",
                "#S..##......2##...#",
                "#...##..##...##...#",
                "#.#.##..##...######",
                "#.#.##.###...##...#",
                "#...##.###.#.##.#.#",
                "#...##..##.#.##.#.#",
                "#.....1.##.#.....X#",
                "#.......##........#",
                "###################",
            },
            new[]
            {
                "###################",
                "#.......#.##......#",
                "#..1....#.##..3...#",
                "#....##.#.##....#.#",
                "##.####.#.##..##..#",
                "##.####...##..##..#",
                "#..######.###.###.#",
                "#....##.......##.X#",
                "#S...##...2...#####",
                "#....##..####.##..#",
                "###################",
            },
        };

        private static readonly float[] StageStepSeconds = { 0.275f, 0.235f, 0.205f };

        private readonly Image[,] signalTiles = new Image[MazeWidth, MazeHeight];
        private readonly TMP_Text[] signalRelayLabels = new TMP_Text[3];
        private readonly Image[] signalRelayMarks = new Image[3];
        private readonly Image[] signalTrail = new Image[TrailLength];
        private readonly Vector2[] signalHistory = new Vector2[TrailLength];
        private readonly Vector2Int[] signalRelays = new Vector2Int[3];
        private GameObject signalBackdrop;
        private CanvasGroup signalCanvasGroup;
        private TMP_Text signalTitle;
        private TMP_Text signalStageLabel;
        private TMP_Text signalInstructions;
        private TMP_Text signalStatus;
        private TMP_Text signalControls;
        private TMP_Text signalEntryLabel;
        private TMP_Text signalExitLabel;
        private Image signalPulse;
        private Action signalAccepted;
        private Vector3 signalWorldPosition;
        private Vector2Int signalOrigin;
        private Vector2Int signalDestination;
        private Vector2Int signalCell;
        private bool signalMode;
        private bool signalRunning;
        private int signalStage;
        private int savedSignalStage;
        private Vector3 savedSignalWorldPosition;
        private int signalDirection;
        private int signalQueued;
        private int signalRelayCount;
        private int signalRelaysPassed;
        private int signalHistoryNext;
        private int signalHistoryCount;
        private float signalStep;

        public void OpenResearchSignal(Vector3 position, Action accepted)
        {
            if (isOpen || PauseAndOptionsUI.IsOpen || DocumentReaderUI.IsReading || InventoryUI.IsOpen) return;
            if (signalBackdrop == null) BuildResearchSignal();
            if (backdropRoot != null) backdropRoot.SetActive(false);
            targetAlpha = 0f;

            signalWorldPosition = position;
            signalAccepted = accepted;
            bool sameTerminal = (savedSignalWorldPosition - position).sqrMagnitude < 0.25f;
            signalStage = sameTerminal ? Mathf.Clamp(savedSignalStage, 0, StageStepSeconds.Length - 1) : 0;
            savedSignalWorldPosition = position;
            signalTitle.text = Floor2WestRoomPuzzle.L("title", "A3 기록실 · A1 출입 회로");
            signalInstructions.text = Floor2WestRoomPuzzle.L("instructions", "벽을 피해 번호 순서대로 중계기를 지나 출구에 도달하세요.");
            signalControls.text = Floor2WestRoomPuzzle.L("controls", "WASD / 방향키 / 스틱   방향 전환      Esc / B   나가기");
            LoadSignalStage(false);

            cachedPlayer = FindAnyObjectByType<PlayerController>();
            restorePlayerMoveOnClose = cachedPlayer == null || cachedPlayer.CanMove;
            if (cachedPlayer != null) cachedPlayer.CanMove = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            EventSystem.current?.SetSelectedGameObject(null);

            signalMode = true;
            isOpen = true;
            openedFrame = Time.frameCount;
            signalCanvasGroup.alpha = ScotomaUserSettings.ReduceMotionSickness ? 1f : 0f;
            signalBackdrop.SetActive(true);
        }

        private void UpdateResearchSignal()
        {
            if (!isOpen || Time.frameCount <= openedFrame ||
                PauseAndOptionsUI.IsOpen || DocumentReaderUI.IsReading) return;
            if (ScotomaInput.UiCancelPressedThisFrame())
            {
                savedSignalStage = signalStage;
                CloseResearchSignal(true);
                return;
            }

            float dt = Time.unscaledDeltaTime;
            signalCanvasGroup.alpha = ScotomaUserSettings.ReduceMotionSickness ? 1f :
                Mathf.MoveTowards(signalCanvasGroup.alpha, 1f, dt * 9f);
            if (!signalRunning)
            {
                if (ScotomaInput.ConfirmStartPressedThisFrame()) StartSignal();
                return;
            }

            ReadSignalSteering();
            if (signalStep <= 0.08f) ApplySignalTurn();

            // Limit catch-up to one tile so a long frame cannot skip a turn or a wall.
            float duration = StageStepSeconds[signalStage];
            signalStep += Mathf.Min(dt / duration, 1f);
            Vector2Int next = signalCell + SignalDirections[signalDirection];
            if (!IsSignalOpenCell(next) && signalStep >= WallContact)
            {
                RenderSignal(Vector2.Lerp(SignalPoint(signalCell), SignalPoint(next), WallContact));
                FailSignal("retry", "벽에 닿음 · E / Enter / A로 이 단계 재시도");
                return;
            }

            if (signalStep >= 1f)
            {
                signalStep -= 1f;
                AdvanceSignal();
            }
            if (signalRunning)
            {
                next = signalCell + SignalDirections[signalDirection];
                float fraction = IsSignalOpenCell(next) ? signalStep : Mathf.Min(signalStep, WallContact);
                RenderSignal(Vector2.Lerp(SignalPoint(signalCell), SignalPoint(next), fraction));
            }
        }

        private void ReadSignalSteering()
        {
            Vector2 steering = ScotomaInput.ReadPuzzleDirection();
            if (steering.sqrMagnitude < 0.25f) return;

            int direction = Mathf.Abs(steering.x) >= Mathf.Abs(steering.y) ?
                (steering.x > 0f ? 0 : 2) : (steering.y > 0f ? 1 : 3);
            if (direction != (signalDirection + 2) % 4) signalQueued = direction;
        }

        private void ApplySignalTurn()
        {
            if (signalQueued < 0) return;
            signalDirection = signalQueued;
            signalQueued = -1;
        }

        private void LoadSignalStage(bool advanced)
        {
            string[] tiles = ArchiveMazes[signalStage];
            signalRelayCount = 0;
            for (int y = 0; y < MazeHeight; ++y)
            {
                for (int x = 0; x < MazeWidth; ++x)
                {
                    char tile = tiles[y][x];
                    signalTiles[x, y].enabled = tile == '#';
                    if (tile == 'S') signalOrigin = new Vector2Int(x, y);
                    else if (tile == 'X') signalDestination = new Vector2Int(x, y);
                    else if (tile >= '1' && tile <= '3')
                    {
                        signalRelays[tile - '1'] = new Vector2Int(x, y);
                        ++signalRelayCount;
                    }
                }
            }

            signalStageLabel.text = string.Format(
                Floor2WestRoomPuzzle.L("stage", "{0} / {1} 단계"), signalStage + 1, ArchiveMazes.Length);
            signalEntryLabel.rectTransform.anchoredPosition = SignalPoint(signalOrigin) - Vector2.right * SignalTile;
            signalExitLabel.rectTransform.anchoredPosition = SignalPoint(signalDestination) + Vector2.right * SignalTile;
            signalExitLabel.text = signalStage == ArchiveMazes.Length - 1 ? "A1" : Floor2WestRoomPuzzle.L("exit", "출구");
            for (int i = 0; i < signalRelayMarks.Length; ++i)
            {
                bool exists = i < signalRelayCount;
                signalRelayMarks[i].enabled = exists;
                signalRelayLabels[i].enabled = exists;
                if (!exists) continue;
                Vector2 center = SignalPoint(signalRelays[i]);
                signalRelayMarks[i].rectTransform.anchoredPosition = center;
                signalRelayLabels[i].rectTransform.anchoredPosition = center;
            }

            ResetSignalAttempt();
            signalRunning = false;
            signalStatus.color = ScotomaUiTheme.BoneIvory;
            signalStatus.text = advanced
                ? Floor2WestRoomPuzzle.L("next", "연결 완료 · E / Enter / A로 다음 단계 시작")
                : Floor2WestRoomPuzzle.L("begin", "E / Enter / A로 신호 전송");
        }

        private void ResetSignalAttempt()
        {
            signalRelaysPassed = 0;
            signalCell = signalOrigin;
            signalDirection = 0;
            signalQueued = -1;
            signalStep = 0f;
            signalHistoryCount = 0;
            signalHistoryNext = 0;
            signalPulse.color = ScotomaUiTheme.PaleTungsten;
            for (int i = 0; i < signalRelayCount; ++i)
                signalRelayMarks[i].color = ScotomaUiTheme.ClinicalOchre;

            Vector2 origin = SignalPoint(signalOrigin);
            RememberSignalPoint(origin);
            RenderSignal(origin);
        }

        private void StartSignal()
        {
            ResetSignalAttempt();
            signalRunning = true;
            RefreshSignalStatus();
        }

        private void AdvanceSignal()
        {
            signalCell += SignalDirections[signalDirection];
            RememberSignalPoint(SignalPoint(signalCell));

            if (signalRelaysPassed < signalRelayCount && signalCell == signalRelays[signalRelaysPassed])
            {
                signalRelayMarks[signalRelaysPassed].color = ScotomaUiTheme.PaleTungsten;
                ++signalRelaysPassed;
                RefreshSignalStatus();
            }
            else
            {
                // 상위 번호 중계기를 앞선 번호보다 먼저 통과한 경우 즉시 경고 피드백
                for (int i = signalRelaysPassed + 1; i < signalRelayCount; ++i)
                {
                    if (signalCell == signalRelays[i])
                    {
                        signalStatus.text = Floor2WestRoomPuzzle.L("order_hint", "번호 순서대로 중계기를 거쳐야 함");
                        signalStatus.color = ScotomaUiTheme.ClinicalOchre;
                        ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.TerminalDenied, 0.35f, 0.94f, 1.02f);
                        break;
                    }
                }
            }

            if (signalCell == signalDestination)
            {
                FinishSignalStage();
                return;
            }

            ApplySignalTurn();
        }

        private void FinishSignalStage()
        {
            if (signalRelaysPassed != signalRelayCount)
            {
                RenderSignal(SignalPoint(signalDestination));
                FailSignal("missing", "중계기를 모두 거쳐야 함 · E / Enter / A로 재시도");
                return;
            }

            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.TerminalGranted, signalWorldPosition, 0.75f, 12f);
            if (signalStage + 1 < ArchiveMazes.Length)
            {
                ++signalStage;
                LoadSignalStage(true);
                return;
            }

            savedSignalStage = 0;
            Action accepted = signalAccepted;
            CloseResearchSignal(true);
            accepted?.Invoke();
        }

        private void FailSignal(string key, string fallback)
        {
            signalRunning = false;
            signalPulse.color = ScotomaUiTheme.CrimsonText;
            signalStatus.color = ScotomaUiTheme.CrimsonText;
            signalStatus.text = Floor2WestRoomPuzzle.L(key, fallback);
            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.TerminalDenied, signalWorldPosition, 0.55f, 12f);
        }

        private void RefreshSignalStatus()
        {
            signalStatus.color = ScotomaUiTheme.PaleTungsten;
            string text = signalRelaysPassed == signalRelayCount
                ? Floor2WestRoomPuzzle.L("relay_all", "중계기 {0}/{1} 통과 · 출구로 이동")
                : Floor2WestRoomPuzzle.L("relay_count", "중계기 {0}/{1} 통과");
            signalStatus.text = string.Format(text, signalRelaysPassed, signalRelayCount);
        }

        private void RememberSignalPoint(Vector2 point)
        {
            signalHistory[signalHistoryNext] = point;
            signalHistoryNext = (signalHistoryNext + 1) % TrailLength;
            signalHistoryCount = Mathf.Min(signalHistoryCount + 1, TrailLength);
        }

        private void RenderSignal(Vector2 head)
        {
            signalPulse.rectTransform.anchoredPosition = head;
            Vector2 end = head;
            for (int i = 0; i < signalTrail.Length; ++i)
            {
                var trail = signalTrail[i];
                if (i >= signalHistoryCount)
                {
                    trail.enabled = false;
                    continue;
                }

                Vector2 from = signalHistory[(signalHistoryNext - 1 - i + TrailLength) % TrailLength];
                Vector2 delta = end - from;
                trail.enabled = delta.sqrMagnitude > 0.01f;
                if (trail.enabled)
                {
                    var rect = trail.rectTransform;
                    rect.anchoredPosition = (from + end) * 0.5f;
                    rect.sizeDelta = new Vector2(Mathf.Abs(delta.x) + 5f, Mathf.Abs(delta.y) + 5f);
                }
                end = from;
            }
        }

        private void CloseResearchSignal(bool restoreGameplay)
        {
            signalMode = false;
            signalRunning = false;
            isOpen = false;
            lastClosedFrame = Time.frameCount;
            signalAccepted = null;
            signalBackdrop.SetActive(false);
            if (restoreGameplay) RestoreGameplayControl();
        }

        private void BuildResearchSignal()
        {
            RectTransform backdrop = KeypadRect(transform, "ArchiveSignal_Backdrop", Vector2.zero, Vector2.zero);
            backdrop.anchorMin = Vector2.zero;
            backdrop.anchorMax = Vector2.one;
            backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;
            var scrim = backdrop.gameObject.AddComponent<Image>();
            scrim.sprite = ScotomaUiTheme.GetVignetteBackdropSprite();
            scrim.color = ScotomaUiTheme.VoidUmberBlack;
            signalCanvasGroup = backdrop.gameObject.AddComponent<CanvasGroup>();
            signalBackdrop = backdrop.gameObject;
            var surface = KeypadRect(backdrop, "ArchiveSignal_Instrument", Vector2.zero, new Vector2(856f, 710f));
            surface.gameObject.AddComponent<Image>().color = ScotomaUiTheme.DarkroomCharcoal;

            signalTitle = KeypadText(surface, "Title", "", 34, ScotomaUiTheme.BoneIvory,
                new Vector2(-74, 303), new Vector2(632, 52), TextAlignmentOptions.MidlineLeft);
            signalStageLabel = KeypadText(surface, "Stage", "", 21, ScotomaUiTheme.PaleTungsten,
                new Vector2(310, 303), new Vector2(160, 52), TextAlignmentOptions.MidlineRight);
            signalInstructions = KeypadText(surface, "Instructions", "", 22, ScotomaUiTheme.PaleTungsten,
                new Vector2(0, 255), new Vector2(780, 40), TextAlignmentOptions.MidlineLeft);
            KeypadMark(surface, "UpperRule", new Vector2(0, 231), new Vector2(780, 1), ScotomaUiTheme.HairlineRuleStrong);
            KeypadMark(surface, "LowerRule", new Vector2(0, -234), new Vector2(780, 1), ScotomaUiTheme.HairlineRuleStrong);
            signalStatus = KeypadText(surface, "Status", "", 25, ScotomaUiTheme.BoneIvory,
                new Vector2(0, -273), new Vector2(780, 50), TextAlignmentOptions.MidlineLeft);
            signalControls = KeypadText(surface, "Controls", "", 19, ScotomaUiTheme.AshInk,
                new Vector2(0, -319), new Vector2(780, 36), TextAlignmentOptions.MidlineLeft);

            var board = KeypadRect(surface, "Circuit", Vector2.zero, Vector2.zero);
            KeypadMark(board, "Display", Vector2.zero, new Vector2(MazeWidth, MazeHeight) * SignalTile,
                new Color(0.065f, 0.061f, 0.047f));
            var wallColor = new Color(0.29f, 0.255f, 0.198f);
            for (int y = 0; y < MazeHeight; ++y)
                for (int x = 0; x < MazeWidth; ++x)
                {
                    Vector2 center = SignalPoint(new Vector2Int(x, y));
                    signalTiles[x, y] = KeypadMark(board, "Wall", center, Vector2.one * SignalTile, wallColor);
                }

            signalEntryLabel = KeypadText(board, "Origin", "IN", 17, ScotomaUiTheme.BoneIvory,
                Vector2.zero, new Vector2(39f, 32f));
            signalExitLabel = KeypadText(board, "Destination", "", 17, ScotomaUiTheme.BoneIvory,
                Vector2.zero, new Vector2(39f, 32f));
            signalExitLabel.enableAutoSizing = true;
            signalExitLabel.fontSizeMin = 11f;
            signalExitLabel.fontSizeMax = 17f;
            for (int i = 0; i < signalRelayMarks.Length; ++i)
            {
                signalRelayMarks[i] = KeypadMark(board, "Relay", Vector2.zero, new Vector2(26f, 26f), ScotomaUiTheme.ClinicalOchre);
                signalRelayLabels[i] = KeypadText(board, "RelayNumber", (i + 1).ToString(), 18, ScotomaUiTheme.DarkroomCharcoal,
                    Vector2.zero, new Vector2(28f, 28f));
            }

            for (int i = signalTrail.Length - 1; i >= 0; --i)
            {
                Color trace = ScotomaUiTheme.PaleTungsten;
                trace.a = Mathf.Lerp(0.95f, 0.17f, i / (float)(TrailLength - 1));
                signalTrail[i] = KeypadMark(board, "SignalTrail", Vector2.zero, Vector2.zero, trace);
            }
            signalPulse = KeypadMark(board, "Pulse", Vector2.zero, new Vector2(13f, 13f), ScotomaUiTheme.PaleTungsten);
            signalPulse.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            signalBackdrop.SetActive(false);
        }

        private static bool InSignalBounds(Vector2Int cell) => cell.x >= 0 && cell.x < MazeWidth && cell.y >= 0 && cell.y < MazeHeight;
        private bool IsSignalOpenCell(Vector2Int cell) => InSignalBounds(cell) && ArchiveMazes[signalStage][cell.y][cell.x] != '#';

        private static Vector2 SignalPoint(Vector2Int cell) =>
            new Vector2(cell.x - (MazeWidth - 1) * 0.5f, (MazeHeight - 1) * 0.5f - cell.y) * SignalTile;
    }
}

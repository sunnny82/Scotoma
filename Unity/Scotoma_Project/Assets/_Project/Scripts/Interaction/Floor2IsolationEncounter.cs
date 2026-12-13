using System.Collections;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.Monster;
using Scotoma.Player;
using Scotoma.UI;
using UnityEngine;

namespace Scotoma.Interaction
{
    internal enum Floor2IsolationAction { ReadLog = 3, Monitor = 4, AccessReader = 5 }

    public sealed partial class Floor2IsolationEncounter : MonoBehaviour
    {
        internal const float RecordingDuration = 8f;
        internal const int MarkerCount = 4;
        private const float ContinuousAlarm = 4.60f;
        private const float CorridorClockOffset = 1.35f;
        private const float VisibleGazeDuration = 1.55f;
        private const float MaxGazeDuration = 8f;
        private static readonly float[,] Markers =
        {
            { 1.35f, 3.00f, 4.60f, 6.25f }, { 1.65f, 3.25f, 4.90f, 6.45f }
        };
        private static readonly int AnimatorState = Animator.StringToHash("State");
        private static readonly int AnimatorSpeed = Animator.StringToHash("Speed");
        private static readonly int AnimatorPatrolSpeed = Animator.StringToHash("PatrolSpeed");
        private static readonly int EmissionMap = Shader.PropertyToID("_EmissionMap");

        [SerializeField] private Transform eastPanels;
        [SerializeField] private BoxCollider eastBlocker;
        [SerializeField] private Renderer eastIndicator;
        [SerializeField] private Material sealedMaterial;
        [SerializeField] private Material releasedMaterial;
        [SerializeField] private Transform creature;
        [SerializeField] private Animator creatureAnimator;
        [SerializeField] private Transform creatureHead;
        [SerializeField] private Transform[] waypoints;
        [SerializeField] private BoxCollider observationWindow;
        [SerializeField] private Renderer monitor;
        [SerializeField] private Texture2D[] recordings;
        [SerializeField] private Texture2D standbyDisplay;
        [SerializeField] private Texture2D clearedDisplay;

        private FloorTransitionManager flow;
        private PlayerController watchingPlayer;
        private bool heardHiddenCreature;
        private float gazeTime;
        private float visibleGazeTime;
        private Coroutine releaseRoutine;
        private MaterialPropertyBlock display;
        private Vector3 closedPanels;
        private Vector3 hidingPosition;
        private Quaternion hidingRotation;
        private Quaternion restBody;
        private Quaternion restHead;
        private float bodyPitch;
        private float bodyRoll;
        private float headRoll;
        private float headYaw;
        private bool released;

        private void Start()
        {
            flow = FloorTransitionManager.Instance;
            closedPanels = eastPanels.localPosition;
            hidingPosition = creature.position;
            hidingRotation = creature.rotation;
            restBody = creatureAnimator.transform.localRotation;
            if (creatureHead != null) restHead = creatureHead.localRotation;
            display = new MaterialPropertyBlock();
            InitializeAftermath();
            if (flow != null)
            {
                flow.OnProgressChanged += OnProgressChanged;
                released = flow.Progress.HasReleasedFloor2IsolationSubject;
            }
            RestoreConfiguration();
        }

        private void OnDestroy()
        {
            if (flow != null) flow.OnProgressChanged -= OnProgressChanged;
        }

        private void OnDisable()
        {
            ReleasePlayerLook();
            StopAftermath();
        }

        private void LateUpdate()
        {
            TryPlayHiddenBreath();
            UpdatePlayerLook();
            UpdatePreparationFocus();
            UpdateRamFootwork();
            if (releaseRoutine == null) return;
            creatureAnimator.transform.localRotation = restBody * Quaternion.Euler(bodyPitch, 0f, bodyRoll);
            if (creatureHead != null)
            {
                Quaternion held = restHead * Quaternion.Euler(6f, headYaw, headRoll);
                creatureHead.localRotation = Quaternion.Slerp(creatureHead.localRotation, held, 0.72f);
            }
        }

        private void OnProgressChanged(RunProgressState progress)
        {
            RefreshSouthAccess();
            if (released == progress.HasReleasedFloor2IsolationSubject)
            {
                if (released && releaseRoutine == null) RefreshEastAccess();
                if (!progress.HasBreachedFloor2PreparationRoom && preparationPursuer != null && preparationPursuer.enabled)
                {
                    StopAftermath();
                    RestoreConfiguration();
                }
                return;
            }
            released = progress.HasReleasedFloor2IsolationSubject;
            if (released && HasExitKeycard)
            {
                SetMonitor(Texture2D.blackTexture);
                releaseRoutine = StartCoroutine(ReleaseCreature());
                return;
            }

            if (releaseRoutine != null) StopCoroutine(releaseRoutine);
            releaseRoutine = null;
            StopAftermath();
            preparationDoor?.RestorePreparationDoor(progress.HasBreachedFloor2PreparationRoom);
            ReleasePlayerLook();
            heardHiddenCreature = false;
            RestoreConfiguration();
        }

        private void TryPlayHiddenBreath()
        {
            if (released || heardHiddenCreature || player == null || creature == null ||
                (flow != null && flow.IsTransitioning) || !player.CanMove ||
                (player.transform.position - hidingPosition).sqrMagnitude > 25f)
                return;

            var audio = ScotomaAudioManager.Instance;
            if (audio == null || audio.IsWorldAudioPaused) return;
            Vector3 mouth = creatureHead != null ? creatureHead.position : creature.position + Vector3.up * 1.3f;
            audio.PlaySfx3D(ScotomaSfxId.MonsterHideBreath, mouth, 0.44f, 6.5f);
            heardHiddenCreature = true;
        }

        private void UpdatePlayerLook()
        {
            if (watchingPlayer == null || PauseAndOptionsUI.IsOpen) return;

            Vector3 view = watchingPlayer.ViewPosition;
            Vector3 target = creatureHead != null ? creatureHead.position : creature.position + Vector3.up * 1.65f;
            bool visible = true;
            if (observationWindow != null)
            {
                Bounds pane = observationWindow.bounds;
                if (view.z < pane.center.z && target.z > pane.center.z)
                {
                    float windowFraction = (pane.center.z - view.z) / (target.z - view.z);
                    Vector3 projected = Vector3.Lerp(view, target, windowFraction);
                    float windowX = Mathf.Clamp(projected.x, pane.min.x + 0.15f, pane.max.x - 0.15f);
                    float windowY = Mathf.Clamp(projected.y, pane.min.y + 0.12f, pane.max.y - 0.12f);
                    visible = Mathf.Approximately(projected.x, windowX) && Mathf.Approximately(projected.y, windowY);
                    if (!visible) target = new Vector3(windowX, windowY, pane.center.z);
                }
            }

            watchingPlayer.AimForcedLook(target, ScotomaUserSettings.ReduceMotionSickness ? 65f : 112f);
            gazeTime += Time.deltaTime;
            if (visible) visibleGazeTime += Time.deltaTime;
            if (visibleGazeTime >= VisibleGazeDuration || gazeTime >= MaxGazeDuration) ReleasePlayerLook();
        }

        private void ReleasePlayerLook()
        {
            if (watchingPlayer != null) watchingPlayer.EndForcedLook();
            watchingPlayer = null;
        }

        private void RestoreConfiguration()
        {
            RefreshEastAccess();
            if (!released) creature.SetPositionAndRotation(hidingPosition, hidingRotation);
            ResetPose();
            SetMonitor(released ? clearedDisplay : standbyDisplay);
            RestoreAftermath();
        }

        internal bool HasExitKeycard => flow != null && flow.Progress.HasFloor2To3FKeycard;
        internal Transform EscapeCreature => creature;

        internal bool SuspendCreatureForElevator()
        {
            bool interrupted = releaseRoutine != null || aftermathRoutine != null;
            if (!interrupted) return false;

            if (releaseRoutine != null) StopCoroutine(releaseRoutine);
            releaseRoutine = null;
            ReleasePlayerLook();
            StopAftermath();
            RefreshEastAccess();
            ResetPose();
            return true;
        }

        internal void RestoreCreatureAfterElevatorAbort()
        {
            if (isActiveAndEnabled) RestoreConfiguration();
        }

        private void RefreshEastAccess()
        {
            bool open = released && HasExitKeycard;
            SetEastShutterOpen(open);
            PositionEastPanels(open ? 1f : 0f);
        }

        private bool CanUseControls =>
            flow != null && !flow.IsTransitioning &&
            !PauseAndOptionsUI.IsOpen && !DocumentReaderUI.IsReading && !InventoryUI.IsOpen && !BreakerPuzzleUI.IsOpen;

        internal bool IsAvailable(Floor2IsolationAction action) => CanUseControls && (action switch
        {
            Floor2IsolationAction.ReadLog => true,
            Floor2IsolationAction.Monitor => !released,
            Floor2IsolationAction.AccessReader => CanScanSouthAccess,
            _ => false
        });

        internal void Interact(Floor2IsolationAction action)
        {
            if (!IsAvailable(action)) return;
            switch (action)
            {
                case Floor2IsolationAction.ReadLog:
                    ReadLog();
                    break;
                case Floor2IsolationAction.Monitor:
                    BreakerPuzzleUI.EnsureInstance()?.OpenIsolationCctv(this);
                    break;
                case Floor2IsolationAction.AccessReader:
                    accessRoutine = StartCoroutine(OpenSouthAccess());
                    break;
            }
        }

        internal static float MarkerTime(int feed, int frame) => Markers[feed, frame];
        private static float CommonTime(int feed, float seconds) => seconds + (feed == 1 ? CorridorClockOffset : 0f);

        internal Texture2D CCTVFrame(int feed, float seconds, bool cleared = false)
        {
            float t = CommonTime(feed, seconds);
            bool lit = t >= ContinuousAlarm || (t >= 2f && t < 2.38f) || (t >= 3f && t < 3.38f);
            return recordings[feed * 3 + (cleared ? 2 : lit ? 1 : 0)];
        }

        internal bool TrySynchronize(int isolationFrame, int corridorFrame)
        {
            if (!HasExitKeycard || flow.IsTransitioning || released ||
                isolationFrame < 0 || isolationFrame >= MarkerCount || corridorFrame < 0 || corridorFrame >= MarkerCount)
                return false;
            if (Mathf.Abs(CommonTime(0, MarkerTime(0, isolationFrame)) - ContinuousAlarm) > 0.01f ||
                Mathf.Abs(CommonTime(1, MarkerTime(1, corridorFrame)) - ContinuousAlarm) > 0.01f)
                return false;

            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.TerminalGranted, monitor.transform.position, 0.66f, 11f);
            flow.RecordFloor2IsolationSubjectReleased();
            return true;
        }

        private void ReadLog()
        {
            DocumentReaderUI.EnsureInstance()?.OpenTemporaryNote(new ClueDocumentData
            {
                DocumentId = "2F_A9_Isolation_Transfer_Log",
                ClassificationStamp = "A9",
                Title = L("log_title", "A7 비상 이송 기록"),
                MetadataLine = "A9 / A7",
                BodyText = L("log_body", "침상과 동쪽 복도의 녹화 시계는 어긋나 있다. 두 화면의 경보등이 두 번 점멸한 뒤 계속 켜지는 첫 정지 지점을 각각 맞춰라. 두 지점을 맞춘 뒤 동기화를 승인하면 동쪽 셔터가 해제된다."),
                DiagramType = ClueDiagramType.None
            });
        }

        private IEnumerator ReleaseCreature()
        {
            var audio = ScotomaAudioManager.Instance;
            audio?.PlaySfx3D(ScotomaSfxId.DoorSlide, eastBlocker.transform.position + Vector3.up, 0.82f, 18f);
            const float openDuration = 0.76f;
            for (float elapsed = 0f; elapsed < openDuration; elapsed += Time.deltaTime)
            {
                PositionEastPanels(Mathf.SmoothStep(0f, 1f, elapsed / openDuration));
                yield return null;
            }
            RefreshEastAccess();
            if (!HasExitKeycard)
            {
                releaseRoutine = null;
                yield break;
            }
            yield return HoldAndListen(0.72f, -12f, 30f);

            watchingPlayer = FindAnyObjectByType<PlayerController>();
            if (watchingPlayer != null)
            {
                gazeTime = visibleGazeTime = 0f;
                watchingPlayer.BeginForcedLook();
            }

            float footstepDistance = 0f;
            float strideTime = 0f;
            bool heavyFoot = true;
            for (int index = 0; index < waypoints.Length; ++index)
            {
                Vector3 destination = waypoints[index].position;
                while ((destination - creature.position).sqrMagnitude > 0.0004f)
                {
                    Vector3 previous = creature.position;
                    Vector3 heading = destination - previous;
                    heading.y = 0f;
                    if (heading.sqrMagnitude > 0.0004f)
                        creature.rotation = Quaternion.RotateTowards(creature.rotation, Quaternion.LookRotation(heading),
                            155f * Time.deltaTime);

                    strideTime += Time.deltaTime;
                    float stride = Mathf.Sin(strideTime * 5.5f);
                    float speed = (index < 3 ? 1.42f : 1.91f) + 0.40f * stride;
                    creature.position = Vector3.MoveTowards(previous, destination, speed * Time.deltaTime);
                    bodyPitch = 8f + 3f * stride;
                    bodyRoll = (index == 0 ? 3f : 7f) * stride - 3f;
                    headRoll = 14f - 5f * stride;
                    headYaw = -18f + 8f * Mathf.Sin(strideTime * 2.6f);
                    SetWalkSpeed(speed);

                    footstepDistance += Vector3.Distance(previous, creature.position);
                    float interval = heavyFoot ? 0.68f : 0.41f;
                    if (footstepDistance >= interval)
                    {
                        footstepDistance -= interval;
                        audio?.PlaySfx3D(ScotomaSfxId.MonsterFootstep, creature.position + Vector3.up * 0.17f,
                            heavyFoot ? 0.66f : 0.38f, 18f, heavyFoot ? 0.74f : 1.04f, heavyFoot ? 0.82f : 1.10f);
                        heavyFoot = !heavyFoot;
                    }
                    yield return null;
                }

                if (index == 0)
                {
                    SetMonitor(clearedDisplay);
                    yield return HoldAndListen(0.92f, 29f, -45f);
                }
                if (index == 2)
                {
                    clearedEastThreshold = true;
                    RefreshSouthAccess();
                }
            }

            ResetPose();
            ReleasePlayerLook();
            releaseRoutine = null;
            if (preparationDoor != null) aftermathRoutine = StartCoroutine(RunPreparationAmbush(true));
        }

        private IEnumerator HoldAndListen(float duration, float tilt, float look)
        {
            SetWalkSpeed(0f);
            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.MonsterBreath, creature.position + Vector3.up * 1.35f,
                0.65f, 14f, 0.68f, 0.78f);
            float previousRoll = headRoll;
            float previousYaw = headYaw;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float turn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 6f));
                headRoll = Mathf.Lerp(previousRoll, tilt, turn);
                headYaw = Mathf.Lerp(previousYaw, look, turn);
                bodyPitch = 13f + 2f * Mathf.Sin(t * 9f);
                bodyRoll = 0.3f * headRoll;
                yield return null;
            }
        }

        private void SetWalkSpeed(float speed)
        {
            creatureAnimator.SetInteger(AnimatorState, speed > 0f ? (int)MonsterState.Patrolling : (int)MonsterState.Idle);
            creatureAnimator.SetFloat(AnimatorSpeed, speed);
            creatureAnimator.SetFloat(AnimatorPatrolSpeed, speed);
            creatureAnimator.speed = speed > 0f ? Mathf.Clamp(speed / 1.65f, 0.68f, 1.28f) : 1f;
        }

        private void ResetPose()
        {
            bodyPitch = bodyRoll = headRoll = headYaw = 0f;
            creatureAnimator.transform.localRotation = restBody;
            if (creatureHead != null) creatureHead.localRotation = restHead;
            SetWalkSpeed(0f);
        }

        private void SetMonitor(Texture texture)
        {
            monitor.GetPropertyBlock(display);
            display.SetTexture(EmissionMap, texture);
            monitor.SetPropertyBlock(display);
        }

        private void SetEastShutterOpen(bool open)
        {
            eastBlocker.enabled = !open;
            eastIndicator.sharedMaterial = open ? releasedMaterial : sealedMaterial;
            eastPanels.gameObject.SetActive(!open);
        }

        private void PositionEastPanels(float fraction) =>
            eastPanels.localPosition = closedPanels + Vector3.up * (eastBlocker.size.y + 0.16f) * fraction;

        internal static string L(string key, string fallback) => ScotomaLocalization.Get("a7_isolation." + key, fallback);
    }
}

using System.Collections;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.Monster;
using Scotoma.Player;
using Scotoma.UI;
using UnityEngine;

namespace Scotoma.Interaction
{
    public sealed partial class Floor2IsolationEncounter
    {
        internal const float PursuitDuration = 7f;

        [SerializeField] private Transform southPanels;
        [SerializeField] private BoxCollider southBlocker;
        [SerializeField] private Renderer southReaderIndicator;
        [SerializeField] private Floor2WestRoomPuzzle preparationDoor;
        [SerializeField] private Renderer preparationTriggerTile;
        [SerializeField] private Transform preparationStrikePosition;
        [SerializeField] private Transform preparationRetreatPosition;

        private readonly RaycastHit[] retreatSightHits = new RaycastHit[24];
        private PlayerController player;
        private Vector3 southPanelsClosed;
        private Coroutine accessRoutine;
        private Coroutine aftermathRoutine;
        private bool clearedEastThreshold;
        private Camera preparationFocusCamera;
        private float preparationFocusStartFov;
        private float preparationFocusTime;
        private bool preparationDoorCloseup;
        private Vector3 preparationCameraLocalPosition;
        private Quaternion preparationCameraLocalRotation;
        private PlayerFlashlightController preparationFlashlight;
        private bool preparationFlashlightWasOn;
        private MonsterAI preparationPursuer;
        private FloorScenarioController floorScenario;
        private RuntimeFloorNavGrid preparationNavGrid;
        private Vector3 preparationNavCenter;

        private bool CanReachSouthReader => player != null && southBlocker != null &&
            southBlocker.transform.InverseTransformPoint(player.transform.position).z > 0f;

        private bool CanScanSouthAccess => clearedEastThreshold && CanReachSouthReader &&
            southBlocker.enabled && accessRoutine == null && flow.Progress.HasFloor2ObservationKeycard;

        private void InitializeAftermath()
        {
            player = FindAnyObjectByType<PlayerController>();
            if (southPanels != null) southPanelsClosed = southPanels.localPosition;
        }

        internal string SouthAccessPrompt()
        {
            if (!CanUseControls || !CanReachSouthReader || !southBlocker.enabled || accessRoutine != null)
                return string.Empty;
            if (!clearedEastThreshold) return L("access_sealed", "A7 격리 중 · 이송 완료 대기");
            return flow.Progress.HasFloor2ObservationKeycard
                ? L("access_scan", "[E] 관찰실 키카드 찍기")
                : L("access_card_required", "관찰실 키카드 필요");
        }

        private void RefreshSouthAccess()
        {
            if (flow == null || southBlocker == null) return;
            bool open = flow.Progress.HasOpenedFloor2IsolationAccess;
            if (southReaderIndicator != null)
                southReaderIndicator.sharedMaterial = clearedEastThreshold || open ? releasedMaterial : sealedMaterial;
            if (accessRoutine != null) return;
            southBlocker.enabled = !open;
            southPanels.gameObject.SetActive(!open);
            PositionSouthPanels(open ? 1f : 0f);
        }

        private IEnumerator OpenSouthAccess()
        {
            Vector3 doorway = southBlocker.transform.position + Vector3.up;
            var audio = ScotomaAudioManager.Instance;
            audio?.PlaySfx3D(ScotomaSfxId.TerminalGranted, doorway, 0.64f, 11f);
            audio?.PlaySfx3D(ScotomaSfxId.DoorSlide, doorway, 0.82f, 16f);
            const float duration = 0.70f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                PositionSouthPanels(Mathf.SmoothStep(0f, 1f, t / duration));
                yield return null;
            }
            accessRoutine = null;
            flow.RecordFloor2IsolationAccessOpened();
        }

        private void PositionSouthPanels(float fraction) =>
            southPanels.localPosition = southPanelsClosed + Vector3.up * (southBlocker.size.y + 0.16f) * fraction;

        private void RestoreAftermath()
        {
            clearedEastThreshold = released;
            RefreshSouthAccess();
            if (!released) return;

            if (preparationDoor == null || preparationStrikePosition == null || preparationRetreatPosition == null)
            {
                Transform last = waypoints[waypoints.Length - 1];
                creature.SetPositionAndRotation(last.position, last.rotation);
                return;
            }

            bool breached = flow.Progress.HasBreachedFloor2PreparationRoom;
            Transform next = breached ? preparationRetreatPosition : preparationStrikePosition;
            creature.SetPositionAndRotation(next.position, next.rotation);
            aftermathRoutine = StartCoroutine(breached ? ResumePreparationPursuer() : RunPreparationAmbush(false));
        }

        private void StopAftermath()
        {
            if (accessRoutine != null) StopCoroutine(accessRoutine);
            if (aftermathRoutine != null) StopCoroutine(aftermathRoutine);
            accessRoutine = null;
            aftermathRoutine = null;
            EndPreparationFocus(true);
            if (preparationPursuer != null && preparationPursuer.enabled)
            {
                if (floorScenario != null) floorScenario.UnbindFloor2EncounterMonster(preparationPursuer);
                preparationPursuer.enabled = false;
                if (player != null && player.GazeDetector != null && player.GazeDetector.MonsterTarget == creature)
                    player.GazeDetector.MonsterTarget = null;
            }
        }

        private void BeginPreparationFocus()
        {
            preparationFocusCamera = player.GetComponentInChildren<Camera>();
            if (preparationFocusCamera == null) return;
            preparationFocusStartFov = preparationFocusCamera.fieldOfView;
            preparationFocusTime = 0f;
            player.BeginForcedLook();
        }

        private void UpdatePreparationFocus()
        {
            if (preparationFocusCamera == null || player == null || PauseAndOptionsUI.IsOpen) return;
            bool reduceMotion = ScotomaUserSettings.ReduceMotionSickness;
            Vector3 door = preparationDoor.PreparationDoorPosition + Vector3.up * 1.25f;
            if (preparationDoorCloseup)
            {
                Vector3 viewpoint = preparationDoor.PreparationDoorViewpoint;
                preparationFocusCamera.transform.SetPositionAndRotation(viewpoint, Quaternion.LookRotation(door - viewpoint));
                preparationFocusCamera.fieldOfView = preparationFocusStartFov * (reduceMotion ? 0.88f : 0.72f);
                return;
            }

            player.AimForcedLook(door, reduceMotion ? 135f : 215f);
            preparationFocusTime += Time.deltaTime;
            float zoom = Mathf.SmoothStep(0f, 1f, (preparationFocusTime - 0.20f) / 0.85f);
            float targetFov = preparationFocusStartFov * (reduceMotion ? 0.83f : 0.54f);
            preparationFocusCamera.fieldOfView = Mathf.Lerp(preparationFocusStartFov, targetFov, zoom);
        }

        private void ShowPreparationDoorCloseup()
        {
            if (preparationFocusCamera == null) return;
            preparationCameraLocalPosition = preparationFocusCamera.transform.localPosition;
            preparationCameraLocalRotation = preparationFocusCamera.transform.localRotation;
            preparationFlashlight = player.GetComponent<PlayerFlashlightController>();
            preparationFlashlightWasOn = preparationFlashlight != null && preparationFlashlight.IsOn;
            if (preparationFlashlightWasOn) preparationFlashlight.SetFlashlightOn(false, false);
            preparationDoorCloseup = true;
        }

        private void EndPreparationFocus(bool restoreFov)
        {
            if (preparationFocusCamera == null) return;
            if (preparationDoorCloseup)
            {
                preparationFocusCamera.transform.SetLocalPositionAndRotation(
                    preparationCameraLocalPosition, preparationCameraLocalRotation);
                if (preparationFlashlight != null) preparationFlashlight.SetFlashlightOn(preparationFlashlightWasOn, false);
                preparationFlashlight = null;
                preparationDoorCloseup = false;
            }

            if (player != null) player.EndForcedLook();
            if (restoreFov) preparationFocusCamera.fieldOfView = preparationFocusStartFov;
            preparationFocusCamera = null;
        }

        private IEnumerator ResumePreparationPursuer()
        {
            yield return null;
            if (player != null) yield return PreparePursuitNavigation(creature.position.y);
            StartPreparationPursuit();
            aftermathRoutine = null;
        }

        private IEnumerator PreparePursuitNavigation(float floorY)
        {
            Vector3 center = new Vector3(0f, floorY, 21f);
            if (preparationNavGrid == null || preparationNavCenter != center)
            {
                preparationNavCenter = center;
                preparationNavGrid = new RuntimeFloorNavGrid(center);
            }

            Physics.SyncTransforms();
            return preparationNavGrid.BuildFromPhysicsOverFrames(creature, player.transform);
        }

        private void StartPreparationPursuit()
        {
            if (player == null) return;
            ResetPose();
            preparationPursuer = creature.GetComponent<MonsterAI>();
            if (preparationPursuer == null) preparationPursuer = creature.gameObject.AddComponent<MonsterAI>();
            else preparationPursuer.ResetMonster(creature.position, creature.rotation);
            Physics.SyncTransforms();
            preparationPursuer.ConfigureRuntime(player.transform, player.GazeDetector, null, false, false, null,
                navCenter: preparationNavCenter, preparedGrid: preparationNavGrid);
            floorScenario = FindAnyObjectByType<FloorScenarioController>();
            if (floorScenario != null) floorScenario.BindFloor2EncounterMonster(preparationPursuer);
            preparationPursuer.enabled = true;
            preparationPursuer.BeginScriptedPursuit(PursuitDuration);
        }

        private IEnumerator RunPreparationAmbush(bool waitForCover)
        {
            Camera view = player != null ? player.GetComponentInChildren<Camera>() : Camera.main;
            if (waitForCover)
            {
                float outOfSight = 0f;
                while (outOfSight < 0.45f)
                {
                    Vector3 head = creatureHead != null ? creatureHead.position : creature.position + Vector3.up * 1.7f;
                    bool seen = VisibleFromPlayer(view, head) ||
                        VisibleFromPlayer(view, creature.position + Vector3.up * 0.85f);
                    outOfSight = seen ? 0f : outOfSight + Time.deltaTime;
                    yield return null;
                }
                creature.SetPositionAndRotation(preparationStrikePosition.position, preparationStrikePosition.rotation);
            }

            if (player == null || preparationTriggerTile == null)
            {
                aftermathRoutine = null;
                yield break;
            }

            Bounds tile = preparationTriggerTile.bounds;
            var controller = player.GetComponent<CharacterController>();
            // 체크포인트 복구 중에는 플레이어가 새 위치로 이동한 뒤에만 매복을 시작합니다.
            yield return null;
            while (!player.CanMove || !IsOnPreparationTile(controller, tile)) yield return null;

            BeginPreparationFocus();
            Vector3 strike = preparationStrikePosition.position;
            yield return HitPreparationDoor(strike, 0.43f, 6f, false);
            yield return HitPreparationDoor(strike, 0.54f, 10f, false);
            ShowPreparationDoorCloseup();
            yield return HitPreparationDoor(strike, 0.43f, 12f, true);
            flow.RecordFloor2PreparationRoomBreached();

            Vector3 threshold = preparationDoor.PreparationDoorExterior;
            const float rushSpeed = 3.6f;
            creatureAnimator.SetInteger(AnimatorState, (int)MonsterState.Chasing);
            creatureAnimator.SetFloat(AnimatorSpeed, rushSpeed);
            creatureAnimator.speed = 1.10f;
            // The doorway has opened. Sample the changed layout while the creature moves through it.
            IEnumerator navigation = PreparePursuitNavigation(threshold.y);
            while (navigation.MoveNext() || (creature.position - threshold).sqrMagnitude > 0.0004f)
            {
                creature.position = Vector3.MoveTowards(creature.position, threshold, rushSpeed * Time.deltaTime);
                yield return null;
            }

            EndPreparationFocus(false);
            StartPreparationPursuit();
            aftermathRoutine = null;
        }

        private static bool IsOnPreparationTile(CharacterController controller, Bounds tile)
        {
            if (controller == null || !controller.isGrounded) return false;
            Vector3 feet = controller.transform.position;
            return feet.x >= tile.min.x && feet.x <= tile.max.x && feet.z >= tile.min.z &&
                feet.z <= tile.max.z && Mathf.Abs(feet.y - tile.center.y) < 0.30f;
        }

        private bool VisibleFromPlayer(Camera view, Vector3 target)
        {
            if (view == null) return false;
            Vector3 viewport = view.WorldToViewportPoint(target);
            if (viewport.z <= view.nearClipPlane || viewport.x < -0.07f || viewport.x > 1.07f ||
                viewport.y < -0.08f || viewport.y > 1.08f) return false;

            Vector3 origin = view.transform.position;
            Vector3 offset = target - origin;
            float distance = offset.magnitude;
            int count = Physics.RaycastNonAlloc(origin, offset / distance, retreatSightHits, distance,
                ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider hit = retreatSightHits[i].collider;
                if (hit == observationWindow || hit.transform.IsChildOf(creature) ||
                    (player != null && hit.transform.IsChildOf(player.transform))) continue;
                return false;
            }
            return true;
        }

        private IEnumerator HitPreparationDoor(Vector3 strike, float duration, float rattle, bool breaks)
        {
            Vector3 doorway = preparationDoor.PreparationDoorPosition + Vector3.up;
            var audio = ScotomaAudioManager.Instance;
            Vector3 lunge = strike + creature.forward * (breaks ? 0.46f : 0.30f);
            // Lead with the shoulder before the impact, then recoil.
            const float windup = 0.13f;
            for (float t = 0f; t < windup; t += Time.deltaTime)
            {
                float rise = Mathf.Clamp01(t / windup);
                creature.position = Vector3.Lerp(strike, lunge, rise);
                creatureAnimator.transform.localRotation = restBody * Quaternion.Euler(19f * rise, 0f, -14f * rise);
                yield return null;
            }
            audio?.PlaySfx3D(ScotomaSfxId.BumpMetal, doorway, breaks ? 1f : 0.94f, 58f, breaks ? 0.61f : 0.75f, 0.84f,
                minDistance: 7f);
            if (breaks) audio?.PlaySfx3D(ScotomaSfxId.DoorSlide, doorway, 0.9f, 49f, 0.62f, 0.70f, minDistance: 5f);

            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float progress = Mathf.Clamp01(t / duration);
                float shake = Mathf.Cos(t * 52f) * rattle * (1f - progress);
                float open = breaks ? 1f - (1f - progress) * (1f - progress) : 0f;
                preparationDoor.SetPreparationImpact(shake, open);
                creature.position = Vector3.Lerp(lunge, strike, Mathf.SmoothStep(0f, 1f, progress));
                creatureAnimator.transform.localRotation = restBody *
                    Quaternion.Euler(19f * (1f - progress), 0f, -14f * (1f - progress));
                yield return null;
            }

            preparationDoor.SetPreparationImpact(0f, breaks ? 1f : 0f);
            creature.position = strike;
            creatureAnimator.transform.localRotation = restBody;
        }
    }
}

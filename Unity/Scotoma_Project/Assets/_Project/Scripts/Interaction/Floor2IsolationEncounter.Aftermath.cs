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
        internal const float PursuitRampUpSeconds = 0.65f;
        private const float RamStepLength = 0.48f;
        private const float Floor2RoamSafeZoneMaxZ = 8.0f;

        public static float ResolvePursuitSpeedLimit()
        {
            switch (ScotomaUserSettings.Difficulty)
            {
                case ScotomaDifficultyLevel.Explorer:
                    return 3.35f;
                case ScotomaDifficultyLevel.Nightmare:
                    return 4.10f;
                default:
                    return 3.75f;
            }
        }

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
        private Transform[] runtimeFloor2PatrolWaypoints;
        private TwoBoneLimb ramLeftLeg, ramRightLeg;
        private Transform ramShoulder;
        private Vector3 ramStart, ramForward, ramExit, ramLeftFoot, ramRightFoot;
        private Quaternion ramLeftFootRotation, ramRightFootRotation;
        private float ramImpactDistance;
        private bool ramFootworkActive;

        private bool CanReachSouthReader => player != null && southBlocker != null &&
            southBlocker.transform.InverseTransformPoint(player.transform.position).z > 0f;

        private bool CanScanSouthAccess => clearedEastThreshold && CanReachSouthReader &&
            southBlocker.enabled && accessRoutine == null && HasExitKeycard && flow.Progress.HasFloor2ObservationKeycard;

        private void InitializeAftermath()
        {
            player = FindAnyObjectByType<PlayerController>();
            if (southPanels != null) southPanelsClosed = southPanels.localPosition;
            Transform[] bones = creatureAnimator.GetComponentsInChildren<Transform>(true);
            ramShoulder = System.Array.Find(bones, bone => bone.name == "Right_UpperArm");
            ramLeftLeg = TwoBoneLimb.Find(bones, "Left_UpperLeg", "Left_LowerLeg", "Left_Foot");
            ramRightLeg = TwoBoneLimb.Find(bones, "Right_UpperLeg", "Right_LowerLeg", "Right_Foot");
        }

        internal string SouthAccessPrompt()
        {
            if (!CanUseControls || !CanReachSouthReader || !southBlocker.enabled || accessRoutine != null)
                return string.Empty;
            if (!clearedEastThreshold) return ScotomaLocalization.Get("a7_isolation.access_sealed", "A7 격리 중 · 이송 완료 대기");
            if (!HasExitKeycard) return ScotomaLocalization.Get("observation_gate.exit_card_required", "상층 보안 카드 미확인");
            return flow.Progress.HasFloor2ObservationKeycard
                ? ScotomaLocalization.Get("a7_isolation.access_scan", "[E] 관찰실 키카드 찍기")
                : ScotomaLocalization.Get("a7_isolation.access_card_required", "관찰실 키카드 필요");
        }

        private void RefreshSouthAccess()
        {
            if (flow == null || southBlocker == null) return;
            bool open = HasExitKeycard && flow.Progress.HasOpenedFloor2IsolationAccess;
            if (southReaderIndicator != null)
                southReaderIndicator.sharedMaterial = HasExitKeycard && (clearedEastThreshold || open) ? releasedMaterial : sealedMaterial;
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
            bool isSecondBlackout = flow.Progress.PowerState == FacilityPowerState.SecondBlackout_Emergency;
            if (breached && isSecondBlackout)
            {
                // 2차 정전 비상계단 진입 시: 비상계단/보안실에서 떨어진 2층 북·동측 복도에서 배회 시작 (자동 추격 금지)
                Transform patrolStart = (waypoints != null && waypoints.Length > 0 && waypoints[waypoints.Length - 1] != null)
                    ? waypoints[waypoints.Length - 1]
                    : preparationRetreatPosition;
                creature.SetPositionAndRotation(patrolStart.position, patrolStart.rotation);
                aftermathRoutine = StartCoroutine(ResumePreparationPursuer(startPursuit: false));
                return;
            }

            Transform next = breached ? preparationRetreatPosition : preparationStrikePosition;
            creature.SetPositionAndRotation(next.position, next.rotation);
            aftermathRoutine = StartCoroutine(breached ? ResumePreparationPursuer(startPursuit: true) : RunPreparationAmbush(false));
        }

        private void StopAftermath()
        {
            if (accessRoutine != null) StopCoroutine(accessRoutine);
            if (aftermathRoutine != null) StopCoroutine(aftermathRoutine);
            accessRoutine = null;
            aftermathRoutine = null;
            ramFootworkActive = false;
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

        private IEnumerator ResumePreparationPursuer(bool startPursuit = true)
        {
            yield return null;
            if (player != null) yield return PreparePursuitNavigation(creature.position.y);
            StartPreparationPursuit(keepRunningPose: false, startPursuit: startPursuit);
            aftermathRoutine = null;
        }

        private static bool TryGetFloor2ElevatorBounds(out Bounds cabin, out Bounds approach)
        {
            cabin = default;
            approach = default;
            NextAreaElevator elevator = FindAnyObjectByType<NextAreaElevator>();
            if (elevator == null || !elevator.TryGetCabinBounds(out cabin)) return false;
            approach = cabin;
            approach.Expand(new Vector3(1.10f, 0.0f, 1.10f));
            return true;
        }

        private Transform[] EnsureFloor2PatrolWaypoints(float floorY)
        {
            if (runtimeFloor2PatrolWaypoints != null && runtimeFloor2PatrolWaypoints.Length > 0 && runtimeFloor2PatrolWaypoints[0] != null)
            {
                return runtimeFloor2PatrolWaypoints;
            }

            Vector3[] coords =
            {
                new Vector3(-3.10f, floorY, 12.00f),
                new Vector3(3.10f, floorY, 12.00f),
                new Vector3(3.10f, floorY, 18.20f),
                new Vector3(-3.10f, floorY, 18.20f),
                new Vector3(-16.48f, floorY, 20.35f),
                new Vector3(-2.39f, floorY, 37.55f),
                new Vector3(7.76f, floorY, 37.55f),
                new Vector3(11.16f, floorY, 33.55f)
            };

            runtimeFloor2PatrolWaypoints = new Transform[coords.Length];
            for (int i = 0; i < coords.Length; i++)
            {
                GameObject wp = new GameObject("Runtime_2F_PatrolWP_" + i);
                wp.transform.SetParent(transform, false);
                wp.transform.position = coords[i];
                runtimeFloor2PatrolWaypoints[i] = wp.transform;
            }
            return runtimeFloor2PatrolWaypoints;
        }

        private IEnumerator PreparePursuitNavigation(float floorY)
        {
            Vector3 center = new Vector3(0f, floorY, 21f);
            if (preparationNavGrid == null || preparationNavCenter != center)
            {
                preparationNavCenter = center;
                preparationNavGrid = new RuntimeFloorNavGrid(center);
            }

            Bounds? excludedApproach = TryGetFloor2ElevatorBounds(out _, out Bounds approach) ? approach : (Bounds?)null;
            Physics.SyncTransforms();
            return preparationNavGrid.BuildFromPhysicsOverFrames(creature, player.transform, excludedApproach);
        }

        private void StartPreparationPursuit(bool keepRunningPose = false, bool startPursuit = true)
        {
            if (player == null) return;
            if (!keepRunningPose) ResetPose();
            preparationPursuer = creature.GetComponent<MonsterAI>();
            if (preparationPursuer == null) preparationPursuer = creature.gameObject.AddComponent<MonsterAI>();
            else if (!keepRunningPose) preparationPursuer.ResetMonster(creature.position, creature.rotation);
            Physics.SyncTransforms();

            Bounds? elevatorCabin = TryGetFloor2ElevatorBounds(out Bounds cabin, out _) ? cabin : (Bounds?)null;
            Transform[] patrolPoints = EnsureFloor2PatrolWaypoints(creature.position.y);
            preparationPursuer.ConfigureRuntime(
                player.transform,
                player.GazeDetector,
                patrolPoints,
                false,
                false,
                null,
                MonsterState.Patrolling,
                navCenter: preparationNavCenter,
                preparedGrid: preparationNavGrid,
                elevatorCabin: elevatorCabin);
            preparationPursuer.ConfigureDynamicRoam(true, Floor2RoamSafeZoneMaxZ);

            floorScenario = FindAnyObjectByType<FloorScenarioController>();
            if (floorScenario != null) floorScenario.BindFloor2EncounterMonster(preparationPursuer);
            preparationPursuer.enabled = true;
            if (startPursuit)
            {
                preparationPursuer.BeginScriptedPursuit(PursuitDuration, ResolvePursuitSpeedLimit(), PursuitRampUpSeconds);
            }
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

            // Clear the previous catch before the cinematic. ResetMonster also plays the patrol clip.
            if (preparationPursuer != null) preparationPursuer.ResetMonster(creature.position, creature.rotation);
            ResetPose();
            BeginPreparationFocus();
            Vector3 strike = preparationStrikePosition.position;
            yield return RattlePreparationDoor(strike, 0.43f, 6f);
            yield return RattlePreparationDoor(strike, 0.54f, 10f);
            ShowPreparationDoorCloseup();
            Vector3 threshold = preparationDoor.PreparationDoorExterior;
            yield return RamPreparationDoor(strike, threshold);
            flow.RecordFloor2PreparationRoomBreached();

            const float rushSpeed = 3.6f;
            // The doorway has opened. Sample the changed layout while the creature moves through it.
            IEnumerator navigation = PreparePursuitNavigation(threshold.y);
            while (navigation.MoveNext() || (creature.position - threshold).sqrMagnitude > 0.0004f)
            {
                MoveRam(Vector3.MoveTowards(creature.position, threshold, rushSpeed * Time.deltaTime));
                yield return null;
            }

            ramFootworkActive = false;
            creatureAnimator.speed = 1f;
            EndPreparationFocus(false);
            StartPreparationPursuit(keepRunningPose: true);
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

        private IEnumerator RattlePreparationDoor(Vector3 strike, float duration, float rattle)
        {
            Vector3 doorway = preparationDoor.PreparationDoorPosition + Vector3.up;
            var audio = ScotomaAudioManager.Instance;
            Vector3 lunge = strike + creature.forward * 0.30f;
            // Lead with the shoulder before the impact, then recoil.
            const float windup = 0.13f;
            for (float t = 0f; t < windup; t += Time.deltaTime)
            {
                float rise = Mathf.Clamp01(t / windup);
                creature.position = Vector3.Lerp(strike, lunge, rise);
                creatureAnimator.transform.localRotation = restBody * Quaternion.Euler(19f * rise, 0f, -14f * rise);
                yield return null;
            }
            audio?.PlaySfx3D(ScotomaSfxId.BumpMetal, doorway, 0.94f, 58f, 0.75f, 0.84f, minDistance: 7f);
            audio?.PlaySfx3D(ScotomaSfxId.MonsterDoorRattle, doorway, 0.62f, 32f, minDistance: 5f);

            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float progress = Mathf.Clamp01(t / duration);
                float shake = Mathf.Cos(t * 52f) * rattle * (1f - progress);
                preparationDoor.SetPreparationImpact(shake, 0f);
                creature.position = Vector3.Lerp(lunge, strike, Mathf.SmoothStep(0f, 1f, progress));
                creatureAnimator.transform.localRotation = restBody *
                    Quaternion.Euler(19f * (1f - progress), 0f, -14f * (1f - progress));
                yield return null;
            }

            preparationDoor.SetPreparationImpact(0f, 0f);
            creature.position = strike;
            creatureAnimator.transform.localRotation = restBody;
        }

        private IEnumerator RamPreparationDoor(Vector3 strike, Vector3 threshold)
        {
            Vector3 forward = Vector3.ProjectOnPlane(threshold - strike, Vector3.up).normalized;
            BeginRamFootwork(strike, forward, threshold);
            const float windup = 0.20f;
            for (float t = 0f; t < windup; t += Time.deltaTime)
            {
                float load = Mathf.SmoothStep(0f, 1f, t / windup);
                SetRamPose(0.32f * load);
                yield return null;
            }

            Vector3 face = preparationDoor.PreparationDoorInsideFace;
            SetRamPose(1f);
            ramImpactDistance = Mathf.Clamp(MaxRamTravel(strike, forward, face), 0.14f, 0.56f);

            const float charge = 0.24f;
            for (float t = Time.deltaTime; t < charge; t += Time.deltaTime)
            {
                float step = Mathf.Clamp01(t / charge);
                SetRamPose(Mathf.Lerp(0.32f, 1f, step));
                MoveRam(strike + forward * (ramImpactDistance * step * step));
                yield return null;
            }

            SetRamPose(1f);
            float finalTravel = Mathf.Min(ramImpactDistance, MaxRamTravel(strike, forward, face));
            Vector3 contact = strike + forward * finalTravel;
            MoveRam(contact);

            Vector3 impact = face + Vector3.up * 0.20f;
            var audio = ScotomaAudioManager.Instance;
            audio?.PlaySfx3D(ScotomaSfxId.BumpMetal, impact, 1f, 58f, 0.61f, 0.78f, minDistance: 7f);
            audio?.PlaySfx3D(ScotomaSfxId.MonsterDoorRattle, impact, 0.72f, 32f, minDistance: 5f);
            audio?.PlaySfx3D(ScotomaSfxId.DoorSlide, impact, 0.85f, 49f, 0.62f, 0.70f, minDistance: 5f);
            const float impactOpening = 0.16f;
            preparationDoor.SetPreparationImpact(0f, impactOpening);
            creatureAnimator.SetInteger(AnimatorState, (int)MonsterState.Chasing);

            Vector3 through = Vector3.Lerp(contact, threshold, 0.52f);
            const float swing = 0.31f;
            for (float t = 0f; t < swing; t += Time.deltaTime)
            {
                float step = Mathf.Clamp01(t / swing);
                float remaining = 1f - step;
                preparationDoor.SetPreparationImpact(0f, Mathf.Lerp(impactOpening, 1f, 1f - remaining * remaining * remaining));
                MoveRam(Vector3.Lerp(contact, through, step * (0.67f + 0.33f * step)));
                SetRamPose(1f - Mathf.SmoothStep(0f, 1f, step));
                yield return null;
            }

            preparationDoor.SetPreparationImpact(0f, 1f);
            MoveRam(through);
            SetRamPose(0f);
        }

        private float MaxRamTravel(Vector3 strike, Vector3 forward, Vector3 face)
        {
            float shoulderReach = ramShoulder != null
                ? Vector3.Dot(ramShoulder.position - creature.position, forward) + 0.09f : 0.58f;
            float headReach = creatureHead != null
                ? Vector3.Dot(creatureHead.position - creature.position, forward) + 0.15f : 0f;
            return Vector3.Dot(face - strike, forward) - Mathf.Max(shoulderReach, headReach);
        }

        private void MoveRam(Vector3 point)
        {
            float speed = Vector3.Distance(creature.position, point) / Mathf.Max(Time.deltaTime, 0.001f);
            creature.position = point;
            creatureAnimator.SetFloat(AnimatorSpeed, speed);
            creatureAnimator.speed = Mathf.Clamp(speed / 3.6f, 0f, 1.35f);
        }

        private void BeginRamFootwork(Vector3 start, Vector3 forward, Vector3 exit)
        {
            if (ramLeftLeg == null || ramRightLeg == null) return;

            ramStart = start;
            ramForward = forward;
            ramExit = exit;
            ramImpactDistance = 0.36f;
            ramLeftFoot = ramLeftLeg.End.position;
            ramRightFoot = ramRightLeg.End.position;
            ramLeftFootRotation = ramLeftLeg.End.rotation;
            ramRightFootRotation = ramRightLeg.End.rotation;
            ramFootworkActive = true;
        }

        private void UpdateRamFootwork()
        {
            if (!ramFootworkActive) return;

            // Drive the step phase by actual travel. The supporting foot keeps its world position.
            float distance = Mathf.Max(0f, Vector3.Dot(creature.position - ramStart, ramForward));
            float phase = distance <= ramImpactDistance ? distance / ramImpactDistance :
                1f + (distance - ramImpactDistance) / RamStepLength;
            int step = Mathf.FloorToInt(phase);
            float fraction = phase - step;
            float remaining = Vector3.Dot(ramExit - creature.position, ramForward);
            float weight = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(remaining / 0.28f));
            bool rightStepping = (step & 1) == 0;
            PlaceRamFoot(ramRightLeg, ramRightFoot, ramRightFootRotation, step, fraction, rightStepping, weight);
            PlaceRamFoot(ramLeftLeg, ramLeftFoot, ramLeftFootRotation, step, fraction, !rightStepping, weight);
        }

        private void PlaceRamFoot(TwoBoneLimb leg, Vector3 anchor, Quaternion rotation, int step, float fraction,
            bool stepping, float weight)
        {
            int previousStep = step - (stepping ? 2 : 1);
            float travel = previousStep < 0 ? 0f : ramImpactDistance + previousStep * RamStepLength + 0.10f;
            float lift = 0f;
            if (stepping)
            {
                float landing = ramImpactDistance + step * RamStepLength + 0.10f;
                travel = Mathf.SmoothStep(travel, landing, fraction);
                lift = Mathf.Sin(fraction * Mathf.PI) * 0.14f;
            }

            Vector3 target = anchor + ramForward * travel + Vector3.up * lift;
            Quaternion animatedRotation = leg.End.rotation;
            leg.Solve(Vector3.Lerp(leg.End.position, target, weight), ramForward);
            leg.End.rotation = Quaternion.Slerp(animatedRotation, rotation, weight);
        }

        private void SetRamPose(float weight)
        {
            creatureAnimator.transform.localRotation = restBody * Quaternion.Euler(20f * weight, -28f * weight, -12f * weight);
        }
    }
}

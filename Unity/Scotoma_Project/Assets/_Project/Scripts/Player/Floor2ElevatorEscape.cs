using System;
using System.Collections;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.Interaction;
using Scotoma.Monster;
using UnityEngine;

namespace Scotoma.Player
{
    [RequireComponent(typeof(NextAreaElevator))]
    public sealed class Floor2ElevatorEscape : MonoBehaviour
    {
        private const float MaximumLiveApproachDistance = 5.5f;
        private const float StagedApproachDelay = 0.43f;
        private const float DragDistance = 3.75f;
        private const float FallEndsAt = 0.5f;
        private const float SecondPullStartsAt = 1.4f;
        private const float KickStartsAt = 2.55f;
        private const float KickExtendsAt = 2.71f;
        private const float KickContactAt = 2.86f;
        private const float RecoilEndsAt = 3.24f;
        private const float FeetInsideAt = 5.45f;
        private const float BeginClosingAt = 5.85f;
        private const float ImpactHold = 0.26f;
        private static readonly int MonsterStateId = Animator.StringToHash("State");
        private static readonly int MonsterSpeedId = Animator.StringToHash("Speed");

        [SerializeField] private GameObject playerLowerBody;

        private readonly RaycastHit[] approachHits = new RaycastHit[16];
        private NextAreaElevator elevator;
        private PlayerController player;
        private Camera view;
        private Transform pursuer;
        private MonsterAI pursuerAi;
        private Floor2IsolationEncounter encounter;
        private bool pursuerWasEnabled;
        private bool encounterInterrupted;
        private Animator monsterAnimator;
        private AnimatorCullingMode monsterCullingMode;
        private Transform monsterHips;
        private Transform monsterSpine;
        private Transform monsterHead;
        private Transform[] monsterSkinBones;
        private Transform middleFinger;
        private Transform[] fingers;
        private Quaternion[] fingerRest;
        private GameObject legs;
        private TwoBoneLimb leftLeg, rightLeg, grabbingArm, supportingArm;
        private TwoBoneLimb monsterLeftLeg, monsterRightLeg;
        private PlayerFlashlightController flashlight;
        private bool flashlightWasOn;
        private Light shotLight;
        private Vector3 doorway, outward, sideways;
        private Vector3 monsterStart, approachStart, playerStart, startingEye, cameraLocalPosition, hipsRest;
        private Quaternion monsterRotation, startingView, cameraLocalRotation, spineRest, headRest, legHeading;
        private Quaternion leftFootRest, rightFootRest;
        private float playerPitch, cameraFov, monsterPlaybackSpeed, monsterAnimationSpeed;
        private float approachDelay, approachDuration, time;
        private double startedAt;
        private float doorsClosedAt = -1f;
        private int monsterAnimationState;
        private bool sequenceRunning;
        private bool monsterPoseHeld;

        private void Awake() => elevator = GetComponent<NextAreaElevator>();

        internal bool TryPlay(PlayerController target, Transform monster, Floor2IsolationEncounter isolation, Action depart)
        {
            if (sequenceRunning) return true;
            if (playerLowerBody == null || target == null || monster == null || !monster.gameObject.activeInHierarchy ||
                !elevator.IsPlayerInsideCabin || !elevator.IsOpen)
                return false;

            doorway = elevator.DoorwayFloor;
            outward = Vector3.ProjectOnPlane(doorway - elevator.CabinCenter.position, Vector3.up).normalized;
            sideways = Vector3.Cross(Vector3.up, outward);
            Vector3 exterior = doorway + outward * 0.93f + sideways * 0.27f;
            Vector3 offset = monster.position - exterior;
            bool liveApproach = Vector3.Dot(monster.position - doorway, outward) >= 0.35f &&
                offset.sqrMagnitude <= MaximumLiveApproachDistance * MaximumLiveApproachDistance &&
                HasClearApproach(monster, target.transform, exterior);

            view = target.GetComponentInChildren<Camera>();
            monsterAnimator = monster.GetComponentInChildren<Animator>();
            if (view == null || monsterAnimator == null) return false;

            Transform[] monsterBones = monsterAnimator.GetComponentsInChildren<Transform>(true);
            SkinnedMeshRenderer monsterSkin = monsterAnimator.GetComponentInChildren<SkinnedMeshRenderer>();
            monsterSkinBones = monsterSkin != null ? monsterSkin.bones : monsterBones;
            grabbingArm = TwoBoneLimb.Find(monsterBones, "Right_UpperArm", "Right_LowerArm", "Right_Hand");
            supportingArm = TwoBoneLimb.Find(monsterBones, "Left_UpperArm", "Left_LowerArm", "Left_Hand");
            monsterLeftLeg = TwoBoneLimb.Find(monsterBones, "Left_UpperLeg", "Left_LowerLeg", "Left_Foot");
            monsterRightLeg = TwoBoneLimb.Find(monsterBones, "Right_UpperLeg", "Right_LowerLeg", "Right_Foot");
            monsterHips = FindBone(monsterBones, "Hips");
            monsterSpine = FindBone(monsterBones, "Spine");
            monsterHead = FindBone(monsterBones, "Head");
            middleFinger = FindBone(monsterBones, "Right_MiddleProximal");
            if (grabbingArm == null || monsterHips == null || monsterSpine == null ||
                monsterLeftLeg == null || monsterRightLeg == null) return false;

            legs = Instantiate(playerLowerBody, doorway, Quaternion.identity, transform);
            Transform[] playerBones = legs.GetComponentsInChildren<Transform>(true);
            leftLeg = TwoBoneLimb.Find(playerBones, "Bip01 L Thigh", "Bip01 L Calf", "Bip01 L Foot");
            rightLeg = TwoBoneLimb.Find(playerBones, "Bip01 R Thigh", "Bip01 R Calf", "Bip01 R Foot");
            Transform leftToe = FindBone(playerBones, "Bip01 L Toe0");
            Transform rightToe = FindBone(playerBones, "Bip01 R Toe0");
            if (leftLeg == null || rightLeg == null || leftToe == null || rightToe == null)
            {
                Destroy(legs);
                legs = null;
                return false;
            }

            Vector3 modelForward = Vector3.ProjectOnPlane(
                (leftToe.position - leftLeg.End.position) + (rightToe.position - rightLeg.End.position), Vector3.up);
            if (modelForward.sqrMagnitude < 0.0001f) modelForward = Vector3.forward;
            legHeading = Quaternion.LookRotation(outward) * Quaternion.Inverse(Quaternion.LookRotation(modelForward));
            leftFootRest = leftLeg.End.rotation;
            rightFootRest = rightLeg.End.rotation;
            player = target;
            pursuer = monster;
            encounter = isolation;
            encounterInterrupted = encounter != null && encounter.SuspendCreatureForElevator();
            pursuerAi = pursuer.GetComponent<MonsterAI>();
            pursuerWasEnabled = pursuerAi != null && pursuerAi.enabled;
            playerStart = player.transform.position;
            playerPitch = player.CurrentPitch;
            startingEye = view.transform.position;
            startingView = view.transform.rotation;
            cameraLocalPosition = view.transform.localPosition;
            cameraLocalRotation = view.transform.localRotation;
            cameraFov = view.fieldOfView;
            monsterStart = pursuer.position;
            monsterRotation = pursuer.rotation;
            monsterCullingMode = monsterAnimator.cullingMode;
            monsterPlaybackSpeed = monsterAnimator.speed;
            monsterAnimationState = monsterAnimator.GetInteger(MonsterStateId);
            monsterAnimationSpeed = monsterAnimator.GetFloat(MonsterSpeedId);
            approachStart = liveApproach ? monsterStart : Point(0.16f, 4.9f, 0.045f);
            approachDelay = liveApproach ? 0f : StagedApproachDelay;
            approachDuration = approachDelay + Mathf.Clamp(Vector3.Distance(approachStart, exterior) / 4.8f, 0.23f, 1.12f);
            fingers = Array.FindAll(monsterBones, bone =>
                bone.name.StartsWith("Right_", StringComparison.Ordinal) &&
                bone.name.EndsWith("Proximal", StringComparison.Ordinal) && bone.childCount > 0);
            fingerRest = new Quaternion[fingers.Length];

            sequenceRunning = true;
            if (pursuerAi != null) pursuerAi.enabled = false;
            monsterAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            monsterAnimator.speed = 1f;
            monsterAnimator.SetInteger(MonsterStateId, (int)MonsterState.Chasing);
            monsterAnimator.SetFloat(MonsterSpeedId, 4.8f);
            player.BeginForcedLook();
            MovePlayer(elevator.CabinCenter.position + Vector3.up * 0.035f);
            view.transform.SetPositionAndRotation(startingEye, startingView);
            SetShotLight();
            startedAt = Time.timeAsDouble;
            elevator.ScheduleClose(startedAt + approachDuration + BeginClosingAt);
            StartCoroutine(Play(depart));
            return true;
        }

        private bool HasClearApproach(Transform monster, Transform target, Vector3 exterior)
        {
            Vector3 from = monster.position + Vector3.up * 0.82f;
            Vector3 reach = exterior + Vector3.up * 0.82f - from;
            if (reach.sqrMagnitude < 0.01f) return true;
            int count = Physics.SphereCastNonAlloc(from, 0.23f, reach.normalized, approachHits,
                reach.magnitude, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Transform hit = approachHits[i].collider.transform;
                if (!hit.IsChildOf(monster) && !hit.IsChildOf(target)) return false;
            }
            return true;
        }

        private IEnumerator Play(Action depart)
        {
            var audio = ScotomaAudioManager.Instance;
            double contactAt = startedAt + approachDuration;
            if (approachDelay > 0f)
            {
                while (Time.timeAsDouble < startedAt + approachDelay) yield return null;
                audio?.PlaySfx3D(ScotomaSfxId.MonsterFootstep, approachStart, 0.78f, 13f);
                while (Time.timeAsDouble < (startedAt + approachDelay + contactAt) * 0.5) yield return null;
                audio?.PlaySfx3D(ScotomaSfxId.MonsterFootstep, Point(0.2f, 2.65f, 0.12f), 0.84f, 13f);
            }
            while (Time.timeAsDouble < contactAt) yield return null;

            hipsRest = monsterHips.localPosition;
            spineRest = monsterSpine.localRotation;
            if (monsterHead != null) headRest = monsterHead.localRotation;
            grabbingArm.StoreRestPose();
            supportingArm?.StoreRestPose();
            monsterLeftLeg.StoreRestPose();
            monsterRightLeg.StoreRestPose();
            for (int i = 0; i < fingers.Length; ++i) fingerRest[i] = fingers[i].localRotation;
            monsterAnimator.speed = 0f;
            monsterPoseHeld = true;
            audio?.PlaySfx3D(ScotomaSfxId.MonsterBreath, doorway + outward * 0.55f + Vector3.up * 0.7f, 0.82f, 14f);

            while (Time.timeAsDouble < contactAt + FallEndsAt) yield return null;
            audio?.PlaySfx2D(ScotomaSfxId.LandingThud, 0.69f, 0.85f, 0.95f);
            audio?.PlaySfx2D(ScotomaSfxId.MonsterDragShort, 0.68f, 1f, 1f);
            while (Time.timeAsDouble < contactAt + SecondPullStartsAt) yield return null;
            audio?.PlaySfx2D(ScotomaSfxId.MonsterDragLong, 0.83f, 1f, 1f);
            while (Time.timeAsDouble < contactAt + KickContactAt) yield return null;
            audio?.PlaySfx3D(ScotomaSfxId.MonsterKickImpact, Point(0.26f, DragDistance + 0.68f, 0.38f), 0.67f, 11f);
            double closeAt = contactAt + BeginClosingAt;
            while (Time.timeAsDouble < closeAt) yield return null;
            audio?.PlaySfx3D(ScotomaSfxId.DoorSlide, doorway + Vector3.up, 0.88f, 16f);
            while (Time.timeAsDouble < closeAt + 1.8f && elevator.IsMoving) yield return null;
            bool closed = !elevator.IsOpen && !elevator.IsMoving;
            if (closed)
            {
                doorsClosedAt = (float)(Time.timeAsDouble - startedAt);
                audio?.PlaySfx3D(ScotomaSfxId.BumpMetal, Point(0f, 0.13f, 1.38f), 0.96f, 18f, 0.72f, 0.82f);
                while (Time.timeAsDouble < startedAt + doorsClosedAt + 0.09f) yield return null;
                audio?.PlaySfx3D(ScotomaSfxId.MonsterDoorBreath, Point(0.06f, 0.73f, 1.35f), 0.70f, 5f);
                while (Time.timeAsDouble < startedAt + doorsClosedAt + ImpactHold) yield return null;
            }

            Restore(closed);
            if (closed) depart?.Invoke();
        }

        private void LateUpdate()
        {
            if (!sequenceRunning || legs == null || view == null || pursuer == null) return;

            time = (float)(Time.timeAsDouble - startedAt);
            float beat = time - approachDuration;
            float fall = Ease(beat, 0f, FallEndsAt);
            float firstPull = Ease(beat, FallEndsAt, SecondPullStartsAt - 0.13f);
            float secondPull = Ease(beat, SecondPullStartsAt, KickStartsAt - 0.12f);
            float drag = 0.10f * firstPull + 0.17f * secondPull;
            float recoil = Ease(beat, KickContactAt, RecoilEndsAt);
            float kickLean = Ease(beat, KickStartsAt, KickContactAt) * (1f - recoil);
            float recover = Ease(beat, KickContactAt + 0.08f, FeetInsideAt);
            float retreat = Ease(beat, KickContactAt, FeetInsideAt);
            float lookUp = Ease(beat, RecoilEndsAt + 0.12f, FeetInsideAt - 0.18f);
            float grip = Ease(beat, -0.10f, 0.12f) * (1f - Ease(beat, KickContactAt, KickContactAt + 0.15f));
            float step = Ease(time, approachDelay, approachDuration);
            float closing = 1f - elevator.DoorOpenFraction;
            float launch = Ease(beat, FeetInsideAt, BeginClosingAt);
            float charge = 0.19f * launch + 0.81f * Ease(closing, 0f, 0.88f);
            float impactRecovery = doorsClosedAt < 0f ? 0f : Ease(time, doorsClosedAt, doorsClosedAt + ImpactHold);

            float distanceDragged = DragDistance * (0.33f * firstPull + 0.67f * secondPull);
            float playerDistance = distanceDragged * (1f - retreat);
            float monsterReturn = Ease(beat, RecoilEndsAt + 0.48f, BeginClosingAt + 0.65f);
            float monsterDistance = distanceDragged * (1f - monsterReturn);
            float monsterDepth = Mathf.Lerp(0.93f + 0.32f * recoil + 0.22f * drag * (1f - recoil),
                Mathf.Lerp(0.60f, 1.02f, impactRecovery), charge);
            float monsterSide = Mathf.Lerp(0.27f, 0.035f, charge);
            Vector3 monsterPosition = Point(monsterSide, monsterDistance + monsterDepth, approachStart.y - doorway.y);
            if (time >= approachDelay)
            {
                Quaternion facing = Quaternion.LookRotation(-outward);
                pursuer.SetPositionAndRotation(Vector3.Lerp(approachStart, monsterPosition, step),
                    approachDelay > 0f ? facing : Quaternion.Slerp(monsterRotation, facing, step));
            }

            Vector3 BodyPoint(float x, float depth, float y) => Point(x, playerDistance + depth, y);
            float kickAdvance = 0.20f * kickLean;
            float bodyDepth = Mathf.Lerp(-0.61f + drag, -1.14f, retreat) + kickAdvance - 0.06f * launch;
            legs.transform.SetPositionAndRotation(BodyPoint(-0.03f, bodyDepth, -0.11f - 0.21f * fall), legHeading);
            leftLeg.Reset();
            rightLeg.Reset();
            float freeFootRetreat = Ease(beat, KickContactAt, FeetInsideAt - 0.68f);
            float grabbedFootRetreat = Ease(beat, KickContactAt, FeetInsideAt);
            float chamber = Ease(beat, KickStartsAt, KickExtendsAt);
            float extension = Ease(beat, KickExtendsAt, KickContactAt);
            float withdraw = Ease(beat, KickContactAt, RecoilEndsAt);
            float kickFraming = chamber * (1f - withdraw);
            Vector3 leftFoot = BodyPoint(-0.17f, Mathf.Lerp(-0.60f + drag, -0.99f, freeFootRetreat), 0.108f);
            Vector3 kick = Vector3.Lerp(BodyPoint(-0.24f, -0.31f + drag, 0.25f), BodyPoint(0.26f, 0.70f, 0.38f), extension);
            Vector3 kickKnee = Vector3.up * 0.24f - sideways * 0.78f + outward * 0.30f;
            Vector3 leftKnee = Vector3.Lerp(Vector3.up + outward * 0.42f, kickKnee, kickFraming);
            leftLeg.Solve(Vector3.Lerp(leftFoot, kick, kickFraming), leftKnee);
            rightLeg.Solve(BodyPoint(0.18f, Mathf.Lerp(Mathf.Lerp(-0.38f, 0.18f, step) + 0.11f * fall + drag, -0.59f, grabbedFootRetreat),
                0.105f + 0.08f * grip + 0.065f * Mathf.Sin(grabbedFootRetreat * Mathf.PI)), Vector3.up + outward * 0.38f);
            leftLeg.End.rotation = Quaternion.AngleAxis(-35f * extension * (1f - withdraw), sideways) * legHeading * leftFootRest;
            rightLeg.End.rotation = Quaternion.AngleAxis(-18f * grip, sideways) * legHeading * rightFootRest;

            if (monsterPoseHeld)
            {
                float crouch = Ease(beat, -0.06f, 0.21f) * (1f - recover);
                float lean = (0.16f * launch + 0.84f * charge) * (1f - impactRecovery);
                Vector3 hipsOffset = Vector3.down * (0.63f * crouch + 0.12f * lean) - outward * (0.24f * kickLean);
                monsterHips.localPosition = hipsRest + monsterHips.parent.InverseTransformVector(hipsOffset);
                monsterSpine.localRotation = spineRest;
                float flinch = 16f * recoil * (1f - recover);
                // Keep the reach low and the head above it while the ankle is held.
                monsterSpine.rotation = Quaternion.AngleAxis(18f * crouch - flinch + 22f * lean, pursuer.right) * monsterSpine.rotation;
                if (monsterHead != null)
                {
                    monsterHead.localRotation = headRest;
                    monsterHead.rotation = Quaternion.AngleAxis(-9f * crouch - 42f * lean, pursuer.right) * monsterHead.rotation;
                }
                grabbingArm.Reset();
                supportingArm?.Reset();
                monsterLeftLeg.Reset();
                monsterRightLeg.Reset();
                Vector3 ankle = rightLeg.End.position;
                Vector3 wrist = ankle + outward * 0.11f - sideways * 0.06f + Vector3.up * 0.075f;
                Vector3 reach = wrist - grabbingArm.StartPosition;
                float extra = Mathf.Clamp(reach.magnitude - grabbingArm.Reach + 0.035f, 0f, 0.45f);
                monsterHips.position += reach.normalized * (extra * grip);
                float catchStep = Ease(beat, KickContactAt + 0.03f, RecoilEndsAt + 0.1f);
                float resetStep = Ease(beat, RecoilEndsAt + 0.13f, RecoilEndsAt + 0.46f);
                float leadStep = Ease(beat, FeetInsideAt + 0.05f, BeginClosingAt + 0.36f);
                float trailStep = Ease(closing, 0.37f, 0.82f);
                Vector3 frontFoot = Point(Mathf.Lerp(0.43f, 0.22f, leadStep),
                    monsterDistance + Mathf.Lerp(0.75f + 0.22f * resetStep, 0.34f, leadStep),
                    0.13f + 0.10f * Mathf.Sin(resetStep * Mathf.PI) + 0.15f * Mathf.Sin(leadStep * Mathf.PI));
                Vector3 backFoot = Point(Mathf.Lerp(0.08f, -0.19f, trailStep),
                    monsterDistance + Mathf.Lerp(1.08f + 0.36f * catchStep, 0.82f, trailStep),
                    0.13f + 0.12f * Mathf.Sin(catchStep * Mathf.PI) + 0.10f * Mathf.Sin(trailStep * Mathf.PI));
                float strideWeight = (1f - Ease(beat, KickStartsAt, KickContactAt)) * Ease(distanceDragged, 0f, 0.25f);
                float returnDistance = DragDistance * monsterReturn;
                float returnStride = Ease(returnDistance, 0f, 0.28f) * (1f - charge);
                frontFoot += StepOffset(distanceDragged, strideWeight, 0f, outward) +
                    StepOffset(returnDistance, returnStride, 0.5f, -outward);
                backFoot += StepOffset(distanceDragged, strideWeight, 0.5f, outward) +
                    StepOffset(returnDistance, returnStride, 0f, -outward);
                float footPlant = Ease(beat, -0.06f, 0.21f) * (1f - impactRecovery);
                monsterLeftLeg.Solve(Vector3.Lerp(monsterLeftLeg.End.position, frontFoot, footPlant), -outward);
                monsterRightLeg.Solve(Vector3.Lerp(monsterRightLeg.End.position, backFoot, footPlant), -outward);
                float armSwing = 0.20f * Mathf.Sin(returnDistance * (2f * Mathf.PI / 0.94f)) * Ease(returnDistance, 0f, 0.28f);
                PoseArms(wrist, grip, lean * (1f - Ease(monsterDistance, 0.12f, 0.94f)), footPlant,
                    armSwing * (1f - lean));
                ShapeGrip(ankle, grip);
                KeepMonsterOutside(Ease(beat, FeetInsideAt, BeginClosingAt));
            }

            bool reduceMotion = ScotomaUserSettings.ReduceMotionSickness;
            float settleDuration = approachDelay > 0f ? approachDelay : Mathf.Max(reduceMotion ? 0.62f : 0.42f, approachDuration);
            float settle = Ease(time, 0f, settleDuration);
            float drop = reduceMotion ? 0.38f : 0.67f;
            float depth = Mathf.Lerp(-0.53f + drag, -1.05f, retreat) - 0.05f * launch + kickAdvance;
            Vector3 eye = BodyPoint(0f, depth, 1.49f - drop * fall + 0.16f * lookUp + 0.08f * kickFraming);
            Vector3 cameraPoint = Vector3.Lerp(startingEye, eye, settle);
            Vector3 face = Point(0.06f, monsterDistance + 0.28f, 1.48f);
            if (monsterHead != null && time >= approachDelay)
            {
                Vector3 monsterFace = monsterHead.position + Vector3.up * 0.10f;
                face = approachDelay > 0f ? Vector3.Lerp(face, monsterFace, Ease(time, approachDelay, approachDelay + 0.19f)) : monsterFace;
            }
            Vector3 gripFocus = Vector3.Lerp(rightLeg.End.position + Vector3.up * 0.09f, face, 0.36f);
            Vector3 kickFocus = Vector3.Lerp(leftLeg.End.position, face, 0.45f);
            Vector3 focus = Vector3.Lerp(Vector3.Lerp(gripFocus, kickFocus, chamber * (1f - lookUp)), face, lookUp);
            focus -= sideways * Vector3.Dot(focus - doorway, sideways);
            Quaternion cameraRotation = Quaternion.Slerp(startingView, Quaternion.LookRotation(focus - cameraPoint), settle);
            if (impactRecovery > 0f && view.transform.parent != null)
            {
                Transform cameraParent = view.transform.parent;
                cameraPoint = Vector3.Lerp(cameraPoint, cameraParent.TransformPoint(cameraLocalPosition), impactRecovery);
                cameraRotation = Quaternion.Slerp(cameraRotation, cameraParent.rotation * cameraLocalRotation, impactRecovery);
            }
            view.transform.SetPositionAndRotation(cameraPoint, cameraRotation);
            float closeup = Ease(beat, -0.25f, 0.23f) * (1f - Mathf.Max(chamber, lookUp));
            view.fieldOfView = Mathf.Lerp(cameraFov, Mathf.Min(cameraFov, reduceMotion ? 69f : 60f), closeup);
        }

        private void KeepMonsterOutside(float amount)
        {
            if (amount <= 0f) return;

            // Once the hand lets go, keep the whole animated pose on the corridor side of the panels.
            float clearance = 0f;
            for (int i = 0; i < monsterSkinBones.Length; i++)
            {
                Transform bone = monsterSkinBones[i];
                if (bone == null) continue;
                float depth = Vector3.Dot(bone.position - doorway, outward);
                clearance = Mathf.Max(clearance, (bone == monsterHead ? 0.29f : 0.20f) - depth);
            }
            pursuer.position += outward * (clearance * amount);
        }

        private Vector3 Point(float x, float depth, float y) =>
            doorway + sideways * x + outward * depth + Vector3.up * y;

        private static Vector3 StepOffset(float distance, float weight, float phaseOffset, Vector3 direction)
        {
            const float strideLength = 0.94f;
            const float swingFraction = 0.38f;
            float phase = Mathf.Repeat(distance / strideLength + phaseOffset, 1f);
            float swing = Mathf.Clamp01(phase / swingFraction);
            float along = strideLength * (Mathf.SmoothStep(0f, 1f, swing) - phase - 0.31f);
            return (direction * along + Vector3.up * (0.14f * Mathf.Sin(swing * Mathf.PI))) * weight;
        }

        private static float Ease(float value, float start, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, value));

        private void PoseArms(Vector3 wrist, float grip, float lean, float weight, float swing)
        {
            float reach = Mathf.Max(weight, Mathf.Max(grip, lean));
            if (reach <= 0f) return;

            Vector3 root = pursuer.position;
            Vector3 loweredRight = root - sideways * 0.39f + outward * swing + Vector3.up * 0.71f;
            Vector3 palm = Vector3.Lerp(Vector3.Lerp(grabbingArm.End.position, loweredRight, weight), wrist, grip);
            Vector3 doorHand = Point(-0.34f, 0.38f, 1.18f);
            Vector3 restBend = (grabbingArm.JointPosition - grabbingArm.StartPosition).normalized;
            // The pursuer faces the cabin, so its right elbow bends toward the opposite side of the doorway axis.
            Vector3 outsideBend = (-sideways + outward * 0.34f - Vector3.up * 0.28f).normalized;
            Vector3 bend = Vector3.Slerp(restBend, outsideBend, Mathf.SmoothStep(0f, 1f, reach));
            grabbingArm.Solve(Vector3.Lerp(palm, doorHand, lean), bend);

            if (supportingArm == null) return;
            Vector3 loweredLeft = root + sideways * 0.42f - outward * (0.08f + swing) + Vector3.up * 0.75f;
            supportingArm.Solve(Vector3.Lerp(supportingArm.End.position, loweredLeft, weight),
                sideways + outward * 0.13f - Vector3.up * 0.62f);
        }

        private void ShapeGrip(Vector3 ankle, float amount)
        {
            Transform hand = grabbingArm.End;
            for (int i = 0; i < fingers.Length; ++i) fingers[i].localRotation = fingerRest[i];
            Vector3 toward = ankle - hand.position;
            if (middleFinger != null && toward.sqrMagnitude > 0.0001f)
            {
                Quaternion turn = Quaternion.FromToRotation(middleFinger.position - hand.position, toward);
                hand.rotation = Quaternion.Slerp(Quaternion.identity, turn, amount) * hand.rotation;
            }
            for (int i = 0; i < fingers.Length; ++i)
            {
                Transform finger = fingers[i];
                Vector3 direction = finger.GetChild(0).position - finger.position;
                Vector3 target = ankle - finger.position;
                if (target.sqrMagnitude > 0.0001f)
                    finger.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(direction, target),
                        0.43f * amount) * finger.rotation;
            }
        }

        private void SetShotLight()
        {
            flashlight = player.GetComponent<PlayerFlashlightController>();
            flashlightWasOn = flashlight != null && flashlight.IsOn;
            if (flashlightWasOn) flashlight.SetFlashlightOn(false, false);
            var lightObject = new GameObject("ElevatorEscape_Fill");
            lightObject.transform.SetParent(view.transform, false);
            lightObject.transform.localPosition = new Vector3(0.11f, 0.04f, 0.03f);
            shotLight = lightObject.AddComponent<Light>();
            shotLight.type = LightType.Spot;
            shotLight.range = 3.2f;
            shotLight.spotAngle = 87f;
            shotLight.innerSpotAngle = 37f;
            shotLight.color = new Color(0.87f, 0.91f, 1f);
            shotLight.intensity = 1.12f;
            shotLight.shadows = LightShadows.None;
        }

        private void OnDisable()
        {
            if (!sequenceRunning) return;
            StopAllCoroutines();
            Restore(false);
        }

        private void Restore(bool stayInCabin)
        {
            sequenceRunning = false;
            elevator.CancelScheduledClose();
            if (legs != null)
            {
                legs.SetActive(false);
                Destroy(legs);
                legs = null;
            }

            if (monsterAnimator != null)
            {
                if (monsterPoseHeld)
                {
                    grabbingArm.Reset();
                    supportingArm?.Reset();
                    monsterLeftLeg.Reset();
                    monsterRightLeg.Reset();
                    monsterHips.localPosition = hipsRest;
                    monsterSpine.localRotation = spineRest;
                    if (monsterHead != null) monsterHead.localRotation = headRest;
                    for (int i = 0; i < fingers.Length; ++i) fingers[i].localRotation = fingerRest[i];
                }
                monsterAnimator.cullingMode = monsterCullingMode;
                monsterAnimator.speed = monsterPlaybackSpeed;
                monsterAnimator.SetInteger(MonsterStateId, monsterAnimationState);
                monsterAnimator.SetFloat(MonsterSpeedId, monsterAnimationSpeed);
            }
            if (pursuer != null)
            {
                if (!stayInCabin) pursuer.SetPositionAndRotation(monsterStart, monsterRotation);
                else if (!elevator.IsOpen && !elevator.IsMoving)
                    pursuer.position = Point(0.12f, 1.24f, approachStart.y - doorway.y);
            }
            if (pursuerAi != null) pursuerAi.enabled = pursuerWasEnabled;
            if (player != null)
            {
                if (!stayInCabin) MovePlayer(playerStart);
                player.SetLookPitch(playerPitch);
                player.EndForcedLook();
            }
            if (view != null)
            {
                view.transform.SetLocalPositionAndRotation(cameraLocalPosition, cameraLocalRotation);
                view.fieldOfView = cameraFov;
            }
            if (flashlightWasOn && flashlight != null) flashlight.SetFlashlightOn(true, false);
            if (shotLight != null)
            {
                shotLight.enabled = false;
                Destroy(shotLight.gameObject);
            }
            monsterPoseHeld = false;
            doorsClosedAt = -1f;
            time = 0f;
            if (!stayInCabin && encounterInterrupted && encounter != null)
                encounter.RestoreCreatureAfterElevatorAbort();
        }

        private void MovePlayer(Vector3 point)
        {
            CharacterController controller = player.GetComponent<CharacterController>();
            bool controllerEnabled = controller.enabled;
            controller.enabled = false;
            player.transform.position = point;
            controller.enabled = controllerEnabled;
            Physics.SyncTransforms();
        }

        private static Transform FindBone(Transform[] transforms, string name) =>
            Array.Find(transforms, bone => bone.name == name);
    }
}

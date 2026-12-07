using System;
using System.Collections;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.Monster;
using UnityEngine;

namespace Scotoma.Player
{
    [RequireComponent(typeof(NextAreaElevator))]
    public sealed class Floor2ElevatorEscape : MonoBehaviour
    {
        private const float MaximumPursuerDistance = 5.5f;
        private const float BeginClosingAt = 0.72f;
        private const float ImpactHold = 0.26f;
        private static readonly int MonsterStateId = Animator.StringToHash("State");
        private static readonly int MonsterSpeedId = Animator.StringToHash("Speed");

        [SerializeField] private GameObject playerLowerBody;

        private readonly RaycastHit[] approachHits = new RaycastHit[16];
        private NextAreaElevator elevator;
        private PlayerController player;
        private Camera view;
        private MonsterAI pursuer;
        private Animator monsterAnimator;
        private Transform monsterHips;
        private Transform monsterSpine;
        private Transform monsterHead;
        private Transform middleFinger;
        private Transform[] fingers;
        private Quaternion[] fingerRest;
        private GameObject legs;
        private Limb leftLeg, rightLeg, grabbingArm;
        private Limb monsterLeftLeg, monsterRightLeg;
        private PlayerFlashlightController flashlight;
        private bool flashlightWasOn;
        private Light shotLight;
        private Vector3 doorway, outward, sideways;
        private Vector3 monsterStart, playerStart, startingEye, cameraLocalPosition, hipsRest;
        private Quaternion monsterRotation, startingView, cameraLocalRotation, spineRest, headRest, legHeading;
        private Quaternion leftFootRest, rightFootRest;
        private float playerPitch, cameraFov, monsterPlaybackSpeed, monsterAnimationSpeed;
        private float approachDuration, time;
        private float doorsClosedAt = -1f;
        private int monsterAnimationState;
        private bool sequenceRunning;
        private bool monsterPoseHeld;

        private void Awake() => elevator = GetComponent<NextAreaElevator>();

        internal bool TryPlay(PlayerController target, MonsterAI monster, Action depart)
        {
            if (sequenceRunning) return true;
            if (playerLowerBody == null || target == null || monster == null || !monster.isActiveAndEnabled ||
                monster.CurrentState != MonsterState.Chasing || !elevator.IsPlayerInsideCabin || !elevator.IsOpen)
                return false;

            doorway = elevator.DoorwayFloor;
            outward = Vector3.ProjectOnPlane(doorway - elevator.CabinCenter.position, Vector3.up).normalized;
            sideways = Vector3.Cross(Vector3.up, outward);
            Vector3 exterior = doorway + outward * 0.93f + sideways * 0.27f;
            Vector3 offset = monster.transform.position - exterior;
            if (Vector3.Dot(monster.transform.position - doorway, outward) < 0.35f ||
                offset.sqrMagnitude > MaximumPursuerDistance * MaximumPursuerDistance ||
                !HasClearApproach(monster.transform, target.transform, exterior))
                return false;

            view = target.GetComponentInChildren<Camera>();
            monsterAnimator = monster.GetComponentInChildren<Animator>();
            if (view == null || monsterAnimator == null) return false;

            Transform[] monsterBones = monsterAnimator.GetComponentsInChildren<Transform>(true);
            grabbingArm = Limb.Find(monsterBones, "Right_UpperArm", "Right_LowerArm", "Right_Hand");
            monsterLeftLeg = Limb.Find(monsterBones, "Left_UpperLeg", "Left_LowerLeg", "Left_Foot");
            monsterRightLeg = Limb.Find(monsterBones, "Right_UpperLeg", "Right_LowerLeg", "Right_Foot");
            monsterHips = FindBone(monsterBones, "Hips");
            monsterSpine = FindBone(monsterBones, "Spine");
            monsterHead = FindBone(monsterBones, "Head");
            middleFinger = FindBone(monsterBones, "Right_MiddleProximal");
            if (grabbingArm == null || monsterHips == null || monsterSpine == null ||
                monsterLeftLeg == null || monsterRightLeg == null) return false;

            legs = Instantiate(playerLowerBody, doorway, Quaternion.identity, transform);
            Transform[] playerBones = legs.GetComponentsInChildren<Transform>(true);
            leftLeg = Limb.Find(playerBones, "Bip01 L Thigh", "Bip01 L Calf", "Bip01 L Foot");
            rightLeg = Limb.Find(playerBones, "Bip01 R Thigh", "Bip01 R Calf", "Bip01 R Foot");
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
            playerStart = player.transform.position;
            playerPitch = player.CurrentPitch;
            startingEye = view.transform.position;
            startingView = view.transform.rotation;
            cameraLocalPosition = view.transform.localPosition;
            cameraLocalRotation = view.transform.localRotation;
            cameraFov = view.fieldOfView;
            monsterStart = pursuer.transform.position;
            monsterRotation = pursuer.transform.rotation;
            monsterPlaybackSpeed = monsterAnimator.speed;
            monsterAnimationState = monsterAnimator.GetInteger(MonsterStateId);
            monsterAnimationSpeed = monsterAnimator.GetFloat(MonsterSpeedId);
            approachDuration = Mathf.Clamp(offset.magnitude / 4.8f, 0.23f, 1.12f);
            fingers = Array.FindAll(monsterBones, bone =>
                bone.name.StartsWith("Right_", StringComparison.Ordinal) &&
                bone.name.EndsWith("Proximal", StringComparison.Ordinal) && bone.childCount > 0);
            fingerRest = new Quaternion[fingers.Length];

            sequenceRunning = true;
            pursuer.enabled = false;
            player.BeginForcedLook();
            MovePlayer(elevator.CabinCenter.position + Vector3.up * 0.035f);
            view.transform.SetPositionAndRotation(startingEye, startingView);
            SetShotLight();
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
            while (time < approachDuration)
            {
                time += Time.deltaTime;
                yield return null;
            }

            hipsRest = monsterHips.localPosition;
            spineRest = monsterSpine.localRotation;
            if (monsterHead != null) headRest = monsterHead.localRotation;
            grabbingArm.StoreRestPose();
            monsterLeftLeg.StoreRestPose();
            monsterRightLeg.StoreRestPose();
            for (int i = 0; i < fingers.Length; ++i) fingerRest[i] = fingers[i].localRotation;
            monsterAnimator.speed = 0f;
            monsterPoseHeld = true;
            audio?.PlaySfx3D(ScotomaSfxId.MonsterBreath, doorway + outward * 0.55f + Vector3.up * 0.7f, 0.82f, 14f);

            while (time < approachDuration + 0.51f)
            {
                time += Time.deltaTime;
                yield return null;
            }
            audio?.PlaySfx2D(ScotomaSfxId.LandingThud, 0.69f, 0.85f, 0.95f);
            while (time < approachDuration + BeginClosingAt)
            {
                time += Time.deltaTime;
                yield return null;
            }

            elevator.ForceCloseDoors();
            audio?.PlaySfx3D(ScotomaSfxId.DoorSlide, doorway + Vector3.up, 0.88f, 16f);
            float closingTime = 0f;
            while (closingTime < 1.8f && elevator.IsMoving)
            {
                closingTime += Time.deltaTime;
                time += Time.deltaTime;
                yield return null;
            }
            bool closed = !elevator.IsOpen && !elevator.IsMoving;
            if (closed)
            {
                doorsClosedAt = time;
                audio?.PlaySfx3D(ScotomaSfxId.BumpMetal, Point(0f, 0.13f, 1.38f), 0.96f, 18f, 0.72f, 0.82f);
                while (time < doorsClosedAt + ImpactHold)
                {
                    time += Time.deltaTime;
                    yield return null;
                }
            }

            Restore(true);
            if (closed) depart?.Invoke();
        }

        private void LateUpdate()
        {
            if (!sequenceRunning || legs == null || view == null || pursuer == null) return;

            float beat = time - approachDuration;
            float fall = Ease(beat, 0.09f, 0.49f);
            float pullFree = Ease(beat, 0.54f, 1.04f);
            float lookUp = Ease(beat, 0.78f, 1.32f);
            float grip = Ease(beat, -0.10f, 0.17f) * (1f - Ease(beat, 0.66f, 0.95f));
            float step = Ease(time, 0f, approachDuration);
            float closing = 1f - elevator.DoorOpenFraction;
            float charge = Ease(closing, 0.23f, 0.86f);
            float impactRecovery = doorsClosedAt < 0f ? 0f : Ease(time, doorsClosedAt, doorsClosedAt + ImpactHold);

            Vector3 exterior = Point(0.27f, 0.93f, monsterStart.y - doorway.y);
            Vector3 monsterRecoil = outward * (0.19f * pullFree);
            Vector3 nearDoor = Point(0.035f, Mathf.Lerp(0.43f, 0.76f, impactRecovery), monsterStart.y - doorway.y);
            pursuer.transform.SetPositionAndRotation(
                Vector3.Lerp(Vector3.Lerp(monsterStart, exterior, step) + monsterRecoil, nearDoor, charge),
                Quaternion.Slerp(monsterRotation, Quaternion.LookRotation(-outward), step));

            legs.transform.SetPositionAndRotation(
                Point(-0.03f, Mathf.Lerp(-0.61f, -1.02f, pullFree), -0.11f - 0.21f * fall),
                legHeading);
            leftLeg.Reset();
            rightLeg.Reset();
            leftLeg.Solve(Point(-0.17f, Mathf.Lerp(-0.60f, -0.89f, pullFree), 0.108f), Vector3.up + outward * 0.42f);
            rightLeg.Solve(Point(0.18f, Mathf.Lerp(Mathf.Lerp(-0.38f, 0.18f, step) + 0.11f * fall, -0.55f, pullFree),
                0.105f + 0.08f * grip + 0.065f * Mathf.Sin(pullFree * Mathf.PI)), Vector3.up + outward * 0.38f);
            leftLeg.End.rotation = legHeading * leftFootRest;
            rightLeg.End.rotation = Quaternion.AngleAxis(-18f * grip, sideways) * legHeading * rightFootRest;

            if (monsterPoseHeld)
            {
                float crouch = Ease(beat, -0.06f, 0.21f) * (1f - Ease(beat, 0.74f, 1.17f));
                float lean = charge * (1f - impactRecovery);
                monsterHips.localPosition = hipsRest + monsterHips.parent.InverseTransformVector(Vector3.down * (0.74f * crouch + 0.12f * lean));
                monsterSpine.localRotation = spineRest;
                monsterSpine.rotation = Quaternion.AngleAxis(58f * crouch + 22f * lean, pursuer.transform.right) * monsterSpine.rotation;
                if (monsterHead != null)
                {
                    monsterHead.localRotation = headRest;
                    monsterHead.rotation = Quaternion.AngleAxis(-42f * lean, pursuer.transform.right) * monsterHead.rotation;
                    float headDepth = Vector3.Dot(monsterHead.position - doorway, outward);
                    if (charge > 0f) pursuer.transform.position += outward * Mathf.Max(0f, 0.24f - headDepth);
                }
                grabbingArm.Reset();
                monsterLeftLeg.Reset();
                monsterRightLeg.Reset();
                Vector3 ankle = rightLeg.End.position;
                Vector3 wrist = ankle + outward * 0.11f + sideways * 0.065f + Vector3.up * 0.075f;
                Vector3 reach = wrist - grabbingArm.StartPosition;
                float extra = Mathf.Clamp(reach.magnitude - grabbingArm.Reach + 0.035f, 0f, 0.45f);
                monsterHips.position += reach.normalized * (extra * grip);
                Vector3 frontFoot = Vector3.Lerp(Point(0.43f, 0.75f, 0.13f), Point(0.22f, 0.34f, 0.13f), charge);
                Vector3 backFoot = Vector3.Lerp(Point(0.08f, 1.08f, 0.13f), Point(-0.19f, 0.82f, 0.13f), charge);
                monsterLeftLeg.Solve(Vector3.Lerp(monsterLeftLeg.End.position, frontFoot, Mathf.Max(crouch, lean)), -outward);
                monsterRightLeg.Solve(Vector3.Lerp(monsterRightLeg.End.position, backFoot, Mathf.Max(crouch, lean)), -outward);
                Vector3 palm = Vector3.Lerp(grabbingArm.End.position, wrist, grip);
                Vector3 doorHand = Point(-0.14f, 0.24f, 1.36f);
                grabbingArm.Solve(Vector3.Lerp(palm, doorHand, lean), outward + sideways * 0.64f);
                ShapeGrip(ankle, grip);
            }

            bool reduceMotion = ScotomaUserSettings.ReduceMotionSickness;
            float settle = Ease(time, 0f, Mathf.Max(reduceMotion ? 0.62f : 0.42f, approachDuration));
            float drop = reduceMotion ? 0.12f : 0.28f;
            float depth = Mathf.Lerp(-0.53f, -0.89f, pullFree) - 0.29f * lookUp;
            Vector3 eye = Point(0.035f, depth, 1.49f - drop * fall + 0.15f * lookUp);
            Vector3 cameraPoint = Vector3.Lerp(startingEye, eye, settle);
            Vector3 face = monsterHead != null ? monsterHead.position + Vector3.up * 0.10f : Point(0.06f, 0.28f, 1.48f);
            Vector3 focus = Vector3.Lerp(rightLeg.End.position + Vector3.up * 0.19f, face, lookUp);
            Quaternion cameraRotation = Quaternion.Slerp(startingView, Quaternion.LookRotation(focus - cameraPoint), settle);
            if (impactRecovery > 0f && view.transform.parent != null)
            {
                Transform cameraParent = view.transform.parent;
                cameraPoint = Vector3.Lerp(cameraPoint, cameraParent.TransformPoint(cameraLocalPosition), impactRecovery);
                cameraRotation = Quaternion.Slerp(cameraRotation, cameraParent.rotation * cameraLocalRotation, impactRecovery);
            }
            view.transform.SetPositionAndRotation(cameraPoint, cameraRotation);
            float closeup = Ease(beat, -0.25f, 0.23f) * (1f - lookUp);
            view.fieldOfView = Mathf.Lerp(cameraFov, Mathf.Min(cameraFov, reduceMotion ? 67f : 56f), closeup);
        }

        private Vector3 Point(float x, float depth, float y) =>
            doorway + sideways * x + outward * depth + Vector3.up * y;

        private static float Ease(float value, float start, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, value));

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
                    monsterLeftLeg.Reset();
                    monsterRightLeg.Reset();
                    monsterHips.localPosition = hipsRest;
                    monsterSpine.localRotation = spineRest;
                    if (monsterHead != null) monsterHead.localRotation = headRest;
                    for (int i = 0; i < fingers.Length; ++i) fingers[i].localRotation = fingerRest[i];
                }
                monsterAnimator.speed = monsterPlaybackSpeed;
                monsterAnimator.SetInteger(MonsterStateId, monsterAnimationState);
                monsterAnimator.SetFloat(MonsterSpeedId, monsterAnimationSpeed);
            }
            if (pursuer != null)
            {
                if (!stayInCabin) pursuer.transform.SetPositionAndRotation(monsterStart, monsterRotation);
                pursuer.enabled = true;
            }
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

        private sealed class Limb
        {
            private readonly Transform upper, lower;
            private Quaternion upperRest, lowerRest, endRest;

            private Limb(Transform upper, Transform lower, Transform end)
            {
                this.upper = upper;
                this.lower = lower;
                End = end;
                StoreRestPose();
            }

            internal Transform End { get; }
            internal Vector3 StartPosition => upper.position;
            internal float Reach => Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, End.position);

            internal static Limb Find(Transform[] bones, string upperName, string lowerName, string endName)
            {
                Transform upper = FindBone(bones, upperName);
                Transform lower = FindBone(bones, lowerName);
                Transform end = FindBone(bones, endName);
                return upper != null && lower != null && end != null ? new Limb(upper, lower, end) : null;
            }

            internal void StoreRestPose()
            {
                upperRest = upper.localRotation;
                lowerRest = lower.localRotation;
                endRest = End.localRotation;
            }

            internal void Reset()
            {
                upper.localRotation = upperRest;
                lower.localRotation = lowerRest;
                End.localRotation = endRest;
            }

            internal void Solve(Vector3 goal, Vector3 bend)
            {
                Vector3 from = upper.position;
                Vector3 offset = goal - from;
                if (offset.sqrMagnitude < 0.0001f) return;
                Vector3 direction = offset.normalized;
                float first = Vector3.Distance(from, lower.position);
                float second = Vector3.Distance(lower.position, End.position);
                float reach = Mathf.Clamp(offset.magnitude, Mathf.Abs(first - second) + 0.001f, first + second - 0.001f);
                float along = (first * first - second * second + reach * reach) / (2f * reach);
                float height = Mathf.Sqrt(Mathf.Max(0f, first * first - along * along));
                Vector3 joint = from + direction * along + Vector3.ProjectOnPlane(bend, direction).normalized * height;
                upper.rotation = Quaternion.FromToRotation(lower.position - from, joint - from) * upper.rotation;
                Vector3 endpoint = from + direction * reach;
                lower.rotation = Quaternion.FromToRotation(End.position - lower.position, endpoint - lower.position) * lower.rotation;
            }
        }
    }
}

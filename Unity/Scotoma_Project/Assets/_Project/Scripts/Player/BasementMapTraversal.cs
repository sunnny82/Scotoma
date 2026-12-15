using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.UI;

namespace Scotoma.Player
{
    /// <summary>
    /// 지하 정비 사다리 수동 등반(인간적인 리듬·카메라 모션·금속 발판음)과
    /// 천장 환풍구 끝 일방향 강제 파손(사다리 미배치, 로비 자유낙하 구멍 개방)을 제어합니다.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(PlayerController), typeof(CharacterController))]
    public sealed class BasementMapTraversal : MonoBehaviour
    {
        [SerializeField] private Transform liftCar;
        [SerializeField] private Vector3 lowerCabPosition;
        [SerializeField] private Vector3 upperCabPosition;
        [SerializeField] private Transform cabinLadderBottom, cabinLadderTop, returnLadderBottom, returnLadderTop;
        [SerializeField] private float rideDuration = 4.2f;
        [SerializeField] private float climbDuration = 2.2f;
        [SerializeField] private Transform hiddenReturnHatch;
        [SerializeField] private Transform retractableReturnLadder;
        [SerializeField] private float returnLadderHeight = 2.4f;
        [SerializeField] private bool rearServiceLadder;
        [SerializeField] private Scotoma.Utils.BrokenLiftFaultEffect brokenLiftFault;

        [Header("Manual Ladder Climbing Settings")]
        [SerializeField] private float rungSpacing = 0.38f;
        [SerializeField] private float baseClimbUpSpeed = 1.48f;
        [SerializeField] private float baseClimbDownSpeed = 1.78f;
        [SerializeField] private float fastClimbMultiplier = 1.32f;
        [SerializeField, Range(0.25f, 2.0f)] private float ladderClimbSpeedScale = 0.65f;
        [SerializeField] private float maxLadderYawOffset = 78.0f;

        private PlayerController player;
        private CharacterController controller;
        private Transform eye;
        private float standingHeight;
        private float standingStepOffset;
        private Vector3 standingCenter, eyePosition;
        private readonly Collider[] clearance = new Collider[24];
        private bool crouched, busy;

        // 사다리 수동 등반 상태
        private bool isClimbingLadder;
        private const float LadderInteractRange = 1.45f;

        private float ladderAxisX;
        private float ladderAxisZ;
        private float ladderMinY;
        private float ladderMaxY;
        private float ladderFacingYaw;
        private float climbY;
        private float climbPhase;
        private int lastRungIndex;
        private float ladderYawOffset;
        private float ladderPitch;
        private float climbMotionWeight;
        private float rungImpulse;

        // 천장 환풍구 파손 및 추락 연출 상태
        private Vector3 initialHatchPosition;
        private Quaternion initialHatchRotation;
        private Collider[] hatchColliders;
        private Renderer[] hatchRenderers;
        private readonly RaycastHit[] aimOcclusionHits = new RaycastHit[8];
        private Material cachedHatchMaterial;
        private Vector3 deployedLadderPosition;
        private Vector3 deployedLadderScale;
        private bool returnExitOpened;
        private Coroutine activeTraversalCoroutine;
        private Coroutine hatchFallCoroutine;
        private readonly Transform[] runtimeDebris = new Transform[4];

        public bool IsBusy => busy || isClimbingLadder;
        public bool IsClimbingLadder => isClimbingLadder;
        public bool IsCrouched => crouched;
        public bool ReturnExitOpened => returnExitOpened;
        public bool UsesRearServiceLadder => rearServiceLadder;
        public float ClimbDuration => climbDuration;
        public bool LiftAtUpper => liftCar != null && Mathf.Abs(liftCar.position.y - upperCabPosition.y) < 0.02f;
        public Transform CabinLadderBottom => cabinLadderBottom;
        public Transform CabinLadderTop => cabinLadderTop;
        public Transform HiddenReturnHatch => hiddenReturnHatch;

        public void Configure(Transform car, Vector3 lower, Vector3 upper, Transform insideBottom, Transform insideTop, Transform outsideBottom, Transform outsideTop)
        {
            liftCar = car; lowerCabPosition = lower; upperCabPosition = upper;
            cabinLadderBottom = insideBottom; cabinLadderTop = insideTop; returnLadderBottom = outsideBottom; returnLadderTop = outsideTop;
        }

        public void ConfigureHiddenReturn(Transform hatch, Transform ladder, float ladderHeight = 2.4f)
        {
            hiddenReturnHatch = hatch; retractableReturnLadder = ladder; returnLadderHeight = ladderHeight;
        }

        public void ConfigureRearServiceRoute(Transform bottom, Transform top, Scotoma.Utils.BrokenLiftFaultEffect fault)
        {
            rearServiceLadder = true; cabinLadderBottom = bottom; cabinLadderTop = top; brokenLiftFault = fault;
        }

        private void Awake()
        {
            player = GetComponent<PlayerController>();
            controller = GetComponent<CharacterController>();
            Camera cam = GetComponentInChildren<Camera>();
            eye = cam != null ? cam.transform : null;

            standingHeight = controller.height;
            standingCenter = controller.center;
            eyePosition = eye != null ? eye.localPosition : new Vector3(0.0f, 1.65f, 0.0f);
            standingStepOffset = controller.stepOffset;

            if (hiddenReturnHatch != null)
            {
                initialHatchPosition = hiddenReturnHatch.position;
                initialHatchRotation = hiddenReturnHatch.rotation;
                hatchColliders = hiddenReturnHatch.GetComponentsInChildren<Collider>(true);
                hatchRenderers = hiddenReturnHatch.GetComponentsInChildren<Renderer>(false);
                if (hatchRenderers != null && hatchRenderers.Length > 0 && hatchRenderers[0] != null)
                {
                    cachedHatchMaterial = hatchRenderers[0].sharedMaterial;
                }
            }

            if (retractableReturnLadder != null)
            {
                deployedLadderPosition = retractableReturnLadder.position;
                deployedLadderScale = retractableReturnLadder.localScale;
                retractableReturnLadder.gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            if (DocumentReaderUI.IsReading || Time.frameCount == DocumentReaderUI.LastClosedFrame) return;
            if (PauseAndOptionsUI.IsOpen || Time.frameCount == PauseAndOptionsUI.LastClosedFrame) return;
            if (BreakerPuzzleUI.IsOpen || Time.frameCount == BreakerPuzzleUI.LastClosedFrame) return;
            if (InventoryUI.IsOpen || Time.frameCount == InventoryUI.LastClosedFrame) return;
            if (Cursor.lockState != CursorLockMode.Locked) return;
            if (ScotomaInput.DebugResetPressedThisFrame())
            {
                ResetTraversal();
                return;
            }

            if (isClimbingLadder)
            {
                if (!busy)
                {
                    UpdateLadderClimbing();
                }
                return;
            }

            if (busy || !player.CanMove) return;

            SetCrouched(ScotomaInput.CrouchHeld());

            if (!ScotomaInput.InteractPressedThisFrame() || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())) return;

            if (TryCabinLadder()) return;
            if (TryReturnLadder()) return;
            TryRide();
        }

        public bool SetCrouched(bool value)
        {
            if (value == crouched) return true;

            if (!value && crouched)
            {
                float radius = Mathf.Max(0.18f, controller.radius - 0.02f);
                Vector3 p = transform.position;
                int count = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.85f, p + Vector3.up * (standingHeight - radius), radius, clearance, ~0, QueryTriggerInteraction.Ignore);
                if (count == clearance.Length) return false;
                for (int i = 0; i < count; i++)
                {
                    if (!clearance[i].transform.IsChildOf(transform)) return false;
                }
            }

            crouched = value;
            controller.height = value ? 0.85f : standingHeight;
            controller.stepOffset = value ? 0.025f : standingStepOffset;
            controller.center = value ? new Vector3(standingCenter.x, 0.425f, standingCenter.z) : standingCenter;
            if (eye != null)
            {
                eye.localPosition = value ? new Vector3(eyePosition.x, 0.66f, eyePosition.z) : eyePosition;
            }
            player.MovementSpeedMultiplier = value ? 0.35f : 1.0f;
            return true;
        }

        private void StartTrackedTraversal(IEnumerator routine)
        {
            if (activeTraversalCoroutine != null)
            {
                StopCoroutine(activeTraversalCoroutine);
            }
            activeTraversalCoroutine = StartCoroutine(routine);
        }

        public bool TryRide()
        {
            if (busy || isClimbingLadder || rearServiceLadder || liftCar == null) return false;
            Vector3 local = transform.position - liftCar.position;
            if (Mathf.Abs(local.x) > 0.82f || Mathf.Abs(local.z) > 1.05f || Mathf.Abs(local.y) > 0.2f) return false;
            StartTrackedTraversal(Ride(LiftAtUpper ? lowerCabPosition : upperCabPosition));
            return true;
        }

        public bool TryCabinLadder()
        {
            if (busy || isClimbingLadder || (!rearServiceLadder && !LiftAtUpper)) return false;
            if (cabinLadderBottom == null || cabinLadderTop == null) return false;

            float lowerDist = (transform.position - cabinLadderBottom.position).sqrMagnitude;
            float upperDist = (transform.position - cabinLadderTop.position).sqrMagnitude;
            bool fromBottom = lowerDist <= upperDist;
            if (!TryGetLadderAimPoint(transform.position, eye != null ? eye.position.y : transform.position.y, fromBottom, out Vector3 target)) return false;
            if (eye != null && !IsAimingWithinConeAndClear(eye.position, eye.forward, target, 2.0f, fromBottom ? 0.36f : 0.38f, 0.90f, null)) return false;

            StartTrackedTraversal(MountLadderRoutine(fromBottom));
            return true;
        }

        /// <summary>
        /// 환풍구 끝에 도달해 E키를 누르면 사다리가 내려오는 대신,
        /// 2회 강타 모션으로 천장 환풍구 패널을 부수어 로비로 자유낙하하는 일방향 구멍을 엽니다.
        /// </summary>
        public bool TryReturnLadder()
        {
            if (busy || isClimbingLadder || returnExitOpened) return false;
            if (returnLadderTop == null || hiddenReturnHatch == null) return false;

            // 천장 환풍구 내부에서만 부수기 가능 (로비 바닥에서는 절대 작동 불가)
            if (transform.position.y < returnLadderTop.position.y - 0.55f) return false;

            Vector3 hatchCenter = GetHatchWorldCenter();
            Vector2 flatDelta = new Vector2(transform.position.x - hatchCenter.x, transform.position.z - hatchCenter.z);
            if (flatDelta.sqrMagnitude > 1.75f * 1.75f) return false;

            if (eye != null && !IsAimingWithinConeAndClear(eye.position, eye.forward, hatchCenter, 2.0f, 0.44f, 0.88f, hiddenReturnHatch))
            {
                return false;
            }

            PlayerViewmodelController.ActiveInstance?.PlayVentBreakAnimation();
            StartTrackedTraversal(BreakVentHatchRoutine());
            return true;
        }

        private bool IsAimingWithinConeAndClear(Vector3 camPos, Vector3 camFwd, Vector3 targetPos, float maxDist, float hitRadius, float minDot, Transform ignoreRoot)
        {
            Vector3 toTarget = targetPos - camPos;
            float distSqr = toTarget.sqrMagnitude;
            if (distSqr > maxDist * maxDist || distSqr < 0.0025f) return false;

            float alongRay = Vector3.Dot(camFwd, toTarget);
            if (alongRay <= 0.05f || alongRay > maxDist) return false;

            float dist = Mathf.Sqrt(distSqr);
            if (alongRay < dist * minDot) return false;

            float perpDistSqr = distSqr - alongRay * alongRay;
            if (perpDistSqr > hitRadius * hitRadius) return false;

            if (dist > 0.30f)
            {
                Vector3 rayDir = toTarget / dist;
                int hits = Physics.RaycastNonAlloc(camPos + rayDir * 0.12f, rayDir, aimOcclusionHits, dist - 0.24f, ~0, QueryTriggerInteraction.Ignore);
                Transform selfRoot = transform.root;
                for (int i = 0; i < hits; i++)
                {
                    Transform ht = aimOcclusionHits[i].transform;
                    if (ht == null) continue;
                    if (ht == selfRoot || ht.IsChildOf(selfRoot)) continue;
                    if (ignoreRoot != null && (ht == ignoreRoot || ht.IsChildOf(ignoreRoot))) continue;
                    return false;
                }
            }
            return true;
        }

        public bool TryGetLadderAimPoint(Vector3 playerPosition, float eyeY, bool fromBottom, out Vector3 target)
        {
            target = default;
            if (cabinLadderBottom == null || cabinLadderTop == null) return false;

            Vector3 bottom = cabinLadderBottom.position;
            Vector3 top = cabinLadderTop.position;
            Vector3 anchor = fromBottom ? bottom : top;
            if ((playerPosition - anchor).sqrMagnitude > LadderInteractRange * LadderInteractRange) return false;

            if (fromBottom)
            {
                target = bottom + cabinLadderBottom.forward * 0.15f;
                target.y = Mathf.Clamp(eyeY, bottom.y + 0.5f, bottom.y + 2.5f);
            }
            else
            {
                target = Vector3.Lerp(top, bottom, 0.70f);
                target.y = top.y - 0.15f;
            }
            return true;
        }

        public Vector3 GetHatchWorldCenter()
        {
            if (hiddenReturnHatch == null)
            {
                return new Vector3(-7.6f, 5.04f, 6.95f);
            }

            if (hatchRenderers == null)
            {
                hatchRenderers = hiddenReturnHatch.GetComponentsInChildren<Renderer>(false);
            }

            if (hatchRenderers != null && hatchRenderers.Length > 0)
            {
                bool initializedBounds = false;
                Bounds combined = default;
                for (int i = 0; i < hatchRenderers.Length; i++)
                {
                    Renderer r = hatchRenderers[i];
                    if (r == null || !r.gameObject.activeInHierarchy) continue;
                    if (!initializedBounds)
                    {
                        combined = r.bounds;
                        initializedBounds = true;
                    }
                    else
                    {
                        combined.Encapsulate(r.bounds);
                    }
                }
                if (initializedBounds) return combined.center;
            }

            if (hiddenReturnHatch.childCount > 0)
            {
                return hiddenReturnHatch.GetChild(0).position;
            }

            return hiddenReturnHatch.position + new Vector3(0.0f, 0.0f, 0.45f);
        }

        private IEnumerator MountLadderRoutine(bool fromBottom)
        {
            busy = true;
            player.CanMove = false;
            controller.enabled = false;

            ladderAxisX = cabinLadderBottom.position.x;
            ladderAxisZ = cabinLadderBottom.position.z;
            ladderMinY = cabinLadderBottom.position.y;
            ladderMaxY = cabinLadderTop.position.y;
            ladderFacingYaw = cabinLadderBottom.eulerAngles.y;

            float targetY = fromBottom ? (ladderMinY + 0.10f) : (ladderMaxY - 0.18f);
            Vector3 startPos = transform.position;
            Vector3 targetPos = new Vector3(ladderAxisX, targetY, ladderAxisZ);

            Quaternion startBodyRot = transform.rotation;
            Quaternion targetBodyRot = Quaternion.Euler(0.0f, ladderFacingYaw, 0.0f);

            float startPitch = player.CurrentPitch;
            float targetPitch = fromBottom ? Mathf.Clamp(startPitch, -45.0f, 15.0f) : Mathf.Clamp(startPitch, 10.0f, 55.0f);

            float startEyeY = eye != null ? eye.localPosition.y : eyePosition.y;
            float targetEyeY = ComputeLadderEyeHeight(targetY);

            ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.FootstepMetal, 0.48f, 0.92f, 1.02f);

            const float mountDuration = 0.28f;
            float elapsed = 0.0f;
            while (elapsed < mountDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0.0f, 1.0f, Mathf.Clamp01(elapsed / mountDuration));
                transform.position = Vector3.Lerp(startPos, targetPos, t);
                transform.rotation = Quaternion.Slerp(startBodyRot, targetBodyRot, t);

                if (eye != null)
                {
                    float curPitch = Mathf.Lerp(startPitch, targetPitch, t);
                    float curEyeY = Mathf.Lerp(startEyeY, targetEyeY, t);
                    eye.localPosition = new Vector3(eyePosition.x, curEyeY, eyePosition.z);
                    eye.localRotation = Quaternion.Euler(curPitch, 0.0f, 0.0f);
                }

                yield return null;
            }

            transform.position = targetPos;
            transform.rotation = targetBodyRot;

            climbY = targetY;
            climbPhase = (climbY - ladderMinY) / Mathf.Max(0.1f, rungSpacing);
            lastRungIndex = Mathf.FloorToInt(climbPhase);
            ladderYawOffset = 0.0f;
            ladderPitch = targetPitch;
            climbMotionWeight = 0.0f;
            rungImpulse = 0.0f;
            isClimbingLadder = true;
            busy = false;
        }

        private float ComputeLadderEyeHeight(float currentY)
        {
            // 사다리 최상단(천장 덕트 입구)에 접근할수록 머리가 천장(Y=6.55)에 닿지 않도록 눈높이를 자연스럽게 낮춤
            float crouchBlend = Mathf.InverseLerp(ladderMaxY - 1.25f, ladderMaxY - 0.30f, currentY);
            return Mathf.Lerp(eyePosition.y, 0.66f, crouchBlend);
        }

        /// <summary>
        /// 플레이어가 사다리 위에서 W/S로 직접 오르내릴 때, 실제 사람이 한 칸씩 왼손·오른손 번갈아
        /// 끌어올리는 맥동 속도·좌우 체중 이동(Roll/Sway)·가슴 당김(Z-Bob)·철제 발판 금속음을 구현합니다.
        /// </summary>
        private void UpdateLadderClimbing()
        {
            float dt = Time.deltaTime;
            float sens = player != null ? player.MouseSensitivity : 2.0f;

            // 1. 사다리 위 자유 시점 둘러보기 (좌우 ±78°, 상하 -78°~+82°, InvertY 반영)
            Vector2 lookDelta = ScotomaInput.ReadLookDelta(sens);
            float mouseX = lookDelta.x;
            float mouseY = lookDelta.y;
            ladderYawOffset = Mathf.Clamp(ladderYawOffset + mouseX, -maxLadderYawOffset, maxLadderYawOffset);
            float pitchDelta = ScotomaUserSettings.InvertY ? mouseY : -mouseY;
            ladderPitch = Mathf.Clamp(ladderPitch + pitchDelta, -78.0f, 82.0f);

            // 2. 중도 하차 입력 (E 또는 Space / 게임패드 대응)
            if (ScotomaInput.InteractPressedThisFrame())
            {
                if (climbY <= ladderMinY + 1.15f)
                {
                    StartTrackedTraversal(DismountBottomRoutine());
                    return;
                }
                if (climbY >= ladderMaxY - 0.75f)
                {
                    StartTrackedTraversal(DismountTopToDuctRoutine());
                    return;
                }
                DismountMidLadderDrop();
                return;
            }

            if (ScotomaInput.JumpPressedThisFrame())
            {
                if (climbY <= ladderMinY + 0.90f)
                {
                    StartTrackedTraversal(DismountBottomRoutine());
                }
                else if (climbY >= ladderMaxY - 0.75f)
                {
                    StartTrackedTraversal(DismountTopToDuctRoutine());
                }
                else
                {
                    DismountMidLadderDrop();
                }
                return;
            }

            // 3. 수직 조작 (W/S, 화살표 또는 게임패드 좌스틱 + Shift 급하게 타기)
            float verticalInput = ScotomaInput.ReadMove().y;
            bool isMoving = Mathf.Abs(verticalInput) > 0.05f;
            bool isUrgent = ScotomaInput.SprintHeld();

            if (isMoving)
            {
                float speedScale = Mathf.Clamp(ladderClimbSpeedScale, 0.25f, 2.0f);
                float baseSpeed = (verticalInput > 0.0f ? baseClimbUpSpeed : baseClimbDownSpeed) * speedScale;
                float urgentMult = isUrgent ? fastClimbMultiplier : 1.0f;

                // 인간적인 한 칸 끌어당김 리듬: 손발로 몸을 당길 때 가속하고 다음 칸을 잡는 찰나에 미세 감속
                float sinStep = Mathf.Sin(climbPhase * Mathf.PI);
                float pullPulse = 0.70f + 0.60f * Mathf.Abs(sinStep);

                float deltaY = verticalInput * baseSpeed * urgentMult * pullPulse * dt;
                climbY = Mathf.Clamp(climbY + deltaY, ladderMinY, ladderMaxY);
                climbPhase += deltaY / Mathf.Max(0.1f, rungSpacing);
                climbMotionWeight = Mathf.MoveTowards(climbMotionWeight, 1.0f, dt * 7.5f);

                // 한 칸(Rung) 지날 때마다 왼발·오른발 교대 철제 금속음 & 미세 충격 펄스
                int currentRung = Mathf.FloorToInt(climbPhase);
                if (currentRung != lastRungIndex)
                {
                    lastRungIndex = currentRung;
                    rungImpulse = 1.0f;

                    bool isLeftStep = (currentRung & 1) == 0;
                    float pitchMin = isLeftStep ? 0.88f : 1.02f;
                    float pitchMax = isLeftStep ? 0.95f : 1.10f;
                    float vol = isUrgent ? 0.56f : 0.44f;
                    ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.FootstepMetal, vol, pitchMin, pitchMax);
                }
            }
            else
            {
                climbMotionWeight = Mathf.MoveTowards(climbMotionWeight, 0.0f, dt * 5.5f);
            }

            rungImpulse = Mathf.MoveTowards(rungImpulse, 0.0f, dt * 8.5f);

            // 4. 사다리 최상단/최하단 도달 시 자연스러운 자동 승하차 전환
            if (climbY >= ladderMaxY - 0.04f && verticalInput > 0.05f)
            {
                StartTrackedTraversal(DismountTopToDuctRoutine());
                return;
            }

            if (climbY <= ladderMinY + 0.04f && verticalInput < -0.05f)
            {
                StartTrackedTraversal(DismountBottomRoutine());
                return;
            }

            // 5. 1인칭 사다리 타기 신체 모션 & 카메라 무브먼트 적용 (GC 할당 0, 멀미 완화 반영)
            transform.position = new Vector3(ladderAxisX, climbY, ladderAxisZ);
            transform.rotation = Quaternion.Euler(0.0f, ladderFacingYaw, 0.0f);

            if (eye != null)
            {
                float motionScale = ScotomaUserSettings.ReduceMotionSickness ? 0.15f : 1.0f;
                float swayWave = Mathf.Sin(climbPhase * Mathf.PI);
                float heaveWave = Mathf.Sin(climbPhase * Mathf.PI * 2.0f);
                float breathWave = Mathf.Sin(Time.time * 2.2f);

                float offsetX = swayWave * 0.036f * climbMotionWeight * motionScale;
                float offsetY = ((heaveWave * 0.022f - rungImpulse * 0.012f) * climbMotionWeight + breathWave * 0.005f) * motionScale;
                float offsetZ = (0.024f * Mathf.Abs(swayWave) - 0.008f) * climbMotionWeight * motionScale;

                float bobRoll = -swayWave * 2.4f * climbMotionWeight * motionScale;
                float bobPitch = ((heaveWave * 1.35f + rungImpulse * 0.95f) * climbMotionWeight + breathWave * 0.25f) * motionScale;

                float baseEyeY = ComputeLadderEyeHeight(climbY);
                eye.localPosition = new Vector3(eyePosition.x + offsetX, baseEyeY + offsetY, eyePosition.z + offsetZ);
                eye.localRotation = Quaternion.Euler(Mathf.Clamp(ladderPitch + bobPitch, -82.0f, 82.0f), ladderYawOffset, bobRoll);
            }
        }

        private IEnumerator DismountTopToDuctRoutine()
        {
            busy = true;
            isClimbingLadder = false;

            Vector3 startPos = transform.position;
            Vector3 targetPos = cabinLadderTop.position;
            float startEyeY = eye != null ? eye.localPosition.y : 0.66f;
            float finalYaw = rearServiceLadder ? ladderFacingYaw : ladderFacingYaw + ladderYawOffset;
            Quaternion startBodyRot = transform.rotation;
            Quaternion targetBodyRot = Quaternion.Euler(0.0f, finalYaw, 0.0f);
            float startYawOffset = ladderYawOffset;

            ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.FootstepMetal, 0.50f, 0.85f, 0.95f);

            // 상단 턱을 짚고 몸을 숙여 천장 환풍구 안으로 기어 들어가는 맨틀링 모션
            const float mantleDuration = 0.44f;
            float elapsed = 0.0f;
            while (elapsed < mantleDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0.0f, 1.0f, Mathf.Clamp01(elapsed / mantleDuration));
                float arc = Mathf.Sin(t * Mathf.PI);

                Vector3 pos = Vector3.Lerp(startPos, targetPos, t);
                pos.y += arc * 0.08f;
                transform.position = pos;
                transform.rotation = Quaternion.Slerp(startBodyRot, targetBodyRot, t);

                if (eye != null)
                {
                    float motionScale = ScotomaUserSettings.ReduceMotionSickness ? 0.15f : 1.0f;
                    float curEyeY = Mathf.Lerp(startEyeY, 0.66f, t) - arc * 0.04f * motionScale;
                    float curYawOff = Mathf.Lerp(startYawOffset, 0.0f, t);
                    float heavePitch = arc * 6.5f * motionScale;
                    float heaveRoll = arc * -3.0f * motionScale;
                    eye.localPosition = new Vector3(eyePosition.x, curEyeY, eyePosition.z);
                    eye.localRotation = Quaternion.Euler(Mathf.Clamp(ladderPitch + heavePitch, -82.0f, 82.0f), curYawOff, heaveRoll);
                }

                yield return null;
            }

            transform.position = targetPos;
            transform.rotation = targetBodyRot;
            SetCrouched(true);
            controller.enabled = true;
            Physics.SyncTransforms();

            if (eye != null)
            {
                eye.localPosition = new Vector3(eyePosition.x, 0.66f, eyePosition.z);
                eye.localRotation = Quaternion.Euler(ladderPitch, 0.0f, 0.0f);
            }

            player.SetLookPitch(ladderPitch);
            player.ResetVerticalVelocity();
            player.CanMove = Cursor.lockState == CursorLockMode.Locked;
            busy = false;
        }

        private IEnumerator DismountBottomRoutine()
        {
            busy = true;
            isClimbingLadder = false;

            Vector3 startPos = transform.position;
            Vector3 targetPos = new Vector3(ladderAxisX, ladderMinY, ladderAxisZ) - cabinLadderBottom.forward * 0.18f;
            float startEyeY = eye != null ? eye.localPosition.y : eyePosition.y;
            float finalYaw = ladderFacingYaw + ladderYawOffset;
            Quaternion startBodyRot = transform.rotation;
            Quaternion targetBodyRot = Quaternion.Euler(0.0f, finalYaw, 0.0f);
            float startYawOffset = ladderYawOffset;

            const float dismountDuration = 0.24f;
            float elapsed = 0.0f;
            while (elapsed < dismountDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0.0f, 1.0f, Mathf.Clamp01(elapsed / dismountDuration));
                transform.position = Vector3.Lerp(startPos, targetPos, t);
                transform.rotation = Quaternion.Slerp(startBodyRot, targetBodyRot, t);

                if (eye != null)
                {
                    float curEyeY = Mathf.Lerp(startEyeY, eyePosition.y, t);
                    float curYawOff = Mathf.Lerp(startYawOffset, 0.0f, t);
                    eye.localPosition = new Vector3(eyePosition.x, curEyeY, eyePosition.z);
                    eye.localRotation = Quaternion.Euler(ladderPitch, curYawOff, 0.0f);
                }

                yield return null;
            }

            transform.position = targetPos;
            transform.rotation = targetBodyRot;
            bool stoodUp = SetCrouched(false);
            controller.enabled = true;
            Physics.SyncTransforms();

            if (eye != null)
            {
                eye.localPosition = stoodUp ? eyePosition : new Vector3(eyePosition.x, 0.66f, eyePosition.z);
                eye.localRotation = Quaternion.Euler(ladderPitch, 0.0f, 0.0f);
            }

            ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.LandingThud, 0.42f, 0.92f, 1.04f);
            player.SetLookPitch(ladderPitch);
            player.ResetVerticalVelocity();
            player.CanMove = Cursor.lockState == CursorLockMode.Locked;
            busy = false;
        }

        private void DismountMidLadderDrop()
        {
            isClimbingLadder = false;

            float finalYaw = ladderFacingYaw + ladderYawOffset;
            transform.position = new Vector3(ladderAxisX, climbY, ladderAxisZ) - cabinLadderBottom.forward * 0.24f;
            transform.rotation = Quaternion.Euler(0.0f, finalYaw, 0.0f);
            bool stoodUp = SetCrouched(false);
            controller.enabled = true;
            Physics.SyncTransforms();

            if (eye != null)
            {
                eye.localPosition = stoodUp ? eyePosition : new Vector3(eyePosition.x, 0.66f, eyePosition.z);
                eye.localRotation = Quaternion.Euler(ladderPitch, 0.0f, 0.0f);
            }

            player.SetLookPitch(ladderPitch);
            player.ResetVerticalVelocity();
            player.CanMove = Cursor.lockState == CursorLockMode.Locked;
        }

        /// <summary>
        /// 천장 환풍구 끝 덮개를 2회 발로 차/강타해 부수는 1인칭 모션과 함께 충돌체를 제거해
        /// 로비 바닥으로 자유낙하할 수 있는 일방향 구멍을 개방합니다 (사다리 미배치).
        /// </summary>
        private IEnumerator BreakVentHatchRoutine()
        {
            busy = true;
            returnExitOpened = true;
            bool resumeMove = player.CanMove;
            player.CanMove = false;

            // 사다리는 절대 내려오지 않도록 비활성 유지
            if (retractableReturnLadder != null && retractableReturnLadder.gameObject.activeSelf)
            {
                retractableReturnLadder.gameObject.SetActive(false);
            }

            Vector3 hatchCenter = GetHatchWorldCenter();
            float basePitch = player.CurrentPitch;
            float baseEyeY = eye != null ? eye.localPosition.y : 0.66f;

            // 1차 타격: 예비 동작 -> 강한 하향 타격 -> 환풍구 덮개가 찌그러지며 반쯤 벌어짐
            const float strike1Duration = 0.34f;
            float elapsed = 0.0f;
            bool strike1HitPlayed = false;
            while (elapsed < strike1Duration)
            {
                elapsed += Time.deltaTime;
                float p = Mathf.Clamp01(elapsed / strike1Duration);

                float pitchOffset;
                float rollOffset;
                float eyeYOffset;
                if (p < 0.45f)
                {
                    float u = p / 0.45f;
                    pitchOffset = Mathf.Lerp(0.0f, -6.5f, u);
                    rollOffset = Mathf.Lerp(0.0f, -2.6f, u);
                    eyeYOffset = Mathf.Lerp(0.0f, 0.038f, u);
                }
                else if (p < 0.72f)
                {
                    float u = (p - 0.45f) / 0.27f;
                    pitchOffset = Mathf.Lerp(-6.5f, 11.5f, u);
                    rollOffset = Mathf.Lerp(-2.6f, 3.8f, u);
                    eyeYOffset = Mathf.Lerp(0.038f, -0.055f, u);

                    if (!strike1HitPlayed && u >= 0.65f)
                    {
                        strike1HitPlayed = true;
                        ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.FootstepMetal, hatchCenter, 0.90f, 18.0f, 0.70f, 0.78f);
                        ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.LandingThud, 0.68f, 0.82f, 0.92f);
                    }
                }
                else
                {
                    float u = (p - 0.72f) / 0.28f;
                    pitchOffset = Mathf.Lerp(11.5f, 1.5f, u);
                    rollOffset = Mathf.Lerp(3.8f, 0.0f, u);
                    eyeYOffset = Mathf.Lerp(-0.055f, 0.0f, u);
                }

                if (strike1HitPlayed && hiddenReturnHatch != null)
                {
                    float sagT = Mathf.Clamp01((p - 0.60f) / 0.35f);
                    float rattle = Mathf.Sin(sagT * Mathf.PI * 3.0f) * (1.0f - sagT) * 3.5f;
                    hiddenReturnHatch.rotation = initialHatchRotation * Quaternion.Euler(16.0f * sagT + rattle, 0.0f, rattle * 0.4f);
                }

                if (eye != null)
                {
                    float motionScale = ScotomaUserSettings.ReduceMotionSickness ? 0.15f : 1.0f;
                    eye.localPosition = new Vector3(eyePosition.x, baseEyeY + eyeYOffset * motionScale, eyePosition.z);
                    eye.localRotation = Quaternion.Euler(Mathf.Clamp(basePitch + pitchOffset * motionScale, -82.0f, 82.0f), 0.0f, rollOffset * motionScale);
                }

                yield return null;
            }

            // 2차 강타: 더 크게 힘을 모아 부수기 -> 경첩 파단 + 충돌체 제거 + 로비 바닥으로 추락
            const float strike2Duration = 0.44f;
            elapsed = 0.0f;
            bool strike2BreakPlayed = false;
            while (elapsed < strike2Duration)
            {
                elapsed += Time.deltaTime;
                float p = Mathf.Clamp01(elapsed / strike2Duration);

                float pitchOffset;
                float rollOffset;
                float eyeYOffset;
                if (p < 0.38f)
                {
                    float u = p / 0.38f;
                    pitchOffset = Mathf.Lerp(1.5f, -9.5f, u);
                    rollOffset = Mathf.Lerp(0.0f, 3.2f, u);
                    eyeYOffset = Mathf.Lerp(0.0f, 0.052f, u);
                }
                else if (p < 0.62f)
                {
                    float u = (p - 0.38f) / 0.24f;
                    pitchOffset = Mathf.Lerp(-9.5f, 16.0f, u);
                    rollOffset = Mathf.Lerp(3.2f, -4.8f, u);
                    eyeYOffset = Mathf.Lerp(0.052f, -0.075f, u);

                    if (!strike2BreakPlayed && u >= 0.65f)
                    {
                        strike2BreakPlayed = true;
                        SetHatchCollidersEnabled(false);
                        Physics.SyncTransforms();

                        ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.StairCollapse, hatchCenter, 0.82f, 24.0f, 1.14f, 1.24f);
                        ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.LandingThud, 0.80f, 0.78f, 0.88f);

                        if (hatchFallCoroutine != null) StopCoroutine(hatchFallCoroutine);
                        hatchFallCoroutine = StartCoroutine(AnimateBrokenHatchFallRoutine(hatchCenter));
                    }
                }
                else
                {
                    float u = (p - 0.62f) / 0.38f;
                    float shake = Mathf.Sin(u * Mathf.PI * 5.0f) * (1.0f - u) * 2.2f;
                    pitchOffset = Mathf.Lerp(16.0f, 0.0f, u) + shake;
                    rollOffset = Mathf.Lerp(-4.8f, 0.0f, u) - shake * 0.7f;
                    eyeYOffset = Mathf.Lerp(-0.075f, 0.0f, u);
                }

                if (eye != null)
                {
                    float motionScale = ScotomaUserSettings.ReduceMotionSickness ? 0.15f : 1.0f;
                    eye.localPosition = new Vector3(eyePosition.x, baseEyeY + eyeYOffset * motionScale, eyePosition.z);
                    eye.localRotation = Quaternion.Euler(Mathf.Clamp(basePitch + pitchOffset * motionScale, -82.0f, 82.0f), 0.0f, rollOffset * motionScale);
                }

                yield return null;
            }

            if (eye != null)
            {
                eye.localPosition = new Vector3(eyePosition.x, baseEyeY, eyePosition.z);
                eye.localRotation = Quaternion.Euler(basePitch, 0.0f, 0.0f);
            }

            player.SetLookPitch(basePitch);
            player.CanMove = resumeMove && Cursor.lockState == CursorLockMode.Locked;
            busy = false;
        }

        private void SetHatchCollidersEnabled(bool enabledState)
        {
            if (hatchColliders == null) return;
            for (int i = 0; i < hatchColliders.Length; i++)
            {
                if (hatchColliders[i] != null)
                {
                    hatchColliders[i].enabled = enabledState;
                }
            }
        }

        /// <summary>
        /// 부서져 떨어져 나간 천장 환풍구 패널과 파편이 5m 아래 1층 로비 바닥으로
        /// 중력 가속 및 회전하며 추락해 바닥에 충돌하는 연출을 수행합니다.
        /// </summary>
        private IEnumerator AnimateBrokenHatchFallRoutine(Vector3 breakOrigin)
        {
            float floorY = returnLadderBottom != null ? (returnLadderBottom.position.y + 0.045f) : 0.06f;

            // 런타임 소형 금속 파편 4개 생성 (충돌체 없음)
            CleanupRuntimeDebris();
            Vector3[] debrisVelocities = new Vector3[4];
            Vector3[] debrisAngVel = new Vector3[4];
            for (int i = 0; i < runtimeDebris.Length; i++)
            {
                GameObject shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shard.name = "Runtime_VentBreak_Debris";
                Collider col = shard.GetComponent<Collider>();
                if (col != null) Destroy(col);
                if (cachedHatchMaterial != null && shard.TryGetComponent<Renderer>(out Renderer r))
                {
                    r.sharedMaterial = cachedHatchMaterial;
                }

                float angle = (i * 90.0f + 25.0f) * Mathf.Deg2Rad;
                shard.transform.position = breakOrigin + new Vector3(Mathf.Cos(angle) * 0.24f, -0.05f, Mathf.Sin(angle) * 0.24f);
                shard.transform.localScale = new Vector3(0.14f + (i % 2) * 0.06f, 0.03f, 0.10f + ((i + 1) % 2) * 0.05f);
                runtimeDebris[i] = shard.transform;
                debrisVelocities[i] = new Vector3(Mathf.Cos(angle) * (0.55f + i * 0.12f), -1.2f - i * 0.35f, Mathf.Sin(angle) * (0.55f + i * 0.12f));
                debrisAngVel[i] = new Vector3(140.0f + i * 45.0f, 95.0f - i * 35.0f, 160.0f + i * 30.0f);
            }

            Vector3 hatchPos = hiddenReturnHatch != null ? hiddenReturnHatch.position : breakOrigin;
            Vector3 hatchVel = new Vector3(0.18f, -1.8f, 0.22f);
            bool hatchBounced = false;
            bool hatchSettled = false;

            const float gravityAccel = -18.5f;
            float elapsed = 0.0f;
            while (elapsed < 2.2f)
            {
                float dt = Time.deltaTime;
                elapsed += dt;

                if (hiddenReturnHatch != null && !hatchSettled)
                {
                    hatchVel.y += gravityAccel * dt;
                    hatchPos += hatchVel * dt;

                    if (hatchPos.y <= floorY)
                    {
                        hatchPos.y = floorY;
                        if (!hatchBounced)
                        {
                            hatchBounced = true;
                            hatchVel = new Vector3(hatchVel.x * 0.35f, 2.2f, hatchVel.z * 0.35f);
                            Vector3 crashPos = new Vector3(breakOrigin.x, floorY, breakOrigin.z);
                            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.StairCollapse, crashPos, 0.62f, 26.0f, 1.24f, 1.36f);
                            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.LandingThud, crashPos, 0.90f, 22.0f, 0.84f, 0.94f);
                        }
                        else
                        {
                            hatchVel = Vector3.zero;
                            hatchSettled = true;
                            hiddenReturnHatch.rotation = Quaternion.Euler(3.0f, 22.0f, -2.5f);
                        }
                    }

                    hiddenReturnHatch.position = hatchPos;
                    if (!hatchSettled)
                    {
                        hiddenReturnHatch.Rotate(new Vector3(185.0f, 65.0f, 95.0f) * dt, Space.Self);
                    }
                }

                for (int i = 0; i < runtimeDebris.Length; i++)
                {
                    Transform shard = runtimeDebris[i];
                    if (shard == null) continue;
                    Vector3 p = shard.position;
                    if (p.y <= floorY - 0.02f) continue;

                    debrisVelocities[i].y += gravityAccel * dt;
                    p += debrisVelocities[i] * dt;
                    if (p.y <= floorY - 0.02f)
                    {
                        p.y = floorY - 0.02f;
                        debrisVelocities[i] = Vector3.zero;
                    }
                    else
                    {
                        shard.Rotate(debrisAngVel[i] * dt, Space.Self);
                    }
                    shard.position = p;
                }

                yield return null;
            }

            hatchFallCoroutine = null;
        }

        private void CleanupRuntimeDebris()
        {
            for (int i = 0; i < runtimeDebris.Length; i++)
            {
                if (runtimeDebris[i] != null)
                {
                    Destroy(runtimeDebris[i].gameObject);
                    runtimeDebris[i] = null;
                }
            }
        }

        private IEnumerator Ride(Vector3 destination)
        {
            busy = true;
            bool resume = player.CanMove;
            player.CanMove = false;
            controller.enabled = false;
            Vector3 start = liftCar.position;
            Vector3 offset = transform.position - start;
            float elapsed = 0.0f;
            while (elapsed < rideDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0.0f, 1.0f, Mathf.Clamp01(elapsed / rideDuration));
                liftCar.position = Vector3.Lerp(start, destination, t);
                transform.position = liftCar.position + offset;
                yield return null;
            }
            liftCar.position = destination;
            transform.position = destination + offset;
            controller.enabled = true;
            player.CanMove = resume && Cursor.lockState == CursorLockMode.Locked;
            busy = false;
        }

        public void ResetTraversal()
        {
            bool interrupted = busy || isClimbingLadder;
            if (activeTraversalCoroutine != null)
            {
                StopCoroutine(activeTraversalCoroutine);
                activeTraversalCoroutine = null;
            }
            if (hatchFallCoroutine != null)
            {
                StopCoroutine(hatchFallCoroutine);
                hatchFallCoroutine = null;
            }
            StopAllCoroutines();
            busy = false;
            isClimbingLadder = false;
            controller.enabled = true;

            if (liftCar != null && !rearServiceLadder)
            {
                liftCar.position = lowerCabPosition;
            }
            if (brokenLiftFault != null)
            {
                brokenLiftFault.ResetEffect();
            }

            crouched = false;
            controller.height = standingHeight;
            controller.center = standingCenter;
            controller.stepOffset = standingStepOffset;
            if (eye != null)
            {
                eye.localPosition = eyePosition;
                eye.localRotation = Quaternion.Euler(player != null ? player.CurrentPitch : 0.0f, 0.0f, 0.0f);
            }
            if (player != null)
            {
                player.MovementSpeedMultiplier = 1.0f;
                player.ResetVerticalVelocity();
            }

            returnExitOpened = false;
            CleanupRuntimeDebris();

            if (hiddenReturnHatch != null)
            {
                hiddenReturnHatch.position = initialHatchPosition;
                hiddenReturnHatch.rotation = initialHatchRotation;
                SetHatchCollidersEnabled(true);
            }

            if (retractableReturnLadder != null)
            {
                retractableReturnLadder.position = deployedLadderPosition;
                retractableReturnLadder.localScale = deployedLadderScale;
                retractableReturnLadder.gameObject.SetActive(false);
            }

            Physics.SyncTransforms();

            if (interrupted && player != null)
            {
                player.CanMove = Cursor.lockState == CursorLockMode.Locked;
            }
        }

        private void OnDisable()
        {
            if (controller != null && eye != null)
            {
                ResetTraversal();
            }
        }

        private void OnDestroy()
        {
            CleanupRuntimeDebris();
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            if (cabinLadderBottom != null && cabinLadderTop != null)
            {
                Gizmos.DrawLine(cabinLadderBottom.position, cabinLadderTop.position);
                Gizmos.DrawWireSphere(cabinLadderBottom.position, 1.45f);
            }
            if (returnLadderBottom != null && returnLadderTop != null)
            {
                Gizmos.DrawLine(returnLadderBottom.position, returnLadderTop.position);
                Gizmos.DrawWireSphere(returnLadderTop.position, 1.55f);
            }
        }
    }
}

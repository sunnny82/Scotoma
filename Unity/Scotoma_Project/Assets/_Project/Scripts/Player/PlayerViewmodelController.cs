using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Scotoma.Core;
using Scotoma.Interaction;

namespace Scotoma.Player
{
    /// <summary>
    /// 1인칭 뷰모델에 표시되는 현재 장비/연출 상태 (G2-08).
    /// </summary>
    public enum PlayerViewmodelItem
    {
        None = 0,
        SecurityKeycard = 1,
        MechanicalKey = 2,
        NecrosisSyringe = 3,
        TwoHandPry = 4
    }

    /// <summary>
    /// 1인칭 팔·장갑 손·핵심 아이템(NC-7 괴사 주사기, 보안 키카드, 물리 열쇠) 뷰모델 및
    /// 주요 액션/시네마틱 컷신(4F 주사 처치, 3F 첫 조우 시선 컷신, 키카드 인증, 열쇠 해금, 환풍구 파손)을
    /// ScotomaShaderRegistry(Shader.Find 0건) 기반으로 제어하는 컨트롤러 (G2-08).
    /// </summary>
    public sealed class PlayerViewmodelController : MonoBehaviour
    {
        private static PlayerViewmodelController activeInstance;
        public static PlayerViewmodelController ActiveInstance => activeInstance;

        private PlayerController playerController;
        private Transform cameraTransform;
        private Transform rigRoot;
        private Transform rightArmPivot;
        private Transform leftArmPivot;
        private Transform syringePropRoot;
        private Transform syringePlungerTransform;
        private Transform keycardPropRoot;
        private Transform keyPropRoot;
        private Renderer keyMetalRenderer;

        private readonly List<UnityEngine.Object> runtimeDisposables = new List<UnityEngine.Object>(16);
        private Material steelKeyMaterial;
        private Material brassKeyMaterial;

        private PlayerViewmodelItem activeItem = PlayerViewmodelItem.None;
        private bool isActionAnimating = false;
        private bool isCutscenePlaying = false;
        private float swayPhase = 0.0f;
        private float syringeReadyBlend = 0.0f;
        private PlayerInteractor cachedInteractor;
        private Coroutine activeActionCoroutine;
        private Coroutine activeCutsceneCoroutine;

        private static readonly Vector3 RigHiddenLocalPos = new Vector3(0.0f, -0.42f, 0.28f);
        private static readonly Vector3 RigIdleLocalPos = new Vector3(0.0f, -0.14f, 0.34f);
        private static readonly Vector3 RightArmRestPos = new Vector3(0.24f, -0.08f, 0.08f);
        private static readonly Vector3 LeftArmRestPos = new Vector3(-0.24f, -0.12f, 0.06f);
        private static readonly Vector3 PlungerDrawnPos = new Vector3(0.0f, 0.0f, -0.082f);
        private static readonly Vector3 PlungerPressedPos = new Vector3(0.0f, 0.0f, -0.042f);

        public PlayerViewmodelItem ActiveItem => activeItem;
        public bool IsRigBuilt => rigRoot != null;
        public bool IsActionAnimating => isActionAnimating;
        public bool IsCutscenePlaying => isCutscenePlaying;
        public Transform RigRoot => rigRoot;

        private void Awake()
        {
            activeInstance = this;
            playerController = GetComponent<PlayerController>();
            cachedInteractor = GetComponent<PlayerInteractor>();
            Camera cam = GetComponentInChildren<Camera>();
            if (cam != null)
            {
                cameraTransform = cam.transform;
            }
            BuildViewmodelRigIfPossible();
        }

        private void OnEnable()
        {
            if (activeInstance == null) activeInstance = this;
            if (FloorTransitionManager.Instance != null)
            {
                FloorTransitionManager.Instance.OnProgressChanged += HandleProgressChanged;
            }
            SyncPassiveHeldItemFromProgress();
        }

        private void OnDisable()
        {
            if (FloorTransitionManager.Instance != null)
            {
                FloorTransitionManager.Instance.OnProgressChanged -= HandleProgressChanged;
            }
        }

        private void OnDestroy()
        {
            if (activeInstance == this)
            {
                activeInstance = null;
            }
            if (activeActionCoroutine != null) StopCoroutine(activeActionCoroutine);
            if (activeCutsceneCoroutine != null) StopCoroutine(activeCutsceneCoroutine);

            for (int i = 0; i < runtimeDisposables.Count; i++)
            {
                if (runtimeDisposables[i] != null)
                {
                    Destroy(runtimeDisposables[i]);
                }
            }
            runtimeDisposables.Clear();
        }

        public void EnsureRigAttached()
        {
            if (cameraTransform == null)
            {
                Camera cam = GetComponentInChildren<Camera>();
                if (cam != null) cameraTransform = cam.transform;
            }
            BuildViewmodelRigIfPossible();
            SyncPassiveHeldItemFromProgress();
        }

        private void HandleProgressChanged(RunProgressState _)
        {
            if (!isActionAnimating && !isCutscenePlaying)
            {
                SyncPassiveHeldItemFromProgress();
            }
        }

        /// <summary>
        /// 2차 정전 이후 NC-7 괴사 주사기를 소지 중이면 우측 손 뷰모델을 상시 장비 상태로 동기화합니다.
        /// 평상시 빈손 탐색에서는 시야 방해를 최소화하기 위해 뷰모델을 화면 하단 밖으로 숨깁니다.
        /// </summary>
        public void SyncPassiveHeldItemFromProgress()
        {
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            bool shouldHoldSyringe = ftm != null &&
                                     ftm.Progress.HasNecrosisSyringe &&
                                     !ftm.Progress.IsMonsterDefeated;
            SetActiveItem(shouldHoldSyringe ? PlayerViewmodelItem.NecrosisSyringe : PlayerViewmodelItem.None);
        }

        public void SetActiveItem(PlayerViewmodelItem item)
        {
            activeItem = item;
            if (rigRoot == null) return;

            bool visible = item != PlayerViewmodelItem.None;
            rigRoot.gameObject.SetActive(visible);
            if (rightArmPivot != null) rightArmPivot.gameObject.SetActive(visible);
            if (leftArmPivot != null) leftArmPivot.gameObject.SetActive(item == PlayerViewmodelItem.TwoHandPry);
            if (syringePropRoot != null) syringePropRoot.gameObject.SetActive(item == PlayerViewmodelItem.NecrosisSyringe);
            if (keycardPropRoot != null) keycardPropRoot.gameObject.SetActive(item == PlayerViewmodelItem.SecurityKeycard);
            if (keyPropRoot != null) keyPropRoot.gameObject.SetActive(item == PlayerViewmodelItem.MechanicalKey);

            if (syringePlungerTransform != null && !isCutscenePlaying)
            {
                syringePlungerTransform.localPosition = PlungerDrawnPos;
            }
        }

        private void Update()
        {
            if (rigRoot == null || !rigRoot.gameObject.activeSelf) return;
            if (isActionAnimating || isCutscenePlaying) return;

            float dt = Time.deltaTime;
            float motionScale = ScotomaUserSettings.ReduceMotionSickness ? 0.25f : 1.0f;
            float speedFactor = (playerController != null && playerController.IsSprinting) ? 1.8f : 1.0f;
            swayPhase += dt * (2.2f * speedFactor);

            float swayX = Mathf.Sin(swayPhase) * 0.008f * motionScale;
            float swayY = Mathf.Abs(Mathf.Cos(swayPhase)) * 0.006f * motionScale;

            // 괴사 주사기 보유 상태에서 정면 사각지대 타깃 조준 시 주사기를 살짝 들어 올려 처치 준비 피드백 제공
            float targetReady = 0.0f;
            if (activeItem == PlayerViewmodelItem.NecrosisSyringe)
            {
                if (cachedInteractor == null) cachedInteractor = GetComponent<PlayerInteractor>();
                if (cachedInteractor != null && cachedInteractor.CurrentTarget != null && cachedInteractor.CurrentTarget.CanInteract())
                {
                    targetReady = 1.0f;
                }
            }
            syringeReadyBlend = Mathf.MoveTowards(syringeReadyBlend, targetReady, dt * 5.0f);

            rigRoot.localPosition = RigIdleLocalPos + new Vector3(swayX, -swayY + syringeReadyBlend * 0.045f, syringeReadyBlend * 0.06f);
            if (rightArmPivot != null)
            {
                rightArmPivot.localPosition = RightArmRestPos;
                rightArmPivot.localRotation = Quaternion.Euler(
                    Mathf.Lerp(4.0f, -14.0f, syringeReadyBlend),
                    Mathf.Lerp(-12.0f, -2.0f, syringeReadyBlend),
                    Mathf.Lerp(2.0f, -6.0f, syringeReadyBlend));
            }
        }

        public void PlayKeycardSwipeAnimation()
        {
            EnsureRigAttached();
            if (rigRoot == null || isCutscenePlaying) return;
            RestartActionRoutine(KeycardSwipeRoutine());
        }

        public void PlayKeyUnlockAnimation(bool isBrassRooftopKey)
        {
            EnsureRigAttached();
            if (rigRoot == null || isCutscenePlaying) return;
            if (keyMetalRenderer != null)
            {
                keyMetalRenderer.sharedMaterial = isBrassRooftopKey ? brassKeyMaterial : steelKeyMaterial;
            }
            RestartActionRoutine(KeyUnlockRoutine());
        }

        public void PlayVentBreakAnimation()
        {
            EnsureRigAttached();
            if (rigRoot == null || isCutscenePlaying) return;
            RestartActionRoutine(VentBreakRoutine());
        }

        /// <summary>
        /// 4F 클라이맥스 괴물 정면 사각지대 NC-7 괴사 약물 주사 처치 1인칭 시네마틱 컷신 (G2-08).
        /// </summary>
        public void PlaySyringeInjectCutscene(Transform monsterTransform)
        {
            EnsureRigAttached();
            if (rigRoot == null) return;
            if (activeActionCoroutine != null)
            {
                StopCoroutine(activeActionCoroutine);
                activeActionCoroutine = null;
                isActionAnimating = false;
            }
            if (activeCutsceneCoroutine != null)
            {
                StopCoroutine(activeCutsceneCoroutine);
            }
            activeCutsceneCoroutine = StartCoroutine(SyringeInjectCutsceneRoutine(monsterTransform));
        }

        /// <summary>
        /// 3F 복도 괴물 첫 조우 시 짧은 시네마틱 카메라 시선 유도 연출 (G2-08, 멀미 감소 옵션 준수).
        /// </summary>
        public void PlayFirstEncounterCutscene(Transform monsterTransform)
        {
            if (monsterTransform == null || playerController == null || isCutscenePlaying) return;
            if (activeCutsceneCoroutine != null)
            {
                StopCoroutine(activeCutsceneCoroutine);
            }
            activeCutsceneCoroutine = StartCoroutine(FirstEncounterCutsceneRoutine(monsterTransform));
        }

        private void RestartActionRoutine(IEnumerator routine)
        {
            if (activeActionCoroutine != null)
            {
                StopCoroutine(activeActionCoroutine);
            }
            activeActionCoroutine = StartCoroutine(routine);
        }

        private IEnumerator KeycardSwipeRoutine()
        {
            isActionAnimating = true;
            SetActiveItem(PlayerViewmodelItem.SecurityKeycard);

            const float duration = 0.58f;
            float elapsed = 0.0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float lunge = Mathf.Sin(t * Mathf.PI);
                float swipeY = Mathf.Sin(t * Mathf.PI * 1.35f) * 0.06f;

                rigRoot.localPosition = Vector3.Lerp(RigHiddenLocalPos, RigIdleLocalPos, Mathf.Clamp01(lunge * 1.4f)) +
                                        new Vector3(-0.08f * lunge, swipeY, 0.16f * lunge);
                if (rightArmPivot != null)
                {
                    rightArmPivot.localPosition = RightArmRestPos;
                    rightArmPivot.localRotation = Quaternion.Euler(-18.0f * lunge, -24.0f * lunge, -14.0f * lunge);
                }
                yield return null;
            }

            isActionAnimating = false;
            activeActionCoroutine = null;
            SyncPassiveHeldItemFromProgress();
        }

        private IEnumerator KeyUnlockRoutine()
        {
            isActionAnimating = true;
            SetActiveItem(PlayerViewmodelItem.MechanicalKey);

            const float duration = 0.68f;
            float elapsed = 0.0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float insert = Mathf.Sin(t * Mathf.PI);
                float twist = t > 0.30f && t < 0.78f
                    ? Mathf.Sin(((t - 0.30f) / 0.48f) * Mathf.PI) * 78.0f
                    : 0.0f;

                rigRoot.localPosition = Vector3.Lerp(RigHiddenLocalPos, RigIdleLocalPos, Mathf.Clamp01(insert * 1.5f)) +
                                        new Vector3(-0.06f * insert, 0.04f * insert, 0.15f * insert);
                if (rightArmPivot != null)
                {
                    rightArmPivot.localPosition = RightArmRestPos;
                    rightArmPivot.localRotation = Quaternion.Euler(-10.0f * insert, -14.0f * insert, -twist);
                }
                yield return null;
            }

            isActionAnimating = false;
            activeActionCoroutine = null;
            SyncPassiveHeldItemFromProgress();
        }

        private IEnumerator VentBreakRoutine()
        {
            isActionAnimating = true;
            SetActiveItem(PlayerViewmodelItem.TwoHandPry);

            const float duration = 0.62f;
            float elapsed = 0.0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float thrust = t < 0.45f
                    ? Mathf.SmoothStep(0.0f, 1.0f, t / 0.45f)
                    : Mathf.SmoothStep(1.0f, 0.0f, (t - 0.45f) / 0.55f);

                rigRoot.localPosition = Vector3.Lerp(RigHiddenLocalPos, RigIdleLocalPos, Mathf.Clamp01(thrust * 1.4f)) +
                                        new Vector3(0.0f, 0.08f * thrust, 0.20f * thrust);
                if (rightArmPivot != null)
                {
                    rightArmPivot.localPosition = RightArmRestPos + new Vector3(-0.04f * thrust, 0.04f * thrust, 0.06f * thrust);
                    rightArmPivot.localRotation = Quaternion.Euler(-22.0f * thrust, -10.0f, 8.0f * thrust);
                }
                if (leftArmPivot != null)
                {
                    leftArmPivot.localPosition = LeftArmRestPos + new Vector3(0.04f * thrust, 0.04f * thrust, 0.06f * thrust);
                    leftArmPivot.localRotation = Quaternion.Euler(-22.0f * thrust, 10.0f, -8.0f * thrust);
                }
                yield return null;
            }

            isActionAnimating = false;
            activeActionCoroutine = null;
            SyncPassiveHeldItemFromProgress();
        }

        private IEnumerator SyringeInjectCutsceneRoutine(Transform monsterTransform)
        {
            isCutscenePlaying = true;
            SetActiveItem(PlayerViewmodelItem.NecrosisSyringe);

            bool reducedMotion = ScotomaUserSettings.ReduceMotionSickness;
            if (playerController != null && !reducedMotion)
            {
                playerController.TriggerFirstEncounterZoom(0.90f);
            }

            // Phase 1 (0.00~0.26s): 주사기 치켜들기 & 괴물 정면 조준
            // Phase 2 (0.26~0.54s): 전방 급속 찌르기 + 플런저 완전 압입
            // Phase 3 (0.54~0.92s): 반동 회수 및 숨 고르기
            const float totalDuration = 0.92f;
            float elapsed = 0.0f;
            Quaternion startYaw = playerController != null ? playerController.transform.rotation : Quaternion.identity;

            while (elapsed < totalDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / totalDuration);

                if (monsterTransform != null && playerController != null && t < 0.55f)
                {
                    Vector3 toMonster = monsterTransform.position - playerController.transform.position;
                    toMonster.y = 0.0f;
                    if (toMonster.sqrMagnitude > 0.01f)
                    {
                        Quaternion lookYaw = Quaternion.LookRotation(toMonster.normalized, Vector3.up);
                        float alignRate = reducedMotion ? 0.35f : 0.72f;
                        playerController.transform.rotation = Quaternion.Slerp(startYaw, lookYaw, Mathf.Clamp01(t * 3.0f) * alignRate);
                    }
                }

                Vector3 armOffset;
                Vector3 armEuler;
                float plungerT = 0.0f;

                if (t < 0.28f)
                {
                    float p = t / 0.28f;
                    float e = p * p * (3.0f - 2.0f * p);
                    armOffset = new Vector3(-0.04f * e, 0.10f * e, -0.04f * e);
                    armEuler = new Vector3(-28.0f * e, -16.0f * e, -18.0f * e);
                }
                else if (t < 0.56f)
                {
                    float p = (t - 0.28f) / 0.28f;
                    float e = 1.0f - (1.0f - p) * (1.0f - p);
                    armOffset = Vector3.Lerp(new Vector3(-0.04f, 0.10f, -0.04f), new Vector3(-0.14f, 0.03f, 0.24f), e);
                    armEuler = Vector3.Lerp(new Vector3(-28.0f, -16.0f, -18.0f), new Vector3(-8.0f, -26.0f, -6.0f), e);
                    plungerT = e;
                }
                else
                {
                    float p = (t - 0.56f) / 0.36f;
                    float e = p * p * (3.0f - 2.0f * p);
                    armOffset = Vector3.Lerp(new Vector3(-0.14f, 0.03f, 0.24f), new Vector3(0.0f, -0.24f, -0.04f), e);
                    armEuler = Vector3.Lerp(new Vector3(-8.0f, -26.0f, -6.0f), new Vector3(18.0f, -8.0f, 4.0f), e);
                    plungerT = 1.0f;
                }

                rigRoot.localPosition = RigIdleLocalPos + armOffset;
                if (rightArmPivot != null)
                {
                    rightArmPivot.localPosition = RightArmRestPos;
                    rightArmPivot.localRotation = Quaternion.Euler(armEuler);
                }
                if (syringePlungerTransform != null)
                {
                    syringePlungerTransform.localPosition = Vector3.Lerp(PlungerDrawnPos, PlungerPressedPos, plungerT);
                }

                yield return null;
            }

            isCutscenePlaying = false;
            activeCutsceneCoroutine = null;
            SyncPassiveHeldItemFromProgress();
        }

        private IEnumerator FirstEncounterCutsceneRoutine(Transform monsterTransform)
        {
            isCutscenePlaying = true;
            bool reducedMotion = ScotomaUserSettings.ReduceMotionSickness;
            const float duration = 0.85f;
            float elapsed = 0.0f;

            while (elapsed < duration && monsterTransform != null && playerController != null)
            {
                elapsed += Time.unscaledDeltaTime;
                Vector3 toMonster = monsterTransform.position - playerController.transform.position;
                toMonster.y = 0.0f;
                if (toMonster.sqrMagnitude > 0.25f)
                {
                    Quaternion targetYaw = Quaternion.LookRotation(toMonster.normalized, Vector3.up);
                    float speed = reducedMotion ? 1.8f : 4.2f;
                    playerController.transform.rotation = Quaternion.Slerp(
                        playerController.transform.rotation,
                        targetYaw,
                        Time.unscaledDeltaTime * speed);
                }
                yield return null;
            }

            isCutscenePlaying = false;
            activeCutsceneCoroutine = null;
        }

        private void BuildViewmodelRigIfPossible()
        {
            if (rigRoot != null || cameraTransform == null) return;

            GameObject rootObj = new GameObject("Runtime_FirstPerson_ViewmodelRig");
            rootObj.transform.SetParent(cameraTransform, false);
            rootObj.transform.localPosition = RigIdleLocalPos;
            rootObj.transform.localRotation = Quaternion.identity;
            rigRoot = rootObj.transform;

            int viewmodelLayer = LayerMask.NameToLayer("Viewmodel");
            int targetLayer = viewmodelLayer >= 0 ? viewmodelLayer : gameObject.layer;

            Material sleeveMat = CreateVmMaterial("VM_M_ClinicalSleeve", new Color(0.16f, 0.19f, 0.21f), 0.05f, 0.18f, Color.black);
            Material gloveMat = CreateVmMaterial("VM_M_NitrileGlove", new Color(0.24f, 0.36f, 0.38f), 0.08f, 0.42f, Color.black);
            Material glassMat = CreateVmMaterial("VM_M_SyringeGlass", new Color(0.76f, 0.84f, 0.82f), 0.10f, 0.88f, Color.black);
            Material serumMat = CreateVmMaterial("VM_M_NC7Serum", new Color(0.14f, 0.56f, 0.34f), 0.05f, 0.70f, new Color(0.06f, 0.28f, 0.15f));
            Material steelMat = CreateVmMaterial("VM_M_Steel", new Color(0.72f, 0.76f, 0.78f), 0.88f, 0.72f, Color.black);
            Material rubberMat = CreateVmMaterial("VM_M_Rubber", new Color(0.10f, 0.11f, 0.12f), 0.05f, 0.22f, Color.black);
            Material cardMat = CreateVmMaterial("VM_M_SecurityCard", new Color(0.84f, 0.86f, 0.84f), 0.08f, 0.52f, Color.black);
            Material cardStripeMat = CreateVmMaterial("VM_M_CardStripe", new Color(0.16f, 0.46f, 0.52f), 0.12f, 0.48f, new Color(0.03f, 0.10f, 0.12f));
            steelKeyMaterial = CreateVmMaterial("VM_M_SteelKey", new Color(0.60f, 0.63f, 0.66f), 0.86f, 0.54f, Color.black);
            brassKeyMaterial = CreateVmMaterial("VM_M_BrassKey", new Color(0.74f, 0.60f, 0.28f), 0.86f, 0.58f, Color.black);

            // Right Arm & Hand
            rightArmPivot = BuildGlovedArm(rigRoot, "RightArm_Pivot", RightArmRestPos, 1.0f, sleeveMat, gloveMat, targetLayer);
            // Left Arm & Hand (2-hand vent pry)
            leftArmPivot = BuildGlovedArm(rigRoot, "LeftArm_Pivot", LeftArmRestPos, -1.0f, sleeveMat, gloveMat, targetLayer);

            // Held Prop 1: Clinical NC-7 Necrosis Syringe
            GameObject syrObj = new GameObject("VM_Prop_NecrosisSyringe");
            syrObj.transform.SetParent(rightArmPivot, false);
            syrObj.transform.localPosition = new Vector3(-0.02f, 0.04f, 0.17f);
            syrObj.transform.localRotation = Quaternion.Euler(8.0f, -8.0f, 0.0f);
            syringePropRoot = syrObj.transform;

            Quaternion alongZ = Quaternion.Euler(90.0f, 0.0f, 0.0f);
            AddVmPart(syringePropRoot, PrimitiveType.Cylinder, "Barrel", new Vector3(0.0f, 0.0f, 0.0f), new Vector3(0.024f, 0.062f, 0.024f), alongZ, glassMat, targetLayer);
            AddVmPart(syringePropRoot, PrimitiveType.Cylinder, "Serum", new Vector3(0.0f, 0.0f, 0.012f), new Vector3(0.017f, 0.042f, 0.017f), alongZ, serumMat, targetLayer);
            AddVmPart(syringePropRoot, PrimitiveType.Cylinder, "Stopper", new Vector3(0.0f, 0.0f, -0.028f), new Vector3(0.019f, 0.008f, 0.019f), alongZ, rubberMat, targetLayer);
            AddVmPart(syringePropRoot, PrimitiveType.Cube, "Flange", new Vector3(0.0f, 0.0f, -0.060f), new Vector3(0.040f, 0.032f, 0.006f), Quaternion.identity, steelMat, targetLayer);
            GameObject plungerRoot = new GameObject("Plunger_Pivot");
            plungerRoot.transform.SetParent(syringePropRoot, false);
            plungerRoot.transform.localPosition = PlungerDrawnPos;
            syringePlungerTransform = plungerRoot.transform;
            AddVmPart(syringePlungerTransform, PrimitiveType.Cylinder, "PlungerRod", new Vector3(0.0f, 0.0f, 0.0f), new Vector3(0.008f, 0.026f, 0.008f), alongZ, steelMat, targetLayer);
            AddVmPart(syringePlungerTransform, PrimitiveType.Cylinder, "ThumbCap", new Vector3(0.0f, 0.0f, -0.026f), new Vector3(0.024f, 0.004f, 0.024f), alongZ, steelMat, targetLayer);
            AddVmPart(syringePropRoot, PrimitiveType.Cylinder, "Hub", new Vector3(0.0f, 0.0f, 0.068f), new Vector3(0.013f, 0.010f, 0.013f), alongZ, steelMat, targetLayer);
            AddVmPart(syringePropRoot, PrimitiveType.Cylinder, "Needle", new Vector3(0.0f, 0.0f, 0.104f), new Vector3(0.003f, 0.028f, 0.003f), alongZ, steelMat, targetLayer);

            // Held Prop 2: Security Keycard
            GameObject cardObj = new GameObject("VM_Prop_SecurityKeycard");
            cardObj.transform.SetParent(rightArmPivot, false);
            cardObj.transform.localPosition = new Vector3(-0.02f, 0.04f, 0.19f);
            cardObj.transform.localRotation = Quaternion.Euler(14.0f, -12.0f, 8.0f);
            keycardPropRoot = cardObj.transform;
            AddVmPart(keycardPropRoot, PrimitiveType.Cube, "CardBody", Vector3.zero, new Vector3(0.092f, 0.060f, 0.004f), Quaternion.identity, cardMat, targetLayer);
            AddVmPart(keycardPropRoot, PrimitiveType.Cube, "CardStripe", new Vector3(0.0f, 0.018f, 0.0025f), new Vector3(0.090f, 0.014f, 0.002f), Quaternion.identity, cardStripeMat, targetLayer);

            // Held Prop 3: Physical Key
            GameObject keyObj = new GameObject("VM_Prop_MechanicalKey");
            keyObj.transform.SetParent(rightArmPivot, false);
            keyObj.transform.localPosition = new Vector3(-0.01f, 0.03f, 0.19f);
            keyObj.transform.localRotation = Quaternion.Euler(0.0f, 0.0f, 0.0f);
            keyPropRoot = keyObj.transform;
            GameObject bow = AddVmPart(keyPropRoot, PrimitiveType.Cylinder, "KeyBow", new Vector3(0.0f, 0.0f, -0.020f), new Vector3(0.032f, 0.004f, 0.032f), Quaternion.Euler(0.0f, 0.0f, 90.0f), steelKeyMaterial, targetLayer);
            GameObject shaft = AddVmPart(keyPropRoot, PrimitiveType.Cube, "KeyShaft", new Vector3(0.0f, 0.0f, 0.028f), new Vector3(0.006f, 0.009f, 0.068f), Quaternion.identity, steelKeyMaterial, targetLayer);
            AddVmPart(keyPropRoot, PrimitiveType.Cube, "KeyTeeth", new Vector3(0.0f, -0.009f, 0.044f), new Vector3(0.005f, 0.012f, 0.024f), Quaternion.identity, steelKeyMaterial, targetLayer);
            keyMetalRenderer = shaft != null ? shaft.GetComponent<Renderer>() : (bow != null ? bow.GetComponent<Renderer>() : null);

            SetActiveItem(PlayerViewmodelItem.None);
        }

        private Transform BuildGlovedArm(Transform parent, string name, Vector3 localPos, float sideSign, Material sleeveMat, Material gloveMat, int layer)
        {
            GameObject pivot = new GameObject(name);
            pivot.transform.SetParent(parent, false);
            pivot.transform.localPosition = localPos;
            pivot.layer = layer;

            // Forearm sleeve
            AddVmPart(pivot.transform, PrimitiveType.Cylinder, "Forearm_Sleeve", new Vector3(0.02f * sideSign, -0.06f, -0.10f), new Vector3(0.072f, 0.16f, 0.072f), Quaternion.Euler(78.0f, -8.0f * sideSign, 0.0f), sleeveMat, layer);
            // Wrist cuff
            AddVmPart(pivot.transform, PrimitiveType.Cylinder, "Wrist_Cuff", new Vector3(0.005f * sideSign, -0.01f, 0.045f), new Vector3(0.060f, 0.028f, 0.056f), Quaternion.Euler(82.0f, 0.0f, 0.0f), gloveMat, layer);
            // Gloved palm
            AddVmPart(pivot.transform, PrimitiveType.Cube, "Gloved_Palm", new Vector3(0.0f, 0.01f, 0.11f), new Vector3(0.064f, 0.036f, 0.088f), Quaternion.Euler(8.0f, 0.0f, 0.0f), gloveMat, layer);
            // Curled fingers & thumb
            AddVmPart(pivot.transform, PrimitiveType.Cube, "Gloved_Fingers", new Vector3(0.0f, 0.022f, 0.165f), new Vector3(0.058f, 0.030f, 0.048f), Quaternion.Euler(-22.0f, 0.0f, 0.0f), gloveMat, layer);
            AddVmPart(pivot.transform, PrimitiveType.Cube, "Gloved_Thumb", new Vector3(-0.036f * sideSign, 0.028f, 0.125f), new Vector3(0.022f, 0.022f, 0.054f), Quaternion.Euler(12.0f, 24.0f * sideSign, 0.0f), gloveMat, layer);

            return pivot.transform;
        }

        private Material CreateVmMaterial(string matName, Color baseColor, float metallic, float smoothness, Color emission)
        {
            bool useEmission = emission.maxColorComponent > 0.001f;
            Material mat = ScotomaShaderRegistry.CreateLitMaterialInstance(matName, useEmission);
            mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (useEmission)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
            runtimeDisposables.Add(mat);
            return mat;
        }

        private static GameObject AddVmPart(Transform parent, PrimitiveType primitive, string name, Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat, int layer)
        {
            GameObject go = GameObject.CreatePrimitive(primitive);
            go.name = name;
            go.layer = layer;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);

            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            if (go.TryGetComponent<Renderer>(out Renderer r))
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return go;
        }
    }
}

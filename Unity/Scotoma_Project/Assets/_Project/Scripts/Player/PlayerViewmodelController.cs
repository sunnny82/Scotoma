using System.Collections;
using UnityEngine;
using Scotoma.Core;

namespace Scotoma.Player
{
    /// <summary>
    /// 1인칭 액션/연출에 대응하는 현재 장비·상호작용 상태 (G2-08).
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
    /// 1인칭 주요 액션 및 시네마틱 컷신(4F 주사 처치, 3F 첫 조우 시선 컷신, 키카드 인증, 열쇠 해금, 환풍구 파손)을
    /// 제어하는 컨트롤러 (G2-08).
    /// 임시 프로토타입 느낌을 주던 절차적 프리미티브 손/팔 메쉬는 제거하였으며,
    /// 향후 정식 1인칭 손 프리팹(customViewmodelPrefab)이 할당된 경우에만 시각 모델을 표시합니다.
    /// </summary>
    public sealed class PlayerViewmodelController : MonoBehaviour
    {
        private static PlayerViewmodelController activeInstance;
        public static PlayerViewmodelController ActiveInstance => activeInstance;

        [Header("Optional High-Quality Viewmodel Prefab")]
        [SerializeField] private GameObject customViewmodelPrefab;

        private PlayerController playerController;
        private Transform cameraTransform;
        private Transform rigRoot;
        private GameObject instantiatedCustomVisual;

        private PlayerViewmodelItem activeItem = PlayerViewmodelItem.None;
        private bool isActionAnimating = false;
        private bool isCutscenePlaying = false;
        private Coroutine activeActionCoroutine;
        private Coroutine activeCutsceneCoroutine;

        private static readonly Vector3 RigAnchorLocalPos = new Vector3(0.0f, -0.14f, 0.34f);

        public PlayerViewmodelItem ActiveItem => activeItem;
        public bool IsRigBuilt => rigRoot != null;
        public bool HasVisibleHandMesh => instantiatedCustomVisual != null && instantiatedCustomVisual.activeInHierarchy;
        public bool IsActionAnimating => isActionAnimating;
        public bool IsCutscenePlaying => isCutscenePlaying;
        public Transform RigRoot => rigRoot;

        private void Awake()
        {
            activeInstance = this;
            playerController = GetComponent<PlayerController>();
            Camera cam = GetComponentInChildren<Camera>();
            if (cam != null)
            {
                cameraTransform = cam.transform;
            }
            BuildViewmodelAnchorIfPossible();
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
            if (instantiatedCustomVisual != null)
            {
                Destroy(instantiatedCustomVisual);
                instantiatedCustomVisual = null;
            }
        }

        public void EnsureRigAttached()
        {
            if (cameraTransform == null)
            {
                Camera cam = GetComponentInChildren<Camera>();
                if (cam != null) cameraTransform = cam.transform;
            }
            BuildViewmodelAnchorIfPossible();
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
        /// 2차 정전 이후 NC-7 괴사 주사기 소지 여부를 상태에 동기화합니다.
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

            bool hasCustomVisual = instantiatedCustomVisual != null;
            bool visible = hasCustomVisual && item != PlayerViewmodelItem.None;
            if (instantiatedCustomVisual != null)
            {
                instantiatedCustomVisual.SetActive(visible);
            }
        }

        public void PlayKeycardSwipeAnimation()
        {
            EnsureRigAttached();
            if (rigRoot == null || isCutscenePlaying) return;
            RestartActionRoutine(SimpleActionWindowRoutine(PlayerViewmodelItem.SecurityKeycard, 0.36f, 0.0f));
        }

        public void PlayKeyUnlockAnimation(bool isBrassRooftopKey)
        {
            EnsureRigAttached();
            if (rigRoot == null || isCutscenePlaying) return;
            RestartActionRoutine(SimpleActionWindowRoutine(PlayerViewmodelItem.MechanicalKey, 0.42f, 0.0f));
        }

        public void PlayVentBreakAnimation()
        {
            EnsureRigAttached();
            if (rigRoot == null || isCutscenePlaying) return;
            RestartActionRoutine(SimpleActionWindowRoutine(PlayerViewmodelItem.TwoHandPry, 0.48f, 0.32f));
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

        private IEnumerator SimpleActionWindowRoutine(PlayerViewmodelItem item, float duration, float zoomDuration)
        {
            isActionAnimating = true;
            SetActiveItem(item);

            if (zoomDuration > 0.01f && playerController != null && !ScotomaUserSettings.ReduceMotionSickness)
            {
                playerController.TriggerFirstEncounterZoom(zoomDuration);
            }

            float elapsed = 0.0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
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

            const float totalDuration = 0.85f;
            float elapsed = 0.0f;
            bool acquiredForcedLook = false;
            if (playerController != null && !playerController.IsForcedLookActive)
            {
                playerController.BeginForcedLook();
                acquiredForcedLook = true;
            }

            try
            {
                while (elapsed < totalDuration)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.Clamp01(elapsed / totalDuration);

                    if (monsterTransform != null && playerController != null && t < 0.55f)
                    {
                        Vector3 toMonster = monsterTransform.position - playerController.transform.position;
                        toMonster.y = 0.0f;
                        if (toMonster.sqrMagnitude > 0.01f)
                        {
                            Quaternion lookYaw = Quaternion.LookRotation(toMonster.normalized, Vector3.up);
                            float alignRate = reducedMotion ? 4.5f : 9.0f;
                            playerController.transform.rotation = Quaternion.Slerp(
                                playerController.transform.rotation,
                                lookYaw,
                                Time.deltaTime * alignRate);
                        }
                    }

                    yield return null;
                }
            }
            finally
            {
                if (acquiredForcedLook && playerController != null)
                {
                    playerController.EndForcedLook();
                }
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
                elapsed += Time.deltaTime;
                Vector3 toMonster = monsterTransform.position - playerController.transform.position;
                toMonster.y = 0.0f;
                if (toMonster.sqrMagnitude > 0.25f)
                {
                    Quaternion targetYaw = Quaternion.LookRotation(toMonster.normalized, Vector3.up);
                    float speed = reducedMotion ? 1.8f : 4.2f;
                    playerController.transform.rotation = Quaternion.Slerp(
                        playerController.transform.rotation,
                        targetYaw,
                        Time.deltaTime * speed);
                }
                yield return null;
            }

            isCutscenePlaying = false;
            activeCutsceneCoroutine = null;
        }

        private void BuildViewmodelAnchorIfPossible()
        {
            if (rigRoot != null || cameraTransform == null) return;

            GameObject rootObj = new GameObject("Runtime_FirstPerson_ViewmodelRig");
            rootObj.transform.SetParent(cameraTransform, false);
            rootObj.transform.localPosition = RigAnchorLocalPos;
            rootObj.transform.localRotation = Quaternion.identity;
            rigRoot = rootObj.transform;

            if (customViewmodelPrefab != null)
            {
                instantiatedCustomVisual = Instantiate(customViewmodelPrefab, rigRoot, false);
                instantiatedCustomVisual.name = "Custom_Viewmodel_Visual";
                int viewmodelLayer = LayerMask.NameToLayer("Viewmodel");
                if (viewmodelLayer >= 0)
                {
                    SetLayerRecursively(instantiatedCustomVisual.transform, viewmodelLayer);
                }
                instantiatedCustomVisual.SetActive(false);
            }

            SetActiveItem(PlayerViewmodelItem.None);
        }

        private static void SetLayerRecursively(Transform target, int layer)
        {
            target.gameObject.layer = layer;
            for (int i = 0; i < target.childCount; i++)
            {
                SetLayerRecursively(target.GetChild(i), layer);
            }
        }
    }
}

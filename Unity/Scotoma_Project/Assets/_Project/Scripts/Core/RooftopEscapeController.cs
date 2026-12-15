using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Scotoma.Audio;
using Scotoma.Gaze;
using Scotoma.Interaction;
using Scotoma.Player;
using Scotoma.UI;

namespace Scotoma.Core
{
    /// <summary>
    /// 옥상 헬기장(Rooftop_Helipad.unity) 최종 탈출 시퀀스, 구조 헬기 로터·서치라이트·항공 장애등 연출 및
    /// 헬기 탑승 이륙 엔딩(G1-01)을 제어하는 전용 시나리오 컨트롤러입니다.
    /// </summary>
    public sealed class RooftopEscapeController : MonoBehaviour, IInteractable, ILockedInteractableFeedback
    {
        private static RooftopEscapeController instance;
        public static RooftopEscapeController Instance => instance;

        [Header("Scene Anchors (Auto-Resolved If Unassigned)")]
        [SerializeField] private Transform stairwellArrivalMarker;
        [SerializeField] private Transform helicopterRoot;
        [SerializeField] private Transform mainRotorPivot;
        [SerializeField] private Transform tailRotorPivot;
        [SerializeField] private Transform cabinCameraAnchor;
        [SerializeField] private Light searchlight;
        [SerializeField] private Light[] helipadBeaconLights;

        [Header("Escape Finale Tuning")]
        [SerializeField] private float idleMainRotorRpm = 420.0f;
        [SerializeField] private float takeoffMainRotorRpm = 920.0f;
        [SerializeField] private float takeoffDurationSeconds = 3.4f;

        private PlayerController player;
        private Camera playerCamera;
        private bool isEscapeSequenceRunning = false;
        private bool hasCompletedEscape = false;
        private float currentRotorRpm;
        private Vector3 initialHeliPosition;
        private float initialHeliYaw;
        private float searchlightBaseYaw;
        private Coroutine escapeCoroutine;

        public static bool IsEscapeSequenceRunning => instance != null && instance.isEscapeSequenceRunning;

        // IInteractable 구현: 헬기장 탈출 구역(Rooftop_Helipad_Escape)
        public float HoldDuration => 0.0f;

        public string GetInteractPrompt()
        {
            if (isEscapeSequenceRunning || hasCompletedEscape) return string.Empty;
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            if (ftm != null && !ftm.Progress.HasRooftopEscapeKey)
            {
                return "옥상 탈출 열쇠가 필요합니다";
            }
            return "[E] 구조 헬기 탑승";
        }

        public bool CanInteract()
        {
            if (isEscapeSequenceRunning || hasCompletedEscape) return false;
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            return ftm == null || ftm.Progress.HasRooftopEscapeKey;
        }

        public void OnInteractComplete()
        {
            if (isEscapeSequenceRunning || hasCompletedEscape) return;

            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            if (ftm != null && !ftm.Progress.HasRooftopEscapeKey)
            {
                OnLockedInteractAttempt();
                return;
            }

            if (escapeCoroutine != null)
            {
                StopCoroutine(escapeCoroutine);
            }
            escapeCoroutine = StartCoroutine(PlayHelicopterEscapeFinaleRoutine());
        }

        public void OnLockedInteractAttempt()
        {
            FloorTransitionManager.Instance?.RecordCheckedLockedRooftopDoor();
            ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.TerminalDenied, 0.85f);
            HUDController.Instance?.ShowMonologue("문이 안 열려... 여기까지 왔는데.", 3.6f);
        }

        public void ResetInteractable()
        {
            isEscapeSequenceRunning = false;
            hasCompletedEscape = false;
            currentRotorRpm = idleMainRotorRpm;
            if (helicopterRoot != null)
            {
                helicopterRoot.position = initialHeliPosition;
            }
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            currentRotorRpm = idleMainRotorRpm;
        }

        private void Start()
        {
            ResolveSceneReferences();
            InitializePlayerAndStoryState();
        }

        private void OnDestroy()
        {
            if (escapeCoroutine != null)
            {
                StopCoroutine(escapeCoroutine);
                escapeCoroutine = null;
            }
            if (instance == this)
            {
                instance = null;
            }
            ScotomaAudioManager.Instance?.SetRooftopAmbienceActive(false);
        }

        private void ResolveSceneReferences()
        {
            if (stairwellArrivalMarker == null)
            {
                GameObject m = FloorSceneMarkerRegistry.ResolveObject("Stairwell_Arrival");
                if (m != null) stairwellArrivalMarker = m.transform;
            }
            if (helicopterRoot == null)
            {
                GameObject h = FloorSceneMarkerRegistry.ResolveObject("Rescue_Helicopter");
                if (h != null) helicopterRoot = h.transform;
            }
            if (helicopterRoot != null)
            {
                initialHeliPosition = helicopterRoot.position;
                initialHeliYaw = helicopterRoot.eulerAngles.y;
                if (mainRotorPivot == null) mainRotorPivot = helicopterRoot.Find("MainRotor_Pivot");
                if (tailRotorPivot == null) tailRotorPivot = helicopterRoot.Find("TailRotor_Pivot");
                if (searchlight == null)
                {
                    Transform sl = helicopterRoot.Find("Heli_Searchlight");
                    if (sl != null) searchlight = sl.GetComponent<Light>();
                }
            }

            if (searchlight != null)
            {
                searchlightBaseYaw = searchlight.transform.localEulerAngles.y;
            }

            if (helipadBeaconLights == null || helipadBeaconLights.Length == 0)
            {
                Light[] allLights = FindObjectsByType<Light>(FindObjectsInactive.Exclude);
                List<Light> beacons = new List<Light>(12);
                for (int i = 0; i < allLights.Length; i++)
                {
                    if (allLights[i] != null && allLights[i].name.StartsWith("Helipad_Beacon_"))
                    {
                        beacons.Add(allLights[i]);
                    }
                }
                helipadBeaconLights = beacons.ToArray();
            }
        }

        private void InitializePlayerAndStoryState()
        {
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            if (ftm != null && ftm.CurrentFloor != FacilityFloor.RooftopHelipad)
            {
                ftm.SyncCurrentFloorFromDirectSceneLaunch(FacilityFloor.RooftopHelipad);
            }

            player = FindAnyObjectByType<PlayerController>();
            if (player != null)
            {
                playerCamera = player.GetComponentInChildren<Camera>();
                if (player.GetComponent<PlayerInteractor>() == null)
                {
                    player.gameObject.AddComponent<PlayerInteractor>();
                }
                GazeDetector gd = player.GetComponentInChildren<GazeDetector>();
                if (gd != null)
                {
                    gd.PlayerCamera = playerCamera;
                    player.GazeDetector = gd;
                }

                if (stairwellArrivalMarker != null)
                {
                    CharacterController cc = player.GetComponent<CharacterController>();
                    if (cc != null) cc.enabled = false;
                    player.transform.position = stairwellArrivalMarker.position;
                    player.transform.rotation = stairwellArrivalMarker.rotation;
                    player.SetLookPitch(0.0f);
                    player.ResetVerticalVelocity();
                    if (cc != null) cc.enabled = true;
                    Physics.SyncTransforms();
                }

                player.SetMutationStageByFloor(5, false);
                player.CanMove = true;
            }

            HUDController.EnsureRuntimeReticleForActiveScene();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            if (ScotomaAudioManager.Instance != null)
            {
                ScotomaAudioManager.Instance.SetRooftopAmbienceActive(true);
            }

            HUDController.Instance?.ShowMonologue(
                "차가운 밤바람... 살아있어. 로터 소리가 들려!",
                4.2f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            // 헬기 메인/테일 로터 회전
            if (mainRotorPivot != null)
            {
                mainRotorPivot.Rotate(0.0f, currentRotorRpm * 6.0f * dt, 0.0f, Space.Self);
            }
            if (tailRotorPivot != null)
            {
                tailRotorPivot.Rotate(currentRotorRpm * 11.0f * dt, 0.0f, 0.0f, Space.Self);
            }

            // 서치라이트 부드러운 좌우 스캔
            if (searchlight != null && !isEscapeSequenceRunning)
            {
                float sweep = Mathf.Sin(Time.time * 0.65f) * 26.0f;
                Vector3 e = searchlight.transform.localEulerAngles;
                searchlight.transform.localEulerAngles = new Vector3(e.x, searchlightBaseYaw + sweep, e.z);
            }

            // 헬기장 외곽 항공 장애등 순차 펄스
            if (helipadBeaconLights != null)
            {
                float t = Time.time * 2.8f;
                for (int i = 0; i < helipadBeaconLights.Length; i++)
                {
                    Light b = helipadBeaconLights[i];
                    if (b == null) continue;
                    float wave = 0.5f + 0.5f * Mathf.Sin(t - i * 0.65f);
                    b.intensity = Mathf.Lerp(0.35f, 2.8f, wave * wave);
                }
            }
        }

        private IEnumerator PlayHelicopterEscapeFinaleRoutine()
        {
            isEscapeSequenceRunning = true;
            HUDController.Instance?.ClearMonologue();
            HUDController.Instance?.ShowMonologue("이제... 끝났어.", 3.6f);

            if (player != null)
            {
                player.CanMove = false;
            }

            ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.HeliTakeoff, 0.96f, 0.98f, 1.02f);

            Vector3 camStartPos = playerCamera != null ? playerCamera.transform.position : Vector3.zero;
            Quaternion camStartRot = playerCamera != null ? playerCamera.transform.rotation : Quaternion.identity;
            Vector3 heliStart = helicopterRoot != null ? helicopterRoot.position : Vector3.zero;

            float elapsed = 0.0f;
            bool fadeStarted = false;
            FloorTransitionManager ftm = FloorTransitionManager.Instance;
            bool useCabinCamera = playerCamera != null && cabinCameraAnchor != null;
            if (useCabinCamera)
            {
                if (ftm != null) yield return ftm.PlayExternalFade(0.0f, 1.0f, 0.28f);
                playerCamera.transform.SetPositionAndRotation(cabinCameraAnchor.position, cabinCameraAnchor.rotation);
                if (ftm != null) StartCoroutine(ftm.PlayExternalFade(1.0f, 0.0f, 0.35f));
            }

            while (elapsed < takeoffDurationSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(elapsed / takeoffDurationSeconds);
                float liftEase = p * p * (3.0f - 2.0f * p);

                currentRotorRpm = Mathf.Lerp(idleMainRotorRpm, takeoffMainRotorRpm, p);

                if (helicopterRoot != null)
                {
                    float liftY = liftEase * 14.0f;
                    float driftZ = liftEase * 6.0f;
                    float pitchTilt = Mathf.Sin(p * Mathf.PI) * 7.0f;
                    helicopterRoot.position = heliStart + new Vector3(0.0f, liftY, driftZ);
                    helicopterRoot.rotation = Quaternion.Euler(pitchTilt, initialHeliYaw, 0.0f);
                }

                if (useCabinCamera)
                {
                    playerCamera.transform.SetPositionAndRotation(cabinCameraAnchor.position, cabinCameraAnchor.rotation);
                }
                else if (playerCamera != null && helicopterRoot != null)
                {
                    Vector3 seatPos = helicopterRoot.position + new Vector3(0.0f, 1.55f, -0.4f);
                    playerCamera.transform.position = Vector3.Lerp(camStartPos, seatPos, Mathf.Min(1.0f, p * 2.2f));
                    Quaternion lookBack = Quaternion.LookRotation((new Vector3(0.0f, 0.5f, -10.0f) - playerCamera.transform.position).normalized, Vector3.up);
                    playerCamera.transform.rotation = Quaternion.Slerp(camStartRot, lookBack, liftEase * 0.85f);
                }

                if (!fadeStarted && p >= 0.62f && ftm != null)
                {
                    fadeStarted = true;
                    StartCoroutine(ftm.PlayExternalFade(0.0f, 1.0f, 1.25f));
                }

                yield return null;
            }

            hasCompletedEscape = true;
            ScotomaAudioManager.Instance?.SetRooftopAmbienceActive(false);

            PauseAndOptionsUI pauseUi = PauseAndOptionsUI.EnsureInstance();
            if (ftm != null)
            {
                ftm.TryOpenRooftopHelipadDoor();
            }
            if (pauseUi != null && !PauseAndOptionsUI.IsOpen)
            {
                pauseUi.ShowEndingCredits();
            }

            isEscapeSequenceRunning = false;
            escapeCoroutine = null;
        }
    }
}

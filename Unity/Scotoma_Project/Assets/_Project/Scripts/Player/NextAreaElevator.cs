using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.UI;

namespace Scotoma.Player
{
    /// <summary>Lobby door control and a departure hook; supports power and 1F keycard verification.</summary>
    public sealed class NextAreaElevator : MonoBehaviour
    {
        [SerializeField] private Transform leftDoor, rightDoor, callButton, cabinCenter;
        [SerializeField] private PlayerController actor;
        [SerializeField] private string nextAreaId = "";
        [SerializeField] private UnityEvent departureRequested = new UnityEvent();
        [SerializeField] private float openingDistance = .84f;
        [SerializeField] private float openingSeconds = 1.1f;
        [SerializeField] private Light cabinLight;
        [SerializeField] private Renderer cabinCeilingPanel;

        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private MaterialPropertyBlock cabinLightProperties;
        private float originalCabinLightIntensity;
        private float lastCabinLightLevel = -1.0f;

        private Vector3 leftClosed, rightClosed;
        private float opening;
        private double? scheduledCloseAt;
        private bool targetOpen, initialized, departureQueuedWhileOpening;
        private Camera actorCamera;
        private Func<bool> accessValidator;
        private Action<bool> accessFeedbackCallback;
        private readonly RaycastHit[] callButtonOcclusionHits = new RaycastHit[8];

        public event Action OnElevatorDeparted;

        public bool IsOpen => opening >= .999f;
        public bool IsOpeningOrOpen => targetOpen && opening > .001f;
        public bool IsMoving => targetOpen ? !IsOpen : opening > .001f;
        public bool IsPlayerInsideCabin => IsInsideCabin();
        public bool HasDestination => !string.IsNullOrWhiteSpace(nextAreaId);
        public string NextAreaId
        {
            get => nextAreaId;
            set => nextAreaId = value;
        }
        public Transform CallButton => callButton;
        public Transform CabinCenter => cabinCenter;
        internal Vector3 DoorwayFloor => (leftClosed + rightClosed) * 0.5f;
        internal float DoorOpenFraction => opening;

        internal bool TryGetCabinBounds(out Bounds bounds)
        {
            bounds = default;
            if (cabinCenter == null) return false;
            if (!initialized && (leftDoor == null || rightDoor == null)) return false;

            Vector3 center = cabinCenter.position;
            Vector3 doorway = initialized ? DoorwayFloor : (leftDoor.position + rightDoor.position) * 0.5f;
            float dx = Mathf.Abs(doorway.x - center.x);
            float dz = Mathf.Abs(doorway.z - center.z);
            float sizeX = dx >= dz ? Mathf.Max(2.5f, 2f * dx + 0.40f) : 2.5f;
            float sizeZ = dz > dx ? Mathf.Max(2.5f, 2f * dz + 0.40f) : 2.5f;
            bounds = new Bounds(center + Vector3.up, new Vector3(sizeX, 2.8f, sizeZ));
            return true;
        }

        public void Configure(Transform left, Transform right, Transform button, Transform cabin, PlayerController player)
        {
            leftDoor = left;
            rightDoor = right;
            callButton = button;
            cabinCenter = cabin;
            actor = player;
        }

        /// <summary>
        /// 런타임 전력 및 키카드 인증 조건 콜백을 연결합니다 (원본 씬 수정 없이 전력/키카드 제어 연동).
        /// </summary>
        public void BindAccessControl(Func<bool> validator, Action<bool> feedbackCallback = null)
        {
            accessValidator = validator;
            accessFeedbackCallback = feedbackCallback;
        }

        public void ForceCloseDoors()
        {
            if (!initialized) return;
            CancelScheduledClose();
            targetOpen = false;
        }

        // The shot and the doors share a game-time deadline even if a frame straddles the start.
        internal void ScheduleClose(double startTime) => scheduledCloseAt = startTime;

        internal void CancelScheduledClose() => scheduledCloseAt = null;

        public void SyncCabinLightVisual()
        {
            if (cabinLight == null || cabinCeilingPanel == null) return;

            Material material = cabinCeilingPanel.sharedMaterial;
            if (material == null || !material.HasProperty(EmissionColor)) return;

            float level = cabinLight.enabled && originalCabinLightIntensity > 0.0f
                ? Mathf.Clamp01(cabinLight.intensity / originalCabinLightIntensity)
                : 0.0f;
            if (Mathf.Approximately(lastCabinLightLevel, level)) return;

            cabinLightProperties ??= new MaterialPropertyBlock();
            cabinCeilingPanel.GetPropertyBlock(cabinLightProperties);
            cabinLightProperties.SetColor(EmissionColor, material.GetColor(EmissionColor) * level);
            cabinCeilingPanel.SetPropertyBlock(cabinLightProperties);
            lastCabinLightLevel = level;
        }

        private void Awake()
        {
            if (cabinLight != null)
            {
                originalCabinLightIntensity = cabinLight.intensity;
                SyncCabinLightVisual();
            }

            if (leftDoor == null || rightDoor == null)
            {
                enabled = false;
                return;
            }
            leftClosed = leftDoor.position;
            rightClosed = rightDoor.position;
            initialized = true;
        }

        private void Update()
        {
            if (!DocumentReaderUI.IsReading && Time.frameCount != DocumentReaderUI.LastClosedFrame &&
                !PauseAndOptionsUI.IsOpen && Time.frameCount != PauseAndOptionsUI.LastClosedFrame &&
                !BreakerPuzzleUI.IsOpen && Time.frameCount != BreakerPuzzleUI.LastClosedFrame &&
                !InventoryUI.IsOpen && Time.frameCount != InventoryUI.LastClosedFrame &&
                Cursor.lockState == CursorLockMode.Locked && actor != null && actor.CanMove && !actor.IsForcedLookActive)
            {
                if (ScotomaInput.DebugResetPressedThisFrame())
                {
                    departureQueuedWhileOpening = false;
                    ResetDoors();
                }
                else if (ScotomaInput.InteractPressedThisFrame())
                {
                    bool insideCabin = IsInsideCabin();
                    if (insideCabin && targetOpen)
                    {
                        if (opening >= 0.55f)
                        {
                            departureQueuedWhileOpening = false;
                            TryRequestDeparture(true);
                        }
                        else
                        {
                            departureQueuedWhileOpening = true;
                        }
                    }
                    else if (!(IsOpen && insideCabin && TryRequestDeparture()))
                    {
                        departureQueuedWhileOpening = false;
                        TryToggleDoors();
                    }
                }
            }
            bool scheduledClose = scheduledCloseAt.HasValue && Time.timeAsDouble >= scheduledCloseAt.Value;
            if (scheduledClose) targetOpen = false;
            if (!targetOpen && opening > .001f && InDoorway())
            {
                CancelScheduledClose();
                scheduledClose = false;
                targetOpen = true;
            }
            float duration = Mathf.Max(.1f, openingSeconds);
            float next = scheduledClose
                ? Mathf.Min(opening, 1f - Mathf.Clamp01((float)(Time.timeAsDouble - scheduledCloseAt.Value) / duration))
                : Mathf.MoveTowards(opening, targetOpen ? 1 : 0, Time.deltaTime / duration);
            if (scheduledClose && next <= 0f) CancelScheduledClose();
            if (!Mathf.Approximately(next, opening))
            {
                opening = next;
                ApplyDoors();
            }

            if (departureQueuedWhileOpening)
            {
                if (!targetOpen || !IsInsideCabin())
                {
                    departureQueuedWhileOpening = false;
                }
                else if (opening >= 0.55f)
                {
                    departureQueuedWhileOpening = false;
                    TryRequestDeparture(true);
                }
            }
        }

        private static bool OverUI() => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        public bool TryToggleDoors()
        {
            if (!initialized || actor == null || OverUI()) return false;
            bool insideCabin = IsInsideCabin();
            if (!insideCabin && !IsAimingAtCallButton()) return false;

            // 문을 열려고 할 때 전력 복구 및 1층 키카드 보유 여부 확인
            if (!targetOpen && accessValidator != null && !accessValidator.Invoke())
            {
                accessFeedbackCallback?.Invoke(false);
                return false;
            }

            if (targetOpen && InDoorway()) return false;
            bool openingNow = !targetOpen;
            targetOpen = openingNow;
            if (!openingNow) departureQueuedWhileOpening = false;
            if (openingNow)
            {
                accessFeedbackCallback?.Invoke(true);
            }
            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.DoorSlide, leftClosed, 0.80f, 18.0f, 0.95f, 1.05f);
            return true;
        }

        public bool TryRequestDeparture(bool allowWhileOpening = false)
        {
            bool doorReady = IsOpen || (allowWhileOpening && targetOpen && opening >= 0.55f);
            if (OverUI() || !doorReady || !IsInsideCabin()) return false;
            if (accessValidator != null && !accessValidator.Invoke())
            {
                accessFeedbackCallback?.Invoke(false);
                return false;
            }
            if (!HasDestination && OnElevatorDeparted == null) return false;

            departureQueuedWhileOpening = false;
            accessFeedbackCallback?.Invoke(true);
            if (HasDestination)
            {
                departureRequested.Invoke();
            }
            OnElevatorDeparted?.Invoke();
            return true;
        }

        private bool IsAimingAtCallButton()
        {
            if (callButton == null || actor == null) return false;
            if (actorCamera == null)
            {
                actorCamera = actor.GetComponentInChildren<Camera>();
                if (actorCamera == null) actorCamera = Camera.main;
            }
            if (actorCamera == null) return false;

            const float maxDist = 2.25f;
            const float hitRadius = 0.32f;
            const float minDot = 0.90f;

            Vector3 camPos = actorCamera.transform.position;
            Vector3 camFwd = actorCamera.transform.forward;
            Vector3 toTarget = callButton.position - camPos;
            float distSqr = toTarget.sqrMagnitude;
            if (distSqr > maxDist * maxDist || distSqr < 0.0025f) return false;

            float alongRay = Vector3.Dot(camFwd, toTarget);
            if (alongRay <= 0.05f || alongRay > maxDist) return false;

            float dist = Mathf.Sqrt(distSqr);
            if (alongRay < dist * minDot) return false;

            float perpDistSqr = distSqr - alongRay * alongRay;
            if (perpDistSqr > hitRadius * hitRadius) return false;

            // 벽 너머 호출 버튼 오작동 차단 (0-GC RaycastNonAlloc)
            if (dist > 0.25f)
            {
                Vector3 rayDir = toTarget / dist;
                int hitCount = Physics.RaycastNonAlloc(camPos + rayDir * 0.12f, rayDir, callButtonOcclusionHits, dist - 0.18f, ~0, QueryTriggerInteraction.Ignore);
                Transform actorRoot = actor.transform.root;
                for (int i = 0; i < hitCount; i++)
                {
                    Transform ht = callButtonOcclusionHits[i].transform;
                    if (ht == null) continue;
                    if (ht == actorRoot || ht.IsChildOf(actorRoot)) continue;
                    if (ht == callButton || ht.IsChildOf(callButton) || callButton.IsChildOf(ht)) continue;
                    if (ht == transform || ht.IsChildOf(transform)) continue;
                    return false;
                }
            }

            return true;
        }

        private bool IsInsideCabin()
        {
            if (actor == null || cabinCenter == null) return false;
            Vector3 p = actor.transform.position - cabinCenter.position;
            return Mathf.Abs(p.x) < .95f && p.y >= -.3f && p.y <= 1.2f && Mathf.Abs(p.z) < 1.05f;
        }

        private bool InDoorway()
        {
            if (!initialized || actor == null) return false;
            Vector3 p = actor.transform.position;
            return Mathf.Abs(p.x - (leftClosed.x + rightClosed.x) * .5f) < 1.1f &&
                Mathf.Abs(p.z - leftClosed.z) < .45f && Mathf.Abs(p.y - cabinCenter.position.y) < .3f;
        }

        private void ApplyDoors()
        {
            float t = Mathf.SmoothStep(0, 1, opening);
            leftDoor.position = leftClosed + Vector3.left * (openingDistance * t);
            rightDoor.position = rightClosed + Vector3.right * (openingDistance * t);
        }

        public void ResetDoors()
        {
            if (!initialized) return;
            CancelScheduledClose();
            targetOpen = InDoorway();
            opening = targetOpen ? 1 : 0;
            ApplyDoors();
            Physics.SyncTransforms();
        }

        private void OnDisable()
        {
            if (initialized) ResetDoors();
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            if (callButton != null) Gizmos.DrawWireSphere(callButton.position, 1.8f);
            if (cabinCenter != null) Gizmos.DrawWireCube(cabinCenter.position + Vector3.up, new Vector3(1.9f, 2, 2.1f));
        }
    }
}

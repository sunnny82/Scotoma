using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

namespace Scotoma.Player
{
    /// <summary>Lobby door control and a departure hook; no destination is assumed by the map.</summary>
    public sealed class NextAreaElevator : MonoBehaviour
    {
        [SerializeField] private Transform leftDoor, rightDoor, callButton, cabinCenter;
        [SerializeField] private PlayerController actor;
        [SerializeField] private string nextAreaId = "";
        [SerializeField] private UnityEvent departureRequested = new UnityEvent();
        [SerializeField] private float openingDistance = .84f;
        [SerializeField] private float openingSeconds = 1.1f;
        private Vector3 leftClosed, rightClosed;
        private float opening;
        private bool targetOpen, initialized;
        public bool IsOpen => opening >= .999f;
        public bool IsMoving => targetOpen ? !IsOpen : opening > .001f;
        public bool HasDestination => !string.IsNullOrWhiteSpace(nextAreaId);
        public string NextAreaId => nextAreaId;

        public void Configure(Transform left, Transform right, Transform button, Transform cabin, PlayerController player)
        { leftDoor = left; rightDoor = right; callButton = button; cabinCenter = cabin; actor = player; }

        private void Awake()
        {
            if (leftDoor == null || rightDoor == null) { enabled = false; return; }
            leftClosed = leftDoor.position; rightClosed = rightDoor.position; initialized = true;
        }

        private void Update()
        {
            if (Cursor.lockState == CursorLockMode.Locked && actor != null && actor.CanMove)
            {
                if (Input.GetKeyDown(KeyCode.R)) ResetDoors();
                else if (Input.GetKeyDown(KeyCode.E))
                {
                    if (!(IsOpen && IsInsideCabin() && TryRequestDeparture())) TryToggleDoors();
                }
            }
            if (!targetOpen && opening > .001f && InDoorway()) targetOpen = true;
            float next = Mathf.MoveTowards(opening, targetOpen ? 1 : 0, Time.deltaTime / Mathf.Max(.1f, openingSeconds));
            if (Mathf.Approximately(next, opening)) return;
            opening = next; ApplyDoors();
        }

        private static bool OverUI() => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        public bool TryToggleDoors()
        {
            if (!initialized || actor == null || OverUI()) return false;
            var p = actor.transform.position;
            bool nearButton = callButton != null && (p + Vector3.up * 1.3f - callButton.position).sqrMagnitude <= 3.24f;
            if (!nearButton && !IsInsideCabin()) return false;
            if (targetOpen && InDoorway()) return false;
            targetOpen = !targetOpen; return true;
        }

        public bool TryRequestDeparture()
        {
            if (OverUI() || !HasDestination || !IsOpen || !IsInsideCabin()) return false;
            departureRequested.Invoke(); return true;
        }

        private bool IsInsideCabin()
        {
            if (actor == null || cabinCenter == null) return false;
            Vector3 p = actor.transform.position - cabinCenter.position;
            return Mathf.Abs(p.x) < .95f && Mathf.Abs(p.y) < .3f && Mathf.Abs(p.z) < 1.05f;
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
            Physics.SyncTransforms();
        }

        public void ResetDoors()
        {
            if (!initialized) return;
            targetOpen = InDoorway(); opening = targetOpen ? 1 : 0; ApplyDoors();
        }

        private void OnDisable() { if (initialized) ResetDoors(); }
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            if (callButton != null) Gizmos.DrawWireSphere(callButton.position, 1.8f);
            if (cabinCenter != null) Gizmos.DrawWireCube(cabinCenter.position + Vector3.up, new Vector3(1.9f, 2, 2.1f));
        }
    }
}

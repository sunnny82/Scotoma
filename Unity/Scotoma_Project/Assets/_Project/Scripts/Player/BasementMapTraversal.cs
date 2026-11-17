using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Scotoma.Player
{
    /// <summary>Local map-review traversal. Power puzzles and collapse events are separate gameplay work.</summary>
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
        private PlayerController player;
        private CharacterController controller;
        private Transform eye;
        private float standingHeight;
        private float standingStepOffset;
        private Vector3 standingCenter, eyePosition;
        private readonly Collider[] clearance = new Collider[24];
        private bool crouched, busy;
        private Quaternion closedHatchRotation;
        private Vector3 deployedLadderPosition;
        private Vector3 deployedLadderScale;
        private bool returnExitOpened;
        public bool IsBusy => busy;
        public bool IsCrouched => crouched;
        public bool ReturnExitOpened => returnExitOpened;
        public bool UsesRearServiceLadder => rearServiceLadder;
        public bool LiftAtUpper => liftCar != null && Mathf.Abs(liftCar.position.y - upperCabPosition.y) < .02f;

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
            player = GetComponent<PlayerController>(); controller = GetComponent<CharacterController>(); eye = GetComponentInChildren<Camera>().transform;
            standingHeight = controller.height; standingCenter = controller.center; eyePosition = eye.localPosition;
            standingStepOffset = controller.stepOffset;
            if (hiddenReturnHatch != null) closedHatchRotation = hiddenReturnHatch.localRotation;
            if (retractableReturnLadder != null) { deployedLadderPosition = retractableReturnLadder.position; deployedLadderScale = retractableReturnLadder.localScale; }
        }
        private void Update()
        {
            if (Cursor.lockState != CursorLockMode.Locked) return;
            if (Input.GetKeyDown(KeyCode.R)) { ResetTraversal(); return; }
            if (busy || !player.CanMove) return;
            SetCrouched(Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl));
            if (!Input.GetKeyDown(KeyCode.E) || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())) return;
            if (TryCabinLadder()) return;
            if (TryReturnLadder()) return;
            TryRide();
        }
        public bool SetCrouched(bool value)
        {
            if (!value && crouched)
            {
                Vector3 p = transform.position + Vector3.up * .05f;
                int count = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * .33f, p + Vector3.up * 1.47f, .31f, clearance, ~0, QueryTriggerInteraction.Ignore);
                if (count == clearance.Length) return false;
                for (int i = 0; i < count; i++) if (!clearance[i].transform.IsChildOf(transform)) return false;
            }
            crouched = value; controller.height = value ? .85f : standingHeight;
            controller.stepOffset = value ? .025f : standingStepOffset;
            controller.center = value ? new Vector3(standingCenter.x, .425f, standingCenter.z) : standingCenter;
            eye.localPosition = value ? new Vector3(eyePosition.x, .66f, eyePosition.z) : eyePosition;
            player.MovementSpeedMultiplier = value ? .35f : 1;
            return true;
        }
        public bool TryRide()
        {
            if (busy || rearServiceLadder || liftCar == null) return false;
            Vector3 local = transform.position - liftCar.position;
            if (Mathf.Abs(local.x) > .82f || Mathf.Abs(local.z) > 1.05f || Mathf.Abs(local.y) > .2f) return false;
            StartCoroutine(Ride(LiftAtUpper ? lowerCabPosition : upperCabPosition)); return true;
        }
        public bool TryCabinLadder()
        {
            if (busy || (!rearServiceLadder && !LiftAtUpper)) return false;
            return TryLadder(cabinLadderBottom, cabinLadderTop, true);
        }
        public bool TryReturnLadder()
        {
            if (busy || returnLadderBottom == null || returnLadderTop == null) return false;
            // This is the escape from below: the lobby floor never offers an entrance into the return route.
            if (transform.position.y < returnLadderTop.position.y - .3f || Vector3.Distance(transform.position, returnLadderTop.position) > 1.25f) return false;
            StartCoroutine(ExitThroughHiddenHatch()); return true;
        }
        private IEnumerator ExitThroughHiddenHatch()
        {
            busy = true; bool resume = player.CanMove; player.CanMove = false;
            if (!returnExitOpened && hiddenReturnHatch != null && retractableReturnLadder != null)
            {
                returnExitOpened = true;
                SetLadderExtension(.12f);
                retractableReturnLadder.gameObject.SetActive(true);
                float elapsed = 0;
                while (elapsed < 1.1f)
                {
                    elapsed += Time.deltaTime; float t = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / 1.1f));
                    hiddenReturnHatch.localRotation = closedHatchRotation * Quaternion.Euler(-95 * t, 0, 0);
                    SetLadderExtension(Mathf.Lerp(.12f, 1, t));
                    yield return null;
                }
                SetLadderExtension(1);
            }
            yield return Climb(returnLadderTop.position, returnLadderBottom.position, false, false);
            player.CanMove = resume && Cursor.lockState == CursorLockMode.Locked;
        }
        private void SetLadderExtension(float extension)
        {
            retractableReturnLadder.localScale = new Vector3(deployedLadderScale.x, deployedLadderScale.y * extension, deployedLadderScale.z);
            retractableReturnLadder.position = deployedLadderPosition + Vector3.up * (returnLadderHeight * (1 - extension));
        }
        private bool TryLadder(Transform bottom, Transform top, bool insideCabin)
        {
            if (bottom == null || top == null) return false;
            float lower = Vector3.Distance(transform.position, bottom.position), upper = Vector3.Distance(transform.position, top.position);
            if (Mathf.Min(lower, upper) > 1.25f) return false;
            bool goingUp = lower < upper;
            StartCoroutine(Climb(goingUp ? bottom.position : top.position, goingUp ? top.position : bottom.position, goingUp, insideCabin)); return true;
        }
        private IEnumerator Ride(Vector3 destination)
        {
            busy = true; bool resume = player.CanMove; player.CanMove = false; controller.enabled = false;
            Vector3 start = liftCar.position; Vector3 offset = transform.position - start; float elapsed = 0;
            while (elapsed < rideDuration)
            {
                elapsed += Time.deltaTime; float t = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / rideDuration));
                liftCar.position = Vector3.Lerp(start, destination, t); transform.position = liftCar.position + offset; yield return null;
            }
            liftCar.position = destination; transform.position = destination + offset;
            controller.enabled = true; player.CanMove = resume && Cursor.lockState == CursorLockMode.Locked; busy = false;
        }
        private IEnumerator Climb(Vector3 from, Vector3 to, bool goingUp, bool insideCabin)
        {
            busy = true; bool resume = player.CanMove; player.CanMove = false; controller.enabled = false; SetCrouched(true);
            Vector3 begin = transform.position; float elapsed = 0;
            float duration = Mathf.Max(climbDuration, Mathf.Abs(to.y - from.y) / 1.3f);
            Vector3 lower = goingUp ? from : to, upper = goingUp ? to : from;
            Vector3 axisTop = new Vector3(lower.x, upper.y, lower.z);
            // The route is represented by physical endpoints; the player follows the ladder before stepping out.
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime; float t = Mathf.Clamp01(elapsed / duration);
                if (t < .12f) transform.position = Vector3.Lerp(begin, from, t / .12f);
                else
                {
                    float q = (t - .12f) / .88f;
                    if (goingUp) transform.position = q < .78f ? Vector3.Lerp(from, axisTop, Mathf.SmoothStep(0, 1, q / .78f)) : Vector3.Lerp(axisTop, to, Mathf.SmoothStep(0, 1, (q - .78f) / .22f));
                    else transform.position = q < .22f ? Vector3.Lerp(from, axisTop, Mathf.SmoothStep(0, 1, q / .22f)) : Vector3.Lerp(axisTop, to, Mathf.SmoothStep(0, 1, (q - .22f) / .78f));
                }
                yield return null;
            }
            transform.position = to; controller.enabled = true; Physics.SyncTransforms();
            if (!goingUp) SetCrouched(false);
            player.CanMove = resume && Cursor.lockState == CursorLockMode.Locked; busy = false;
        }
        public void ResetTraversal()
        {
            bool interrupted = busy;
            StopAllCoroutines(); busy = false; controller.enabled = true;
            if (liftCar != null && !rearServiceLadder) liftCar.position = lowerCabPosition;
            if (brokenLiftFault != null) brokenLiftFault.ResetEffect();
            crouched = false; controller.height = standingHeight; controller.center = standingCenter; eye.localPosition = eyePosition; player.MovementSpeedMultiplier = 1;
            controller.stepOffset = standingStepOffset;
            returnExitOpened = false;
            if (hiddenReturnHatch != null) hiddenReturnHatch.localRotation = closedHatchRotation;
            if (retractableReturnLadder != null)
            {
                retractableReturnLadder.position = deployedLadderPosition;
                retractableReturnLadder.localScale = deployedLadderScale;
                retractableReturnLadder.gameObject.SetActive(false);
            }
            if (interrupted) player.CanMove = Cursor.lockState == CursorLockMode.Locked;
        }
        private void OnDisable()
        {
            if (controller != null && eye != null) ResetTraversal();
        }
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            if (cabinLadderBottom != null && cabinLadderTop != null) { Gizmos.DrawLine(cabinLadderBottom.position, cabinLadderTop.position); Gizmos.DrawWireSphere(cabinLadderBottom.position, 1.25f); }
            if (returnLadderBottom != null && returnLadderTop != null) { Gizmos.DrawLine(returnLadderBottom.position, returnLadderTop.position); Gizmos.DrawWireSphere(returnLadderBottom.position, 1.25f); }
        }
    }
}

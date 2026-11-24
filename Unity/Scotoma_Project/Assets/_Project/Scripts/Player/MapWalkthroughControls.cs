using UnityEngine;
using UnityEngine.EventSystems;
using Scotoma.UI;

namespace Scotoma.Player
{
    /// <summary>Cursor release and return-to-start controls for the map inspection scene.</summary>
    [RequireComponent(typeof(PlayerController))]
    [DisallowMultipleComponent]
    public sealed class MapWalkthroughControls : MonoBehaviour
    {
        private PlayerController player;
        private BasementMapTraversal basementTraversal;
        private Vector3 spawnPosition;
        private Quaternion spawnRotation;
        private bool captured;

        private void Awake()
        {
            player = GetComponent<PlayerController>();
            basementTraversal = GetComponent<BasementMapTraversal>();
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
        }

        private void Start()
        {
            SetCaptured(true);
        }

        private void Update()
        {
            if (DocumentReaderUI.IsReading || Time.frameCount == DocumentReaderUI.LastClosedFrame)
            {
                return;
            }

            if (PauseAndOptionsUI.IsOpen || Time.frameCount == PauseAndOptionsUI.LastClosedFrame)
            {
                return;
            }

            if (BreakerPuzzleUI.IsOpen || Time.frameCount == BreakerPuzzleUI.LastClosedFrame)
            {
                return;
            }

            if (!captured)
            {
                if (Input.GetMouseButtonDown(0) &&
                    (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
                    SetCaptured(true);
                return;
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (Input.GetKeyDown(KeyCode.R) &&
                (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) &&
                (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)))
                player.ResetPlayer(spawnPosition, spawnRotation);
#endif
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && !PauseAndOptionsUI.IsOpen && !DocumentReaderUI.IsReading)
            {
                PauseAndOptionsUI pauseUi = PauseAndOptionsUI.EnsureInstance();
                if (pauseUi != null)
                {
                    pauseUi.HandleApplicationFocusLost();
                }
                else
                {
                    SetCaptured(false);
                }
            }
        }

        private void OnDisable()
        {
            SetCaptured(false);
        }

        public void SetCapturedExternal(bool value)
        {
            SetCaptured(value);
        }

        private void SetCaptured(bool value)
        {
            captured = value;
            if (player != null) player.CanMove = value && (basementTraversal == null || !basementTraversal.IsBusy);
            Cursor.lockState = value ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !value;
        }
    }
}

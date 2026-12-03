using System;
using UnityEngine;
using Scotoma.Core;

namespace Scotoma.Interaction
{
    /// <summary>
    /// 층별 진행 및 보안 인증에 사용되는 키카드/출입증/열쇠 역할 열거형
    /// </summary>
    public enum KeycardRole
    {
        Lobby1F_GateAndElevator2F = 1, // 1층 로비 획득: 전력 복구 후 직원 게이트 통과 + 2층 엘리베이터 작동 겸용
        Floor2_ToElevator3F = 2,       // 2층 연구실 획득: 3층행 엘리베이터 키카드
        Floor3_ToElevator4F = 3,       // 3층 실험실 획득: 4층행 엘리베이터 키카드
        Floor4_MainEntrancePass = 4,   // 4층 병실 획득: 1층 정문 관리자 마스터 패스 (인증 시 2차 정전 발생)
        Rooftop_EscapeKey = 5,         // 4층 괴물 처치 후 획득: 옥상 헬기장 탈출 열쇠
        Lobby1F_BasementDoorKey = 6,   // 1층 상점 구역 획득: 지하 전기실 입구 물리 열쇠
        Floor2_ObservationAccess = 7  // 2층 동쪽 부품실 획득: 북쪽 관찰 구역 출입
    }

    /// <summary>
    /// 보안 키카드, 정문 출입증 및 옥상 열쇠 상호작용 컴포넌트
    /// </summary>
    public class Keycard : MonoBehaviour, IInteractable
    {
        [Header("Keycard Settings")]
        [SerializeField] private int keycardId = 1;
        [SerializeField] private KeycardRole keycardRole = KeycardRole.Lobby1F_GateAndElevator2F;
        [SerializeField] private float holdDuration = 0.0f;
        [SerializeField] private float rotateSpeed = 0.0f;

        [Header("State (Read-Only)")]
        [SerializeField] private bool isCollected = false;

        private Vector3 initialPosition;
        private Quaternion initialRotation;
        private string cachedPrompt;

        public event Action<Keycard> OnKeycardCollected;

        public float HoldDuration => holdDuration;
        public bool IsCollected => isCollected;
        public int KeycardId => keycardId;
        public KeycardRole Role => keycardRole;

        public void Configure(int id, KeycardRole role, float duration = 0.5f)
        {
            keycardId = id;
            keycardRole = role;
            holdDuration = duration;
            BuildPromptCache();
        }

        private void Awake()
        {
            initialPosition = transform.position;
            initialRotation = transform.rotation;
            SyncRoleFromId();
            BuildPromptCache();
        }

        private void OnValidate()
        {
            SyncRoleFromId();
            BuildPromptCache();
        }

        private void SyncRoleFromId()
        {
            if (keycardId >= 1 && keycardId <= (int)KeycardRole.Floor2_ObservationAccess)
            {
                keycardRole = (KeycardRole)keycardId;
            }
        }

        private void BuildPromptCache()
        {
            switch (keycardRole)
            {
                case KeycardRole.Lobby1F_GateAndElevator2F:
                    cachedPrompt = "[E] 1층 보안 키카드 획득";
                    break;
                case KeycardRole.Floor2_ToElevator3F:
                    cachedPrompt = "[E] 3층 보안 키카드 획득";
                    break;
                case KeycardRole.Floor3_ToElevator4F:
                    cachedPrompt = "[E] 4층 보안 키카드 획득";
                    break;
                case KeycardRole.Floor4_MainEntrancePass:
                    cachedPrompt = "[E] 정문 관리자 마스터 패스 획득";
                    break;
                case KeycardRole.Rooftop_EscapeKey:
                    cachedPrompt = "[E] 옥상 열쇠 획득";
                    break;
                case KeycardRole.Lobby1F_BasementDoorKey:
                    cachedPrompt = "[E] 지하 전기실 열쇠 획득";
                    break;
                case KeycardRole.Floor2_ObservationAccess:
                    cachedPrompt = Floor2ObservationGate.L("pick_up", "[E] 관찰실 키카드 획득");
                    break;
                default:
                    cachedPrompt = $"[E] 보안 키카드 #{keycardId} 획득";
                    break;
            }
        }

        private void Update()
        {
            if (isCollected || rotateSpeed <= 0.001f) return;

            transform.Rotate(Vector3.up, rotateSpeed * Time.deltaTime, Space.World);
        }

        public bool CanInteract()
        {
            return !isCollected;
        }

        public string GetInteractPrompt()
        {
            if (string.IsNullOrEmpty(cachedPrompt))
            {
                BuildPromptCache();
            }
            return cachedPrompt;
        }

        public void OnInteractComplete()
        {
            if (isCollected) return;

            isCollected = true;
            gameObject.SetActive(false);

            if (LobbyPowerAndPuzzleController.Instance != null)
            {
                LobbyPowerAndPuzzleController.Instance.NotifyKeycardCollected(keycardRole);
            }

            if (FloorTransitionManager.Instance != null)
            {
                FloorTransitionManager.Instance.RecordKeycardCollected(keycardRole);
            }

            OnKeycardCollected?.Invoke(this);
        }

        public void ResetInteractable(Vector3 spawnPosition)
        {
            initialPosition = spawnPosition;
            ResetInteractable();
        }

        public void ResetInteractable()
        {
            isCollected = false;
            transform.position = initialPosition;
            transform.rotation = initialRotation;
            gameObject.SetActive(true);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, 0.75f);
        }
    }
}

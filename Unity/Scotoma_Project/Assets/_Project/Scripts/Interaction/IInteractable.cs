namespace Scotoma.Interaction
{
    /// <summary>
    /// 인게임 상호작용 오브젝트(키카드, 방폭 해치 등) 공통 인터페이스
    /// 홀드형(Channeled) 상호작용 및 단일 씬 메모리 리셋(ResetRun)을 지원합니다.
    /// </summary>
    public interface IInteractable
    {
        /// <summary>
        /// 상호작용 완료까지 E 키를 누르고 시선을 유지해야 하는 시간(초)
        /// </summary>
        float HoldDuration { get; }

        /// <summary>
        /// 현재 상호작용(홀드 진행)이 가능한 상태인지 여부
        /// </summary>
        bool CanInteract();

        /// <summary>
        /// 조준점이 대상에 닿았을 때 화면 중앙에 표시할 안내 문구
        /// </summary>
        string GetInteractPrompt();

        /// <summary>
        /// 홀드 게이지가 100%에 도달했을 때 실행되는 상호작용 완료 콜백
        /// </summary>
        void OnInteractComplete();

        /// <summary>
        /// GameManager.ResetRun() 호출 시 씬 재로드 없이 초기 상태로 복구
        /// </summary>
        void ResetInteractable();
    }

    /// <summary>
    /// 잠금 상태(CanInteract == false)에서도 E키 입력 시 잠김 효과음/짧은 독백 피드백을 제공하는 선택 인터페이스.
    /// </summary>
    public interface ILockedInteractableFeedback
    {
        void OnLockedInteractAttempt();
    }
}

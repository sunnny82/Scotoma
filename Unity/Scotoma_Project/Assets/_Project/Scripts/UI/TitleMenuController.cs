using System.Collections;
using Scotoma.Audio;
using Scotoma.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Scotoma.UI
{
    public sealed class TitleMenuController : MonoBehaviour
    {
        [SerializeField] private GameObject navigation;
        [SerializeField] private GameObject dialog;
        [SerializeField] private GameObject volumeControls;
        [SerializeField] private Button quitConfirmation;
        [SerializeField] private Button firstButton;
        [SerializeField] private Button backButton;
        [SerializeField] private Text dialogTitle;
        [SerializeField] private Text dialogBody;
        [SerializeField] private Text volumeValue;
        [SerializeField] private Graphic recordLamp;
        [SerializeField] private CanvasGroup blackout;

        private GameObject previousSelection;
        private bool loading;

        private void Start()
        {
            Time.timeScale = 1.0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            DocumentReaderUI.Instance?.ForceCloseImmediate();
            PauseAndOptionsUI.Instance?.ForceCloseImmediate(false);
            ScotomaAudioManager.Instance?.ResetAudioState();
            if (firstButton != null) firstButton.Select();
        }

        private void Update()
        {
            recordLamp.canvasRenderer.SetAlpha(0.65f + 0.35f * Mathf.Cos(Time.unscaledTime * 2.4f));
            if (!loading && dialog.activeSelf && Input.GetKeyDown(KeyCode.Escape))
                CloseDialog();
        }

        public void NewGame()
        {
            if (loading) return;
            loading = true;
            StartCoroutine(EnterLobby());
        }

        private IEnumerator EnterLobby()
        {
            ScotomaUserSettings.Save();
            if (blackout != null) blackout.blocksRaycasts = true;
            if (navigation != null) navigation.SetActive(false);
            FloorTransitionManager.Instance?.ResetFullRun();
            while (blackout != null && blackout.alpha < 1f)
            {
                blackout.alpha = Mathf.MoveTowards(blackout.alpha, 1f, Time.unscaledDeltaTime * 2.5f);
                yield return null;
            }
            yield return SceneManager.LoadSceneAsync("Entrance_Lobby");
        }

        public void OpenArchive()
        {
            DocumentReaderUI reader = DocumentReaderUI.Instance;
            if (reader != null && reader.CollectedClues != null && reader.CollectedClues.Count > 0)
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendLine($"수집된 연구소 단서  ({reader.CollectedClues.Count} / 10)\n");
                for (int i = 0; i < reader.CollectedClues.Count; i++)
                {
                    sb.AppendLine($"{i + 1:00}. {reader.CollectedClues[i].Title}");
                }
                ShowDialog("격리 기록", sb.ToString().TrimEnd(), false, false);
                return;
            }

            ShowDialog("격리 기록", "열람 예시   /   사건 기록 01\n\n정전 직후, 연구동의 모든 출입문이 잠겼다.\n복도 끝 관찰실에서 아직 빛이 새어 나온다.", false, false);
        }

        public void OpenSettings()
        {
            ShowDialog("환경 설정", "전체 음량  (인게임 ESC에서 감도 · 시야각 · 세부 음량 설정 가능)", true, false);
            UpdateVolumeLabel();
        }

        public void OpenQuit()
        {
            ShowDialog("게임 종료", "연구시설을 떠나 게임을 종료할까요?", false, true);
        }

        private void ShowDialog(string heading, string body, bool volume, bool quit)
        {
            if (loading) return;
            previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (dialogTitle != null) dialogTitle.text = heading;
            if (dialogBody != null) dialogBody.text = body;
            if (volumeControls != null) volumeControls.SetActive(volume);
            if (quitConfirmation != null) quitConfirmation.gameObject.SetActive(quit);
            if (navigation != null) navigation.SetActive(false);
            if (dialog != null) dialog.SetActive(true);
            if (backButton != null) backButton.Select();
        }

        public void CloseDialog()
        {
            if (dialog != null) dialog.SetActive(false);
            if (navigation != null) navigation.SetActive(true);
            if (EventSystem.current != null)
            {
                GameObject target = previousSelection != null ? previousSelection : (firstButton != null ? firstButton.gameObject : null);
                EventSystem.current.SetSelectedGameObject(target);
            }
        }

        public void VolumeDown() => ChangeVolume(-0.05f);
        public void VolumeUp() => ChangeVolume(0.05f);

        private void ChangeVolume(float amount)
        {
            ScotomaUserSettings.MasterVolume = ScotomaUserSettings.MasterVolume + amount;
            ScotomaUserSettings.Save();
            ScotomaAudioManager.Instance?.PlaySfx2D(ScotomaSfxId.TerminalGranted, 0.2f);
            UpdateVolumeLabel();
        }

        private void UpdateVolumeLabel()
        {
            if (volumeValue != null)
            {
                volumeValue.text = Mathf.RoundToInt(ScotomaUserSettings.MasterVolume * 100f) + "%";
            }
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}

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
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            firstButton.Select();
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
            blackout.blocksRaycasts = true;
            navigation.SetActive(false);
            FloorTransitionManager.Instance?.ResetFullRun();
            while (blackout.alpha < 1f)
            {
                blackout.alpha = Mathf.MoveTowards(blackout.alpha, 1f, Time.unscaledDeltaTime * 2.5f);
                yield return null;
            }
            yield return SceneManager.LoadSceneAsync("Entrance_Lobby");
        }

        public void OpenArchive()
        {
            ShowDialog("격리 기록", "열람 예시   /   사건 기록 01\n\n정전 직후, 연구동의 모든 출입문이 잠겼다.\n복도 끝 관찰실에서 아직 빛이 새어 나온다.", false, false);
        }

        public void OpenSettings()
        {
            ShowDialog("환경 설정", "전체 음량", true, false);
            UpdateVolumeLabel();
        }

        public void OpenQuit()
        {
            ShowDialog("게임 종료", "연구시설을 떠나 게임을 종료할까요?", false, true);
        }

        private void ShowDialog(string heading, string body, bool volume, bool quit)
        {
            if (loading) return;
            previousSelection = EventSystem.current.currentSelectedGameObject;
            dialogTitle.text = heading;
            dialogBody.text = body;
            volumeControls.SetActive(volume);
            quitConfirmation.gameObject.SetActive(quit);
            navigation.SetActive(false);
            dialog.SetActive(true);
            backButton.Select();
        }

        public void CloseDialog()
        {
            dialog.SetActive(false);
            navigation.SetActive(true);
            EventSystem.current.SetSelectedGameObject(previousSelection != null ? previousSelection : firstButton.gameObject);
        }

        public void VolumeDown() => ChangeVolume(-0.05f);
        public void VolumeUp() => ChangeVolume(0.05f);

        private void ChangeVolume(float amount)
        {
            var audio = ScotomaAudioManager.Instance;
            if (audio == null) return;
            audio.MasterVolume += amount;
            audio.PlaySfx2D(ScotomaSfxId.TerminalGranted, 0.2f);
            UpdateVolumeLabel();
        }

        private void UpdateVolumeLabel()
        {
            var audio = ScotomaAudioManager.Instance;
            if (audio != null) volumeValue.text = Mathf.RoundToInt(audio.MasterVolume * 100f) + "%";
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

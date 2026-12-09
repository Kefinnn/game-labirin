using UnityEngine;
using UnityEngine.SceneManagement;

namespace LabirinLompat
{
    public class MainMenu : MonoBehaviour
    {
        public GameObject helpPanel;
        void Start() { Time.timeScale = 1f; }
        public void PlayGame() { SceneManager.LoadScene("Game"); }
        public void ShowHelp() { if (helpPanel != null) helpPanel.SetActive(true); }
        public void HideHelp() { if (helpPanel != null) helpPanel.SetActive(false); }
        public void QuitGame()
        {
            Application.Quit();
            Debug.Log("Keluar hanya menutup aplikasi hasil build; tombol ini tidak menutup Unity Editor.");
        }
    }
}

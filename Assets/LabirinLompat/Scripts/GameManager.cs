using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

namespace LabirinLompat
{
    public class GameManager : MonoBehaviour
    {
        public int requiredCoins = 6;
        public Text coinText;
        public Text statusText;
        public Text resultText;
        public GameObject winPanel;
        public GateController gate;
        public PlayerMotor player;
        public int CollectedCoins { get; private set; }
        public bool Won { get; private set; }

        void Start()
        {
            Time.timeScale = 1f;
            if (winPanel != null) winPanel.SetActive(false);
            Refresh();
        }
        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) BackToMenu();
        }
        public void CollectCoin()
        {
            if (Won) return;
            CollectedCoins = Mathf.Min(CollectedCoins + 1, requiredCoins);
            Refresh();
            if (CollectedCoins >= requiredCoins && gate != null) gate.OpenGate();
        }
        void Refresh()
        {
            if (coinText != null) coinText.text = "Koin: " + CollectedCoins + "/" + requiredCoins;
            if (statusText != null) statusText.text = CollectedCoins >= requiredCoins
                ? "Gerbang terbuka! Menuju FINISH."
                : "Ambil 6 koin dan lompati rintangan.";
        }
        public void TryWin()
        {
            if (Won || CollectedCoins < requiredCoins || gate == null || !gate.IsFullyOpen) return;
            Won = true;
            if (player != null) player.SetCanMove(false);
            if (statusText != null) statusText.text = "Misi selesai!";
            if (resultText != null) resultText.text = "BERHASIL!\nSemua koin terkumpul.";
            if (winPanel != null) winPanel.SetActive(true);
        }
        public void RestartGame()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("Game");
        }
        public void BackToMenu()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("MainMenu");
        }
    }
}

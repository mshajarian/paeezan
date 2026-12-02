
using ScriptableObjects.GameEvents;
using ScriptableObjects.Services;
using TMPro;
using UnityEngine;

namespace UI
{
    public class GameOverPanelManager : MonoBehaviour
    {
        [SerializeField] private IntEvent OnScoreChanged;
        [SerializeField] private NullEvent OnGameStarted;
        [SerializeField] private TextMeshProUGUI playerNameText;
        [SerializeField] private TextMeshProUGUI playerScoreText;
        [SerializeField] private TextMeshProUGUI playerHighScoreText;

        private void Start()
        {
            playerNameText.text = PlayerPrefsSaveService.Main.LoadString("PlayerName", "Honey Drops");
            ResetRunScore();
        }

        private void OnEnable()
        {
            OnScoreChanged.OnEventRaised += OnScoreChange;
            if (OnGameStarted)
                OnGameStarted.OnEventRaised += ResetRunScore;
        }

        private void OnDisable()
        {
            OnScoreChanged.OnEventRaised -= OnScoreChange;
            if (OnGameStarted)
                OnGameStarted.OnEventRaised -= ResetRunScore;
        }

        private void ResetRunScore()
        {
            OnScoreChange(0);
        }

        private void OnScoreChange(int score)
        {
            playerScoreText.text = "Score : " + score;
            int highScore = Mathf.Max(score, PlayerPrefsSaveService.Main.LoadHighScore());
            playerHighScoreText.text = "High Score : " + highScore;
        }
    }
}

using DG.Tweening;
using Enums;
using ScriptableObjects.GameEvents;
using ScriptableObjects.Services;
using TMPro;
using UnityEngine;

namespace UI
{
    public class GameSceneManager : MonoBehaviour
    {
        [SerializeField] private IntEvent OnScoreChanged;
        [SerializeField] private NullEvent OnGameEnded;
        [SerializeField] private NullEvent OnGameStarted;

        [SerializeField] private TextMeshProUGUI playerNameText;
        [SerializeField] private TextMeshProUGUI playerScoreText;
        [SerializeField] private TextMeshProUGUI playerHighScoreText;

        private int playerScore;
        private int playerHighScore;
        private bool highScoreSoundPlayed;
        private Color initialScoreColor;

        private void Awake()
        {
            initialScoreColor = playerScoreText.color;
        }

        private void Start()
        {
            playerNameText.text = PlayerPrefsSaveService.Main.LoadString("PlayerName", "Honey Drops");
            
            playerScore = 0;
            playerScoreText.text = "Score : 0";

            playerHighScore = PlayerPrefsSaveService.Main.LoadHighScore();
            playerHighScoreText.text = "HighScore : " + playerHighScore;
        }

        private void OnEnable()
        {
            OnScoreChanged.OnEventRaised += OnScoreChange;
            OnGameStarted.OnEventRaised += OnGameStart;
        }

        private void OnDisable()
        {
            OnScoreChanged.OnEventRaised -= OnScoreChange;
            OnGameStarted.OnEventRaised -= OnGameStart;
            if (playerScoreText)
            {
                playerScoreText.DOKill();
                playerScoreText.rectTransform.DOKill();
            }
        }

        private void OnGameStart()
        {
            playerScoreText.DOKill();
            playerScoreText.rectTransform.DOKill();
            playerScoreText.color = initialScoreColor;
            playerScoreText.rectTransform.localScale = Vector3.one;

            highScoreSoundPlayed = false;

            playerScore = 0;
            playerScoreText.text = "Score : 0";
        }

        private void OnScoreChange(int score)
        {
            bool doubledStar = score - playerScore > 1;
            playerScore = score;
            playerScoreText.text = "Score : " + score;

            if (doubledStar)
            {
                playerScoreText.DOKill();
                playerScoreText.rectTransform.DOKill();
                playerScoreText.color = new Color32(255, 205, 79, 255);
                playerScoreText.rectTransform.localScale = Vector3.one;
                playerScoreText.DOColor(initialScoreColor, .55f).SetUpdate(true);
                playerScoreText.rectTransform
                    .DOPunchScale(new Vector3(.2f, .2f, 0f), .38f, 7, .55f).SetUpdate(true);
            }
            
            if (playerScore > playerHighScore)
            {
                playerHighScore = playerScore;
                PlayerPrefsSaveService.Main.SaveHighScore(playerHighScore);
                playerHighScoreText.text = "HighScore : " + playerHighScore;
                
                if (!highScoreSoundPlayed)
                {
                    highScoreSoundPlayed = true;
                    AudioManger.AudioManager.Instance.PlaySFX(SoundType.HighScore);
                }
            }
        }

    }
}

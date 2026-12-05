using Export;
using Progression;
using UnityEngine;

namespace ScriptableObjects.Services
{
    [CreateAssetMenu(menuName = "Services/Player Prefs Save Service", fileName = "PlayerPrefsSaveService")]
    public class PlayerPrefsSaveService : ScriptableObject
    {
        private const string HighScoreKey = "PlayerScore";
        private const int DefaultHighScore = 5000;

        public static PlayerPrefsSaveService Main
        {
            get
            {
                if (!_main)
                {
                    _main = Resources.Load<PlayerPrefsSaveService>("PlayerPrefsSaveService");
                }
                return _main;
            }
        }
        private static PlayerPrefsSaveService _main;
        private static ProgressionService progression;

        public static ProgressionService Progression =>
            progression ??= new ProgressionService(new PlayerPrefsProgressionStorage("Progression"));

        
        public void SaveInt(string key, int value)
        {
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
            PlayerDataJsonExporter.SaveJsonFromPlayerPrefs();
        }

        public int LoadInt(string key, int defaultValue = 0)
        {
            return PlayerPrefs.GetInt(key, defaultValue);
        }

        public int LoadHighScore()
        {
            int previousMenuScore = LoadInt("PlayerHighScore", -1);
            int previousExportScore = LoadInt("Score", -1);
            int highScore = Mathf.Max(LoadInt(HighScoreKey, -1), Mathf.Max(previousMenuScore, previousExportScore));
            return highScore >= 0 ? highScore : DefaultHighScore;
        }

        public void SaveHighScore(int score)
        {
            if (score > LoadHighScore())
                SaveInt(HighScoreKey, score);
        }

        public void SaveFloat(string key, float value)
        {
            PlayerPrefs.SetFloat(key, value);
            PlayerPrefs.Save();
            PlayerDataJsonExporter.SaveJsonFromPlayerPrefs();
        }

        public float LoadFloat(string key, float defaultValue = 0f)
        {
            return PlayerPrefs.GetFloat(key, defaultValue);
        }

        public void SaveString(string key, string value)
        {
            PlayerPrefs.SetString(key, value);
            PlayerPrefs.Save();
            PlayerDataJsonExporter.SaveJsonFromPlayerPrefs();
        }

        public string LoadString(string key, string defaultValue = "")
        {
            return PlayerPrefs.GetString(key, defaultValue);
        }
    }
}

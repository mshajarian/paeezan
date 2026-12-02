using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Progression.Tests
{
    public sealed class LegacyLoopTests
    {
        private const BindingFlags InstanceMethods = BindingFlags.Instance | BindingFlags.NonPublic;

        [Test]
        public void ResultsReflectNewBestAndClearRunScoreOnRetryEvent()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Scene_Game.unity");
            ScriptableObject scoreEvent = null;
            ScriptableObject retryEvent = null;
            MonoBehaviour manager = null;
            try
            {
                manager = FindComponent(scene, "GameOverPanelManager");
                using var binding = new SerializedObject(manager);
                var score = binding.FindProperty("playerScoreText").objectReferenceValue;
                var highScore = binding.FindProperty("playerHighScoreText").objectReferenceValue;
                var scoreReference = binding.FindProperty("OnScoreChanged");
                var retryReference = binding.FindProperty("OnGameStarted");
                var authoredRetryEvent = retryReference.objectReferenceValue;
                Assert.That(AssetDatabase.GetAssetPath(authoredRetryEvent), Does.EndWith("/OnStartGameEvent.asset"));

                scoreEvent = ScriptableObject.CreateInstance(scoreReference.objectReferenceValue.GetType());
                retryEvent = ScriptableObject.CreateInstance(authoredRetryEvent.GetType());
                scoreReference.objectReferenceValue = scoreEvent;
                retryReference.objectReferenceValue = retryEvent;
                binding.ApplyModifiedPropertiesWithoutUndo();

                manager.GetType().GetMethod("OnEnable", InstanceMethods).Invoke(manager, null);
                scoreEvent.GetType().GetMethod("Raise").Invoke(scoreEvent, new object[] { int.MaxValue });
                Assert.That(LabelText(score), Does.EndWith(int.MaxValue.ToString()));
                Assert.That(LabelText(highScore), Does.EndWith(int.MaxValue.ToString()));

                retryEvent.GetType().GetMethod("Raise").Invoke(retryEvent, null);
                Assert.That(LabelText(score), Is.EqualTo("Score : 0"));
            }
            finally
            {
                if (manager && scoreEvent && retryEvent)
                    manager.GetType().GetMethod("OnDisable", InstanceMethods).Invoke(manager, null);
                EditorSceneManager.ClosePreviewScene(scene);
                if (scoreEvent)
                    UnityEngine.Object.DestroyImmediate(scoreEvent);
                if (retryEvent)
                    UnityEngine.Object.DestroyImmediate(retryEvent);
            }
        }

        [Test]
        public void LeaderboardAssignsSequentialRanksAfterInsertingThePlayer()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Scene_Menu.unity");
            try
            {
                var board = FindComponent(scene, "LeaderboardData");
                var playersField = board.GetType().GetField("players");
                var playerType = playersField.FieldType.GetGenericArguments()[0];
                var players = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(playerType));
                var scoreField = playerType.GetField("score");
                var rankField = playerType.GetField("rank");

                var first = Activator.CreateInstance(playerType);
                var user = Activator.CreateInstance(playerType);
                var last = Activator.CreateInstance(playerType);
                scoreField.SetValue(first, 9000);
                scoreField.SetValue(user, 8500);
                scoreField.SetValue(last, 8000);
                players.Add(first);
                players.Add(last);
                playersField.SetValue(board, players);

                var insert = (IEnumerator)board.GetType().GetMethod("InsertUserCoroutine", InstanceMethods)
                    .Invoke(board, new[] { user });
                while (insert.MoveNext()) { }

                Assert.That(players.Cast<object>(), Is.EqualTo(new[] { first, user, last }));
                Assert.That(players.Cast<object>().Select(player => (int)rankField.GetValue(player)),
                    Is.EqualTo(new[] { 1, 2, 3 }));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static MonoBehaviour FindComponent(Scene scene, string name)
        {
            return scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
                .Single(component => component && component.GetType().Name == name);
        }

        private static string LabelText(UnityEngine.Object label)
        {
            return (string)label.GetType().GetProperty("text").GetValue(label);
        }
    }
}

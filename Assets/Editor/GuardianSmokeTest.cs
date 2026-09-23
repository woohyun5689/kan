using System;
using System.IO;
using System.Linq;
using ContinentGuardian;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContinentGuardian.Editor
{
    public static class GuardianSmokeTest
    {
        private const string SaveFileName = "continent_guardian_save.json";

        [MenuItem("Tools/Continent Guardian/4. Run Runtime Smoke Test")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException(
                    "Stop Play Mode before running the runtime smoke test.");
            }

            Scene activeScene = SceneManager.GetActiveScene();
            bool activeSceneWasDirty = activeScene.IsValid() && activeScene.isDirty;
            string savePath = Path.Combine(Application.persistentDataPath, SaveFileName);
            SaveFileSnapshot[] savesBefore =
            {
                SaveFileSnapshot.Capture(savePath),
                SaveFileSnapshot.Capture(savePath + ".bak"),
                SaveFileSnapshot.Capture(savePath + ".tmp"),
            };
            GameObject testObject = null;
            Scene previewScene = default(Scene);
            try
            {
                previewScene = EditorSceneManager.NewPreviewScene();
                testObject = EditorUtility.CreateGameObjectWithHideFlags(
                    "Guardian Runtime Smoke Test", HideFlags.HideAndDontSave);
                SceneManager.MoveGameObjectToScene(testObject, previewScene);
                GuardianGameController controller = testObject.AddComponent<GuardianGameController>();
                GuardianDeepSmokeTests.RunAll(controller);

                UnityEngine.Object.DestroyImmediate(testObject);
                testObject = null;
                bool dirtiedCleanScene = !activeSceneWasDirty && activeScene.IsValid() && activeScene.isDirty;

                Require(!dirtiedCleanScene, "Smoke test dirtied the active scene.");
                Require(savesBefore.All(snapshot => snapshot.MatchesCurrentFile()),
                    "Smoke test changed the player's persistent main/.bak/.tmp save files.");
                Debug.Log("[Continent Guardian] Deep runtime smoke test passed: 3/4 players, phases, invalid input, " +
                          "five independent terrains, continuous-road movement, selected PvP attacks, ranged Archer support, " +
                          "capture prestige transfer, AI Knight progression/events, production gain records, " +
                          "mercenary range/Fortress/garrison defense, three technology branches, city specializations, " +
                          "manual-slot metadata, legacy strategic migration, trade limits, unlimited sandbox, " +
                          "scene cleanliness and save isolation.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                    return;
                }
                throw;
            }
            finally
            {
                if (testObject != null)
                {
                    UnityEngine.Object.DestroyImmediate(testObject);
                }
                if (previewScene.IsValid())
                {
                    EditorSceneManager.ClosePreviewScene(previewScene);
                }
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }

        private sealed class SaveFileSnapshot
        {
            private readonly bool existed;
            private readonly byte[] contents;
            private readonly DateTime lastWriteTimeUtc;
            private readonly string path;

            private SaveFileSnapshot(string path, bool existed, byte[] contents,
                DateTime lastWriteTimeUtc)
            {
                this.path = path;
                this.existed = existed;
                this.contents = contents;
                this.lastWriteTimeUtc = lastWriteTimeUtc;
            }

            public static SaveFileSnapshot Capture(string path)
            {
                return File.Exists(path)
                    ? new SaveFileSnapshot(path, true, File.ReadAllBytes(path),
                        File.GetLastWriteTimeUtc(path))
                    : new SaveFileSnapshot(path, false, Array.Empty<byte>(), DateTime.MinValue);
            }

            public bool MatchesCurrentFile()
            {
                if (File.Exists(path) != existed) return false;
                if (!existed) return true;
                return File.GetLastWriteTimeUtc(path) == lastWriteTimeUtc &&
                       File.ReadAllBytes(path).SequenceEqual(contents);
            }
        }
    }
}

using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace ContinentGuardian
{
    /// <summary>
    /// Opt-in visual QA hook. It is inert during normal play and only runs when the
    /// standalone player receives -guardianCapture &lt;png path&gt;.
    /// </summary>
    public sealed class GuardianVisualCapture : MonoBehaviour
    {
        private string outputPath;
        private bool captureGameplay;
        private bool captureHud;
        private string captureScreen = "title";
        private int capturePlayerCount = 4;
        private int captureWidth;
        private int captureHeight;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void InstallFromCommandLine()
        {
            string[] arguments = Environment.GetCommandLineArgs();
            int captureIndex = Array.FindIndex(arguments,
                argument => string.Equals(argument, "-guardianCapture", StringComparison.OrdinalIgnoreCase));
            if (captureIndex < 0 || captureIndex + 1 >= arguments.Length)
            {
                return;
            }

            var captureObject = new GameObject("Guardian Visual Capture");
            DontDestroyOnLoad(captureObject);
            var capture = captureObject.AddComponent<GuardianVisualCapture>();
            capture.outputPath = Path.GetFullPath(arguments[captureIndex + 1]);
            capture.captureGameplay = Array.Exists(arguments,
                argument => string.Equals(argument, "-guardianCaptureGame", StringComparison.OrdinalIgnoreCase));
            capture.captureHud = Array.Exists(arguments,
                argument => string.Equals(argument, "-guardianCaptureHud", StringComparison.OrdinalIgnoreCase));
            int screenIndex = Array.FindIndex(arguments,
                argument => string.Equals(argument, "-guardianCaptureScreen",
                    StringComparison.OrdinalIgnoreCase));
            if (screenIndex >= 0 && screenIndex + 1 < arguments.Length)
            {
                capture.captureScreen = arguments[screenIndex + 1].Trim().ToLowerInvariant();
                capture.captureGameplay = capture.captureGameplay ||
                    capture.captureScreen == "gameplay" || capture.captureScreen == "pause" ||
                    capture.captureScreen == "help";
                capture.captureHud = true;
            }
            int playerCountIndex = Array.FindIndex(arguments,
                argument => string.Equals(argument, "-guardianCapturePlayers",
                    StringComparison.OrdinalIgnoreCase));
            if (playerCountIndex >= 0 && playerCountIndex + 1 < arguments.Length &&
                int.TryParse(arguments[playerCountIndex + 1], out int requestedPlayers))
            {
                capture.capturePlayerCount = Mathf.Clamp(requestedPlayers, 3, 4);
            }

            capture.captureWidth = ReadPositiveIntArgument(arguments, "-screen-width");
            capture.captureHeight = ReadPositiveIntArgument(arguments, "-screen-height");
            if (capture.captureWidth > 0 && capture.captureHeight > 0)
            {
                // Player preferences are applied during bootstrap and can otherwise replace
                // Unity's command-line window size. Capture runs are opt-in, so re-apply the
                // requested size without persisting it to the player's settings.
                Screen.SetResolution(capture.captureWidth, capture.captureHeight,
                    FullScreenMode.Windowed);
            }
        }

        private static int ReadPositiveIntArgument(string[] arguments, string argumentName)
        {
            int index = Array.FindIndex(arguments,
                argument => string.Equals(argument, argumentName,
                    StringComparison.OrdinalIgnoreCase));
            if (index < 0 || index + 1 >= arguments.Length ||
                !int.TryParse(arguments[index + 1], out int value))
            {
                return 0;
            }
            return Mathf.Max(1, value);
        }

        private IEnumerator Start()
        {
            yield return null;
            yield return new WaitForEndOfFrame();

            GuardianUI ui = FindFirstObjectByType<GuardianUI>();
            if (captureScreen == "newgame" && ui != null)
            {
                ui.OpenNewGameSetupScreen();
                yield return null;
                yield return new WaitForEndOfFrame();
            }

            if (captureGameplay)
            {
                if (captureHud)
                {
                    // Allow the external QA harness to expose the native window at an
                    // off-screen position so IMGUI can be included in ScreenCapture.
                    yield return new WaitForSecondsRealtime(6f);
                }
                GuardianGameController controller = FindFirstObjectByType<GuardianGameController>();
                if (controller != null && !controller.IsUsingTemporaryAutomationPersistence)
                {
                    string automationDirectory = Path.Combine(Path.GetTempPath(),
                        "ContinentGuardianVisualQA");
                    Directory.CreateDirectory(automationDirectory);
                    string automationSavePath = Path.Combine(automationDirectory,
                        "capture_" + Guid.NewGuid().ToString("N") + ".json");
                    if (!controller.TryUseTemporaryAutomationPersistence(automationSavePath,
                            out string persistenceFailure))
                    {
                        Debug.LogWarning("[Continent Guardian] Visual QA persistence sandbox " +
                                         "could not be enabled: " + persistenceFailure);
                    }
                }
                if (controller != null && !controller.HasGame)
                {
                    controller.StartNewGame(capturePlayerCount);
                }
                if (controller != null && controller.HasGame &&
                    controller.State.Phase == GamePhase.Setup)
                {
                    int[] candidates = controller.GetStartingTerritoryCandidateIndices();
                    if (candidates.Length > 0)
                    {
                        controller.SelectTile(candidates[0]);
                        controller.ConfirmStartingTerritory();
                    }
                    else
                    {
                        Debug.LogWarning(
                            "[Continent Guardian] Gameplay capture could not find a starting-territory candidate.");
                    }
                }
                yield return null;
                yield return new WaitForEndOfFrame();

                if (ui != null && captureScreen != "help")
                {
                    // A first-time game can open the guided tutorial automatically. QA captures
                    // for gameplay and pause need the actual responsive HUD, not that modal.
                    ui.ResumeGameplayScreen();
                    yield return null;
                    yield return new WaitForEndOfFrame();
                }

                if (captureScreen == "pause" && ui != null)
                {
                    ui.OpenPauseScreen();
                    yield return null;
                    yield return new WaitForEndOfFrame();
                }
                else if (captureScreen == "help" && ui != null)
                {
                    ui.OpenHelpScreen();
                    yield return null;
                    yield return new WaitForEndOfFrame();
                }

                if (!captureHud)
                {
                    string gameplayDirectory = Path.GetDirectoryName(outputPath);
                    if (!string.IsNullOrEmpty(gameplayDirectory))
                    {
                        Directory.CreateDirectory(gameplayDirectory);
                    }
                    CaptureWorldCamera(outputPath);
                    Debug.Log("[Continent Guardian] Off-screen gameplay capture written: " + outputPath);
                    yield return null;
                    Application.Quit(0);
                    yield break;
                }
            }

            // Give an off-screen QA window enough time to finish font and mesh uploads.
            yield return new WaitForSecondsRealtime(captureHud ? 2f : 1.5f);
            yield return new WaitForEndOfFrame();

            string directory = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            ScreenCapture.CaptureScreenshot(outputPath, 1);
            Debug.Log("[Continent Guardian] Visual capture requested: " + outputPath);
            yield return new WaitForEndOfFrame();
            yield return new WaitForSecondsRealtime(1.0f);
            Application.Quit(0);
        }

        private static void CaptureWorldCamera(string path)
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                throw new InvalidOperationException("Main Camera was not found for visual QA capture.");
            }

            const int width = 1280;
            const int height = 720;
            var renderTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var screenshot = new Texture2D(width, height, TextureFormat.RGB24, false);
            RenderTexture previousActive = RenderTexture.active;
            RenderTexture previousTarget = camera.targetTexture;

            try
            {
                camera.targetTexture = renderTexture;
                RenderTexture.active = renderTexture;
                camera.Render();
                screenshot.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                screenshot.Apply(false, false);
                File.WriteAllBytes(path, screenshot.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                renderTexture.Release();
                Destroy(renderTexture);
                Destroy(screenshot);
            }
        }
    }
}

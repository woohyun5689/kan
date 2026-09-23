using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace ContinentGuardian
{
    [DefaultExecutionOrder(-1000)]
    public sealed class GuardianBootstrap : MonoBehaviour
    {
        private static GuardianBootstrap _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeBootstrap()
        {
            if (FindFirstObjectByType<GuardianBootstrap>() != null)
            {
                return;
            }

            var root = new GameObject("Continent Guardian");
            root.AddComponent<GuardianBootstrap>();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            Application.runInBackground = true;
            GuardianPlayerSettings.EnsureLoaded();
            GuardianPlayerSettings.ApplyDisplaySettings();

            var worldCamera = EnsureCamera();
            EnsureEventSystem();

            var game = GetComponent<GuardianGameController>();
            if (game == null)
            {
                game = gameObject.AddComponent<GuardianGameController>();
            }

            var presentation = GetComponent<GuardianUI>();
            if (presentation == null)
            {
                presentation = gameObject.AddComponent<GuardianUI>();
            }

            var feedback = GetComponent<GuardianFeedback>();
            if (feedback == null)
            {
                feedback = gameObject.AddComponent<GuardianFeedback>();
            }

            var worldFeedback = GetComponent<GuardianWorldFeedback>();
            if (worldFeedback == null)
            {
                worldFeedback = gameObject.AddComponent<GuardianWorldFeedback>();
            }

            presentation.Initialize(game, worldCamera);
            feedback.Initialize(game);
            worldFeedback.Initialize(game, worldCamera);
        }

        private static Camera EnsureCamera()
        {
            var worldCamera = Camera.main;
            if (worldCamera == null)
            {
                var cameraObject = new GameObject("Main Camera");
                cameraObject.tag = "MainCamera";
                worldCamera = cameraObject.AddComponent<Camera>();
                cameraObject.AddComponent<AudioListener>();
            }

            worldCamera.orthographic = true;
            worldCamera.orthographicSize = 7.95f;
            worldCamera.transform.position = new Vector3(0.015f, 0.56f, -10f);
            worldCamera.clearFlags = CameraClearFlags.SolidColor;
            worldCamera.backgroundColor = new Color32(8, 18, 31, 255);
            worldCamera.nearClipPlane = 0.1f;
            worldCamera.farClipPlane = 100f;
            return worldCamera;
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
            {
                return;
            }

            var eventObject = new GameObject("EventSystem");
            eventObject.AddComponent<EventSystem>();
            eventObject.AddComponent<InputSystemUIInputModule>();
        }
    }
}

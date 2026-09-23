using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ContinentGuardian;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace ContinentGuardian.Editor
{
    /// <summary>
    /// Creates and verifies the minimal scene used by the offline rules prototype.
    /// Every public method can also be called with Unity's -executeMethod argument.
    /// </summary>
    public static class GuardianProjectSetup
    {
        private const string SceneDirectory = "Assets/Scenes";
        private const string ScenePath = SceneDirectory + "/Main.unity";
        private const string RendererAssetPath = "Assets/Settings/Renderer2D.asset";
        private const string PipelineAssetPath = "Assets/Settings/UniversalRP.asset";
        private const string KoreanFontAssetPath =
            "Assets/Resources/Fonts/NotoSansKR-VF.otf";
        private const string KoreanFontLicensePath =
            "Assets/Resources/Fonts/LICENSE-NotoSansKR.txt";
        private const string CompanyName = "Continent Guardian";
        private const string ProductName = "대륙의 수호자";
        private const string BuildRelativePath = "Build/ContinentGuardian.exe";

        [MenuItem("Tools/Continent Guardian/1. Configure Project")]
        public static void Configure()
        {
            if (!CanStartEditorOperation("프로젝트 설정"))
            {
                return;
            }

            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                Debug.Log("[Continent Guardian] 현재 신을 저장하지 않아 프로젝트 설정을 취소했습니다.");
                return;
            }

            try
            {
                EnsureAssetFolder(SceneDirectory);
                ConfigurePlayerSettings();
                ConfigureRenderPipeline();

                Scene scene = OpenOrCreateMainScene();
                GameObject bootstrapObject = ConfigureMainScene(scene);

                if (!EditorSceneManager.SaveScene(scene, ScenePath))
                {
                    throw new InvalidOperationException($"신을 저장하지 못했습니다: {ScenePath}");
                }

                ConfigureBuildSettings();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                if (!Application.isBatchMode)
                {
                    Selection.activeGameObject = bootstrapObject;
                }

                Debug.Log($"[Continent Guardian] 프로젝트 설정 완료: {ScenePath} (1920x1080, 입력 방식 Both)");
            }
            catch (Exception exception)
            {
                ReportFailure("프로젝트 설정", new[] { exception.ToString() });
            }
        }

        [MenuItem("Tools/Continent Guardian/2. Validate Prototype")]
        public static void ValidatePrototype()
        {
            IReadOnlyList<string> errors = GetValidationErrors();
            if (errors.Count > 0)
            {
                ReportFailure("프로토타입 검증", errors);
                return;
            }

            Debug.Log("[Continent Guardian] 프로토타입 검증 통과: 컴파일, URP 2D, 핵심 에셋, Main 신, 빌드 설정이 정상입니다.");
        }

        /// <summary>
        /// Returns the same validation result used by the Editor menu without exiting Unity.
        /// This is intentionally public so Unity CLI Pipeline commands can return structured errors.
        /// </summary>
        public static IReadOnlyList<string> GetValidationErrors()
        {
            return CollectValidationErrors();
        }

        [MenuItem("Tools/Continent Guardian/3. Build Windows")]
        public static void BuildWindows()
        {
            if (!CanStartEditorOperation("Windows 빌드"))
            {
                return;
            }

            List<string> errors = CollectValidationErrors();
            if (errors.Count > 0)
            {
                ReportFailure("Windows 빌드 전 검증", errors);
                return;
            }

            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
            {
                ReportFailure("Windows 빌드", new[] { "Unity Hub에서 Windows Build Support 모듈을 설치해야 합니다." });
                return;
            }

            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName
                ?? throw new InvalidOperationException("프로젝트 루트 경로를 계산할 수 없습니다.");
            string outputPath = Path.Combine(projectRoot, BuildRelativePath.Replace('/', Path.DirectorySeparatorChar));
            string outputDirectory = Path.GetDirectoryName(outputPath)
                ?? throw new InvalidOperationException("빌드 폴더 경로를 계산할 수 없습니다.");

            Directory.CreateDirectory(outputDirectory);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = outputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded || !File.Exists(outputPath))
            {
                ReportFailure(
                    "Windows 빌드",
                    new[]
                    {
                        $"빌드 결과: {report.summary.result}",
                        $"오류 {report.summary.totalErrors}개, 경고 {report.summary.totalWarnings}개",
                        $"예상 출력: {outputPath}"
                    });
                return;
            }

            Debug.Log($"[Continent Guardian] Windows 빌드 완료: {outputPath} ({report.summary.totalSize:N0} bytes)");
        }

        private static bool CanStartEditorOperation(string operationName)
        {
            var errors = new List<string>();
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                errors.Add("Play Mode를 종료한 후 실행하세요.");
            }

            if (EditorApplication.isCompiling)
            {
                errors.Add("스크립트를 컴파일하는 중입니다. 컴파일이 끝난 후 다시 실행하세요.");
            }

            if (BuildPipeline.isBuildingPlayer)
            {
                errors.Add("다른 플레이어 빌드가 진행 중입니다. 완료된 후 다시 실행하세요.");
            }

            if (EditorUtility.scriptCompilationFailed)
            {
                errors.Add("스크립트 컴파일 오류가 있습니다. Console의 오류를 먼저 해결하세요.");
            }

            if (errors.Count == 0)
            {
                return true;
            }

            ReportFailure(operationName, errors);
            return false;
        }

        private static void ConfigurePlayerSettings()
        {
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.productName = ProductName;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;

            if (!TrySetActiveInputHandler(2, out string inputError))
            {
                throw new InvalidOperationException(inputError);
            }
        }

        private static void ConfigureRenderPipeline()
        {
            UniversalRenderPipelineAsset pipeline =
                AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelineAssetPath);
            Renderer2DData renderer = AssetDatabase.LoadAssetAtPath<Renderer2DData>(RendererAssetPath);
            if (pipeline == null || renderer == null)
            {
                throw new InvalidOperationException(
                    "UniversalRP 또는 Renderer2D 에셋을 올바른 형식으로 불러올 수 없습니다.");
            }

            var serializedPipeline = new SerializedObject(pipeline);
            serializedPipeline.Update();
            SerializedProperty rendererDataList =
                serializedPipeline.FindProperty("m_RendererDataList");
            SerializedProperty defaultRendererIndex =
                serializedPipeline.FindProperty("m_DefaultRendererIndex");
            if (rendererDataList == null || defaultRendererIndex == null)
            {
                throw new InvalidOperationException(
                    "UniversalRP의 2D Renderer 연결 속성을 찾을 수 없습니다.");
            }

            if (rendererDataList.arraySize < 1) rendererDataList.arraySize = 1;
            rendererDataList.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            defaultRendererIndex.intValue = 0;
            serializedPipeline.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);

            GraphicsSettings.defaultRenderPipeline = pipeline;
            int originalQualityLevel = QualitySettings.GetQualityLevel();
            try
            {
                for (int index = 0; index < QualitySettings.names.Length; index++)
                {
                    QualitySettings.SetQualityLevel(index, false);
                    QualitySettings.renderPipeline = pipeline;
                }
            }
            finally
            {
                QualitySettings.SetQualityLevel(originalQualityLevel, false);
            }
        }

        private static Scene OpenOrCreateMainScene()
        {
            Scene loadedScene = SceneManager.GetSceneByPath(ScenePath);
            if (loadedScene.IsValid() && loadedScene.isLoaded)
            {
                return loadedScene;
            }

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                return EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            return EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        private static GameObject ConfigureMainScene(Scene scene)
        {
            Camera camera = FindFirstComponentInScene<Camera>(scene);
            if (camera == null)
            {
                var cameraObject = new GameObject("Main Camera");
                SceneManager.MoveGameObjectToScene(cameraObject, scene);
                camera = cameraObject.AddComponent<Camera>();
            }

            camera.gameObject.name = "Main Camera";
            camera.gameObject.tag = "MainCamera";
            camera.orthographic = true;
            camera.orthographicSize = 7.95f;
            camera.transform.position = new Vector3(0.015f, 0.56f, -10f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(8, 18, 31, 255);
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;

            if (FindFirstComponentInScene<AudioListener>(scene) == null)
            {
                camera.gameObject.AddComponent<AudioListener>();
            }

            GuardianBootstrap bootstrap = FindFirstComponentInScene<GuardianBootstrap>(scene);
            if (bootstrap == null)
            {
                var bootstrapObject = new GameObject("Game Bootstrap");
                SceneManager.MoveGameObjectToScene(bootstrapObject, scene);
                bootstrap = bootstrapObject.AddComponent<GuardianBootstrap>();
            }

            bootstrap.gameObject.name = "Game Bootstrap";
            EditorSceneManager.MarkSceneDirty(scene);
            return bootstrap.gameObject;
        }

        private static T FindFirstComponentInScene<T>(Scene scene) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T component = root.GetComponentInChildren<T>(true);
                if (component != null)
                {
                    return component;
                }
            }

            return null;
        }

        private static void ConfigureBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };

            foreach (EditorBuildSettingsScene existingScene in EditorBuildSettings.scenes)
            {
                if (!string.Equals(existingScene.path, ScenePath, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(existingScene.path, "Assets/Scenes/SampleScene.unity",
                        StringComparison.OrdinalIgnoreCase))
                {
                    scenes.Add(existingScene);
                }
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static List<string> CollectValidationErrors()
        {
            var errors = new List<string>();

            if (EditorApplication.isCompiling)
            {
                errors.Add("현재 스크립트 컴파일 중입니다.");
            }

            if (EditorUtility.scriptCompilationFailed)
            {
                errors.Add("스크립트 컴파일이 실패했습니다.");
            }

            RequireAsset(ScenePath, "Main 플레이 신", errors);
            RequireAsset(RendererAssetPath, "2D Renderer 에셋", errors);
            RequireAsset(PipelineAssetPath, "Universal Render Pipeline 에셋", errors);
            RequireAsset(KoreanFontAssetPath, "내장 한글 글꼴", errors);
            RequireAsset(KoreanFontLicensePath, "내장 한글 글꼴 라이선스", errors);

            if (!GuardianArtCatalog.HasRequiredArt(out string missingArtPath))
            {
                errors.Add("필수 게임 아트가 없습니다: Resources/" + missingArtPath);
            }

            if (!HasGuardianBootstrapScript())
            {
                errors.Add("GuardianBootstrap MonoBehaviour 스크립트를 Assets에서 찾지 못했습니다.");
            }

            ValidateBuildSettings(errors);
            ValidatePlayerSettings(errors);
            ValidateRenderPipelineSettings(errors);

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                ValidateMainSceneContents(errors);
            }

            return errors;
        }

        private static void RequireAsset(string path, string description, ICollection<string> errors)
        {
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path) == null)
            {
                errors.Add($"{description}이(가) 없습니다: {path}");
            }
        }

        private static bool HasGuardianBootstrapScript()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
                if (script != null && script.GetClass() == typeof(GuardianBootstrap))
                {
                    return true;
                }
            }

            return false;
        }

        private static void ValidateBuildSettings(ICollection<string> errors)
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            if (scenes.Length == 0 ||
                !scenes[0].enabled ||
                !string.Equals(scenes[0].path, ScenePath, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"Build Settings의 첫 번째 활성 신이 {ScenePath}이어야 합니다.");
            }
            if (scenes.Any(scene => scene.enabled &&
                                    string.Equals(scene.path, "Assets/Scenes/SampleScene.unity",
                                        StringComparison.OrdinalIgnoreCase)))
            {
                errors.Add("기본 SampleScene은 제품 빌드에 포함하면 안 됩니다.");
            }
        }

        private static void ValidatePlayerSettings(ICollection<string> errors)
        {
            if (PlayerSettings.defaultScreenWidth != 1920 || PlayerSettings.defaultScreenHeight != 1080)
            {
                errors.Add("Player Settings의 기본 해상도가 1920x1080이 아닙니다.");
            }

            if (!string.Equals(PlayerSettings.companyName, CompanyName, StringComparison.Ordinal) ||
                !string.Equals(PlayerSettings.productName, ProductName, StringComparison.Ordinal))
            {
                errors.Add("회사명 또는 제품명이 프로토타입 설정과 다릅니다.");
            }

            if (!TryReadActiveInputHandler(out int activeInputHandler, out string inputError))
            {
                errors.Add(inputError);
            }
            else if (activeInputHandler != 2)
            {
                errors.Add("입력 처리가 Both(2)가 아닙니다. Configure Project를 다시 실행하세요.");
            }
        }

        private static void ValidateRenderPipelineSettings(ICollection<string> errors)
        {
            UniversalRenderPipelineAsset pipeline =
                AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelineAssetPath);
            Renderer2DData renderer = AssetDatabase.LoadAssetAtPath<Renderer2DData>(RendererAssetPath);
            var qualityPipelines = new List<RenderPipelineAsset>();
            for (int index = 0; index < QualitySettings.names.Length; index++)
            {
                qualityPipelines.Add(QualitySettings.GetRenderPipelineAssetAt(index));
            }

            ValidateRenderPipelineAssignments(
                pipeline, renderer, GraphicsSettings.defaultRenderPipeline, qualityPipelines, errors);
        }

        internal static IReadOnlyList<string> GetRenderPipelineValidationErrorsForTests(
            RenderPipelineAsset graphicsPipeline,
            IReadOnlyList<RenderPipelineAsset> qualityPipelines)
        {
            var errors = new List<string>();
            ValidateRenderPipelineAssignments(
                AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelineAssetPath),
                AssetDatabase.LoadAssetAtPath<Renderer2DData>(RendererAssetPath),
                graphicsPipeline,
                qualityPipelines,
                errors);
            return errors;
        }

        private static void ValidateRenderPipelineAssignments(
            UniversalRenderPipelineAsset pipeline,
            Renderer2DData renderer,
            RenderPipelineAsset graphicsPipeline,
            IReadOnlyList<RenderPipelineAsset> qualityPipelines,
            ICollection<string> errors)
        {
            if (pipeline == null)
            {
                errors.Add($"Universal Render Pipeline 에셋 형식이 올바르지 않습니다: {PipelineAssetPath}");
                return;
            }
            if (renderer == null)
            {
                errors.Add($"2D Renderer 에셋 형식이 올바르지 않습니다: {RendererAssetPath}");
                return;
            }
            if (graphicsPipeline != pipeline)
            {
                errors.Add("Graphics Settings의 기본 Render Pipeline이 UniversalRP가 아닙니다.");
            }

            int qualityCount = QualitySettings.names.Length;
            if (qualityPipelines == null || qualityPipelines.Count != qualityCount)
            {
                errors.Add("Quality Settings의 Render Pipeline 목록을 확인할 수 없습니다.");
            }
            else
            {
                for (int index = 0; index < qualityCount; index++)
                {
                    if (qualityPipelines[index] != pipeline)
                    {
                        errors.Add("Quality Settings '" + QualitySettings.names[index] +
                                   "'의 Render Pipeline이 UniversalRP가 아닙니다.");
                    }
                }
            }

            var serializedPipeline = new SerializedObject(pipeline);
            serializedPipeline.Update();
            SerializedProperty rendererDataList =
                serializedPipeline.FindProperty("m_RendererDataList");
            SerializedProperty defaultRendererIndex =
                serializedPipeline.FindProperty("m_DefaultRendererIndex");
            int rendererIndex = defaultRendererIndex?.intValue ?? -1;
            if (rendererDataList == null || rendererIndex < 0 ||
                rendererIndex >= rendererDataList.arraySize ||
                rendererDataList.GetArrayElementAtIndex(rendererIndex).objectReferenceValue != renderer)
            {
                errors.Add("UniversalRP의 기본 Renderer가 Renderer2D 에셋에 연결되지 않았습니다.");
            }
        }

        private static void ValidateMainSceneContents(ICollection<string> errors)
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool openedForValidation = !(scene.IsValid() && scene.isLoaded);

            try
            {
                if (openedForValidation)
                {
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                }

                Camera camera = FindFirstComponentInScene<Camera>(scene);
                if (camera == null || !camera.orthographic)
                {
                    errors.Add("Main 신에 정사 투영(Orthographic) Camera가 없습니다.");
                }

                if (FindFirstComponentInScene<GuardianBootstrap>(scene) == null)
                {
                    errors.Add("Main 신에 GuardianBootstrap 컴포넌트가 없습니다.");
                }
            }
            catch (Exception exception)
            {
                errors.Add($"Main 신을 검증하는 중 예외가 발생했습니다: {exception.Message}");
            }
            finally
            {
                if (openedForValidation && scene.IsValid() && scene.isLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static bool TrySetActiveInputHandler(int value, out string error)
        {
            if (!TryGetActiveInputHandlerProperty(out SerializedObject settings, out SerializedProperty property, out error))
            {
                return false;
            }

            property.intValue = value;
            settings.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        private static bool TryReadActiveInputHandler(out int value, out string error)
        {
            value = -1;
            if (!TryGetActiveInputHandlerProperty(out SerializedObject settings, out SerializedProperty property, out error))
            {
                return false;
            }

            settings.Update();
            value = property.intValue;
            return true;
        }

        private static bool TryGetActiveInputHandlerProperty(
            out SerializedObject settings,
            out SerializedProperty property,
            out string error)
        {
            settings = null;
            property = null;
            error = null;

            UnityEngine.Object[] playerSettingsAssets =
                AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (playerSettingsAssets == null || playerSettingsAssets.Length == 0)
            {
                error = "ProjectSettings/ProjectSettings.asset을 불러올 수 없습니다.";
                return false;
            }

            settings = new SerializedObject(playerSettingsAssets[0]);
            settings.Update();
            property = settings.FindProperty("activeInputHandler");
            if (property == null)
            {
                error = "Player Settings의 activeInputHandler 속성을 찾지 못했습니다.";
                return false;
            }

            return true;
        }

        private static void EnsureAssetFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
            {
                return;
            }

            string parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
            string name = Path.GetFileName(folderPath);
            if (string.IsNullOrEmpty(parent) || string.IsNullOrEmpty(name))
            {
                throw new InvalidOperationException($"에셋 폴더 경로가 잘못되었습니다: {folderPath}");
            }

            if (!AssetDatabase.IsValidFolder(parent))
            {
                EnsureAssetFolder(parent);
            }

            AssetDatabase.CreateFolder(parent, name);
        }

        private static void ReportFailure(string operationName, IReadOnlyList<string> errors)
        {
            string message = operationName + " 실패\n- " + string.Join("\n- ", errors);
            Debug.LogError("[Continent Guardian] " + message);

            if (Application.isBatchMode)
            {
                EditorApplication.Exit(1);
                return;
            }

            EditorUtility.DisplayDialog(operationName + " 실패", message, "확인");
        }
    }
}

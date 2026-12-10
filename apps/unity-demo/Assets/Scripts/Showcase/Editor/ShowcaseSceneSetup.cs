#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace Milestro.Demo.Showcase
{
    public static class ShowcaseSceneSetup
    {
        private const string DemoScenePath = "Assets/Scenes/Demo.unity";

        [MenuItem("Milestro/Setup Panoramic Showcase Scene")]
        public static void SetupPanoramicSceneMenu()
        {
            SetupSceneInternal(saveAndExit: false);
        }

        public static void SetupPanoramicSceneBatch()
        {
            SetupSceneInternal(saveAndExit: true);
        }

        private static void SetupSceneInternal(bool saveAndExit)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            var cam = cameraGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = ShowcaseTheme.Dark.Canvas;
            cam.orthographic = true;
            cameraGo.AddComponent<AudioListener>();

            var eventSystemGo = new GameObject("EventSystem");
            eventSystemGo.AddComponent<EventSystem>();
            var inputSystemUiType = System.Type.GetType(
                "UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (inputSystemUiType != null)
            {
                eventSystemGo.AddComponent(inputSystemUiType);
            }
            else
            {
                eventSystemGo.AddComponent<StandaloneInputModule>();
            }

            var showcaseGo = new GameObject("MilestroShowcase");
            showcaseGo.AddComponent<MilestroShowcaseController>();

            bool saved = EditorSceneManager.SaveScene(scene, DemoScenePath);
            if (!saved)
            {
                Debug.LogError("[ShowcaseSceneSetup] Failed to save " + DemoScenePath);
                if (saveAndExit) EditorApplication.Exit(1);
                return;
            }

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(DemoScenePath, true)
            };
            AssetDatabase.SaveAssets();
            Debug.Log("[ShowcaseSceneSetup] Saved panoramic showcase scene to " + DemoScenePath);
        }
    }
}
#endif

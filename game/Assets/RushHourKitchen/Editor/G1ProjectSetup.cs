using System.IO;
using RHK.Bootstrap;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace RHK.Editor
{
    /// <summary>Reproducible, native-editor creation of the diagnostic G1 scene.</summary>
    public static class G1ProjectSetup
    {
        public const string ScenePath = "Assets/RushHourKitchen/Scenes/G1Foundation.unity";
        private const string ResourcesPath = "Assets/RushHourKitchen/UI/Resources/";

        [MenuItem("Rush Hour Kitchen/G1/Create diagnostic scene")]
        public static void Configure()
        {
            Directory.CreateDirectory("Assets/RushHourKitchen/Scenes");
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(ResourcesPath + "HarnessPanelSettings.asset");
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, ResourcesPath + "HarnessPanelSettings.asset");
            }
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1366, 768);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = .5f;
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ResourcesPath + "HarnessTheme.tss");
            EditorUtility.SetDirty(panel);
            ConfigureInput();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 5;
            camera.backgroundColor = new Color(.83f, .8f, .72f); camera.clearFlags = CameraClearFlags.SolidColor;
            cameraObject.AddComponent<AudioListener>(); cameraObject.AddComponent<CinemachineBrain>();
            var rigObject = new GameObject("G1 Cinemachine Camera");
            var rig = rigObject.AddComponent<CinemachineCamera>();
            rig.transform.SetPositionAndRotation(new Vector3(7, 8, -7), Quaternion.Euler(40, -45, 0));
            var lens = rig.Lens; lens.ModeOverride = LensSettings.OverrideModes.Orthographic;
            lens.OrthographicSize = 5; lens.NearClipPlane = .1f; lens.FarClipPlane = 100; rig.Lens = lens;
            cameraObject.transform.SetPositionAndRotation(rig.transform.position, rig.transform.rotation);
            var light = new GameObject("G1 Light").AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.2f;
            light.transform.rotation = Quaternion.Euler(50, -30, 0);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "G1 Diagnostic Floor"; floor.transform.localScale = new Vector3(.5f, 1, .4f);
            var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = "G1 Diagnostic Scale Marker"; marker.transform.position = new Vector3(0, .5f, 0);
            var appObject = new GameObject("App Scope");
            appObject.SetActive(false);
            cameraObject.transform.SetParent(appObject.transform, true);
            rigObject.transform.SetParent(appObject.transform, true);
            light.transform.SetParent(appObject.transform, true);
            floor.transform.SetParent(appObject.transform, true);
            marker.transform.SetParent(appObject.transform, true);
            var app = appObject.AddComponent<AppLifetimeScope>(); app.SceneCamera = rig;
            appObject.SetActive(true);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.companyName = "RushHourKitchen";
            PlayerSettings.productName = "Rush Hour Kitchen";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.memorySize = 256;
            AssetDatabase.SaveAssets();
            Debug.Log("G1_SETUP_COMPLETE " + ScenePath);
        }

        private static void ConfigureInput()
        {
            ConfigureInputSettings();
            const string path = "Assets/RushHourKitchen/Input/G1InputActions.inputactions";
            if (!File.Exists(path))
            {
                var asset = ScriptableObject.CreateInstance<InputActionAsset>();
                var ui = asset.AddActionMap("UI");
                ui.AddAction("Point", InputActionType.PassThrough, "<Pointer>/position", expectedControlLayout: "Vector2");
                ui.AddAction("Click", InputActionType.PassThrough, "<Mouse>/leftButton", expectedControlLayout: "Button");
                ui.AddAction("RightClick", InputActionType.PassThrough, "<Mouse>/rightButton", expectedControlLayout: "Button");
                ui.AddAction("MiddleClick", InputActionType.PassThrough, "<Mouse>/middleButton", expectedControlLayout: "Button");
                ui.AddAction("ScrollWheel", InputActionType.PassThrough, "<Mouse>/scroll", expectedControlLayout: "Vector2");
                var navigate = ui.AddAction("Navigate", InputActionType.PassThrough, expectedControlLayout: "Vector2");
                navigate.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow").With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
                var submit = ui.AddAction("Submit", InputActionType.Button, "<Keyboard>/enter"); submit.AddBinding("<Keyboard>/space");
                ui.AddAction("Cancel", InputActionType.Button, "<Keyboard>/escape");
                File.WriteAllText(path, asset.ToJson());
                Object.DestroyImmediate(asset);
                AssetDatabase.ImportAsset(path);
            }
            InputSystem.actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(path);
        }

        [MenuItem("Rush Hour Kitchen/G1/Configure supported input devices")]
        public static void ConfigureInputSettings()
        {
            const string path = "Assets/RushHourKitchen/Input/G1InputSettings.asset";
            const string configKey = "com.unity.input.settings";
            var settings = AssetDatabase.LoadAssetAtPath<InputSettings>(path);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<InputSettings>();
                AssetDatabase.CreateAsset(settings, path);
            }
            // Persist before player initialization; unsupported native controllers must
            // never be instantiated and then removed by a scene-time workaround.
            settings.supportedDevices = new UnityEngine.InputSystem.Utilities.ReadOnlyArray<string>(new[] { "Keyboard", "Mouse" });
            settings.scrollDeltaBehavior = InputSettings.ScrollDeltaBehavior.UniformAcrossAllPlatforms;
            InputSystem.settings = settings;
            EditorBuildSettings.AddConfigObject(configKey, settings, true);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Debug.Log("G1_INPUT_SETTINGS_COMPLETE Keyboard,Mouse " + path);
        }
    }
}

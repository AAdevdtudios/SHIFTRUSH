using System.Linq;
using ShiftRush.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace ShiftRush.EditorTools
{
    /// <summary>Moves the authored menu scene to the UI Toolkit document after preserving the previous canvas.</summary>
    public static class InstallPrintMenu
    {
        const string Folder = "Assets/_ShiftRush/Resources/IllegalPrint/";
        const string Archive = "Assets/_ShiftRush/Prefabs/MainMenuLegacy.prefab";

        [MenuItem("SHIFT RUSH/Menu/Install Illegal Print Document")]
        public static void InstallInMainMenu()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.name != "MainMenu")
            {
                Debug.LogWarning("Open MainMenu in Edit Mode to install Illegal Print.");
                return;
            }
            if (!Install(scene)) return;
            EditorSceneManager.SaveScene(scene);
        }

        internal static bool Install(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            if (roots.Any(root => root.GetComponent<PrintMenuDocument>() != null)) return true;
            var legacy = roots.FirstOrDefault(root => root.name == "Canvas - SHIFT RUSH");
            var backdrop = roots.FirstOrDefault(root => root.name == "Canvas - Track Backdrop");
            var room = roots.Select(root => root.GetComponent<Showroom>()).FirstOrDefault(value => value != null);
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Folder + "IllegalPrint.uxml");
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Folder + "RuntimeTheme.tss");
            if (legacy == null || room == null || tree == null || theme == null)
            {
                Debug.LogError("Illegal Print requires the authored MainMenu, showroom, document, and runtime theme.");
                return false;
            }
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(Archive) && !ArchiveScene(roots)) return false;

            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(Folder + "PanelSettings.asset");
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                panel.themeStyleSheet = theme;
                panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                panel.referenceResolution = new Vector2Int(1920, 1080);
                panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                panel.match = .5f;
                AssetDatabase.CreateAsset(panel, Folder + "PanelSettings.asset");
            }

            var menu = new GameObject("Illegal Print Menu");
            Undo.RegisterCreatedObjectUndo(menu, "Install Illegal Print menu");
            var document = menu.AddComponent<UIDocument>();
            document.panelSettings = panel;
            document.visualTreeAsset = tree;
            var controller = menu.AddComponent<PrintMenuDocument>();
            var controllerFields = new SerializedObject(controller);
            controllerFields.FindProperty("showroom").objectReferenceValue = room;
            controllerFields.FindProperty("headlineFont").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Font>("Assets/_ShiftRush/Art/Fonts/BigShouldersDisplay-Black.ttf");
            controllerFields.FindProperty("monoFont").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Font>("Assets/_ShiftRush/Art/Fonts/JetBrainsMono-Bold.ttf");
            controllerFields.ApplyModifiedProperties();
            menu.AddComponent<TheFeed>();
            CopyService(legacy.GetComponentInChildren<MenuSounds>(true), menu.transform);
            CopyService(legacy.GetComponentInChildren<EventSystem>(true), menu.transform);
            Undo.DestroyObjectImmediate(legacy);
            if (backdrop != null) Undo.DestroyObjectImmediate(backdrop);
            EditorSceneManager.MarkSceneDirty(scene);
            return true;
        }

        static void CopyService(Component service, Transform host)
        {
            if (service == null) return;
            var copy = Object.Instantiate(service.gameObject, host);
            copy.name = service.name;
            copy.SetActive(true);
            Undo.RegisterCreatedObjectUndo(copy, "Keep menu service");
        }

        static bool ArchiveScene(GameObject[] roots)
        {
            var group = new GameObject("MainMenuLegacy");
            try
            {
                foreach (var root in roots) root.transform.SetParent(group.transform, true);
                PrefabUtility.SaveAsPrefabAsset(group, Archive, out bool saved);
                return saved;
            }
            finally
            {
                foreach (var root in roots) root.transform.SetParent(null, true);
                Object.DestroyImmediate(group);
            }
        }
    }
}

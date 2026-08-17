using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace FireWing.EditorTools
{
    /// <summary>
    /// FWEditör's front door: one window that launches every FireWing authoring tool and
    /// shows project health at a glance. Everything else in the suite is reachable from
    /// here so a new contributor does not have to learn the menu tree.
    /// </summary>
    public class FWEditorHub : EditorWindow
    {
        [MenuItem("FWEditor/Hub %#f", priority = 0)]
        public static void Open()
        {
            var window = GetWindow<FWEditorHub>();
            window.titleContent = new GUIContent("FWEditör");
            window.minSize = new Vector2(360, 420);
            window.Show();
        }

        void CreateGUI()
        {
            var root = rootVisualElement;
            root.style.paddingLeft = 12;
            root.style.paddingRight = 12;
            root.style.paddingTop = 12;

            root.Add(Header("FWEditör", "FireWing anime game suite"));

            root.Add(Section("Authoring"));
            root.Add(Button("Character Studio", "Body morphs, outfits, locked base layer",
                CharacterStudioWindow.Open));
            root.Add(Button("Map Editor", "Terrain sculpting, object placement, .fwmap I/O",
                MapEditorWindow.Open));
            root.Add(Button("Asset Library", "Browse and import free CC0/MIT assets",
                AssetLibraryWindow.Open));
            root.Add(Button("Toon Material Wizard", "Convert imported materials to FireWing/AnimeToon",
                ToonMaterialWizard.Open));

            root.Add(Section("Publishing"));
            root.Add(Button("Sign in to FireWing.pro", "Account used for publishing maps and servers",
                FWPublishWindow.Open));
            root.Add(Button("Build Game Client", "Player build with the FireWing bootstrap scene",
                () => FWBuildPipeline.BuildClient()));
            root.Add(Button("Build Dedicated Server", "Headless .serv host build",
                () => FWBuildPipeline.BuildServer()));

            root.Add(Section("Utilities"));
            root.Add(Button("Bake Smoothed Outline Normals", "Fixes broken outlines on hard-edged meshes",
                () => OutlineNormalBaker.BakeSelection()));
            root.Add(Button("Open Config File", "firewing.config.json in persistent data",
                () => EditorUtility.RevealInFinder(Core.FWConfig.ConfigPath)));
        }

        static VisualElement Header(string title, string subtitle)
        {
            var box = new VisualElement();
            box.style.marginBottom = 14;

            var t = new Label(title);
            t.style.fontSize = 22;
            t.style.unityFontStyleAndWeight = FontStyle.Bold;
            box.Add(t);

            var s = new Label(subtitle);
            s.style.opacity = 0.65f;
            box.Add(s);
            return box;
        }

        static VisualElement Section(string name)
        {
            var label = new Label(name.ToUpperInvariant());
            label.style.marginTop = 14;
            label.style.marginBottom = 4;
            label.style.fontSize = 10;
            label.style.opacity = 0.55f;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            return label;
        }

        static VisualElement Button(string title, string description, System.Action action)
        {
            var button = new Button(action);
            button.style.height = 46;
            button.style.marginBottom = 4;
            button.style.flexDirection = FlexDirection.Column;
            button.style.alignItems = Align.FlexStart;
            button.style.paddingLeft = 10;

            var t = new Label(title);
            t.style.unityFontStyleAndWeight = FontStyle.Bold;
            button.Add(t);

            var d = new Label(description);
            d.style.fontSize = 10;
            d.style.opacity = 0.6f;
            button.Add(d);

            return button;
        }
    }
}

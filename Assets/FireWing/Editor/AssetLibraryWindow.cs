using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FireWing.EditorTools
{
    /// <summary>
    /// Browser over tools/asset-library/manifest.json — the curated index of free
    /// (CC0 / CC-BY / MIT) anime-suitable assets the project is allowed to ship.
    ///
    /// This window never downloads anything itself; it shows the entry, its licence and
    /// the attribution string, and hands off to tools/asset-library/fetch_assets.py.
    /// Keeping the fetch in a script means the same list drives CI and a fresh clone.
    /// </summary>
    public class AssetLibraryWindow : EditorWindow
    {
        [MenuItem("FWEditor/Asset Library", priority = 12)]
        public static void Open()
        {
            var w = GetWindow<AssetLibraryWindow>();
            w.titleContent = new GUIContent("Asset Library");
            w.minSize = new Vector2(420, 480);
            w.Show();
        }

        [Serializable]
        public class ManifestEntry
        {
            public string id;
            public string name;
            public string category;     // base_mesh, base_layer, outfit, hair, prop, nature, texture, audio
            public string source;
            public string url;
            public string license;      // CC0-1.0, CC-BY-4.0, MIT, ...
            public string attribution;
            public string format;       // glb, fbx, vrm, png, wav
            public string notes;
        }

        [Serializable]
        public class Manifest
        {
            public string schemaVersion;
            public ManifestEntry[] entries;
        }

        Manifest m_Manifest;
        string m_Search = "";
        string m_Category = "";
        Vector2 m_Scroll;
        string m_LoadError;

        static string ManifestPath =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "tools", "asset-library", "manifest.json"));

        void OnEnable() => Reload();

        void Reload()
        {
            m_LoadError = null;
            try
            {
                m_Manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath));
            }
            catch (Exception e)
            {
                m_Manifest = null;
                m_LoadError = $"Could not read {ManifestPath}:\n{e.Message}";
            }
        }

        void OnGUI()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            m_Search = EditorGUILayout.TextField(m_Search, EditorStyles.toolbarSearchField);
            if (GUILayout.Button("Reload", EditorStyles.toolbarButton, GUILayout.Width(60))) Reload();
            EditorGUILayout.EndHorizontal();

            if (m_LoadError != null)
            {
                EditorGUILayout.HelpBox(m_LoadError, MessageType.Error);
                return;
            }
            if (m_Manifest?.entries == null) return;

            var categories = new List<string> { "" };
            foreach (var e in m_Manifest.entries)
                if (!string.IsNullOrEmpty(e.category) && !categories.Contains(e.category))
                    categories.Add(e.category);

            int idx = Mathf.Max(0, categories.IndexOf(m_Category));
            idx = EditorGUILayout.Popup("Category", idx,
                categories.ConvertAll(c => string.IsNullOrEmpty(c) ? "All" : c).ToArray());
            m_Category = categories[idx];

            EditorGUILayout.Space(4);
            EditorGUILayout.HelpBox(
                "Every entry here is free to use and redistribute under the licence shown. " +
                "Run tools/asset-library/fetch_assets.py to download them into Assets/FireWing/Content.",
                MessageType.Info);

            m_Scroll = EditorGUILayout.BeginScrollView(m_Scroll);
            int shown = 0;

            foreach (var entry in m_Manifest.entries)
            {
                if (!string.IsNullOrEmpty(m_Category) && entry.category != m_Category) continue;
                if (!string.IsNullOrEmpty(m_Search) &&
                    entry.name?.IndexOf(m_Search, StringComparison.OrdinalIgnoreCase) < 0 &&
                    entry.id?.IndexOf(m_Search, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                shown++;
                DrawEntry(entry);
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.LabelField($"{shown} / {m_Manifest.entries.Length} entries", EditorStyles.miniLabel);
        }

        void DrawEntry(ManifestEntry entry)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(entry.name, EditorStyles.boldLabel);
            GUILayout.Label(entry.license, EditorStyles.miniLabel, GUILayout.Width(90));
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.LabelField(entry.id, EditorStyles.miniLabel);
            if (!string.IsNullOrEmpty(entry.notes))
                EditorGUILayout.LabelField(entry.notes, EditorStyles.wordWrappedMiniLabel);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Open Source Page", GUILayout.Width(140)))
                Application.OpenURL(entry.url);
            if (GUILayout.Button("Copy Id", GUILayout.Width(70)))
                EditorGUIUtility.systemCopyBuffer = entry.id;
            if (!string.IsNullOrEmpty(entry.attribution) && GUILayout.Button("Copy Attribution", GUILayout.Width(130)))
                EditorGUIUtility.systemCopyBuffer = entry.attribution;
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }
    }
}

using System.IO;
using UnityEditor;
using UnityEngine;
using FireWing.Character;

namespace FireWing.EditorTools
{
    /// <summary>
    /// Character Studio — the authoring counterpart to the in-game character creator.
    /// Both edit the same <see cref="CharacterDefinition"/> JSON, so a character built
    /// here is byte-identical to one a player makes, which keeps the two from drifting.
    /// </summary>
    public class CharacterStudioWindow : EditorWindow
    {
        [MenuItem("FWEditor/Character Studio", priority = 10)]
        public static void Open()
        {
            var w = GetWindow<CharacterStudioWindow>();
            w.titleContent = new GUIContent("Character Studio");
            w.minSize = new Vector2(340, 500);
            w.Show();
        }

        CharacterAssetCatalog m_Catalog;
        CharacterBuilder m_Target;
        CharacterDefinition m_Def = CharacterDefinition.CreateDefault();
        Vector2 m_Scroll;
        string m_NewMorphName = "";

        void OnGUI()
        {
            m_Scroll = EditorGUILayout.BeginScrollView(m_Scroll);

            EditorGUILayout.LabelField("Target", EditorStyles.boldLabel);
            m_Target = (CharacterBuilder)EditorGUILayout.ObjectField(
                "Character In Scene", m_Target, typeof(CharacterBuilder), true);
            m_Catalog = (CharacterAssetCatalog)EditorGUILayout.ObjectField(
                "Asset Catalog", m_Catalog, typeof(CharacterAssetCatalog), false);

            EditorGUILayout.Space(8);
            DrawIdentity();
            EditorGUILayout.Space(8);
            DrawMorphs();
            EditorGUILayout.Space(8);
            DrawColors();
            EditorGUILayout.Space(8);
            DrawBaseLayer();
            EditorGUILayout.Space(8);
            DrawOutfit();
            EditorGUILayout.Space(12);
            DrawIO();

            EditorGUILayout.EndScrollView();
        }

        void DrawIdentity()
        {
            EditorGUILayout.LabelField("Identity", EditorStyles.boldLabel);
            m_Def.displayName = EditorGUILayout.TextField("Name", m_Def.displayName);
            m_Def.archetype = (BodyArchetype)EditorGUILayout.EnumPopup("Archetype", m_Def.archetype);
            m_Def.baseMeshId = EditorGUILayout.TextField("Base Mesh Id", m_Def.baseMeshId);
            m_Def.height = EditorGUILayout.Slider("Height", m_Def.height, 0.85f, 1.15f);
        }

        void DrawMorphs()
        {
            EditorGUILayout.LabelField("Body Morphs", EditorStyles.boldLabel);

            for (int i = 0; i < m_Def.morphs.Count; i++)
            {
                var morph = m_Def.morphs[i];
                EditorGUILayout.BeginHorizontal();
                morph.weight = EditorGUILayout.Slider(morph.blendShapeName, morph.weight, 0f, 100f);
                if (GUILayout.Button("×", GUILayout.Width(22)))
                {
                    m_Def.morphs.RemoveAt(i);
                    EditorGUILayout.EndHorizontal();
                    break;
                }
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.BeginHorizontal();
            m_NewMorphName = EditorGUILayout.TextField(m_NewMorphName);
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(m_NewMorphName)))
            {
                if (GUILayout.Button("Add Morph", GUILayout.Width(90)))
                {
                    m_Def.morphs.Add(new MorphValue(m_NewMorphName.Trim(), 0f));
                    m_NewMorphName = "";
                    GUI.FocusControl(null);
                }
            }
            EditorGUILayout.EndHorizontal();

            if (GUILayout.Button("Import Morph Names From Base Mesh"))
                ImportMorphNames();
        }

        void ImportMorphNames()
        {
            if (m_Catalog == null)
            {
                EditorUtility.DisplayDialog("Character Studio", "Assign an Asset Catalog first.", "OK");
                return;
            }

            var prefab = m_Catalog.ResolveBaseMesh(m_Def.baseMeshId);
            var smr = prefab != null ? prefab.GetComponentInChildren<SkinnedMeshRenderer>() : null;
            if (smr == null || smr.sharedMesh == null)
            {
                EditorUtility.DisplayDialog("Character Studio",
                    $"No skinned mesh found for base mesh '{m_Def.baseMeshId}'.", "OK");
                return;
            }

            int added = 0;
            var mesh = smr.sharedMesh;
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                string name = mesh.GetBlendShapeName(i);
                // The covered-geometry mask is engine-controlled, never a creator slider.
                if (name == CharacterAssetCatalog.CoveredGeometryBlendShape) continue;
                if (m_Def.morphs.Exists(m => m.blendShapeName == name)) continue;
                m_Def.morphs.Add(new MorphValue(name, 0f));
                added++;
            }
            Debug.Log($"[FWEditor] Imported {added} morph name(s) from '{m_Def.baseMeshId}'.");
        }

        void DrawColors()
        {
            EditorGUILayout.LabelField("Colors", EditorStyles.boldLabel);
            m_Def.skinTone = EditorGUILayout.ColorField("Skin", m_Def.skinTone);
            m_Def.hairColor = EditorGUILayout.ColorField("Hair", m_Def.hairColor);
            m_Def.eyeColor = EditorGUILayout.ColorField("Eyes", m_Def.eyeColor);

            EditorGUILayout.LabelField("Derived shade",
                $"RGB {ColorUtility.ToHtmlStringRGB(CharacterBuilder.ShadeOf(m_Def.skinTone))}");
        }

        void DrawBaseLayer()
        {
            EditorGUILayout.LabelField("Locked Base Layer", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Every character permanently wears a base layer. Only its style is selectable — " +
                "the layer cannot be removed, and the body geometry beneath it is masked out.",
                MessageType.Info);
            m_Def.baseLayerStyleId = EditorGUILayout.TextField("Style Id", m_Def.baseLayerStyleId);
        }

        void DrawOutfit()
        {
            EditorGUILayout.LabelField("Outfit", EditorStyles.boldLabel);

            for (int i = 0; i < m_Def.outfit.Count; i++)
            {
                var slot = m_Def.outfit[i];
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.BeginHorizontal();
                slot.slot = EditorGUILayout.TextField("Slot", slot.slot);
                if (GUILayout.Button("×", GUILayout.Width(22)))
                {
                    m_Def.outfit.RemoveAt(i);
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.EndVertical();
                    break;
                }
                EditorGUILayout.EndHorizontal();
                slot.assetId = EditorGUILayout.TextField("Asset Id", slot.assetId);
                slot.tint = EditorGUILayout.ColorField("Tint", slot.tint);
                EditorGUILayout.EndVertical();
            }

            if (GUILayout.Button("Add Outfit Slot"))
                m_Def.outfit.Add(new OutfitSlot { slot = "torso", tint = Color.white });
        }

        void DrawIO()
        {
            EditorGUILayout.BeginHorizontal();

            using (new EditorGUI.DisabledScope(m_Target == null))
            {
                if (GUILayout.Button("Apply To Scene"))
                {
                    Undo.RegisterFullObjectHierarchyUndo(m_Target.gameObject, "Apply Character");
                    m_Target.Build(m_Def.Clone());
                }
            }

            if (GUILayout.Button("Load…"))
            {
                string path = EditorUtility.OpenFilePanel("Load character", "", "fwchar,json");
                if (!string.IsNullOrEmpty(path))
                    m_Def = CharacterDefinition.FromJson(File.ReadAllText(path));
            }

            if (GUILayout.Button("Save…"))
            {
                string path = EditorUtility.SaveFilePanel(
                    "Save character", "", $"{m_Def.displayName}.fwchar", "fwchar");
                if (!string.IsNullOrEmpty(path))
                {
                    m_Def.Sanitize();
                    File.WriteAllText(path, m_Def.ToJson());
                    Debug.Log($"[FWEditor] Saved character to {path}");
                }
            }

            EditorGUILayout.EndHorizontal();
        }
    }
}

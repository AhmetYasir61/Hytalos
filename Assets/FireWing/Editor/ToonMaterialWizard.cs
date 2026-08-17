using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FireWing.EditorTools
{
    /// <summary>
    /// Bulk-converts imported materials (glTF/FBX assets arrive with Standard or HDRP Lit)
    /// to FireWing/AnimeToon, carrying over the base map, colour and alpha mode. Skin,
    /// hair and eye materials get different toon presets because they need different
    /// shadow softness to read correctly.
    /// </summary>
    public class ToonMaterialWizard : EditorWindow
    {
        enum Preset { Auto, Skin, Hair, Cloth, Eye, Prop }

        [MenuItem("FWEditor/Toon Material Wizard", priority = 13)]
        public static void Open()
        {
            var w = GetWindow<ToonMaterialWizard>();
            w.titleContent = new GUIContent("Toon Materials");
            w.minSize = new Vector2(340, 260);
            w.Show();
        }

        Preset m_Preset = Preset.Auto;
        bool m_IncludeChildren = true;

        void OnGUI()
        {
            EditorGUILayout.LabelField("Convert To FireWing/AnimeToon", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Select GameObjects or Materials in the Project/Hierarchy, then convert. " +
                "Auto picks a preset from the material name (skin/face/body, hair, eye, cloth).",
                MessageType.Info);

            m_Preset = (Preset)EditorGUILayout.EnumPopup("Preset", m_Preset);
            m_IncludeChildren = EditorGUILayout.Toggle("Include Children", m_IncludeChildren);

            EditorGUILayout.Space(8);
            if (GUILayout.Button("Convert Selection", GUILayout.Height(30)))
                Convert();
        }

        void Convert()
        {
            var shader = Shader.Find("FireWing/AnimeToon");
            if (shader == null)
            {
                EditorUtility.DisplayDialog("Toon Materials",
                    "Shader 'FireWing/AnimeToon' not found. Make sure Assets/FireWing/Shaders is imported.", "OK");
                return;
            }

            var materials = CollectMaterials();
            if (materials.Count == 0)
            {
                EditorUtility.DisplayDialog("Toon Materials", "Nothing selected with materials on it.", "OK");
                return;
            }

            Undo.RecordObjects(materials.ToArray(), "Convert To Toon");

            int converted = 0;
            foreach (var mat in materials)
            {
                if (mat.shader == shader) continue;

                // Capture the old surface data before swapping the shader, because
                // changing shader drops properties the new one does not declare.
                Texture baseMap = GetFirstTexture(mat, "_BaseMap", "_BaseColorMap", "_MainTex");
                Color baseColor = GetFirstColor(mat, Color.white, "_BaseColor", "_Color");

                mat.shader = shader;
                mat.SetTexture("_BaseMap", baseMap);
                mat.SetColor("_BaseColor", baseColor);

                ApplyPreset(mat, ResolvePreset(mat.name));
                EditorUtility.SetDirty(mat);
                converted++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[FWEditor] Converted {converted} material(s) to FireWing/AnimeToon.");
        }

        Preset ResolvePreset(string materialName)
        {
            if (m_Preset != Preset.Auto) return m_Preset;

            string n = materialName.ToLowerInvariant();
            if (n.Contains("skin") || n.Contains("face") || n.Contains("body")) return Preset.Skin;
            if (n.Contains("hair")) return Preset.Hair;
            if (n.Contains("eye") || n.Contains("iris")) return Preset.Eye;
            if (n.Contains("cloth") || n.Contains("outfit") || n.Contains("dress")) return Preset.Cloth;
            return Preset.Prop;
        }

        static void ApplyPreset(Material mat, Preset preset)
        {
            switch (preset)
            {
                case Preset.Skin:
                    // Soft, warm terminator — skin should never get a razor-hard shadow line.
                    mat.SetColor("_ShadeColor", new Color(0.92f, 0.72f, 0.72f));
                    mat.SetColor("_SecondShadeColor", new Color(0.78f, 0.58f, 0.62f));
                    mat.SetFloat("_ShadeThreshold", 0.08f);
                    mat.SetFloat("_ShadeSoftness", 0.08f);
                    mat.SetFloat("_SpecIntensity", 0.12f);
                    mat.SetFloat("_RimIntensity", 0.55f);
                    mat.SetFloat("_OutlineWidth", 1.0f);
                    break;

                case Preset.Hair:
                    // Hard highlight band is what makes anime hair read as anime hair.
                    mat.SetColor("_ShadeColor", new Color(0.66f, 0.64f, 0.78f));
                    mat.SetFloat("_ShadeThreshold", 0.0f);
                    mat.SetFloat("_ShadeSoftness", 0.02f);
                    mat.SetFloat("_SpecThreshold", 0.72f);
                    mat.SetFloat("_SpecIntensity", 0.9f);
                    mat.SetFloat("_RimIntensity", 0.7f);
                    mat.SetFloat("_OutlineWidth", 1.4f);
                    break;

                case Preset.Eye:
                    // Eyes are art, not surfaces: nearly flat, no outline.
                    mat.SetFloat("_ShadeSoftness", 0.5f);
                    mat.SetFloat("_SpecIntensity", 0f);
                    mat.SetFloat("_RimIntensity", 0f);
                    mat.SetFloat("_OutlineWidth", 0f);
                    break;

                case Preset.Cloth:
                    mat.SetColor("_ShadeColor", new Color(0.60f, 0.60f, 0.74f));
                    mat.SetFloat("_ShadeThreshold", 0.05f);
                    mat.SetFloat("_ShadeSoftness", 0.04f);
                    mat.SetFloat("_SpecIntensity", 0.2f);
                    mat.SetFloat("_OutlineWidth", 1.2f);
                    break;

                default: // Prop
                    mat.SetFloat("_ShadeSoftness", 0.06f);
                    mat.SetFloat("_OutlineWidth", 0.8f);
                    mat.SetFloat("_RimIntensity", 0.25f);
                    break;
            }
        }

        List<Material> CollectMaterials()
        {
            var result = new List<Material>();
            var seen = new HashSet<Material>();

            foreach (var obj in Selection.objects)
            {
                if (obj is Material m)
                {
                    if (seen.Add(m)) result.Add(m);
                    continue;
                }

                if (obj is GameObject go)
                {
                    var renderers = m_IncludeChildren
                        ? go.GetComponentsInChildren<Renderer>(true)
                        : go.GetComponents<Renderer>();

                    foreach (var r in renderers)
                        foreach (var mat in r.sharedMaterials)
                            if (mat != null && seen.Add(mat)) result.Add(mat);
                }
            }
            return result;
        }

        static Texture GetFirstTexture(Material mat, params string[] names)
        {
            foreach (var n in names)
                if (mat.HasProperty(n))
                {
                    var t = mat.GetTexture(n);
                    if (t != null) return t;
                }
            return null;
        }

        static Color GetFirstColor(Material mat, Color fallback, params string[] names)
        {
            foreach (var n in names)
                if (mat.HasProperty(n)) return mat.GetColor(n);
            return fallback;
        }
    }
}

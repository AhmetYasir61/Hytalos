using System.Collections.Generic;
using UnityEngine;

namespace FireWing.Character
{
    /// <summary>
    /// Turns a <see cref="CharacterDefinition"/> into a live GameObject hierarchy.
    ///
    /// Layout produced:
    ///   Character (Animator, this component)
    ///     +-- BaseMesh        SkinnedMeshRenderer, shares the rig
    ///     +-- BaseLayer       SkinnedMeshRenderer, LockedBaseLayer
    ///     +-- Outfit/<slot>   SkinnedMeshRenderer per equipped slot
    ///
    /// Every attachment reuses the base mesh's bones, so outfits deform with the body
    /// morphs without needing their own blendshapes.
    /// </summary>
    [DisallowMultipleComponent]
    public class CharacterBuilder : MonoBehaviour
    {
        [SerializeField] CharacterAssetCatalog m_Catalog;
        [SerializeField] CharacterDefinition m_Definition = CharacterDefinition.CreateDefault();

        SkinnedMeshRenderer m_BaseMesh;
        readonly List<GameObject> m_Spawned = new List<GameObject>();

        public CharacterDefinition Definition => m_Definition;

        public void Build(CharacterDefinition definition)
        {
            m_Definition = definition ?? CharacterDefinition.CreateDefault();
            m_Definition.Sanitize();
            Rebuild();
        }

        public void Rebuild()
        {
            if (m_Catalog == null)
            {
                Debug.LogError("[FireWing] CharacterBuilder has no CharacterAssetCatalog assigned.");
                return;
            }

            ClearSpawned();

            var basePrefab = m_Catalog.ResolveBaseMesh(m_Definition.baseMeshId);
            if (basePrefab == null)
            {
                Debug.LogError($"[FireWing] Unknown base mesh '{m_Definition.baseMeshId}'.");
                return;
            }

            var baseInstance = Instantiate(basePrefab, transform);
            baseInstance.name = "BaseMesh";
            m_Spawned.Add(baseInstance);

            m_BaseMesh = baseInstance.GetComponentInChildren<SkinnedMeshRenderer>();
            if (m_BaseMesh == null)
            {
                Debug.LogError($"[FireWing] Base mesh '{m_Definition.baseMeshId}' has no SkinnedMeshRenderer.");
                return;
            }

            ApplyMorphs();
            ApplyColors();
            AttachLockedBaseLayer();
            AttachOutfit();

            transform.localScale = Vector3.one * m_Definition.height;
        }

        void ApplyMorphs()
        {
            var mesh = m_BaseMesh.sharedMesh;
            if (mesh == null) return;

            foreach (var morph in m_Definition.morphs)
            {
                if (string.IsNullOrEmpty(morph.blendShapeName)) continue;

                int index = mesh.GetBlendShapeIndex(morph.blendShapeName);
                if (index < 0)
                {
                    Debug.LogWarning($"[FireWing] Base mesh has no blendshape '{morph.blendShapeName}'; skipped.");
                    continue;
                }
                m_BaseMesh.SetBlendShapeWeight(index, morph.weight);
            }
        }

        void ApplyColors()
        {
            var block = new MaterialPropertyBlock();
            m_BaseMesh.GetPropertyBlock(block);
            block.SetColor("_BaseColor", m_Definition.skinTone);
            block.SetColor("_ShadeColor", ShadeOf(m_Definition.skinTone));
            m_BaseMesh.SetPropertyBlock(block);
        }

        /// <summary>Anime shading reads best when the shadow ramp keeps hue and loses
        /// value + a little saturation, rather than being a flat multiply.</summary>
        public static Color ShadeOf(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            return Color.HSVToRGB(h, Mathf.Clamp01(s * 1.15f), Mathf.Clamp01(v * 0.72f));
        }

        void AttachLockedBaseLayer()
        {
            var prefab = m_Catalog.ResolveBaseLayer(m_Definition.baseLayerStyleId)
                         ?? m_Catalog.ResolveBaseLayer(CharacterAssetCatalog.FallbackBaseLayerId);

            if (prefab == null)
            {
                // Refuse to render a character at all rather than render one uncovered.
                Debug.LogError("[FireWing] No base layer available; hiding character mesh.");
                m_BaseMesh.enabled = false;
                return;
            }

            var go = Instantiate(prefab, transform);
            go.name = "BaseLayer";
            m_Spawned.Add(go);

            var renderers = RebindToBaseRig(go);

            var locked = go.GetComponent<LockedBaseLayer>() ?? go.AddComponent<LockedBaseLayer>();
            locked.Initialize(renderers, m_Definition.baseLayerStyleId);

            HideCoveredGeometry();
        }

        /// <summary>
        /// Masks the base mesh triangles that sit under the locked layer. This is what
        /// makes the layer non-removable: the geometry beneath it is not rendered at all,
        /// so stripping the layer leaves a gap, not a nude body.
        /// </summary>
        void HideCoveredGeometry()
        {
            var mesh = m_BaseMesh.sharedMesh;
            if (mesh == null) return;

            int index = mesh.GetBlendShapeIndex(CharacterAssetCatalog.CoveredGeometryBlendShape);
            if (index < 0)
            {
                Debug.LogWarning(
                    $"[FireWing] Base mesh '{m_Definition.baseMeshId}' is missing the " +
                    $"'{CharacterAssetCatalog.CoveredGeometryBlendShape}' mask blendshape. " +
                    "Author it before shipping this mesh.");
                return;
            }
            m_BaseMesh.SetBlendShapeWeight(index, 100f);
        }

        void AttachOutfit()
        {
            foreach (var slot in m_Definition.outfit)
            {
                if (slot == null || string.IsNullOrEmpty(slot.assetId)) continue;

                var prefab = m_Catalog.ResolveOutfit(slot.assetId);
                if (prefab == null)
                {
                    Debug.LogWarning($"[FireWing] Unknown outfit asset '{slot.assetId}' for slot '{slot.slot}'.");
                    continue;
                }

                var go = Instantiate(prefab, transform);
                go.name = $"Outfit_{slot.slot}";
                m_Spawned.Add(go);

                foreach (var r in RebindToBaseRig(go))
                {
                    var block = new MaterialPropertyBlock();
                    r.GetPropertyBlock(block);
                    block.SetColor("_BaseColor", slot.tint);
                    block.SetColor("_ShadeColor", ShadeOf(slot.tint));
                    r.SetPropertyBlock(block);
                }
            }
        }

        /// <summary>Re-points an attachment's skinned renderers at the base mesh's bones
        /// so it follows the body's morphs and animation.</summary>
        SkinnedMeshRenderer[] RebindToBaseRig(GameObject attachment)
        {
            var renderers = attachment.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var r in renderers)
            {
                r.bones = m_BaseMesh.bones;
                r.rootBone = m_BaseMesh.rootBone;
                r.updateWhenOffscreen = false;
                r.localBounds = m_BaseMesh.localBounds;
            }
            return renderers;
        }

        void ClearSpawned()
        {
            foreach (var go in m_Spawned)
            {
                if (go == null) continue;
                if (Application.isPlaying) Destroy(go);
                else DestroyImmediate(go);
            }
            m_Spawned.Clear();
            m_BaseMesh = null;
        }
    }
}

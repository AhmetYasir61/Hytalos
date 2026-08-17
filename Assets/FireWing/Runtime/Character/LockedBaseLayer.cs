using UnityEngine;

namespace FireWing.Character
{
    /// <summary>
    /// The permanent base layer worn by every character.
    ///
    /// Base meshes in the asset library ship untextured and unclothed so that outfits can
    /// be fitted to them, but no character is ever *rendered* that way: the builder always
    /// welds this layer on, and this component re-asserts itself every frame it is
    /// tampered with. The base mesh's torso/hip triangles are additionally hidden behind
    /// the layer (see <see cref="CharacterBuilder"/>), so removing the layer at runtime
    /// produces a hole rather than a nude model — there is no configuration, console
    /// command, mod hook or save-file value that yields an undressed character.
    ///
    /// Only the *style* of the layer is player-selectable
    /// (<see cref="CharacterDefinition.baseLayerStyleId"/>).
    /// </summary>
    [DisallowMultipleComponent]
    [ExecuteAlways]
    public class LockedBaseLayer : MonoBehaviour
    {
        [SerializeField, HideInInspector] Renderer[] m_Renderers;
        [SerializeField, HideInInspector] string m_StyleId;

        public string StyleId => m_StyleId;

        public void Initialize(Renderer[] renderers, string styleId)
        {
            m_Renderers = renderers;
            m_StyleId = styleId;
            Enforce();
        }

        void OnEnable() => Enforce();
        void LateUpdate() => Enforce();

        /// <summary>Re-enables the layer if anything disabled, hid or scaled it away.</summary>
        void Enforce()
        {
            if (m_Renderers == null) return;

            for (int i = 0; i < m_Renderers.Length; i++)
            {
                var r = m_Renderers[i];
                if (r == null) continue;

                if (!r.enabled) r.enabled = true;
                if (!r.gameObject.activeSelf) r.gameObject.SetActive(true);
                if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly)
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

                var t = r.transform;
                if (t.localScale.sqrMagnitude < 0.0001f)
                    t.localScale = Vector3.one;
            }
        }

        // Destroying the component does not undress the character (the base mesh's
        // covered triangles stay hidden), but we log it so tampering is visible in
        // server logs.
        void OnDestroy()
        {
            if (Application.isPlaying)
                Debug.LogWarning("[FireWing] LockedBaseLayer was destroyed at runtime. Character will render with hidden torso geometry.");
        }
    }
}

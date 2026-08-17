using UnityEngine;

namespace FireWing.Rendering
{
    /// <summary>
    /// Publishes the art-directed key light that FireWing/AnimeToon reads.
    ///
    /// Anime characters are almost never lit by the same light as the environment — the
    /// face light is placed for readability, not physics. Keeping it as a global shader
    /// value (rather than an HDRP light) is also what makes the toon shader work
    /// unchanged across render pipelines.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class FWSunDriver : MonoBehaviour
    {
        static readonly int SunDirectionId = Shader.PropertyToID("_FWSunDirection");
        static readonly int SunColorId = Shader.PropertyToID("_FWSunColor");
        static readonly int AmbientId = Shader.PropertyToID("_FWAmbient");

        [Tooltip("If set, this light's transform and colour drive the character key light. " +
                 "Otherwise this GameObject's forward direction is used.")]
        [SerializeField] Light m_KeyLight;

        [SerializeField] Color m_Color = Color.white;
        [SerializeField, Range(0f, 4f)] float m_Intensity = 1.0f;
        [SerializeField] Color m_Ambient = new Color(0.18f, 0.19f, 0.24f);

        void OnEnable() => Apply();
        void Update() => Apply();
        void OnValidate() => Apply();

        void Apply()
        {
            Transform source = m_KeyLight != null ? m_KeyLight.transform : transform;
            // Direction *to* the light, which is the opposite of where it points.
            Vector3 toLight = -source.forward.normalized;

            Color c = m_KeyLight != null ? m_KeyLight.color : m_Color;
            float intensity = m_KeyLight != null ? Mathf.Min(m_KeyLight.intensity, 4f) : m_Intensity;

            Shader.SetGlobalVector(SunDirectionId, new Vector4(toLight.x, toLight.y, toLight.z, 0f));
            Shader.SetGlobalVector(SunColorId, (Vector4)(c * intensity));
            Shader.SetGlobalVector(AmbientId, (Vector4)m_Ambient);
        }
    }
}

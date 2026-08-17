using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FireWing.EditorTools
{
    /// <summary>
    /// Bakes area-weighted smoothed normals into vertex colours so the inverted-hull
    /// outline pass stays continuous across hard edges.
    ///
    /// Without this, any mesh with split normals (which is nearly every exported
    /// character) produces an outline that tears apart at every UV seam and hard edge —
    /// the single most common reason toon outlines look broken.
    /// </summary>
    public static class OutlineNormalBaker
    {
        [MenuItem("FWEditor/Bake Smoothed Outline Normals", priority = 40)]
        public static void BakeSelection()
        {
            var meshes = CollectMeshes();
            if (meshes.Count == 0)
            {
                EditorUtility.DisplayDialog("Outline Normals",
                    "Select one or more GameObjects with meshes, or Mesh assets.", "OK");
                return;
            }

            int baked = 0;
            foreach (var mesh in meshes)
            {
                if (!mesh.isReadable)
                {
                    Debug.LogWarning($"[FWEditor] Mesh '{mesh.name}' is not readable. " +
                                     "Enable Read/Write in its import settings and bake again.");
                    continue;
                }

                Bake(mesh);
                EditorUtility.SetDirty(mesh);
                baked++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[FWEditor] Baked smoothed outline normals into {baked} mesh(es).");
        }

        static void Bake(Mesh mesh)
        {
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var triangles = mesh.triangles;

            // Group vertices by position: split normals share a position but not an index.
            var byPosition = new Dictionary<Vector3, Vector3>(vertices.Length);

            // Accumulate face normals weighted by triangle area, so large faces dominate
            // the smoothed direction the way they visually should.
            var accumulated = new Vector3[vertices.Length];
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                Vector3 cross = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                // |cross| is twice the triangle area, which is exactly the weight we want.
                accumulated[a] += cross;
                accumulated[b] += cross;
                accumulated[c] += cross;
            }

            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 p = Round(vertices[i]);
                byPosition.TryGetValue(p, out Vector3 sum);
                byPosition[p] = sum + accumulated[i];
            }

            var colors = new Color[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 smoothed = byPosition[Round(vertices[i])];
                Vector3 n = smoothed.sqrMagnitude > 1e-8f ? smoothed.normalized : normals[i];
                // Encode a signed direction into an unsigned colour channel.
                colors[i] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }

            mesh.colors = colors;
        }

        /// <summary>Quantizes positions so vertices that are "the same point" but differ
        /// by float error still group together.</summary>
        static Vector3 Round(Vector3 v) => new Vector3(
            Mathf.Round(v.x * 10000f) / 10000f,
            Mathf.Round(v.y * 10000f) / 10000f,
            Mathf.Round(v.z * 10000f) / 10000f);

        static List<Mesh> CollectMeshes()
        {
            var result = new List<Mesh>();
            var seen = new HashSet<Mesh>();

            foreach (var obj in Selection.objects)
            {
                if (obj is Mesh mesh)
                {
                    if (seen.Add(mesh)) result.Add(mesh);
                    continue;
                }

                if (obj is GameObject go)
                {
                    foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        if (smr.sharedMesh != null && seen.Add(smr.sharedMesh)) result.Add(smr.sharedMesh);
                    foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                        if (mf.sharedMesh != null && seen.Add(mf.sharedMesh)) result.Add(mf.sharedMesh);
                }
            }
            return result;
        }
    }
}

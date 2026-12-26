using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Snowscape.Landscape
{
    public static class AlpineRelief
    {
        // One shared instance per surface type. The scene's Snowfall owns the copies.
        private static Material Variant(Material surface, string name, bool distant, bool authored)
        {
            var material = new Material(surface) { name = name };
            if (distant) material.EnableKeyword("_ALPINE_DISTANT");
            if (authored) material.SetFloat("_Backdrop", 1f);
            return material;
        }

        internal static Material[] Apply(Scene scene, MeshRenderer[] scenery)
        {
            var surface = Resources.Load<Material>("AlpineGround");
            if (!surface || !surface.shader.isSupported) return null;
            var meshes = new Dictionary<string, Mesh>();
            foreach (var mesh in Resources.LoadAll<Mesh>("Ridge")) meshes[mesh.name] = mesh;
            Material peaks = null, cliffs = null, nearCliffs = null;
            foreach (var source in scenery)
            {
                if (!source || !source.enabled || source.gameObject.scene != scene) continue;
                string label = source.name;
                int suffix = label.IndexOf(" (", System.StringComparison.Ordinal);
                if (suffix >= 0) label = label.Substring(0, suffix);
                // Authored cliffs have no packed vertex attributes. Cliff02c is in
                // the playable valley, so it still needs full normals and shadows.
                if (label == "Cliff04_Snow" || label == "Cliff04Snow" || label == "Cliff02c")
                {
                    source.sharedMaterial = label == "Cliff02c"
                        ? (nearCliffs ??= Variant(surface, "Alpine Cliffs", false, true))
                        : (cliffs ??= Variant(surface, "Distant Cliffs", true, true));
                    continue;
                }
                if (label == "BigCliffWithPlants") label = "BigCliff";
                if (!meshes.TryGetValue(label + "_0", out Mesh high) || source.transform.Find("Alpine rock")) continue;
                bool distant = label == "DistantBackgroundMountains";
                if (distant) peaks ??= Variant(surface, "Distant Peaks", true, false);

                // Leave the baked batch, collider, navigation and original layer intact.
                // A missing resource never hides the authored renderer.
                var root = new GameObject("Alpine rock") { layer = source.gameObject.layer };
                root.transform.SetParent(source.transform, false);
                Renderer Add(Mesh mesh)
                {
                    var part = new GameObject(mesh.name) { layer = root.layer };
                    part.transform.SetParent(root.transform, false);
                    part.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var draw = part.AddComponent<MeshRenderer>();
                    draw.sharedMaterial = distant ? peaks : surface;
                    draw.renderingLayerMask = source.renderingLayerMask;
                    draw.receiveShadows = true;
                    draw.shadowCastingMode = distant ? ShadowCastingMode.Off : source.shadowCastingMode;
                    draw.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                    return draw;
                }
                var close = Add(high);
                if (meshes.TryGetValue(label + "_1", out Mesh low))
                {
                    var group = root.AddComponent<LODGroup>();
                    float threshold = high.bounds.size.magnitude > 30 ? .85f : .27f;
                    group.SetLODs(new[] { new LOD(threshold, new[] { close }), new LOD(.001f, new[] { Add(low) }) });
                    group.RecalculateBounds();
                }
                source.enabled = false;
            }
            return new[] { peaks, cliffs, nearCliffs };
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Snowscape.Landscape
{
    public static class AlpineRelief
    {
        // One shared instance per surface type. The scene's Snowfall owns the copies.
        private static Material Distant(Material surface)
        {
            var material = new Material(surface) { name = "Distant Peaks" };
            material.EnableKeyword("_ALPINE_DISTANT");
            return material;
        }

        internal static Material[] Apply(Scene scene, MeshRenderer[] scenery)
        {
            var surface = Resources.Load<Material>("AlpineGround");
            if (!surface || !surface.shader.isSupported) return null;
            var meshes = new Dictionary<string, Mesh>();
            foreach (var mesh in Resources.LoadAll<Mesh>("Ridge")) meshes[mesh.name] = mesh;
            foreach (var mesh in Resources.LoadAll<Mesh>("Snowscape/Valley"))
                if (mesh.name == "Cliff04_0" || mesh.name == "Cliff02c_0") meshes.Add(mesh.name, mesh);
            Material peaks = null, fort = null;
            foreach (var source in scenery)
            {
                if (!source || !source.enabled || source.gameObject.scene != scene) continue;
                string label = source.name;
                int suffix = label.IndexOf(" (", System.StringComparison.Ordinal);
                if (suffix >= 0) label = label.Substring(0, suffix);
                if (label == "Cliff04_Snow" || label == "Cliff04Snow") label = "Cliff04";
                if (label == "BigCliffWithPlants") label = "BigCliff";
                if (!meshes.TryGetValue(label + "_0", out Mesh high) || source.transform.Find("Alpine rock")) continue;
                bool distant = label == "DistantBackgroundMountains" || label == "Cliff04";
                if (distant) peaks ??= Distant(surface);
                bool fortification = label == "CastleCliff";
                if (fortification && !fort)
                {
                    fort = new Material(surface) { name = "Granite courses" };
                    fort.EnableKeyword("_ALPINE_FORT");
                }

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
                    draw.sharedMaterial = distant ? peaks : fortification ? fort : surface;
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
            return new[] { peaks, fort };
        }
    }
}

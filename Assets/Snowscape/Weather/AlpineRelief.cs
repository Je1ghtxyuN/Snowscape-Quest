using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Snowscape.Landscape
{
    public static class AlpineRelief
    {
        public static void Apply(Scene scene)
        {
            var surface = Resources.Load<Material>("AlpineGround");
            if (!surface || !surface.shader.isSupported) return;
            var meshes = new Dictionary<string, Mesh>();
            foreach (var mesh in Resources.LoadAll<Mesh>("Ridge")) meshes[mesh.name] = mesh;
            var backdrop = new MaterialPropertyBlock();
            backdrop.SetFloat("_Backdrop", 1f);
            foreach (var source in Object.FindObjectsByType<MeshRenderer>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (source.gameObject.scene != scene || !source.enabled) continue;
                string label = source.name;
                int suffix = label.IndexOf(" (", System.StringComparison.Ordinal);
                if (suffix >= 0) label = label.Substring(0, suffix);
                // The large outer range uses its own, already detailed cliff geometry.
                // Give it the same snow line without interpreting its artist vertex
                // colours as the packed attributes of the smaller baked landforms.
                if (label == "Cliff04_Snow" || label == "Cliff04Snow" || label == "Cliff02c")
                {
                    source.sharedMaterial = surface;
                    source.SetPropertyBlock(backdrop);
                    continue;
                }
                if (label == "BigCliffWithPlants") label = "BigCliff";
                if (!meshes.TryGetValue(label + "_0", out Mesh high) || source.transform.Find("Alpine rock")) continue;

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
                    draw.sharedMaterial = surface;
                    draw.renderingLayerMask = source.renderingLayerMask;
                    draw.receiveShadows = true;
                    draw.shadowCastingMode = label == "DistantBackgroundMountains" ?
                        ShadowCastingMode.Off : source.shadowCastingMode;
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
        }
    }
}

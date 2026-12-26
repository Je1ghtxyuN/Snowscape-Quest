using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Snowscape.Props
{
    internal static class WinterProps
    {
        internal const string Root = "Winter Props";

        internal static void Apply(Scene scene, MeshRenderer[] scenery)
        {
            var parts = new Dictionary<string, Mesh>();
            Material surface = null;
            foreach (var piece in Resources.LoadAll("Snowscape/Workshop"))
            {
                if (piece is Mesh mesh) parts.Add(mesh.name,mesh);
                if (piece is Material material) surface = material;
            }
            if (!surface || !surface.shader || !surface.shader.isSupported || !SystemInfo.supports2DArrayTextures) return;

            foreach (var original in scenery)
            {
                if (!original || !original.enabled || original.gameObject.scene != scene) continue;
                string label = original.name;
                int suffix = label.IndexOf(" (", System.StringComparison.Ordinal);
                if (suffix >= 0) label = label.Substring(0,suffix);
                // The two Arctic Tundra prefabs have different model and object names.
                if (label == "Well") label = "SnowyWell";
                if (label == "CampfireBurning") label = "CampFireWinter";
                if (!parts.TryGetValue(label + "_0", out var close) ||
                    !parts.TryGetValue(label + "_1", out var distant) ||
                    !close || !distant || original.transform.Find(Root)) continue;

                // Keep the original pivot, colliders, tags, fire particles and all
                // scripted components. A baked static batch cannot be edited in place.
                var root = new GameObject(Root) { layer = original.gameObject.layer };
                root.transform.SetParent(original.transform, false);
                Renderer Visual(Mesh mesh)
                {
                    var child = new GameObject(mesh.name) { layer = root.layer };
                    child.transform.SetParent(root.transform,false);
                    child.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var draw = child.AddComponent<MeshRenderer>();
                    draw.sharedMaterial = surface;
                    draw.shadowCastingMode = original.shadowCastingMode;
                    draw.receiveShadows = original.receiveShadows;
                    draw.renderingLayerMask = original.renderingLayerMask;
                    draw.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                    return draw;
                }
                var group = root.AddComponent<LODGroup>();
                group.SetLODs(new[] {
                    new LOD(.24f, new[] { Visual(close) }),
                    new LOD(.002f, new[] { Visual(distant) })
                });
                group.RecalculateBounds();
                original.enabled = false;
            }
        }
    }
}

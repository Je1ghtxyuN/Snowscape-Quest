using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace Snowscape.Landscape.Editor
{
    // Bake once from the authored FBX contours. Static batching discards individual
    // mesh coordinates in players, so we never try to read or subdivide them there.
    [ScriptedImporter(1, "snowrelief")]
    public sealed class AlpineReliefImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext context)
        {
            var source = new TextAsset(File.ReadAllText(context.assetPath)) { name = "Ridge" };
            context.AddObjectToAsset("Recipe", source);
            context.SetMainObject(source);
            foreach (var line in source.text.Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#")) continue;
                var fields = line.Trim().Split('|');
                string path = "Assets/场景文件/Lowpoly Style/Shared FBX Meshes/" + fields[0] + ".fbx";
                context.DependsOnArtifact(path);
                var mesh = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().OrderByDescending(m => m.vertexCount).FirstOrDefault();
                if (!mesh) { context.LogImportError("Missing landform " + path); continue; }
                var name = Path.GetFileNameWithoutExtension(path);
                float displacement = float.Parse(fields[2], System.Globalization.CultureInfo.InvariantCulture);
                var grid = new Surface(mesh, name, displacement);
                int passes = int.Parse(fields[1]);
                for (int detail = 0; detail <= passes; detail++)
                {
                    if (detail == passes || detail == passes - 2)
                    {
                        var lod = grid.Bake(name + (detail == passes ? "_0" : "_1"));
                        context.AddObjectToAsset(lod.name, lod);
                    }
                    if (detail < passes) grid.Split();
                }
            }
        }

        private sealed class Surface
        {
            private readonly float relief;
            private readonly bool trail, paving, glacier, distant, wall;
            private readonly List<V> points = new List<V>();
            private List<int> indices = new List<int>();

            public Surface(Mesh input, string name, float amount)
            {
                relief = amount;
                trail = name == "SnowyHillFlat" || name == "IceFloeLow";
                distant = name == "DistantBackgroundMountains";
                wall = name == "SnowyOldStoneWall";
                paving = name == "Street";
                glacier = name == "IceBerg" || name == "GlacierWall";
                // Palette UVs split each flat-shaded face. Weld before refining
                // so that stepping across a colour seam cannot open a crack.
                var lookup = new Dictionary<Vector3Int, int>();
                var positions = input.vertices;
                var remap = new int[positions.Length];
                for (int i = 0; i < positions.Length; ++i)
                {
                    var p = positions[i];
                    var key = Vector3Int.RoundToInt(p * 10000);
                    if (!lookup.TryGetValue(key, out int id))
                    {
                        id = points.Count;
                        lookup.Add(key, id);
                        points.Add(p);
                    }
                    remap[i] = id;
                }
                var faces = input.triangles;
                for (int i = 0; i < faces.Length; i += 3)
                {
                    int a = remap[faces[i]], b = remap[faces[i+1]], c = remap[faces[i+2]];
                    if (a == b || a == c || b == c) continue;
                    indices.Add(a); indices.Add(b); indices.Add(c);
                }
            }

            public void Split()
            {
                var result = new List<int>(indices.Count * 4);
                var edges = new Dictionary<long, int>();
                int Mid(int u, int v)
                {
                    long key = ((long)Min(u, v) << 32) | (uint)Max(u, v);
                    if (edges.TryGetValue(key, out int value)) return value;
                    value = points.Count;
                    edges.Add(key, value);
                    points.Add((points[u] + points[v]) * .5f);
                    return value;
                }
                void Face(int a, int b, int c) { result.Add(a); result.Add(b); result.Add(c); }
                for (int i = 0; i < indices.Count; i += 3)
                {
                    int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                    int d = Mid(a,b), e = Mid(b,c), f = Mid(c,a);
                    Face(a,d,f); Face(d,b,e); Face(f,e,c); Face(d,e,f);
                }
                indices = result;
            }

            private static float Strata(V p)
            {
                return PerlinNoise(17.1f + p.x + .53f*p.y, 51.3f + p.z - .64f*p.y)
                     + PerlinNoise(73.4f + p.y, 13.1f + p.x*.6f - p.z*.81f) - 1f;
            }

            public Mesh Bake(string name)
            {
                var positions = points.ToArray();
                var curvature = new V[positions.Length];
                var weights = new float[positions.Length];
                var normals = new V[positions.Length];
                void Corner(int a, int b, int c)
                {
                    V u = positions[b] - positions[a], v = positions[c] - positions[a];
                    V n = V.Cross(u, v);
                    normals[a] += n.normalized * Atan2(n.magnitude, V.Dot(u,v));
                    // Prefer nearby vertices on skinny triangles at a cliff rim.
                    float s = 1f / Max(u.magnitude,.001f);
                    float t = 1f / Max(v.magnitude,.001f);
                    curvature[a] += u*s + v*t;
                    weights[a] += s + t;
                }
                for (int i = 0; i < indices.Count; i += 3)
                {
                    int a = indices[i], b = indices[i+1], c = indices[i+2];
                    Corner(a,b,c); Corner(b,c,a); Corner(c,a,b);
                }
                var colors = new Color32[positions.Length];
                for (int j = 0; j < positions.Length; j++)
                {
                    V p = positions[j], normal = normals[j].normalized;
                    V bend = curvature[j] / Max(.001f, weights[j]);
                    float recess = V.Dot(normal, bend);
                    float ledge = Clamp01(1.8f - normal.y * 2f);
                    // Preserve the playable snow surface for the original mesh
                    // colliders, planted feet, and ground-projected footprints.
                    if (trail) ledge *= Clamp01((.8f - normal.y) * 4);
                    if (distant) ledge = 1;
                    V q = p / Max(relief * 5, .18f);
                    q.y *= 1.36f;
                    float beds = Strata(q * .51f);
                    float erosion = Strata(q * 1.9f);
                    float strata = .69f*beds + .55f*erosion + .23f*Strata(q * 5.4f);
                    float bevel = Clamp(recess * .59f, -relief*.67f, relief*.45f);
                    float height = (bevel + relief * strata) * ledge;
                    if (!distant && normal.y > .72f)
                        height = Clamp(height, -.015f, .006f);
                    positions[j] += normal * height;
                    float ao = 1 - Clamp01(recess / Max(relief,.01f)) * .44f;
                    colors[j] = new Color(ao, Clamp01(.5f + .58f*beds),
                        paving ? .5f : glacier ? 1f : wall ? .25f : 0f, distant ? 1 : 0);
                }
                var mesh = new Mesh { name = name };
                if (positions.Length > 65534) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.vertices = positions;
                mesh.colors32 = colors;
                mesh.SetTriangles(indices, 0);
                mesh.RecalculateNormals();
                // Keep the angle-weighted normals at palette seams. New normals
                // retain the small-scale erosion in the baked surface.
                var detail = mesh.normals;
                for (int i = 0; i < detail.Length; i++)
                {
                    var v = V.Lerp(normals[i].normalized, detail[i], .62f);
                    detail[i] = v.sqrMagnitude > .001f ? v.normalized : V.up;
                }
                mesh.normals = detail;
                mesh.Optimize();
                return mesh;
            }
        }
    }
}

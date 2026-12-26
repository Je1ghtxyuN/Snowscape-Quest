using System;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using V = UnityEngine.Vector3;

namespace Snowscape.Models.Editor
{
    /// <summary>Refine the original storm snowman in its authored bind spaces at import time.</summary>
    [ScriptedImporter(5, "snowfolk")]
    public sealed class FrostfolkImporter : ScriptedImporter
    {
        [Serializable]
        private class Recipe
        {
            public int seed = 412;
            public string modelGuid = string.Empty;
        }

        public override void OnImportAsset(AssetImportContext context)
        {
            var recipe = JsonUtility.FromJson<Recipe>(File.ReadAllText(context.assetPath));
            string path = AssetDatabase.GUIDToAssetPath(recipe.modelGuid);
            context.DependsOnArtifact(path);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!model) throw new InvalidDataException("Missing original storm snowman FBX.");
            var sources = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (sources.Length != 16) throw new InvalidDataException("Unexpected storm snowman hierarchy.");

            // Only identical (joint, matrix) pairs are interchangeable. In particular,
            // polySurface143 is outside group1 and has its own bind-space offsets.
            var names = new List<string>();
            var poses = new List<Matrix4x4>();
            var parts = new List<Panel>();
            foreach (var source in sources)
            {
                var mesh = source.sharedMesh;
                var bind = mesh.bindposes;
                var bones = source.bones;
                var slots = new int[bind.Length];
                for (int b=0; b<bind.Length; b++)
                {
                    string name = bones[b].name;
                    int i = 0;
                    while (i < poses.Count && (names[i] != name || !poses[i].Equals(bind[b]))) i++;
                    if (i == poses.Count)
                    {
                        names.Add(name);
                        poses.Add(bind[b]);
                    }
                    slots[b] = i;
                }
                parts.Add(new Panel(source.name, mesh, slots));
            }

            var bindings = new TextAsset(string.Join("\n",names)) { name = "Frostfolk" };
            context.AddObjectToAsset("Joints", bindings);
            context.SetMainObject(bindings);
            context.AddObjectToAsset("Snowball", new PackedSnowball(recipe.seed).Build());
            var matrices = poses.ToArray();
            foreach (string key in new[]{"Body","Hat","Scarf"})
            for (int level = 0; level < 3; level++)
            {
                var builder = new Surface();
                foreach (var panel in parts)
                    if (panel.group == key) builder.Add(panel,level);
                var mesh = builder.Finish(key+level,matrices);
                context.AddObjectToAsset(mesh.name,mesh);
            }
        }

        private sealed class Panel
        {
            public readonly string group;
            public readonly V[] positions, normals, curvature;
            public readonly Vector2[] uv;
            public readonly BoneWeight[] weights;
            public readonly int[] triangles;
            public readonly Dictionary<(V,V),float> edgeLimit = new Dictionary<(V,V),float>();

            public Panel(string part, Mesh mesh, int[] slots)
            {
                group = part == "polySurface83" ? "Hat" : part == "polySurface129" ? "Scarf" : "Body";
                // MeshUtility allows editor-only reads of a source imported with Read/Write off.
                using (var data = MeshUtility.AcquireReadOnlyMeshData(mesh))
                {
                    var src = data[0];
                    using var xyz = new NativeArray<V>(src.vertexCount, Allocator.Temp);
                    using var tex = new NativeArray<Vector2>(src.vertexCount, Allocator.Temp);
                    using var index = new NativeArray<int>(src.GetSubMesh(0).indexCount, Allocator.Temp);
                    src.GetVertices(xyz);
                    positions = xyz.ToArray();
                    src.GetNormals(xyz);
                    normals = xyz.ToArray();
                    src.GetUVs(0,tex);
                    uv = tex.ToArray();
                    src.GetIndices(index,0);
                    triangles = index.ToArray();
                }

                weights = mesh.boneWeights;
                if (weights.Length != positions.Length) throw new InvalidDataException("Missing skin on "+part);
                for (int i=0; i<weights.Length; i++)
                {
                    var w = weights[i];
                    w.boneIndex0 = slots[w.boneIndex0];
                    w.boneIndex1 = w.weight1 > 0 ? slots[w.boneIndex1] : 0;
                    w.boneIndex2 = w.weight2 > 0 ? slots[w.boneIndex2] : 0;
                    w.boneIndex3 = w.weight3 > 0 ? slots[w.boneIndex3] : 0;
                    weights[i] = w;
                }

                // Five untextured white arm connectors used lambert2 in the original
                // prefab. Map those to a clean patch of snow, away from the painted sticks.
                if (part == "polySurface108" || part == "polySurface157" || part == "polySurface109" ||
                    part == "polySurface121" || part == "polySurface124")
                    for (int i=0; i<uv.Length; i++) uv[i] = new Vector2(.48f,.205f) + uv[i]*.084f;

                // Duplicate UV vertices must trace the same curve. Keep creases straight
                // whenever a position has deliberately discontinuous shading normals.
                var smooth = new Dictionary<V,V>();
                for (int i=0; i<positions.Length; i++)
                {
                    V p = positions[i];
                    if (!smooth.TryGetValue(p,out var n)) smooth[p] = normals[i];
                    else if (V.Dot(n,normals[i]) < .84f) smooth[p] = V.zero;
                }
                // Limit curvature on narrow faces (particularly the scarf hem). Index
                // by position rather than UV so both copies of a seam use the same limit.
                for (int j=0; j<triangles.Length; j+=3)
                {
                    V a=positions[triangles[j]], b=positions[triangles[j+1]], c=positions[triangles[j+2]];
                    float longest = Mathf.Max((a-b).magnitude,Mathf.Max((a-c).magnitude,(b-c).magnitude));
                    float h = V.Cross(b-a,c-a).magnitude / Mathf.Max(longest,1e-9f);
                    void Limit(V p,V q)
                    {
                        float cap = .107f*h;
                        if (edgeLimit.TryGetValue((p,q),out var previous)) cap = Mathf.Min(previous,cap);
                        edgeLimit[(p,q)] = edgeLimit[(q,p)] = cap;
                    }
                    Limit(a,b); Limit(b,c); Limit(c,a);
                }
                curvature = new V[positions.Length];
                for (int i=0; i<positions.Length; i++) curvature[i] = smooth[positions[i]];
            }
        }

        private sealed class Surface
        {
            private readonly List<V> points = new List<V>();
            private readonly List<V> normals = new List<V>();
            private readonly List<Vector2> uv = new List<Vector2>();
            private readonly List<BoneWeight> skin = new List<BoneWeight>();
            private readonly List<int> faces = new List<int>();

            public void Add(Panel panel, int level)
            {
                int start = points.Count;
                points.AddRange(panel.positions);
                normals.AddRange(panel.normals);
                uv.AddRange(panel.uv);
                skin.AddRange(panel.weights);
                var edges = new Dictionary<(int,int), int>();

                int Split(int a, int b)
                {
                    if (level == 2) return -1;
                    if (b < a) (a,b) = (b,a);
                    V delta = panel.positions[b] - panel.positions[a];
                    if (level == 1 && delta.sqrMagnitude < .0036f*.0036f) return -1;
                    if (edges.TryGetValue((a,b),out int mid)) return mid;
                    // Hermite midpoint using the artist's endpoint tangent planes.
                    // Lock existing vertices, including the smile, beard tips and icicles.
                    V na = panel.curvature[a], nb = panel.curvature[b];
                    V offset = V.zero;
                    if (V.Dot(na,nb) > .14f)
                        offset = (nb*V.Dot(nb,delta) - na*V.Dot(na,delta))*.125f;
                    float limit = Mathf.Min(.00036f,panel.edgeLimit[(panel.positions[a],panel.positions[b])]);
                    if (offset.sqrMagnitude > limit*limit) offset *= limit/offset.magnitude;
                    mid = points.Count;
                    points.Add((panel.positions[a]+panel.positions[b])*.5f + offset);
                    normals.Add(V.Slerp(panel.normals[a],panel.normals[b],.5f).normalized);
                    uv.Add((panel.uv[a]+panel.uv[b])*.5f);
                    skin.Add(Blend(panel.weights[a],panel.weights[b]));
                    edges.Add((a,b),mid);
                    return mid;
                }

                // Choose a conforming triangulation for each combination of split edges.
                // Sharing the midpoint prevents T-junctions on the adaptive middle LOD.
                var tri = panel.triangles;
                for (int i=0; i<tri.Length; i+=3)
                {
                    int a=tri[i], b=tri[i+1], c=tri[i+2];
                    int ab=Split(a,b), bc=Split(b,c), ca=Split(c,a);
                    a+=start; b+=start; c+=start;
                    if (ab>=0 && bc>=0 && ca>=0)
                    {
                        Tri(a,ab,ca); Tri(b,bc,ab); Tri(c,ca,bc); Tri(ab,bc,ca);
                    }
                    else if (ab>=0 && bc>=0) Two(a,b,c,ab,bc);
                    else if (bc>=0 && ca>=0) Two(b,c,a,bc,ca);
                    else if (ca>=0 && ab>=0) Two(c,a,b,ca,ab);
                    else if (ab>=0) { Tri(a,ab,c); Tri(ab,b,c); }
                    else if (bc>=0) { Tri(b,bc,a); Tri(bc,c,a); }
                    else if (ca>=0) { Tri(c,ca,b); Tri(ca,a,b); }
                    else Tri(a,b,c);
                }
            }

            private void Tri(int a,int b,int c)
            {
                faces.Add(a); faces.Add(b); faces.Add(c);
            }

            private void Two(int a,int b,int c,int ab,int bc)
            {
                Tri(ab,b,bc);
                Tri(a,ab,c);
                Tri(ab,bc,c);
            }

            private readonly List<(int joint,float weight)> influences = new List<(int,float)>(8);
            private BoneWeight Blend(BoneWeight a, BoneWeight b)
            {
                influences.Clear();
                void Accumulate(int joint,float weight)
                {
                    if (weight<=0) return;
                    for (int i=0; i<influences.Count; i++)
                        if (influences[i].joint == joint)
                        {
                            influences[i] = (joint,influences[i].weight+weight);
                            return;
                        }
                    influences.Add((joint,weight));
                }
                void Append(BoneWeight v)
                {
                    Accumulate(v.boneIndex0,v.weight0); Accumulate(v.boneIndex1,v.weight1);
                    Accumulate(v.boneIndex2,v.weight2); Accumulate(v.boneIndex3,v.weight3);
                }
                Append(a); Append(b);
                influences.Sort((x,y) => y.weight.CompareTo(x.weight));
                while (influences.Count < 4) influences.Add((0,0));
                float sum = influences[0].weight+influences[1].weight+influences[2].weight+influences[3].weight;
                if (sum <= 0) throw new InvalidDataException("Unweighted edge.");
                return new BoneWeight {
                    boneIndex0=influences[0].joint, weight0=influences[0].weight/sum,
                    boneIndex1=influences[1].joint, weight1=influences[1].weight/sum,
                    boneIndex2=influences[2].joint, weight2=influences[2].weight/sum,
                    boneIndex3=influences[3].joint, weight3=influences[3].weight/sum
                };
            }

            public Mesh Finish(string name,Matrix4x4[] bind)
            {
                if (points.Count==0) throw new InvalidDataException("Missing storm snowman part "+name);
                var mesh = new Mesh { name=name };
                mesh.SetVertices(points);
                mesh.SetUVs(0,uv);
                mesh.SetNormals(normals);
                mesh.SetTriangles(faces,0);
                mesh.bindposes = bind;
                mesh.boneWeights = skin.ToArray();
                mesh.RecalculateTangents();
                return mesh;
            }
        }
    }
}

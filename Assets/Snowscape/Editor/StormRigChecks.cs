using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Compare skin deformation in the actual prefab's bind spaces, including the throwing hand.</summary>
internal static class StormRigChecks
{
    public static void CompareAttack()
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/预制体/敌人/baofengxueren.prefab");
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/敌人/暴风雪人/attack.anim");
        if (!source || !clip) throw new InvalidOperationException("Missing original actor or attack.");
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var actor = (GameObject)PrefabUtility.InstantiatePrefab(source, scene);
            var animator = actor.GetComponent<Animator>();
            var socket = actor.GetComponent<AdvancedEnemyAI>().firePoint;
            var original = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            actor.transform.Find("group1/Hat").gameObject.SetActive(true);
            actor.transform.Find("group1/Scarf").gameObject.SetActive(true);
            Snowscape.Models.SnowmanRig.Apply(actor);
            var rig = actor.transform.Find("Frostfolk");
            if (!rig || !socket || socket.name != "joint16" || original.Length != 16 ||
                original.Any(part => part.enabled) || animator != actor.GetComponent<Animator>() ||
                !animator.runtimeAnimatorController.animationClips.Contains(clip))
                throw new InvalidOperationException("Unexpected source renderers, animator or firing socket.");
            var levels = rig.GetComponent<LODGroup>().GetLODs();
            if (levels.Length != 3 || levels.Any(level => level.renderers.Length != 3))
                throw new InvalidOperationException("Incomplete storm snowman LODs.");

            var samples = new HashSet<Vector3Int>();
            bool Matches(Vector3Int p)
            {
                if (samples.Contains(p)) return true;
                for (int z=-1; z<=1; z++)
                for (int y=-1; y<=1; y++)
                for (int x=-1; x<=1; x++)
                    if (samples.Contains(p + new Vector3Int(x,y,z))) return true;
                return false;
            }

            var authored = original.Select(s => new Deformation(s)).ToArray();
            var rebuilt = levels.Select(level => level.renderers.Cast<SkinnedMeshRenderer>()
                .Select(s => new Deformation(s)).ToArray()).ToArray();
            int compared = 0;
            Vector3 initial = default;
            float reach = 0f;
            foreach (float time in new[] { 0f, .26f, .39f, .53f, .70f, .88f })
            {
                clip.SampleAnimation(actor, time);
                if (time == 0) initial = socket.position;
                reach = Mathf.Max(reach, Vector3.Distance(initial, socket.position));
                foreach (var level in rebuilt)
                {
                    samples.Clear();
                    foreach (var part in level)
                        foreach (var p in part.WorldMillimetres()) samples.Add(p);
                    foreach (var part in authored)
                    {
                        foreach (var p in part.WorldMillimetres())
                        {
                            if (!Matches(p))
                                throw new InvalidOperationException($"Storm skin mismatch at {time:F2}s on {part.name}, {p} mm");
                            compared++;
                        }
                    }
                }
            }
            if (reach < .1f) throw new InvalidOperationException("Attack did not move the throwing hand.");
            Debug.Log($"[Snowscape] PASS original attack, 6 poses x 3 LODs, {compared} vertex checks, hand travel {reach:F2}m");
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    // Different local scales on the artist's panels and the combined renderer make
    // direct comparisons of BakeMesh output ambiguous. Apply each actual bind pose
    // with the animated world matrix instead, once per joint and sampled pose.
    private sealed class Deformation
    {
        public readonly string name;
        private readonly Vector3[] vertices;
        private readonly Transform[] joints;
        private readonly BoneWeight[] weights;
        private readonly Matrix4x4[] bind, world;

        public Deformation(SkinnedMeshRenderer skin)
        {
            name = skin.name;
            var mesh = skin.sharedMesh;
            joints = skin.bones;
            bind = mesh.bindposes;
            weights = mesh.boneWeights;
            if (joints.Length != bind.Length || joints.Any(b => !b) || weights.Length != mesh.vertexCount)
                throw new InvalidOperationException("Missing joint or weight on " + name);
            world = new Matrix4x4[joints.Length];
            using var data = MeshUtility.AcquireReadOnlyMeshData(mesh);
            using var raw = new NativeArray<Vector3>(mesh.vertexCount, Allocator.Temp);
            data[0].GetVertices(raw);
            vertices = raw.ToArray();
        }

        public IEnumerable<Vector3Int> WorldMillimetres()
        {
            for (int i=0; i<joints.Length; i++) world[i] = joints[i].localToWorldMatrix * bind[i];
            for (int i=0; i<vertices.Length; i++)
            {
                var p = vertices[i];
                var w = weights[i];
                var point = world[w.boneIndex0].MultiplyPoint3x4(p) * w.weight0;
                if (w.weight1 > 0) point += world[w.boneIndex1].MultiplyPoint3x4(p) * w.weight1;
                if (w.weight2 > 0) point += world[w.boneIndex2].MultiplyPoint3x4(p) * w.weight2;
                if (w.weight3 > 0) point += world[w.boneIndex3].MultiplyPoint3x4(p) * w.weight3;
                yield return Vector3Int.RoundToInt(point * 1000);
            }
        }
    }
}

using UnityEngine;
using UnityEngine.Rendering;

// A short, soft contact patch keeps snowmen grounded when quality settings
// disable real-time shadows. Its plane follows the slope under the snowman.
internal sealed class SnowmanShadow : MonoBehaviour
{
    private MeshRenderer patch;
    private Transform viewer;
    private float nextSample;
    private Vector3 normal, ground;

    private void LateUpdate()
    {
        var actor = transform.parent;
        if (!actor) return;
        if (Time.time >= nextSample)
        {
            if (!viewer && Camera.main) viewer = Camera.main.transform;
            var p = actor.position;
            bool nearby = viewer && (viewer.position - p).sqrMagnitude < 24f * 24f;
            nextSample = Time.time + (nearby ? .1f : .5f);
            if (!patch)
            {
                if (!Snowfall.ContactResources(out Mesh mesh, out Material material)) return;
                gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                patch = gameObject.AddComponent<MeshRenderer>();
                patch.sharedMaterial = material;
                patch.shadowCastingMode = ShadowCastingMode.Off;
                patch.receiveShadows = false;
                patch.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            }
            if (!nearby || !Physics.Raycast(p + Vector3.up * .7f, Vector3.down, out var hit, 1.3f,
                1 | (1 << 6), QueryTriggerInteraction.Ignore) || hit.normal.y < .72f || hit.collider.CompareTag("water"))
            {
                patch.enabled = false;
                return;
            }
            normal = hit.normal;
            ground = hit.point + normal * .018f;
            patch.enabled = true;
        }
        if (!patch || !patch.enabled) return;
        var center = actor.position;
        center.y += Vector3.Dot(ground - center, normal) / normal.y;
        transform.SetPositionAndRotation(center, Quaternion.FromToRotation(Vector3.up, normal));
    }
}

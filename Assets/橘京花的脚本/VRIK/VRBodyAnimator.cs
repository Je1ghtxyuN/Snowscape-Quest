using UnityEngine;

public class VRBodyAnimator : MonoBehaviour
{
    public Animator animator;
    public Transform headset;
    public float speedSmoothTime = 0.1f;
    public float animationSpeedMultiplier = 1f;
    public float turnSpeed = 5f;
    public float turnThreshold = 30f;
    public float floorHeightOffset;

    private Vector3 previousPos;
    private float currentSpeed, speedVelocity;
    private static readonly int Speed = Animator.StringToHash("Speed");

    private void Start()
    {
        if (!animator) animator = GetComponent<Animator>();
        if (!headset && Camera.main) headset = Camera.main.transform;
        if (headset) previousPos = headset.position;
    }

    private void Update()
    {
        if (!headset) return;
        var head = headset.position;
        var delta = head - previousPos;
        previousPos = head;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        head.y = (transform.parent ? transform.parent.position.y : 0f) + floorHeightOffset;
        transform.position = Vector3.Lerp(transform.position, head, dt * 20f);
        delta.y = 0f;
        float speed = delta.sqrMagnitude > 1f ? 0f : delta.magnitude / dt;
        currentSpeed = Mathf.SmoothDamp(currentSpeed, speed, ref speedVelocity, speedSmoothTime);
        if (animator) animator.SetFloat(Speed, currentSpeed * animationSpeedMultiplier);

        Vector3 forward = Vector3.ProjectOnPlane(headset.forward, Vector3.up);
        if (forward.sqrMagnitude > 0.001f &&
            (currentSpeed > 0.05f || Vector3.Angle(transform.forward, forward) > turnThreshold))
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(forward), dt * turnSpeed);
    }
}

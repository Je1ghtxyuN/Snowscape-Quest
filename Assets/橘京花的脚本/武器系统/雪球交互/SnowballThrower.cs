using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using XR = UnityEngine.XR;

[RequireComponent(typeof(XRDirectInteractor))]
[DefaultExecutionOrder(-120)]
public class SnowballThrower : MonoBehaviour
{
    public GameObject snowballPrefab;
    public InputActionReference gripAction;
    [SerializeField] private Vector3 spawnOffset = new Vector3(0, -0.05f, 0.15f);
    [SerializeField] private float throwForceMultiplier = 1.2f;
    [SerializeField] private float gravityScale = 0.5f;
    [Range(2, 16)] [SerializeField] private int velocitySmoothingFrames = 10;
    [Min(1f)] [SerializeField] private float maximumSpeed = 23f;
    public bool canThrow = true;

    private XRDirectInteractor hand;
    private XRGrabInteractable held;
    private Rigidbody heldBody;
    private Collider[] playerColliders;
    private Transform origin;
    private Vector3 lastHandPosition, velocity;
    private bool discard, sampling;
    private float lastGripTime = -1f;
    private bool Ready => canThrow && Time.timeScale > 0f && !SnowMenu.BlocksGameplay &&
        (!GameRoundManager.Instance || GameRoundManager.Instance.IsFighting || GameRoundManager.Instance.isGameComplete);

    private void Awake()
    {
        hand = GetComponent<XRDirectInteractor>();
        // The original controller has no trigger for XRDirectInteractor. Set up a palm-sized
        // probe before the interactor validates its collider configuration in Awake.
        if (!TryGetComponent(out Collider _))
        {
            var volume = gameObject.AddComponent<SphereCollider>();
            volume.isTrigger = true;
            volume.radius = 0.065f / Mathf.Max(0.001f, Mathf.Abs(transform.lossyScale.x));
        }
        var player = GetComponentInParent<PlayerHealth>();
        origin = player ? player.transform : null;
        playerColliders = (origin ? origin : transform).GetComponentsInChildren<Collider>(true);
    }

    private void OnEnable()
    {
        if (!gripAction || gripAction.action == null) return;
        gripAction.action.performed += OnGripPressed;
        gripAction.action.canceled += OnGripReleased;
        gripAction.action.Enable();
    }

    private void OnDisable()
    {
        if (gripAction && gripAction.action != null)
        {
            gripAction.action.performed -= OnGripPressed;
            gripAction.action.canceled -= OnGripReleased;
        }
        CancelHeld();
        sampling = false;
    }

    private void Update()
    {
        if (!Ready)
        {
            CancelHeld();
            sampling = false;
            return;
        }
        // 在玩家根节点的局部坐标系中估速，过滤摇杆平移、瞬移及转向带来的假速度。
        Vector3 position = origin ? origin.InverseTransformPoint(transform.position) : transform.position;
        Vector3 delta = position - lastHandPosition;
        lastHandPosition = position;
        if (origin) delta = origin.TransformVector(delta);
        float dt = Time.unscaledDeltaTime;
        if (!sampling || dt < 0.0001f || dt > 0.1f || delta.sqrMagnitude > 0.25f)
            velocity = Vector3.zero;
        else
        {
            float window = Mathf.Clamp(velocitySmoothingFrames, 2, 16) / 180f;
            velocity = Vector3.Lerp(velocity, delta / dt, 1f - Mathf.Exp(-dt / window));
        }
        sampling = true;
    }

    private void OnGripPressed(InputAction.CallbackContext context) => BeginGrab();
    private void OnGripReleased(InputAction.CallbackContext context) => Release();

    public void BeginGrab()
    {
        if (!isActiveAndEnabled || !Ready || held || !snowballPrefab || !hand.isActiveAndEnabled || !hand.interactionManager ||
            hand.hasSelection || hand.isPerformingManualInteraction || Time.time - lastGripTime < 0.16f) return;
        lastGripTime = Time.time;
        Vector3 offset = Vector3.ClampMagnitude(transform.TransformVector(spawnOffset), 0.22f);
        var ball = Instantiate(snowballPrefab, transform.position + offset, transform.rotation);
        if (!ball.TryGetComponent(out held) || !ball.TryGetComponent(out heldBody) ||
            !ball.TryGetComponent(out SnowballCollision collision))
        {
            Destroy(ball);
            return;
        }
        discard = false;
        held.throwOnDetach = false;
        heldBody.useGravity = false;
        heldBody.detectCollisions = false;
        collision.Hold();
        held.selectExited.AddListener(Released);
        hand.StartManualInteraction((IXRSelectInteractable)held);
        if (!held || !held.isSelected) { CancelHeld(); return; }
        Pulse(0.12f, 0.035f);
    }

    public void Release()
    {
        if (!held) return;
        discard = !Ready;
        if (hand.isPerformingManualInteraction) hand.EndManualInteraction();
        else CancelHeld();
    }

    public void CancelHeld()
    {
        if (!held) return;
        discard = true;
        if (hand && hand.isPerformingManualInteraction && hand.interactionManager) hand.EndManualInteraction();
        if (held)
        {
            held.selectExited.RemoveListener(Released);
            Destroy(held.gameObject);
            held = null;
        }
        heldBody = null;
        velocity = Vector3.zero;
    }

    private void Released(SelectExitEventArgs args)
    {
        if (!held) return;
        var ball = held.gameObject;
        var rb = heldBody;
        held.selectExited.RemoveListener(Released);
        held = null;
        heldBody = null;
        if (args.isCanceled || discard || !Ready || !rb)
        {
            Destroy(ball);
            return;
        }
        var launch = Vector3.ClampMagnitude(velocity * throwForceMultiplier, maximumSpeed);
        if (float.IsNaN(launch.sqrMagnitude) || float.IsInfinity(launch.sqrMagnitude)) launch = Vector3.zero;
        rb.isKinematic = false;
        rb.detectCollisions = true;
        rb.useGravity = false;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.velocity = launch;
        rb.angularVelocity = Vector3.Cross(transform.forward, launch) * 0.4f;
        var ballCollider = ball.GetComponent<Collider>();
        if (ballCollider)
            foreach (var item in playerColliders)
                if (item && item.enabled && item.gameObject.activeInHierarchy) Physics.IgnoreCollision(ballCollider, item);
        ball.GetComponent<SnowballCollision>().LaunchPlayer(gravityScale);
        Pulse(Mathf.Lerp(0.08f, 0.28f, launch.magnitude / maximumSpeed), 0.045f);
    }

    internal static void Pulse(float strength, float seconds)
    {
        var device = XR.InputDevices.GetDeviceAtXRNode(XR.XRNode.RightHand);
        if (device.isValid && device.TryGetHapticCapabilities(out var info) && info.supportsImpulse)
            device.SendHapticImpulse(0, strength, seconds);
    }
}

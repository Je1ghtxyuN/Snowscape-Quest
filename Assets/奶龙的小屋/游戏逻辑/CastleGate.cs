using UnityEngine;
using System.Collections;

public class CastleGate : MonoBehaviour
{
    [Header("旋转设置")]
    public float rotationAngle = 105f;
    public float rotationDuration = 2.0f;

    [Header("门扇模型")]
    public Transform leftDoor;
    public Transform rightDoor;

    private Vector3 leftDoorInitialRotation;
    private Vector3 rightDoorInitialRotation;
    private Vector3 leftDoorTargetRotation;
    private Vector3 rightDoorTargetRotation;

    [Header("碰撞体设置")]
    public Collider specificColliderToRemove;

    [Header("音效设置")]
    public AudioClip openSound;
    private AudioSource audioSource;

    [Header("触发器设置")]
    public Collider triggerCollider;
    private bool hasOpened = false;

    void Start()
    {
        leftDoorInitialRotation = leftDoor.localEulerAngles;
        rightDoorInitialRotation = rightDoor.localEulerAngles;
        leftDoorTargetRotation = leftDoorInitialRotation + new Vector3(0, 0, rotationAngle);
        rightDoorTargetRotation = rightDoorInitialRotation + new Vector3(0, 0, -rotationAngle);

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 0f; // 建议改为1f以启用3D音效
        }

        if (triggerCollider != null) triggerCollider.isTrigger = true;
        // 关卡里的触发器横跨入口，但后沿到门扇还有约 14 米。只延长通向门扇的一端。
        if (gameObject.scene.path == "Assets/Scenes/SnowmanGame/1.unity" &&
            triggerCollider is BoxCollider approach && specificColliderToRemove)
        {
            Vector3 barrier = approach.transform.InverseTransformPoint(specificColliderToRemove.bounds.center);
            float gap = barrier.z - (approach.center.z + approach.size.z * 0.5f);
            if (gap > 0f)
            {
                approach.size += Vector3.forward * gap;
                approach.center += Vector3.forward * (gap * 0.5f);
            }
        }
    }

    private void OnTriggerEnter(Collider other) => TryOpen(other);

    // 玩家可能在触发区内完成最后一波。恢复探索后无需再走出、走回。
    private void OnTriggerStay(Collider other) => TryOpen(other);

    private void TryOpen(Collider other)
    {
        var round = GameRoundManager.Instance;
        if (hasOpened || !round || !round.isGameComplete || SnowMenu.BlocksGameplay) return;
        if (!other.CompareTag("Player") && !other.GetComponentInParent<PlayerHealth>()) return;
        StartCoroutine(OpenGateSequence());
    }

    private IEnumerator OpenGateSequence()
    {
        hasOpened = true;

        if (openSound != null) audioSource.PlayOneShot(openSound);

        float elapsedTime = 0f;
        Vector3 leftDoorStartRot = leftDoor.localEulerAngles;
        Vector3 rightDoorStartRot = rightDoor.localEulerAngles;

        while (elapsedTime < rotationDuration)
        {
            float t = elapsedTime / rotationDuration;
            t = Mathf.SmoothStep(0f, 1f, t);

            leftDoor.localEulerAngles = Vector3.Lerp(leftDoorStartRot, leftDoorTargetRotation, t);
            rightDoor.localEulerAngles = Vector3.Lerp(rightDoorStartRot, rightDoorTargetRotation, t);

            elapsedTime += Time.deltaTime;
            yield return null;
        }

        leftDoor.localEulerAngles = leftDoorTargetRotation;
        rightDoor.localEulerAngles = rightDoorTargetRotation;

        if (specificColliderToRemove != null) specificColliderToRemove.enabled = false;
        if (triggerCollider != null) triggerCollider.enabled = false;
    }
}

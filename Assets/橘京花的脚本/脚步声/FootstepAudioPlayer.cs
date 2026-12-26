using System;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class FootstepAudioPlayer : MonoBehaviour
{
    [SerializeField] private FootstepAudioData footstepAudioData;
    [SerializeField] private float raycastDistance = 0.2f;
    [SerializeField] private float footstepDistance = 2f;
    private AudioSource source;
    private Vector3 lastPosition;
    private float distance, nextStep;
    private bool left;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        lastPosition = transform.position;
    }

    private void Update()
    {
        Vector3 delta = transform.position - lastPosition;
        lastPosition = transform.position;
        delta.y = 0f;
        // 平移里程驱动落脚。暂停、瞬移或校准不累积步数。
        if (Time.timeScale <= 0f || delta.sqrMagnitude > 4f)
        {
            distance = 0f;
            return;
        }
        distance += delta.magnitude;
        if (distance < Mathf.Max(0.25f, footstepDistance)) return;
        distance = 0f;
        PlayFootstep();
    }

    public void PlayFootstep()
    {
        if (Time.timeScale <= 0f || Time.time < nextStep || !footstepAudioData ||
            footstepAudioData.FootstepAudio == null) return;
        // 原来每帧探测并打印地面标签。现在仅在一次落脚时探测，略抬高起点避免穿入雪面。
        var origin = transform.position + Vector3.up * 0.28f + transform.right * (left ? -0.12f : 0.12f);
        if (!Physics.Raycast(origin, Vector3.down, out var hit, 0.28f + Mathf.Max(0.15f, raycastDistance),
            Physics.DefaultRaycastLayers & ~(1 << 7) & ~(1 << 11), QueryTriggerInteraction.Ignore)) return;
        string surface = hit.collider.tag;
        foreach (var step in footstepAudioData.FootstepAudio)
        {
            if (step == null || !string.Equals(step.Tag, surface, StringComparison.OrdinalIgnoreCase) ||
                step.AudioClips == null || step.AudioClips.Count == 0) continue;
            var clip = step.AudioClips[UnityEngine.Random.Range(0, step.AudioClips.Count)];
            bool snow = surface == "snow";
            if (clip) source.PlayOneShot(clip, snow ? 0.4f : 1f);
            if (snow) Snowfall.Step(hit.point, hit.normal, transform.forward, left);
            left = !left;
            nextStep = Time.time + Mathf.Max(0.12f, step.Delay);
            return;
        }
    }

    public void OnFootstepEvent() => PlayFootstep();
}

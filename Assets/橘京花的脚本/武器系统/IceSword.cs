using UnityEngine;
using System.Collections.Generic;

public class IceSword : MonoBehaviour
{
    public float damage = 40f;
    private readonly Dictionary<int, float> hitUntil = new Dictionary<int, float>();
    private void OnEnable() => hitUntil.Clear();

    private void OnTriggerEnter(Collider other)
    {
        if (Time.timeScale <= 0f || SnowMenu.BlocksGameplay) return;
        if (other.TryGetComponent(out SnowballCollision shot) && shot.Parry())
        {
            if (PlayerUpgradeHandler.Instance) PlayerUpgradeHandler.Instance.OnParry();
            SnowballThrower.Pulse(0.36f, 0.06f);
            return;
        }
        var target = other.GetComponentInParent<SnowmanHealth>();
        if (!target) return;
        int id = target.GetInstanceID();
        if (hitUntil.TryGetValue(id, out float until) && until > Time.time) return;
        hitUntil[id] = Time.time + 0.45f;
        var stats = PlayerUpgradeHandler.Instance;
        Snowfall.Impact(other.ClosestPoint(transform.position), -transform.forward, true);
        SnowballThrower.Pulse(0.24f, 0.05f);
        target.TakeDamage(damage * (stats ? stats.WeaponDamage : 1f));
    }
}

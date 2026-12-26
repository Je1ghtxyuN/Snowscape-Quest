using System.Collections.Generic;
using UnityEngine;

public class WaterBuffSystem : MonoBehaviour
{
    public string waterTag = "water";
    public float buffDuration = 20f;
    public PlayerHealth playerHealth;
    public IceArmorVisuals armorVisuals;
    private readonly HashSet<Collider> contacts = new HashSet<Collider>();
    private float expires;
    private bool protectedByWater;

    private void Start()
    {
        if (!playerHealth) playerHealth = GetComponentInParent<PlayerHealth>();
        if (!armorVisuals) armorVisuals = GetComponentInParent<IceArmorVisuals>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(waterTag) || !contacts.Add(other)) return;
        if (ExperimentVisualControl.Instance && !ExperimentVisualControl.Instance.ShouldEnableWaterEnvironment())
        {
            contacts.Remove(other);
            return;
        }
        if (!playerHealth || protectedByWater) return;
        protectedByWater = true;
        playerHealth.SetShield(this, true, armorVisuals);
        if (PlayerVoiceSystem.Instance && (!ExperimentVisualControl.Instance || ExperimentVisualControl.Instance.ShouldShowVisuals()))
            PlayerVoiceSystem.Instance.PlayVoiceOnce("Ice_Armor");
    }

    private void OnTriggerExit(Collider other)
    {
        if (!contacts.Remove(other) || contacts.Count != 0) return;
        expires = Time.time + buffDuration;
        if (PlayerVoiceSystem.Instance) PlayerVoiceSystem.Instance.PlayVoiceOnce("Leave_Water");
    }

    private void Update()
    {
        if (!protectedByWater) return;
        if (contacts.Count > 0)
        {
            contacts.RemoveWhere(IsGone);
            if (contacts.Count == 0) expires = Time.time + buffDuration;
        }
        if (contacts.Count == 0 && Time.time >= expires) Release();
    }

    private static bool IsGone(Collider item) => !item || !item.enabled || !item.gameObject.activeInHierarchy;

    private void Release()
    {
        if (protectedByWater && playerHealth) playerHealth.SetShield(this, false, armorVisuals);
        protectedByWater = false;
        contacts.Clear();
    }

    private void OnDisable() => Release();
}

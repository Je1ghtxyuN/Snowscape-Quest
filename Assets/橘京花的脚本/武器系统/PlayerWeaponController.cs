using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerWeaponController : MonoBehaviour
{
    public InputActionReference switchWeaponAction;
    public SnowballThrower snowballThrower;
    public GameObject iceSwordObject;
    public Animator handAnimator;
    public bool hasUnlockedSword;

    private static readonly int Grip = Animator.StringToHash("IsHoldingSword");
    private bool sword, wasReady;
    private bool Ready => !SnowMenu.BlocksGameplay && Time.timeScale > 0f &&
        (!GameRoundManager.Instance || GameRoundManager.Instance.IsFighting || GameRoundManager.Instance.isGameComplete);

    private void OnEnable()
    {
        if (switchWeaponAction && switchWeaponAction.action != null)
        {
            switchWeaponAction.action.performed += OnSwitchWeaponPressed;
            switchWeaponAction.action.Enable();
        }
        Sync();
    }

    private void OnDisable()
    {
        if (switchWeaponAction && switchWeaponAction.action != null)
            switchWeaponAction.action.performed -= OnSwitchWeaponPressed;
        if (snowballThrower)
        {
            snowballThrower.CancelHeld();
            snowballThrower.canThrow = false;
        }
        if (iceSwordObject) iceSwordObject.SetActive(false);
    }

    private void Update()
    {
        if (Ready != wasReady) Sync();
    }

    private void OnSwitchWeaponPressed(InputAction.CallbackContext context)
    {
        if (!Ready || !hasUnlockedSword || !iceSwordObject) return;
        sword = !sword;
        Sync();
        SnowballThrower.Pulse(0.16f, 0.05f);
    }

    public void UnlockSword()
    {
        if (!iceSwordObject) return;
        if (!hasUnlockedSword && PetVoiceSystem.Instance) PetVoiceSystem.Instance.PlayVoice("Weapon_Sword");
        hasUnlockedSword = sword = true;
        Sync();
    }

    private void Sync()
    {
        wasReady = Ready;
        if (snowballThrower)
        {
            snowballThrower.canThrow = wasReady && !sword;
            if (!snowballThrower.canThrow) snowballThrower.CancelHeld();
        }
        if (iceSwordObject) iceSwordObject.SetActive(wasReady && sword);
        if (handAnimator && handAnimator.runtimeAnimatorController) handAnimator.SetBool(Grip, wasReady && sword);
    }
}

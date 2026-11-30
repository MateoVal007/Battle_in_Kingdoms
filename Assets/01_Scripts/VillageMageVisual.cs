using UnityEngine;

public sealed class VillageMageVisual : MonoBehaviour
{
    public Animator animator;
    string state;
    bool wasAirborne;
    float landUntil;
    int attack;
    Renderer[] skins;
    MaterialPropertyBlock tint;
    bool tinted;
    bool wasDown;
    VillageRastanDeathEffect rastanDeath;

    internal void Present(VillageHero hero)
    {
        transform.localRotation = Quaternion.Euler(0, hero.Facing < 0 ? -137f : 137f, 0);
        bool airborne = hero.PresentationAirborne;
        if (wasAirborne && !airborne) landUntil = Time.time + .23f;
        wasAirborne = airborne;
        bool newAttack = attack != hero.AttackSerial;
        attack = hero.AttackSerial;
        bool attacking = !hero.IsDown && hero.PresentationAttackAge < .36f;

        string clip;
        if (hero.IsDown) clip = "Idle";
        else if (attacking) clip = airborne ? "AirCast" : hero.crouching ? "CrouchCast" : "Cast";
        else if (airborne) clip = "Jump";
        else if (Time.time < landUntil) clip = "Land";
        else if (hero.crouching)
        {
            bool inCrouch = state == "CrouchIdle" || state == "CrouchCast";
            var info = animator.GetCurrentAnimatorStateInfo(0);
            clip = inCrouch || (state == "CrouchDown" && info.IsName("CrouchDown") && info.normalizedTime >= 1)
                ? "CrouchIdle" : "CrouchDown";
        }
        else clip = hero.PresentationSpeed > .1f ? "Walk" : "Idle";

        // Classic Rastan golden fire-pillar death disintegration for Mage — restore bones BEFORE Animator on revive!
        if (!rastanDeath)
        {
            rastanDeath = GetComponent<VillageRastanDeathEffect>();
            if (!rastanDeath) rastanDeath = gameObject.AddComponent<VillageRastanDeathEffect>();
        }
        bool revived = wasDown && !hero.IsDown;
        if (!hero.IsDown)
            rastanDeath.SyncState(false, animator ? animator.transform : transform, VillageRastanDeathEffect.Variant.Mage);
        if (revived) state = null;
        wasDown = hero.IsDown;

        if (animator)
        {
            animator.speed = hero.IsDown ? 0f : 1f;
            if (state != clip || (attacking && newAttack))
            {
                if (state == null) animator.Play(clip, 0, 0);
                else animator.CrossFadeInFixedTime(clip, attacking ? .04f : .065f, 0, 0);
                animator.Update(0f);
                state = clip;
            }
        }
        if (hero.IsDown)
            rastanDeath.SyncState(true, animator ? animator.transform : transform, VillageRastanDeathEffect.Variant.Mage);

        bool reviving = rastanDeath && rastanDeath.IsReviving;
        bool flash = !hero.IsDown && !reviving && hero.RecoveryRemaining > 0 && Mathf.FloorToInt(Time.time * 12) % 2 == 0;
        if (flash || (tinted && !hero.IsDown))
        {
            skins ??= GetComponentsInChildren<Renderer>(true);
            tint ??= new MaterialPropertyBlock();
            tint.SetColor("_BaseColor", flash ? new Color(1, .55f, .5f) : Color.white);
            foreach (var skin in skins) if (skin) skin.SetPropertyBlock(flash ? tint : null);
        }
        tinted = flash;
    }
}

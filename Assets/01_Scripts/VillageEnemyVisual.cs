using UnityEngine;

public sealed class VillageEnemyVisual : MonoBehaviour
{
    public Animator animator;
    public const float FallDuration = 1.3f;
    int previousHealth;
    float previousAttack, holdUntil, nextHitAnimAt, hitFlashUntil;
    Vector3 previousPosition;
    string state;
    bool initialized;
    Renderer[] cachedRenderers;
    MaterialPropertyBlock armorBlock;
    bool armorFlashed;

    public void Present(VillageEnemy enemy)
    {
        if (!initialized)
        {
            previousHealth = enemy.health;
            previousPosition = enemy.transform.position;
            cachedRenderers = GetComponentsInChildren<Renderer>(true);
            armorBlock = new MaterialPropertyBlock();
            initialized = true;
        }
        if (enemy.WhipArmorFlashing)
        {
            armorBlock.SetColor("_BaseColor", new Color(1.35f, 1.25f, 1.05f, 1f));
            armorBlock.SetColor("_EmissionColor", new Color(0.45f, 0.55f, 0.75f, 1f));
            if (cachedRenderers != null) foreach (var r in cachedRenderers) if (r) r.SetPropertyBlock(armorBlock);
            armorFlashed = true;
        }
        else if (enemy.health > 0 && Time.time < hitFlashUntil)
        {
            armorBlock.SetColor("_BaseColor", new Color(1.28f, 0.72f, 0.65f, 1f));
            armorBlock.SetColor("_EmissionColor", new Color(0.35f, 0.08f, 0.06f, 1f));
            if (cachedRenderers != null) foreach (var r in cachedRenderers) if (r) r.SetPropertyBlock(armorBlock);
            armorFlashed = true;
        }
        else if (armorFlashed)
        {
            if (cachedRenderers != null) foreach (var r in cachedRenderers) if (r) r.SetPropertyBlock(null);
            armorFlashed = false;
        }
        if(enemy.IsFrozen){previousHealth=enemy.health;previousAttack=0;previousPosition=enemy.transform.position;holdUntil=0;return;}
        float deltaX=enemy.transform.position.x-previousPosition.x;
        float movement = Mathf.Abs(deltaX);
        previousPosition = enemy.transform.position;
        if (enemy.health <= 0)
        {
            Play("Fall");
            previousHealth = enemy.health;
            return;
        }
        transform.localRotation = Quaternion.Euler(0, enemy.Facing > 0 ? 110 : -110, 0);
        if (enemy.health < previousHealth)
        {
            hitFlashUntil = Time.time + 0.13f;
            if (Time.time >= nextHitAnimAt)
            {
                Play("Hit", true);
                holdUntil = Time.time + .42f;
                nextHitAnimAt = Time.time + 2.6f;
            }
        }
        else if (enemy.AttackVisual > 0 && previousAttack <= 0)
        {
            Play("Attack", true);
            animator.speed = .433333f / Mathf.Max(.1f, enemy.windup);
            holdUntil = Time.time + 1.3f / animator.speed;
        }
        else if (Time.time >= holdUntil)
            Play(movement > .0005f ? enemy.bomber&&deltaX*enemy.Facing<0?"WalkBack":"Walk" : "Idle");
        previousAttack = enemy.AttackVisual;
        previousHealth = enemy.health;
    }

    void Play(string next, bool restart = false)
    {
        if (state == next && !restart) return;
        animator.speed = 1;
        if (state == null || next == "Fall") animator.Play(next, 0, 0);
        else animator.CrossFadeInFixedTime(next, .065f, 0, 0);
        state = next;
    }

    void OnEnable() { initialized = false; state = null; holdUntil = previousAttack = nextHitAnimAt = hitFlashUntil = 0; }
}

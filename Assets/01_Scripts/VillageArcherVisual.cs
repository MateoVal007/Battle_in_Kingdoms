using UnityEngine;

public sealed class VillageArcherVisual : MonoBehaviour
{
    public Animator animator;
    public Transform muzzle;
    int previousHealth;
    float previousAttack, heldUntil;
    string state;
    bool initialized;

    public void Present(VillageEnemy enemy)
    {
        transform.localRotation = Quaternion.Euler(0, enemy.Facing * 90 - 23, 0);
        if (!initialized) { previousHealth = enemy.health; initialized = true; }
        if (enemy.IsFrozen) { previousAttack = 0; previousHealth = enemy.health; return; }
        string next = null;
        float speed = 1f;
        if (enemy.health <= 0) next = "Fall";
        else if (enemy.health < previousHealth) { next = "Hit"; heldUntil = Time.time + .5f; }
        else if (enemy.AttackVisual > 0 && previousAttack <= 0)
        {
            next = "Shoot";
            speed = .433333f / Mathf.Max(.15f, enemy.windup);
            heldUntil = Time.time + 1.0f / speed;
        }
        else if (Time.time >= heldUntil) next = "Idle";
        if (next != null && (next != state || next == "Shoot" || next == "Hit"))
        {
            animator.speed = speed;
            if (state == null || next == "Fall" || next == "Shoot" || next == "Hit") animator.Play(next, 0, 0);
            else animator.CrossFadeInFixedTime(next, .06f, 0, 0);
            state = next;
        }
        previousHealth = enemy.health; previousAttack = enemy.AttackVisual;
    }
    void OnEnable() { initialized = false; state = null; heldUntil = previousAttack = 0; }
}

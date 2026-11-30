using Fusion;
using UnityEngine;

namespace Kingdoms.ShootEmUp
{
    public enum LevelMode
    {
        OnFoot,
        TransitionToFlight,
        Flight,
        TransitionToFoot,
        Victory,
        Defeat
    }

    // Level 3 is exclusively for Character 3 (Animal Ágil) and Character 4 (Valkiria)
    public enum HeroArchetype
    {
        AgileAnimal = 0, // Personaje 3 · Animal ágil (arco rápido + flecha cargada perforante)
        Valkyrie = 1     // Personaje 4 · Valkiria (abanico 3 flechas + vuelo alado limitado 2 s)
    }

    public struct ShootEmUpCommand : INetworkInput
    {
        public Vector2 Move;
        public float AimAngleDeg;
        public NetworkBool HasExplicitAim;
        public NetworkButtons Buttons; // 0=Jump, 1=Crouch, 2=Attack, 3=Charge, 4=Special, 5=Combo
    }

    [System.Serializable]
    public sealed class ShootEmUpConfig
    {
        [Header("Salud y vidas (GDD)")]
        public int maxHealth = 100;
        public int reviveHealth = 50;
        public int healAmount = 25;
        public int pitfallDamage = 25;
        public int initialTeamLives = 3;
        public int maxTeamLives = 10;
        public int maxValkyrieArmor = 40;
        public float respawnProtectionSeconds = 2f;
        public float hitRecoverySeconds = 1.4f;

        [Header("Modo a pie (Beat 'em up + Escaleras + Agacharse)")]
        public float walkSpeed = 6.2f;
        public float crouchWalkSpeed = 3.2f;
        public float climbSpeed = 4.8f;
        public float jumpSpeed = 10.8f;
        public float gravity = 26f;
        public float standHeight = 1.90f;
        public float crouchHeight = 1.12f;
        public float footAttackCooldown = 0.34f;
        public float pitfallY = -5.5f;

        [Header("Personaje 3 · Animal ágil (GDD)")]
        public float agileSpeedMultiplier = 1.24f;
        public float agileJumpMultiplier = 1.14f;
        public int agileArrowDamage = 16;
        public int agileChargedDamage = 46;
        public float agileChargeDuration = 0.55f;
        public float agileSpecialCooldown = 1.4f;

        [Header("Personaje 4 · Valkiria (GDD)")]
        public float valkyrieGlideDuration = 2.0f; // GDD: Vuelo limitado hasta 2 segundos
        public float valkyrieGlideSpeed = 7.6f;
        public float valkyrieGlideRechargeRate = 0.78f;
        public int valkyrieSpreadDamage = 12;

        [Header("Modo vuelo 360 (Forgotten Worlds)")]
        public float scrollSpeed = 5.4f;
        public float flightMoveSpeed = 9.5f;
        public float flightAimTurnSpeed = 720f;
        public float keyboardAimSpinSpeed = 230f;
        public float flightFireInterval = 0.19f;
        public float flightShotSpeed = 26f;
        public float viewportHalfWidth = 10.5f;
        public float viewportHalfHeight = 5.6f;

        [Header("Habilidad combinada cooperativa (GDD)")]
        public float comboRequestWindow = 2f;
        public float comboDuration = 5f;
        public float comboCooldown = 45f;
        public float comboDamageMultiplier = 1.85f;
        public float comboFireRateMultiplier = 1.55f;

        [Header("Transiciones")]
        public float modeTransitionDuration = 1.15f;
    }
}

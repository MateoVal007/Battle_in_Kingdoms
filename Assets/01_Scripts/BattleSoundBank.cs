using System;
using UnityEngine;

public enum BattleSfx
{
    ArmorPick,
    ArrowAnimal,
    ArrowImpact,
    ArrowValkiria,
    ChantreesBookPick,
    ChestOpen,
    DaggerThrow,
    DeadEnemy,
    DoorDestroyFortress,
    DoorOpen,
    DragonFire,
    DragonSound1,
    DragonSound2,
    Enemy1Attack,
    ExplosionBomb,
    FireMagic,
    FlappingWingsDragon,
    HitMagic,
    IceMagic,
    LandingFly,
    LostArmor,
    MachineShoot,
    MagicProyectileNormal,
    PlasmaItemPick,
    PlayerDied,
    PotionPick,
    Punch,
    PunchHit,
    ReactorExplotion,
    RessurectionPlayer,
    ResurrectedPlayerL12,
    RisingToFly,
    ShieldDesactivation,
    ShieldEnergyActive,
    ShieldImpact,
    StarPickUp,
    SwordAttack,
    SwordHit,
    SwordSliceHit,
    WhipAttack,
    WingValkiriaFlap
}

[Serializable]
public struct BattleSoundEntry
{
    public BattleSfx id;
    public AudioClip clip;
}

/// <summary>
/// Dedicated ScriptableObject file (must match class name BattleSoundBank.cs so Unity
/// ALWAYS serializes and reloads Resources/BattleSoundBank.asset across Play Mode runs and builds!).
/// </summary>
public sealed class BattleSoundBank : ScriptableObject
{
    public BattleSoundEntry[] entries;
    public AudioClip menuMusic;
    public AudioClip level1Music;
    public AudioClip level2Music;
    public AudioClip level3Music;
}

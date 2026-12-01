using UnityEngine;

[CreateAssetMenu(menuName = "Encounter Forge/Ability")]
public sealed class Ability : ScriptableObject
{
    public enum AttackType { Melee, Ranged }

    [SerializeField] private AttackType type;
    [SerializeField, Min(1)] private int damage = 20;
    [SerializeField, Min(0.1f)] private float range = 1.8f;
    [SerializeField, Min(0f)] private float windup = 0.7f;
    [SerializeField, Min(0f)] private float cooldown = 0.6f;

    public AttackType Type => type;
    public int Damage => damage;
    public float Range => range;
    public float Windup => windup;
    public float Cooldown => cooldown;

    public bool IsValid => damage > 0 && float.IsFinite(range) && range >= 0.1f &&
        float.IsFinite(windup) && windup >= 0f && float.IsFinite(cooldown) && cooldown >= 0f;
}

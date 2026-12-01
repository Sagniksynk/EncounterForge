using UnityEngine;

[CreateAssetMenu(menuName = "Encounter Forge/Enemy Archetype")]
public sealed class EnemyArchetype : ScriptableObject
{
    [SerializeField, Min(1)] private int maxHealth = 100;
    [SerializeField, Min(0.1f)] private float moveSpeed = 3f;
    [SerializeField] private Ability ability;

    public int MaxHealth => maxHealth;
    public float MoveSpeed => moveSpeed;
    public Ability Ability => ability;

    public bool IsValid => maxHealth > 0 && float.IsFinite(moveSpeed) && moveSpeed >= 0.1f &&
        ability != null && ability.IsValid;
}

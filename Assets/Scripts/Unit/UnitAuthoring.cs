using UnityEngine;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
public class UnitAuthoring : MonoBehaviour
{
    [Header("Unit Stats")]
    public float health = 100f;
    public float maxHealth = 100f;
    public float movementSpeed = 5f;

    [Header("Combat Stats")]
    public float attackDamage = 10f;
    public float attackRange = 5f;
    public float attackCooldown = 1.5f;
    public float detectionRange = 20f;

    [Header("Movement")]
    public Vector3 destination = Vector3.zero;

    [Header("Ownership")]
    public UnitSide side = UnitSide.Player;

    private class UnitBaker : Baker<UnitAuthoring> 
    {
        public override void Bake(UnitAuthoring authoring)
        {
            Entity entity = GetEntity(TransformUsageFlags.Dynamic);
            AddComponent(entity, new FleeDestination 
            {
                value_ = authoring.transform.position
            });
            AddComponent(entity, new AttackFlash
            {
                remaining_ = 0f,
                duration_ = 0.2f
            });
            AddComponent(entity, new URPMaterialPropertyBaseColor
            {
                Value = new float4(1f, 1f, 1f, 1f)
            });
            AddComponent(entity, new Health
            {
                value_ = authoring.health,
                maxValue_ = authoring.maxHealth
            });
            AddComponent(entity, new MovementSpeed 
            {
                value_ = authoring.movementSpeed
            });
            AddComponent(entity, new Destination
            {
                value_ = authoring.transform.position
            });
            AddComponent(entity, new AttackDamage
            {
                value_ = authoring.attackDamage
            }); 
            AddComponent(entity, new AttackRange
            {
                value_ = authoring.attackRange
            }); 
            AddComponent(entity, new AttackCooldown
            {
                duration_ = authoring.attackCooldown,
                timer_ = 0f
            });
            AddComponent(entity, new CombatTarget 
            {
                value_ = Entity.Null
            });
            AddComponent(entity, new FormationMembership 
            {
                value_ = Entity.Null
            });
            AddComponent(entity, new FacingDirection
            {
                value_ = quaternion.identity
            });
            AddComponent(entity, new SideComponent
            {
                value_ = authoring.side
            });
            AddComponent(entity, new CombatIntentComponent
            {
                value_ = CombatIntent.None
            });
            AddComponent(entity, new DetectionRange
            {
                value_ = authoring.detectionRange
            });
            AddComponent(entity, new FleeingState
            {
                value_ = false
            });
            AddComponent(entity, new FormationStatModifiers 
            {
                damageMultiplier_ = 1.0f,
                attackSpeedMultiplier_ = 1.0f,
                defenseMultiplier_ = 1.0f,
                movementMultiplier_ = 1.0f
            });

            // Player unit start under direct control
            // Enemy units start under AI control.
            AddComponent(entity, new UnitControlState
            {
                value_ =
                authoring.side == UnitSide.Enemy ?
                UnitControlMode.Squad : UnitControlMode.Individual
            });
        }
    }
}

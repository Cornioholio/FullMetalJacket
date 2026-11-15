using UnityEngine;
using Unity.Entities;
using Unity.Mathematics;

public class UnitAuthoring : MonoBehaviour
{
    [Header("Unit Stats")]
    public float health = 100f;
    public float movementSpeed = 5f;

    [Header("Combat Stats")]
    public float attackDamage = 10f;
    public float attackRange = 5f;
    public float attackCooldown = 1.5f;

    [Header("Movement")]
    public Vector3 destination = Vector3.zero;

    [Header("Ownership")]
    public UnitSide side = UnitSide.Player;

    private class UnitBaker : Baker<UnitAuthoring> 
    {
        public override void Bake(UnitAuthoring authoring)
        {
            Entity entity = GetEntity(TransformUsageFlags.Dynamic);

            AddComponent(entity, new Health
            {
                value_ = authoring.health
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
                value_ = authoring.attackDamage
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
            AddComponent(entity, new UnitControlState
            {
                value_ = UnitControlMode.Individual
            });
        }
    }
}

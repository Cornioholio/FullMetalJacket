using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using Unity.Collections;
[UpdateAfter(typeof(BehaviourTreeSystem))]
public partial class UnitCombatSystem : SystemBase
{
    private EntityQuery combatQuery;

    protected override void OnCreate()
    {
        combatQuery = GetEntityQuery(
            ComponentType.ReadWrite<Health>(),
            ComponentType.ReadOnly<SideComponent>(),
            ComponentType.ReadOnly<AttackDamage>(),
            ComponentType.ReadOnly<AttackRange>(),
            ComponentType.ReadWrite<AttackCooldown>(),
            ComponentType.ReadOnly<CombatTarget>(),
            ComponentType.ReadOnly<CombatIntentComponent>(),
            ComponentType.ReadOnly<UnitControlState>(),
            ComponentType.ReadOnly<LocalTransform>(),
            ComponentType.ReadWrite<AttackFlash>(),
            ComponentType.ReadOnly<FormationStatModifiers>()
        );
    }

    protected override void OnUpdate()
    {
        float deltaTime = SystemAPI.Time.DeltaTime;

        using NativeArray<Entity> attackers = combatQuery.ToEntityArray(Allocator.Temp);

        foreach (Entity attacker in attackers)
        {
            Health attackerHealth =
                EntityManager.GetComponentData<Health>(attacker);

            if (attackerHealth.value_ <= 0f)
            {
                continue;
            }

            UnitControlState controlState =
                EntityManager.GetComponentData<UnitControlState>(attacker);

            if (controlState.value_ != UnitControlMode.Squad)
            {
                continue;
            }

            CombatIntentComponent intent =
                EntityManager.GetComponentData<CombatIntentComponent>(attacker);

            if (intent.value_ != CombatIntent.Attack)
            {
                continue;
            }

            CombatTarget combatTarget =
                EntityManager.GetComponentData<CombatTarget>(attacker);

            Entity target = combatTarget.value_;

            if (target == Entity.Null ||
                !EntityManager.Exists(target) ||
                !EntityManager.HasComponent<Health>(target) ||
                !EntityManager.HasComponent<SideComponent>(target) ||
                !EntityManager.HasComponent<LocalTransform>(target))
            {
                continue;
            }

            Health targetHealth =
                EntityManager.GetComponentData<Health>(target);

            if (targetHealth.value_ <= 0f)
            {
                continue;
            }

            SideComponent attackerSide =
                EntityManager.GetComponentData<SideComponent>(attacker);

            SideComponent targetSide =
                EntityManager.GetComponentData<SideComponent>(target);

            if (attackerSide.value_ == targetSide.value_)
            {
                continue;
            }

            // Verify the target is still within attack range.
            LocalTransform attackerTransform =
                EntityManager.GetComponentData<LocalTransform>(attacker);

            LocalTransform targetTransform =
                EntityManager.GetComponentData<LocalTransform>(target);

            float3 direction =
                targetTransform.Position - attackerTransform.Position;

            direction.y = 0f;

            float distanceSq = math.lengthsq(direction);

            AttackRange range =
                EntityManager.GetComponentData<AttackRange>(attacker);

            if (distanceSq > range.value_ * range.value_)
            {
                continue;
            }

            // Update attack cooldown.
            AttackCooldown cooldown =
                EntityManager.GetComponentData<AttackCooldown>(attacker);

            cooldown.timer_ = math.max(
                0f,
                cooldown.timer_ - deltaTime);

            if (cooldown.timer_ > 0f)
            {
                EntityManager.SetComponentData(attacker, cooldown);
                continue;
            }

            // Apply damage.
            FormationStatModifiers attackerModifiers = EntityManager.GetComponentData<FormationStatModifiers>(attacker);
            FormationStatModifiers targetModifiers = EntityManager.GetComponentData<FormationStatModifiers>(target);

            AttackDamage damage = EntityManager.GetComponentData<AttackDamage>(attacker);

            // Apply attacker's damage bonus
            float modifiedDamage = damage.value_ * attackerModifiers.damageMultiplier_;

            // Apply target's defensive bonus
            modifiedDamage /= math.max(0.01f, targetModifiers.defenseMultiplier_);

            targetHealth.value_ = math.max(0f, targetHealth.value_ - modifiedDamage);

            EntityManager.SetComponentData(target, targetHealth);

            AttackFlash attackFlash = EntityManager.GetComponentData<AttackFlash>(attacker);

            attackFlash.remaining_ = attackFlash.duration_;

            EntityManager.SetComponentData(attacker, attackFlash);

            // Reset cooldown. Clamp to avoid zero-duration attacks.
            float modifiedCooldown = cooldown.duration_ / attackerModifiers.attackSpeedMultiplier_;

            cooldown.timer_ = math.max(0.1f, modifiedCooldown);

            EntityManager.SetComponentData(attacker, cooldown);
        }
    }
}
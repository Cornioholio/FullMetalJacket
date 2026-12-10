using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;


[UpdateAfter(typeof(FormationLayoutSystem))]
//[UpdateBefore(typeof(UnitCombatSystem))]
public partial class BehaviourTreeSystem : SystemBase
{
    private EntityQuery behaviourQuery;
    private EntityQuery availableUnitsQuery;

    private BehaviourNode rootNode_;

    protected override void OnCreate()
    {
        behaviourQuery = GetEntityQuery(
            ComponentType.ReadWrite<Health>(),
            ComponentType.ReadOnly<SideComponent>(),
            ComponentType.ReadOnly<AttackRange>(),
            ComponentType.ReadWrite<CombatTarget>(),
            ComponentType.ReadWrite<CombatIntentComponent>(),
            ComponentType.ReadOnly<UnitControlState>(),
            ComponentType.ReadWrite<Destination>(),
            ComponentType.ReadOnly<LocalTransform>(),
            ComponentType.ReadOnly<DetectionRange>()
        );

        availableUnitsQuery = GetEntityQuery(
            ComponentType.ReadOnly<Health>(),
            ComponentType.ReadOnly<SideComponent>(),
            ComponentType.ReadOnly<LocalTransform>()
        );

        rootNode_ = new SelectorNode(
            // Priority 1. handle the dead
            new SequenceNode(
                new ConditionNode(IsDead),
                new ActionNode(StopDeadUnit)),
            // Priority 2. combat behaviour
            new SequenceNode(
                new ConditionNode(IsAlive),
                new ActionNode(AcquireTarget),
                new ActionNode(EngageTarget))
            );
    }

    protected override void OnUpdate()
    {
        using NativeArray<Entity> units = behaviourQuery.ToEntityArray(Allocator.Temp);
        using NativeArray<Entity> availableUnits = availableUnitsQuery.ToEntityArray(Allocator.Temp);

        BehaviourTreeContext context = new BehaviourTreeContext
        {
            entityManager = EntityManager,
            availableUnits = availableUnits
        };

        foreach (Entity unit in units) 
        {
            UnitControlState controlState = EntityManager.GetComponentData<UnitControlState>(unit);

            // Individual player controller units do not run their BT
            if (controlState.value_ != UnitControlMode.Squad) 
            {
                continue;
            }

            context.entity = unit;

            rootNode_.Evaluate(context);
        }
    }

    // CONDITIONS

    private bool IsDead(BehaviourTreeContext context) 
    {
        Health health = context.entityManager.GetComponentData<Health>(context.entity);

        return health.value_ <= 0f;
    }
    private bool IsAlive(BehaviourTreeContext context) 
    {
        return !IsDead(context);
    }

    // ACTIONS
    private BehaviourStatus StopDeadUnit(BehaviourTreeContext context) 
    {
        EntityManager manager = context.entityManager;
        Entity unit = context.entity;

        CombatTarget target = manager.GetComponentData<CombatTarget>(unit);
        CombatIntentComponent intent = manager.GetComponentData<CombatIntentComponent>(unit);
        LocalTransform transform = manager.GetComponentData<LocalTransform>(unit);

        manager.SetComponentData(unit, new Destination
        {
            value_ = transform.Position
        });

        bool wasEngaged = target.value_ != Entity.Null || intent.value_ != CombatIntent.None;

        target.value_ = Entity.Null;
        intent.value_ = CombatIntent.None;  

        manager.SetComponentData(unit, target);
        manager.SetComponentData(unit, intent);

        if (wasEngaged)
        {
            RequestFormationRebuild(manager, unit);
        }

        return BehaviourStatus.Success;
    }
    private BehaviourStatus AcquireTarget(BehaviourTreeContext context) 
    {
        EntityManager manager = context.entityManager;
        Entity unit = context.entity;

        SideComponent ownSide = manager.GetComponentData<SideComponent>(unit);
           
        LocalTransform ownTransform = manager.GetComponentData<LocalTransform>(unit);

        CombatTarget currentTarget = manager.GetComponentData<CombatTarget>(unit);

        CombatIntentComponent intent = manager.GetComponentData<CombatIntentComponent>(unit);

        // Keep the existing target if it is still valid 
        if (IsValidEnemy(manager, unit, currentTarget.value_)) 
        {
            return BehaviourStatus.Success;
        }

        Entity closestEnemy = Entity.Null;
        float closestDistanceSq = float.MaxValue;

        // Search all available units.
        for (int i = 0; i < context.availableUnits.Length; i++) 
        {
            Entity candidate = context.availableUnits[i];

            if (candidate == unit) 
            {
                continue;
            }

            SideComponent candidateSide = manager.GetComponentData<SideComponent>(candidate);

            // Only consider opposing sides
            if (candidateSide.value_ == ownSide.value_) 
            {
                continue;
            }

            Health candidateHealth = manager.GetComponentData<Health>(candidate);

            if (candidateHealth.value_ <= 0f) 
            {
                continue;
            }

            LocalTransform candidateTransform = manager.GetComponentData<LocalTransform>(candidate);
            float3 direction = candidateTransform.Position - ownTransform.Position;

            direction.y = 0f;

            float distanceSq = math.lengthsq(direction);

            DetectionRange detectionRange = manager.GetComponentData<DetectionRange>(unit);
            float detectionRangeSq = detectionRange.value_ * detectionRange.value_;
            
            if (distanceSq > detectionRangeSq) 
            {
                continue;
            }
            if (distanceSq < closestDistanceSq)
            {
                closestDistanceSq = distanceSq;
                closestEnemy = candidate;
            }
        }

        if (closestEnemy == Entity.Null) 
        {
            bool wasEngaged = currentTarget.value_ != Entity.Null || intent.value_ != CombatIntent.None;

            currentTarget.value_ = Entity.Null;
            intent.value_ = CombatIntent.None;

            manager.SetComponentData(unit, currentTarget);
            manager.SetComponentData(unit, intent);

            if (wasEngaged) 
            {
                RequestFormationRebuild(manager, unit);
            }

            return BehaviourStatus.Failure;
        }
        // Store new target
        currentTarget.value_ = closestEnemy;

        manager.SetComponentData(unit, currentTarget);

        return BehaviourStatus.Success;
    }

    private BehaviourStatus EngageTarget(BehaviourTreeContext context) 
    {
        EntityManager manager = context.entityManager;
        Entity unit = context.entity;

        CombatTarget combatTarget = manager.GetComponentData<CombatTarget>(unit);

        if (!IsValidEnemy(manager, unit, combatTarget.value_)) 
        {
            return BehaviourStatus.Failure;
        }

        Entity target = combatTarget.value_;

        LocalTransform ownTransform = manager.GetComponentData<LocalTransform>(unit);

        LocalTransform targetTransform = manager.GetComponentData<LocalTransform>(target);

        AttackRange attackRange = manager.GetComponentData<AttackRange>(unit);

        float3 direction = targetTransform.Position - ownTransform.Position;

        direction.y = 0f;

        float distanceSq = math.lengthsq(direction);
        float rangeSq = attackRange.value_ * attackRange.value_;

        CombatIntentComponent intent = manager.GetComponentData<CombatIntentComponent>(unit);
        Destination destination = manager.GetComponentData<Destination>(unit);

        if (distanceSq <= rangeSq) 
        {
            // Within range, request and attack
            intent.value_ = CombatIntent.Attack;

            // Stop approaching enemy.
            destination.value_ = ownTransform.Position;
        } else 
        {
            // Outside range: approach enemy
            intent.value_ = CombatIntent.Approach;

            destination.value_ = new float3(
                targetTransform.Position.x,
                ownTransform.Position.y,
                targetTransform.Position.z);
        }

        manager.SetComponentData(unit, intent);
        manager.SetComponentData(unit, destination);

        return BehaviourStatus.Success;
    }

    // VALIDATION

    private bool IsValidEnemy(EntityManager manager, Entity attacker, Entity target) 
    {
        if (target == Entity.Null ||
            target == attacker ||
            !manager.Exists(target)) 
        {
            return false;
        }

        if (!manager.HasComponent<Health>(target) || 
            !manager.HasComponent<SideComponent>(target)) 
        {
            return false;
        }

        Health targetHealth = manager.GetComponentData<Health>(target);

        if (targetHealth.value_ <= 0f)
        {
            return false;
        }

        SideComponent attackerSide = manager.GetComponentData<SideComponent>(attacker);
        SideComponent targetSide = manager.GetComponentData<SideComponent>(target);

        return attackerSide.value_ != targetSide.value_;
    }

    // FORMATION

    private void RequestFormationRebuild(EntityManager manager, Entity unit) 
    {
        if (!manager.HasComponent<FormationMembership>(unit)) 
        {
            return;
        }

        FormationMembership membership = manager.GetComponentData<FormationMembership>(unit);

        Entity squad = membership.value_;

        if (squad == Entity.Null ||
            !manager.Exists(squad) ||
            !manager.HasComponent<FormationSettings>(squad)) 
        {
            return;
        }

        FormationSettings settings = manager.GetComponentData<FormationSettings>(squad);

        settings.dirty_ = true;

        manager.SetComponentData(squad, settings);
    }
}

using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEditor;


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
            ComponentType.ReadOnly<DetectionRange>(),
            ComponentType.ReadWrite<FleeingState>()
        );

        availableUnitsQuery = GetEntityQuery(
            ComponentType.ReadOnly<Health>(),
            ComponentType.ReadOnly<SideComponent>(),
            ComponentType.ReadOnly<LocalTransform>(),
            ComponentType.ReadOnly<CombatTarget>()
        );

        rootNode_ = new SelectorNode(
            // Priority 1. handle the dead
            new SequenceNode(
                new ConditionNode(IsDead),
                new ActionNode(StopDeadUnit)),
            // Priority 2. Enemy units below 25%
            new SequenceNode(
                new ConditionNode(IsEnemy),
                new ConditionNode(IsLowHealth),
                new ActionNode(StartFleeing),
                new ActionNode(FleeFromEnemies)),
            // Priority 3. Units already fleeing
            new SequenceNode(
                new ConditionNode(IsFleeing),
                new ActionNode(FleeFromEnemies)),
            // Priority 4. Normal combat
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
    private bool IsEnemy(BehaviourTreeContext context)
    {
        SideComponent side = context.entityManager.GetComponentData<SideComponent>(context.entity);

        return side.value_ == UnitSide.Enemy;
    }

    private bool IsLowHealth(BehaviourTreeContext context)
    {
        EntityManager manager = context.entityManager;

        Health health = context.entityManager.GetComponentData<Health>(context.entity);

        FleeingState fleeing = manager.GetComponentData<FleeingState>(context.entity);

        if (fleeing.value_ || fleeing.decisionMade_) 
        {
            return false;
        }
        if (health.maxValue_ <= 0f)
        {
            return false;
        }

        float aggression = GetAggression(manager, context.entity);
        float carefulness = GetCarefulness(manager, context.entity);

        float fleeThreshold = 0.25f - (aggression * 0.15f) + (carefulness * 0.1f);
        UnityEngine.Debug.Log($"Health: {health.value_}/{health.maxValue_}, " +
          $"Threshold: {fleeThreshold}, " +
          $"Aggression: {aggression}, " +
          $"Carefulness: {carefulness}");
        return health.value_ <= health.maxValue_ * fleeThreshold;
    }
    private float GetCarefulness(EntityManager manager, Entity unit)
    {
        if (!manager.HasComponent<FormationMembership>(unit))
        {
            return 0f;
        }

        FormationMembership membership = manager.GetComponentData<FormationMembership>(unit);

        Entity squad = membership.value_;

        if (squad == Entity.Null ||
            !manager.Exists(squad) ||
            !manager.HasComponent<AIPersonality>(squad))
        {
            return 0f;
        }

        AIPersonality personality = manager.GetComponentData<AIPersonality>(squad);

        return math.saturate(personality.carefulness_);
    }
    private float GetAggression(EntityManager manager, Entity unit) 
    {
        if (!manager.HasComponent<FormationMembership>(unit)) 
        {
            return 0f;
        }

        FormationMembership membership = manager.GetComponentData<FormationMembership>(unit);

        Entity squad = membership.value_;

        if (squad == Entity.Null ||
            !manager.Exists(squad) ||
            !manager.HasComponent<AIPersonality>(squad)) 
        {
            return 0f;
        }

        AIPersonality personality = manager.GetComponentData<AIPersonality>(squad);

        return math.saturate(personality.aggression_);
    }
    private bool IsFleeing(BehaviourTreeContext context)
    {
        FleeingState fleeing = context.entityManager.GetComponentData<FleeingState>(context.entity);

        return fleeing.value_;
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
    private BehaviourStatus StartFleeing(BehaviourTreeContext context)
    {
        EntityManager manager = context.entityManager;
        Entity unit = context.entity;

        FleeingState fleeing = manager.GetComponentData<FleeingState>(unit);

        float aggression = GetAggression(manager, unit);
        float carefulness = GetCarefulness(manager, unit);

        // calculate probability of fleeing
        float fleeChance = math.saturate(0.5f + (carefulness * 0.25f) - (aggression * 0.25f));

        // only make decision once
        fleeing.decisionMade_ = true;

        if (UnityEngine.Random.value < fleeChance) 
        {
            fleeing.value_ = true;
            manager.SetComponentData(unit, fleeing);

            return BehaviourStatus.Success;
        }

        manager.SetComponentData(unit, fleeing);

        return BehaviourStatus.Failure;
    }

    private BehaviourStatus FleeFromEnemies(BehaviourTreeContext context)
    {
        EntityManager manager = context.entityManager;
        Entity unit = context.entity;

        LocalTransform ownTransform = manager.GetComponentData<LocalTransform>(unit);
        SideComponent ownSide = manager.GetComponentData<SideComponent>(unit);

        float3 fleeDireciton = float3.zero;

        Entity nearestEnemy = Entity.Null;
        float nearestDistanceSq = float.MaxValue;

        // Find nearest liing enemy
        for (int i = 0; i < context.availableUnits.Length; i++)
        {
            Entity candidate = context.availableUnits[i];

            if (candidate == Entity.Null)
            {
                continue;
            }

            SideComponent candidateSide = manager.GetComponentData<SideComponent>(candidate);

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

            float3 direction = ownTransform.Position - candidateTransform.Position;

            direction.y = 0f;

            float distanceSq = math.lengthsq(direction);

            if (distanceSq < nearestDistanceSq)
            {
                nearestDistanceSq = distanceSq;
                nearestEnemy = candidate;
            }
        }

        if (nearestEnemy != Entity.Null)
        {
            LocalTransform enemyTransform = manager.GetComponentData<LocalTransform>(nearestEnemy);

            fleeDireciton = ownTransform.Position - enemyTransform.Position;

            fleeDireciton.y = 0f;

            if (math.lengthsq(fleeDireciton) > 0.0001f)
            {
                fleeDireciton = math.normalize(fleeDireciton);
            }
        } else
        {
            // No living enemies remain
            // COntinue moving in the units current forward direction

            fleeDireciton = -math.rotate(ownTransform.Rotation, new float3(0f, 0f, 1f));
        }

        if (math.lengthsq(fleeDireciton) <= 0.0001f) 
        {
            fleeDireciton = new float3(0f, 0f, -1f);
        }

        fleeDireciton = math.normalize(fleeDireciton);

        DetectionRange detection = manager.GetComponentData<DetectionRange>(unit);

        float retreatDistance = math.max(detection.value_, 10f);

        float3 retreatDestination = ownTransform.Position + fleeDireciton * retreatDistance;

        retreatDestination.y = ownTransform.Position.y;

        CombatTarget target = manager.GetComponentData<CombatTarget>(unit);

        CombatIntentComponent intent = manager.GetComponentData<CombatIntentComponent>(unit);

        target.value_ = Entity.Null;
        intent.value_ = CombatIntent.Flee;

        manager.SetComponentData(unit, target);
        manager.SetComponentData(unit, intent);

        manager.SetComponentData(unit, new Destination
        {
            value_ = retreatDestination
        });

        return BehaviourStatus.Running;
    }

    private BehaviourStatus AcquireTarget(BehaviourTreeContext context) 
    {
        EntityManager manager = context.entityManager;
        Entity unit = context.entity;

        SideComponent side = manager.GetComponentData<SideComponent>(unit);
        LocalTransform transform = manager.GetComponentData<LocalTransform>(unit);
        CombatTarget currentTarget = manager.GetComponentData<CombatTarget>(unit);
        CombatIntentComponent intent = manager.GetComponentData<CombatIntentComponent>(unit);
        DetectionRange detectionRange = manager.GetComponentData<DetectionRange>(unit);

        float detectionRangeSq = detectionRange.value_ * detectionRange.value_;

        float opportunism = GetOpportunism(manager, unit);
        
        // Keep the existing target if it is still valid 
        if (IsValidEnemy(manager, unit, currentTarget.value_)) 
        {
            int currentAttackers = CountFriendlyAttackers(manager, context.availableUnits, unit, currentTarget.value_);

            if (currentAttackers == 0)
            { 
                return BehaviourStatus.Success; 
            }
        }
        

        // Track both nearest unclaimed enemy and nearest enemy overall
        Entity bestTarget = Entity.Null;
        Entity fallbackTarget = Entity.Null;

        float bestScore = float.MaxValue;
        float fallbackScore = float.MaxValue;

        for (int i = 0; i < context.availableUnits.Length; i++) 
        {
            Entity candidate = context.availableUnits[i];

            if (!IsValidEnemy(manager, unit, candidate)) 
            {
                continue;
            }

            LocalTransform candidateTransform = manager.GetComponentData<LocalTransform>(candidate);

            float distanceSq = math.distancesq(transform.Position, candidateTransform.Position);

            // Ignore enemies outside detection range
            if (distanceSq > detectionRangeSq)
            {
                continue;
            }

            Health candidateHealth = manager.GetComponentData<Health>(candidate);

            float distanceScore = 0f;

            // Normalise distance and health into 0 - 1 range
            if (detectionRangeSq > 0f) 
            {
                distanceScore = math.saturate(distanceSq / detectionRangeSq);
            }

            float healthScore = 1f;
            if (candidateHealth.maxValue_ > 0f) 
            {
                healthScore = math.saturate(candidateHealth.value_ / candidateHealth.maxValue_);
            }

            // Low opportunism favours nearby enemies, high favours weakened
            float targetScore = math.lerp(distanceScore, healthScore, opportunism);

            if (targetScore < fallbackScore)
            {
                fallbackScore = targetScore;
                fallbackTarget = candidate;
            }

            // Prefer enemies not already targeted by friendly unit
            int attackers = CountFriendlyAttackers(manager, context.availableUnits, unit, candidate);

            if (attackers == 0 && targetScore < bestScore) 
            {
                bestScore = targetScore;
                bestTarget = candidate;
            }
        }

        // Use an unclaimed enemy if possible
        // If all are targeted share nearest
        Entity selectedTarget = bestTarget != Entity.Null ? bestTarget : fallbackTarget;

        if (selectedTarget != Entity.Null) 
        {
            currentTarget.value_ = selectedTarget;
            manager.SetComponentData(unit, currentTarget);

            return BehaviourStatus.Success;
        }
       
        // No targets found
        bool wasEngaged = currentTarget.value_ != Entity.Null || intent.value_ != CombatIntent.None;

        currentTarget.value_ = Entity.Null;
        intent.value_ = CombatIntent.None;
        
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
            // Enter attack mode, only stop when entering attack range
            if (intent.value_ != CombatIntent.Attack)
            {
                destination.value_ = ownTransform.Position;
            }

            intent.value_ = CombatIntent.Attack;

        }
        else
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
    private float GetOpportunism(EntityManager manager, Entity unit) 
    {
        // If the unit has not been assigned
        if (!manager.HasComponent<FormationMembership>(unit)) 
        {
            return 0f;
        }

        FormationMembership membership = manager.GetComponentData<FormationMembership>(unit);

        Entity squad = membership.value_;

        // Safely handle mssing squad for personality data
        if (squad == Entity.Null ||
            !manager.Exists(squad) ||
            !manager.HasComponent<AIPersonality>(squad)) 
        {
            return 0f;
        }

        AIPersonality personality = manager.GetComponentData<AIPersonality>(squad);

        return math.saturate(personality.opportunism_);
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
    private int CountFriendlyAttackers(EntityManager manager, NativeArray<Entity> availableUnits, Entity unit, Entity candidate) 
    {
        SideComponent ownSide = manager.GetComponentData<SideComponent>(unit);
        int count = 0;

        for (int i = 0; i < availableUnits.Length; i++) 
        {
            Entity other = availableUnits[i];

            // Dont count unit itself
            if (other == unit) 
            {
                continue;
            }

            if (!manager.Exists(other)) 
            {
                continue;
            }

            Health otherhealth = manager.GetComponentData<Health>(other);

            // Ignore the dead
            if (otherhealth.value_ <= 0f) 
            {
                continue;
            }

            SideComponent otherSide = manager.GetComponentData<SideComponent>(other);

            // Only count units on same side
            if (otherSide.value_ != ownSide.value_) 
            {
                continue;
            }

            CombatTarget otherTarget = manager.GetComponentData<CombatTarget>(other);

            if (otherTarget.value_ == candidate) 
            {
                count++;
            }

        }

        return count;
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

using System.Diagnostics;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using Unity.VisualScripting;
using UnityEngine;

[UpdateBefore(typeof(FormationChangeSystem))]
public partial struct EnemyCounterFormaitonSystem : ISystem 
{
    private EntityQuery squadQuery;

    public void OnCreate(ref SystemState state) 
    {
        squadQuery = state.GetEntityQuery(
            ComponentType.ReadWrite<SquadFormation>(),
            ComponentType.ReadWrite<FormationSettings>(),
            ComponentType.ReadWrite<CounterFormationInitialized>(),
            ComponentType.ReadOnly<SquadMember>(),
            ComponentType.ReadOnly<AIPersonality>(),
            ComponentType.ReadWrite<FormationSwitchCooldown>());
    }

    public void OnUpdate(ref SystemState state) 
    {
        EntityManager manager = state.EntityManager;
        float deltaTime = SystemAPI.Time.DeltaTime;

        using var squads = squadQuery.ToEntityArray(Unity.Collections.Allocator.Temp);

        foreach (Entity enemySquad in squads) 
        {
            CounterFormationInitialized initialized = manager.GetComponentData<CounterFormationInitialized>(enemySquad);

            FormationSwitchCooldown cooldown = manager.GetComponentData<FormationSwitchCooldown>(enemySquad);
            AIPersonality personality = manager.GetComponentData<AIPersonality>(enemySquad);

            if (cooldown.timer_ > 0f) 
            {
                cooldown.timer_ = math.max(0f, cooldown.timer_ - deltaTime);

                manager.SetComponentData(enemySquad, cooldown);

                continue;
            }

            DynamicBuffer<SquadMember> enemyMembers = manager.GetBuffer<SquadMember>(enemySquad);

            if (!TryGetSquadSide(manager, enemyMembers, out UnitSide enemySide)) 
            {
                continue;
            }

            // Only proess enemy squads
            if (enemySide != UnitSide.Enemy) 
            {
                continue;
            }

            if (!TryGetSquadCentre(manager, enemyMembers, out float3 enemyCentre)) 
            {
                continue;
            }

            Entity closestPlayerSquad = Entity.Null;
            float closestDistanceSq = float.MaxValue;

            foreach (Entity candidateSquad in squads) 
            {
                if (candidateSquad == enemySquad) 
                {
                    continue;
                }

                DynamicBuffer<SquadMember> candidateMembers = manager.GetBuffer<SquadMember>(candidateSquad);

                if (!TryGetSquadSide(manager, candidateMembers, out UnitSide candidateSide)) 
                {
                    continue;
                }

                if (candidateSide != UnitSide.Player) 
                {
                    continue;
                }

                if (!TryGetSquadCentre(manager, candidateMembers, out float3 candidateCentre)) 
                {
                    continue;
                }

                float distanceSq = math.distancesq(enemyCentre, candidateCentre);

                if (distanceSq >= closestDistanceSq) 
                {
                    continue;
                }
                closestDistanceSq = distanceSq;
                closestPlayerSquad = candidateSquad;
            }

            if (closestPlayerSquad == Entity.Null ||
                !manager.Exists(closestPlayerSquad) ||
                !manager.HasComponent<SquadFormation>(closestPlayerSquad)) 
            {
                continue; 

            }
            SquadFormation playerFormation = manager.GetComponentData<SquadFormation>(closestPlayerSquad);

            if (initialized.value_ && initialized.lastPlayerFormation_ == playerFormation.type_)
            {
                continue;
            }
            uint seed = math.hash(new uint2((uint)enemySquad.Index, (uint)(SystemAPI.Time.ElapsedTime * 1000.0)));

            if (seed == 0) 
            {
                seed = 1;
            }

            Unity.Mathematics.Random random = new Unity.Mathematics.Random(seed);

            // record that the player formation has been considered
            initialized.value_ = true;
            initialized.lastPlayerFormation_ = playerFormation.type_;

            manager.SetComponentData(enemySquad, initialized);

            // Start cooldown before processing
            cooldown.timer_ = cooldown.duration_;

            manager.SetComponentData(enemySquad, cooldown);
                      
            SquadFormation enemyFormation = manager.GetComponentData<SquadFormation>(enemySquad);

            SquadFormationType previousFormation = enemyFormation.type_;

            SquadFormationType counterType = GetCounterFormation(playerFormation.type_, enemyFormation.type_, personality.aggression_, personality.carefulness_, ref random);

            if (!TryGetSettings(counterType, out FormationSettings newSettings))
            {
                continue;
            }

            enemyFormation.type_ = counterType;

            manager.SetComponentData(enemySquad, enemyFormation);
            manager.SetComponentData(enemySquad, newSettings);

            if (previousFormation == counterType) 
            {
                UnityEngine.Debug.Log($"Enemy maintained {counterType}." +
                    $"Player formation: {playerFormation.type_}");
            } else 
            {
                UnityEngine.Debug.Log($"Enemy squad changed formation to {counterType} " + $" to counter player's {playerFormation.type_}");
   
            }
        }
    }

    private static bool TryGetSquadSide(EntityManager manager, DynamicBuffer<SquadMember> members, out UnitSide side) 
    {
        side = default;

        foreach (SquadMember member in members) 
        {
            Entity unit = member.value_;

            if (!manager.Exists(unit) || 
                !manager.HasComponent<SideComponent>(unit))
            {
                continue;
            }

            side = manager.GetComponentData<SideComponent>(unit).value_;

            return true;
        }

        return false;
    }

    private static bool TryGetSquadCentre(EntityManager manager, DynamicBuffer<SquadMember> members, out float3 centre) 
    {
        centre = float3.zero;
        int count = 0;

        foreach (SquadMember member in members) 
        {
            Entity unit = member.value_;

            if (!manager.Exists(unit) ||
                !manager.HasComponent<LocalTransform>(unit)) 
            {
                continue;
            }

            if (manager.HasComponent<Health>(unit) &&
                manager.GetComponentData<Health>(unit).value_ <= 0f) 
            {
                continue;
            }

            centre += manager.GetComponentData<LocalTransform>(unit).Position;

            count++;
        }

        if (count == 0) 
        {
            return false;
        }

        centre /= count;

        return true;
    }

    private static SquadFormationType GetCounterFormation(SquadFormationType playerType, SquadFormationType currentFormation, float aggression, float carefulness, ref Unity.Mathematics.Random random) 
    {
        float cautiousChance = carefulness * (1f - aggression);
        switch (playerType) 
        {
            case SquadFormationType.Offensive:
                // Careful squads favour diggin in, less careful squads use defence
                if (random.NextFloat() < carefulness) 
                {
                    return SquadFormationType.DigIn;
                }
                return SquadFormationType.Defensive;
            case SquadFormationType.Defensive:
                // Cautious squads are more likely to maintain their current formation
                // Aggrssive squads favour switching to offence
                if (random.NextFloat() < cautiousChance) 
                {
                    return currentFormation;
                }
                return SquadFormationType.Offensive;
            case SquadFormationType.CQB:

                if (random.NextFloat() < cautiousChance) 
                {
                    return SquadFormationType.Defensive;
                }

                return SquadFormationType.Offensive;
            case SquadFormationType.DigIn:
                // Aggressive squads respond with offence instead of CQB sometimes
                if (random.NextFloat() < aggression) 
                {
                    return SquadFormationType.Offensive;
                }
                return SquadFormationType.CQB;
            default:
                return SquadFormationType.Defensive;
        }
    }

    private static bool TryGetSettings(SquadFormationType type, out FormationSettings settings) 
    {
        settings = default;

        switch (type)
        {
            case SquadFormationType.Offensive:
                settings = new FormationSettings
                {
                    layoutType_ = SquadFormationLayoutType.Wedge,
                    spacing_ = 2.5f,
                    depthSpacing_ = 2.5f,
                    columns_ = 2,
                    dirty_ = true
                };
                return true;
            case SquadFormationType.Defensive:
                settings = new FormationSettings
                {
                    layoutType_ = SquadFormationLayoutType.Grid,
                    spacing_ = 2.0f,
                    depthSpacing_ = 2.0f,
                    columns_ = 4,
                    dirty_ = true
                };
                return true;
            case SquadFormationType.CQB:
                settings = new FormationSettings
                {
                    layoutType_ = SquadFormationLayoutType.Grid,
                    spacing_ = 1.0f,
                    depthSpacing_ = 1.5f,
                    columns_ = 2,
                    dirty_ = true
                };
                return true;
            case SquadFormationType.DigIn:
                settings = new FormationSettings
                {
                    layoutType_ = SquadFormationLayoutType.Grid,
                    spacing_ = 3.0f,
                    depthSpacing_ = 3.0f,
                    columns_ = 4,
                    dirty_ = true
                };
                return true;
            default:
                return false;
        }
    }
}
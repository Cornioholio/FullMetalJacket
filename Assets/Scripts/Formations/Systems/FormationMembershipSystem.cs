using UnityEngine;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

[BurstCompile]
public partial class FormationMembershipSystem : SystemBase 
{
    [BurstCompile]
    protected override void OnUpdate()
    {
        // Find soldiers that have requested squad assignment.
        EntityQuery requestQuery = GetEntityQuery(ComponentType.ReadOnly<FormationAssignmentRequest>(), ComponentType.ReadOnly<FormationMembership>());
        using NativeArray<Entity> units = requestQuery.ToEntityArray(Allocator.Temp);

        foreach (Entity unit in units) 
        {
            Debug.Log($"Processing squad assignment for {unit}");
            FormationAssignmentRequest request = EntityManager.GetComponentData<FormationAssignmentRequest>(unit);
            FormationMembership membership = EntityManager.GetComponentData<FormationMembership>(unit);

            Entity newSquad = request.value_;
            if (EntityManager.Exists(newSquad) &&
    EntityManager.HasComponent<AIPersonality>(newSquad))
            {
                AIPersonality personality =
                    EntityManager.GetComponentData<AIPersonality>(newSquad);

                Debug.Log(
                    $"ASSIGNING SQUAD {newSquad} | " +
                    $"Opportunism: {personality.opportunism_}");
            }

            Entity oldSquad = membership.value_;

            Debug.Log($"New squad: {newSquad}, old squad: {oldSquad}");
            Debug.Log($"Squad exists: {EntityManager.Exists(newSquad)}");
            Debug.Log($"Has member buffer: {EntityManager.Exists(newSquad) && EntityManager.HasBuffer<SquadMember>(newSquad)}");

            // Validate destination squad
            if (newSquad == Entity.Null ||
                !EntityManager.Exists(newSquad) ||
                !EntityManager.HasBuffer<SquadMember>(newSquad)) 
            {
                EntityManager.RemoveComponent<FormationAssignmentRequest>(unit);
                continue;
            }
            // Side validation
            if (!EntityManager.HasComponent<SideComponent>(newSquad) ||
                !EntityManager.HasComponent<SideComponent>(unit)) 
            {
                EntityManager.RemoveComponent<FormationAssignmentRequest>(unit);
                continue;
            }

            // Remove the unit from old squad
            if (oldSquad != Entity.Null &&
                EntityManager.Exists(oldSquad) &&
                EntityManager.HasBuffer<SquadMember>(oldSquad))
            {
                DynamicBuffer<SquadMember> oldMembers = EntityManager.GetBuffer<SquadMember>(oldSquad);

                for (int i = oldMembers.Length - 1; i >= 0; i--)
                {
                    if (oldMembers[i].value_ == unit) 
                    {
                        oldMembers.RemoveAt(i);
                    }
                }
            }

            // Add unit to the new squad
            DynamicBuffer<SquadMember> newMembers = EntityManager.GetBuffer<SquadMember>(newSquad);

            Debug.Log($"New squad buffer length before assignment: {newMembers.Length}");

            bool alreadyMember = false;

            for (int i = 0; i < newMembers.Length; i++)
            {
                if (newMembers[i].value_ == unit) 
                {
                    alreadyMember = true;
                    break;
                }
            }

            if (!alreadyMember) 
            {
                newMembers.Add(new SquadMember
                {
                    value_ = unit
                });
            }

            membership.value_ = newSquad;

            EntityManager.SetComponentData(unit, membership);

            // Initialise formation offset if it doesnt already exist on unit
            if (!EntityManager.HasComponent<FormationOffset>(unit)) 
            {
                EntityManager.AddComponentData(unit, new FormationOffset
                {
                    value_ = float3.zero
                });
            }

            // Copy side
            SideComponent squadSide = EntityManager.GetComponentData<SideComponent>(newSquad);
            EntityManager.SetComponentData(unit, squadSide);

            EntityManager.RemoveComponent<FormationAssignmentRequest>(unit);
        }

    }
}
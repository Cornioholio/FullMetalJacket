using UnityEngine;
using Unity.Entities;
using Unity.Collections;
using Unity.Mathematics;

public class SquadAuthoring : MonoBehaviour
{
    public string squadName = "Alpha Squad";
    public byte teamID = 0;

    // Initially player but we will change at runtime depending on who made the squad.
    public UnitSide side = UnitSide.Player;

    
    [Header("AI Personality")]
    [Range(0f, 1f)]
    public float aggression = 0.5f;

    [Range(0f, 1f)]
    public float carefulness = 0.5f;

    [Range(0f, 1f)]
    public float opportunism = 0.25f;

    private class Baker : Baker<SquadAuthoring> 
    {
        public override void Bake(SquadAuthoring authoring)
        {
            Entity squadEntity = GetEntity(TransformUsageFlags.None);

            AddComponent(squadEntity, new AIPersonality 
            {
                aggression_ = authoring.aggression,
                carefulness_ = authoring.carefulness,
                opportunism_ = authoring.opportunism,
            });
            AddComponent(squadEntity, new FormationSwitchCooldown 
            {
                timer_ = 0f,
                duration_ = 0f
            });
            AddComponent(squadEntity, new Squad
            {
                name_ = new FixedString64Bytes(authoring.squadName),
                teamID_ = authoring.teamID,
                colour_ = FormationColourUtility.GetColour(authoring.teamID)
            });
            AddComponent(squadEntity, new SquadMovementOrder
            {
                destination_ = float3.zero,
                active_ = false
            });
            AddComponent(squadEntity, new CounterFormationInitialized
            {
                value_ = false
            });
            AddComponent(squadEntity, new SquadFormationChangeRequest
            {
                requestedType_ = SquadFormationType.Defensive,
                pending_ = false,
                rejected_ = false
            });
            AddComponent(squadEntity, new SquadFormation
            {
                type_ = SquadFormationType.Defensive
            });
            AddComponent(squadEntity, new FormationSettings
            {
                layoutType_ = SquadFormationLayoutType.Grid,
                spacing_ = 2f,
                depthSpacing_ = 2f,
                columns_ = 4,
                dirty_ = true
            });
            AddComponent(squadEntity, new SquadCombatState
            {
                inCombat_ = false
            });
            AddComponent(squadEntity, new SideComponent
            {
                value_ = authoring.side
            });

            AddBuffer<SquadMember>(squadEntity);
        }
    }
}

using Unity.Entities;

[UpdateAfter(typeof(FormationChangeSystem))]
[UpdateAfter(typeof(FormationMembershipSystem))]
public partial struct FormationStatModifierSystem : ISystem 
{
    public void OnCreate(ref SystemState state) 
    {
        
    }

    public void OnUpdate(ref SystemState state) 
    {
        foreach (var (membership, modifiers) in
            SystemAPI.Query<
                RefRO<FormationMembership>,
                RefRW<FormationStatModifiers>>()) 
        {
            Entity squadEntity = membership.ValueRO.value_;

            // Default to neutral modifiers
            FormationStatModifiers newMods = GetDefaultModifiers();

            // Checl unit belongs to valid squad
            if (squadEntity != Entity.Null &&
                SystemAPI.Exists(squadEntity) &&
                SystemAPI.HasComponent<SquadFormation>(squadEntity))
            {
                SquadFormation squadFormation = SystemAPI.GetComponent<SquadFormation>(squadEntity);
                newMods = GetFormationModifiers(squadFormation.type_);
            }
            // Apply appropriate modifiers to the unit
            modifiers.ValueRW = newMods;
        }
    }

    private static FormationStatModifiers GetDefaultModifiers() 
    {
        return new FormationStatModifiers
        {
            damageMultiplier_ = 1.0f,
            attackSpeedMultiplier_ = 1.0f,
            defenseMultiplier_ = 1.0f,
            movementMultiplier_ = 1.0f
        };
    }

    private static FormationStatModifiers GetFormationModifiers(SquadFormationType formation)
    {
        switch (formation) 
        {
            case SquadFormationType.Offensive:
                return new FormationStatModifiers 
                {
                    damageMultiplier_ = 1.2f,
                    attackSpeedMultiplier_ = 1.0f,
                    defenseMultiplier_ = 0.85f,
                    movementMultiplier_ = 1.1f
                };
            case SquadFormationType.Defensive:
                return new FormationStatModifiers 
                {
                    damageMultiplier_ = 0.9f,
                    attackSpeedMultiplier_ = 1.0f,
                    defenseMultiplier_ = 1.25f,
                    movementMultiplier_ = 0.85f
                };
            case SquadFormationType.CQB:
                return new FormationStatModifiers 
                {
                    damageMultiplier_ = 1.15f,
                    attackSpeedMultiplier_ = 1.2f,
                    defenseMultiplier_ = 1.35f,
                    movementMultiplier_ = 0.75f
                };
            case SquadFormationType.DigIn:
                return new FormationStatModifiers 
                {
                    damageMultiplier_ = 1.0f,
                    attackSpeedMultiplier_ = 1.0f,
                    defenseMultiplier_ = 1.35f,
                    movementMultiplier_ = 0.75f
                };
            default:
                return GetDefaultModifiers();
        }
    }

}
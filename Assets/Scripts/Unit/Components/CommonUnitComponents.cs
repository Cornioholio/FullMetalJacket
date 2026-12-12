using Unity.Entities;
using Unity.Mathematics;

public enum UnitControlMode 
{
    Individual,
    Squad
}
public struct UnitControlState : IComponentData 
{
    public UnitControlMode value_;
}

public enum CombatIntent : byte 
{
    None, 
    Approach,
    Attack,
    Flee
}
public struct CombatIntentComponent : IComponentData 
{
    public CombatIntent value_;
}

public struct UnitBaseStats : IComponentData 
{
    public float accuracy_;
    public float defense_;
    public float suppressionResistance_;
}

public struct Health : IComponentData
{
    public float value_;
    public float maxValue_;
}

public struct AttackDamage : IComponentData 
{
    public float value_;
}
public struct AttackRange : IComponentData 
{
    public float value_;
}
public struct AttackCooldown : IComponentData 
{
    public float duration_;
    public float timer_;
}
public struct CombatTarget : IComponentData 
{
    public Entity value_;
}

public struct DetectionRange : IComponentData 
{
    public float value_;
}
public struct FleeDestination : IComponentData 
{
    public float3 value_;
}
public struct FleeingState : IComponentData
{
    public bool value_;
}
// MOVEMENT --------------------------------------------------
public struct MovementSpeed : IComponentData
{
    public float value_;
}
public struct FacingDirection : IComponentData 
{
    public quaternion value_;
}
/// <summary>
/// Holds unit target move destination given by commander.
/// </summary>
public struct Destination : IComponentData 
{
    public float3 value_;
}

/// <summary>
/// Tag component, ownership determines whether or not unit is selected by commander.
/// </summary>
public struct Selected : IComponentData 
{

}

/// <summary>
/// Marker entity lives here, to show assigned or not
/// </summary>
public struct SquadMarker : IComponentData 
{
    public Entity value_;
}
public struct FacingIndicator : IComponentData 
{
    public Entity value_;
}

public enum UnitSide
{
    Player,
    Enemy
}

public struct SideComponent : IComponentData 
{
    public UnitSide value_;
}
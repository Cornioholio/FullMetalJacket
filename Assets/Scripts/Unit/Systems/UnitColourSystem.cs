using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;

public partial class UnitColourSystem : SystemBase 
{
    private static readonly float4 playerColour = new float4(0f, 1f, 0f, 1f);
    private static readonly float4 enemyColour = new float4(01f, 0f, 0f, 1f);

    protected override void OnUpdate()
    {
        foreach (var (side, materialColour) in SystemAPI.Query<RefRO<SideComponent>, RefRW<URPMaterialPropertyBaseColor>>())
        {
            materialColour.ValueRW.Value = side.ValueRO.value_ == UnitSide.Player ? playerColour : enemyColour;
        }
    }
}
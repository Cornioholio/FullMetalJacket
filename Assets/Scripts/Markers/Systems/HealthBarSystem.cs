
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

public partial class HealthBarSystem : SystemBase
{
    protected override void OnUpdate()
    {
        foreach (var (markerOwner, fill, postTransform, marker) in
            SystemAPI.Query<
                RefRO<MarkerOwner>,
                RefRO<HealthBarFill>,
                RefRW<PostTransformMatrix>>()
                .WithEntityAccess())
        {
            if (markerOwner.ValueRO.type_ != MarkerType.HealthBar)
            {
                continue;
            }

            Entity owner = markerOwner.ValueRO.value_;

            if (!EntityManager.Exists(owner) ||
                !EntityManager.HasComponent<Health>(owner))
            {
                continue;
            }

            float health = EntityManager.GetComponentData<Health>(owner).value_;

            float maxHealth = EntityManager.GetComponentData<Health>(owner).maxValue_;

            // Calculate remaining health percentage.
            float healthPercentage = maxHealth > 0f
                ? math.saturate(health / maxHealth)
                : 0f;

            // Start with the original transform.
            float4x4 barTransform = fill.ValueRO.baseTransform_;

            // Scale the local X axis.
            barTransform.c0 *= healthPercentage;

            // Keep the left edge fixed as the bar shrinks.
            float3 offset =
                fill.ValueRO.baseTransform_.c0.xyz *
                ((1f - healthPercentage) * 0.5f);

            barTransform.c3.xyz -= offset;

            postTransform.ValueRW.Value = barTransform;
        }
    }
}

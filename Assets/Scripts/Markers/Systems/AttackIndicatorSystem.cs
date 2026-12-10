using Unity.Entities;
using Unity.Transforms;
using Unity.Mathematics;

public partial class AttackIndicatorSystem : SystemBase 
{
    protected override void OnUpdate()
    {
        float deltaTime = SystemAPI.Time.DeltaTime;

        foreach (var (markerOwner, visual, markerTransform) in
            SystemAPI.Query<
                RefRO<MarkerOwner>,
                RefRO<AttackIndicatorVisual>,
                RefRW<LocalTransform>>())
        {
            Entity owner = markerOwner.ValueRO.value_;

            if (!EntityManager.Exists(owner) ||
                !EntityManager.HasComponent<AttackFlash>(owner)) 
            {
                markerTransform.ValueRW.Scale = 0f;
                continue;
            }

            AttackFlash flash = EntityManager.GetComponentData<AttackFlash>(owner);

            if (flash.remaining_ > 0f) 
            {
                markerTransform.ValueRW.Scale = visual.ValueRO.baseScale_;
                flash.remaining_ = math.max(0f, flash.remaining_ - deltaTime);
            } else 
            {
                markerTransform.ValueRW.Scale = 0f;
            }

            EntityManager.SetComponentData(owner, flash);
        }
    }
}
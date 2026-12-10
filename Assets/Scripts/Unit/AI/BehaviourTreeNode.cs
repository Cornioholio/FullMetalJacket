using System;
using Unity.Collections;
using Unity.Entities;

public enum BehaviourStatus 
{
    Success,
    Failure,
    Running
}

// Information available to every behaviour tree node
public struct BehaviourTreeContext 
{
    public EntityManager entityManager;
    public Entity entity;
    public NativeArray<Entity> availableUnits;
}

// Base class for all behaviour tree nodes
public abstract class BehaviourNode 
{
    public abstract BehaviourStatus Evaluate(BehaviourTreeContext context);
}

// Executes children in order until one fails
public class SequenceNode : BehaviourNode
{
    private readonly BehaviourNode[] children_;

    public SequenceNode(params BehaviourNode[] children) 
    {
        children_ = children;
    }

    public override BehaviourStatus Evaluate(BehaviourTreeContext context)
    {
        foreach (BehaviourNode child in children_) 
        {
            BehaviourStatus result = child.Evaluate(context);

            if (result != BehaviourStatus.Success) 
            {
                return result;
            }
        }

        return BehaviourStatus.Failure;
    }
}

public class SelectorNode : BehaviourNode 
{
    private readonly BehaviourNode[] children_;

    public SelectorNode(params BehaviourNode[] children) 
    {
        children_ = children;
    }

    public override BehaviourStatus Evaluate(BehaviourTreeContext context)
    {
        foreach (BehaviourNode child in children_) 
        {
            BehaviourStatus result = child.Evaluate(context);

            if (result != BehaviourStatus.Failure) 
            {
                return result;
            }
        }

        return BehaviourStatus.Failure;
    }
}

// Evaluates a boolean condition
public class ConditionNode : BehaviourNode 
{
    private readonly Func<BehaviourTreeContext, bool> condition_;

    public ConditionNode(Func<BehaviourTreeContext, bool> condition) 
    {
        condition_ = condition;
    }

    public override BehaviourStatus Evaluate(BehaviourTreeContext context)
    {
        return condition_(context) ? BehaviourStatus.Success : BehaviourStatus.Failure;
    }
}

// Executes an action
public class ActionNode : BehaviourNode
{
    private readonly Func<BehaviourTreeContext, BehaviourStatus> action_;

    public ActionNode(Func<BehaviourTreeContext, BehaviourStatus> action)
    {
        action_ = action;
    }

    public override BehaviourStatus Evaluate(BehaviourTreeContext context)
    {
        return action_(context);
    }
}

using System;
using UnityEngine;

public class StatModifierInstance
{
    public StatModifier template;
    public float startTime;
    public float endTime; // if duration == 0 => endTime = Mathf.Infinity
    public int stacks;

    public StatModifierInstance(StatModifier template, float now)
    {
        this.template = template;
        startTime = now;
        stacks = 1;
        endTime = template.duration <= 0f ? Mathf.Infinity : now + template.duration;
    }

    public float RemainingTime => Mathf.Max(0f, endTime - Time.time);
    public bool IsExpired => Time.time >= endTime;

    public void Refresh(float now)
    {
        if (template.duration > 0f)
            endTime = now + template.duration;
    }

    public void AddStack()
    {
        stacks = Math.Min(template.maxStacks <= 0 ? int.MaxValue : template.maxStacks, stacks + 1);
    }
}

using System.Collections.Generic;
using Liberty.Engine.Scene;

namespace Liberty.Client.Flight;

public class EffectList
{
    public virtual void Delete() => Clear(EffectType.None);

    public readonly List<EffectInstance> Instances = [];

    public void Add(EffectInstance instance) => Instances.Add(instance.Clone());

    public bool Remove(EffectInstance instance)
    {
        foreach (EffectInstance item in Instances)
        {
            if (item.Effect == instance.Effect && item.Sound == instance.Sound && item.Light == instance.Light)
            {
                item.Release();
                instance.Stop();
                return true;
            }
        }
        return false;
    }

    public void Purge()
    {
        for (int instanceIndex = 0; instanceIndex < Instances.Count;)
        {
            EffectInstance instance = Instances[instanceIndex];
            if (!instance.Alive())
            {
                instance.Delete();
                Instances.RemoveAt(instanceIndex);
            }
            else
            {
                instance.Effect?.Show();
                instanceIndex++;
            }
        }
    }

    public void Clear(EffectType effectType)
    {
        foreach (EffectInstance item in Instances)
        {
            if (effectType == EffectType.None || (item.Archetype != null && item.Archetype.EffectType == effectType))
            {
                item.Stop();
            }
        }
        foreach (EffectInstance item in Instances)
        {
            item.Delete();
        }
        Instances.Clear();
    }

    public void Transfer(EngineInstance? rootInstance, ClientGameObject? target)
    {
        for (int instanceIndex = 0; instanceIndex < Instances.Count;)
        {
            EffectInstance instance = Instances[instanceIndex];

            EngineInstance? attachedInstance = null;
            if (instance.Effect != null)
            {
                attachedInstance = instance.Effect.AttachedInstance;
            }
            else if (instance.Sound != null)
            {
                attachedInstance = instance.Sound.GetInstance();
            }
            else if (instance.Light != null)
            {
                attachedInstance = instance.Light.Instance;
            }

            if (attachedInstance != null && (attachedInstance == rootInstance || Hierarchy.IsDescendant(rootInstance, attachedInstance)))
            {
                if (target == null)
                {
                    instance.Stop();
                }
                else if (instance.Alive())
                {
                    target.Effects.Add(instance);
                    instance.Effect?.SetOwner(target);
                }
                else
                {
                    instance.Stop();
                }
                instance.Delete();
                Instances.RemoveAt(instanceIndex);
            }
            else
            {
                instanceIndex++;
            }
        }
    }
}

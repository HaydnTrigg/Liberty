using System.Collections.Generic;
using System.Linq;

namespace Liberty.Game.Common;

public static class AnimationDatabase
{
    public abstract class ManualChannel
    {
        public abstract void Update(float delta);

        public abstract int GetInstance();
    }

    public static void Add(AnimationDatabase.ManualChannel? channel)
    {
        foreach (AnimatedChannel listed in s_channels)
        {
            if (listed.Channel == channel)
            {
                return;
            }
        }
        if (channel!.GetInstance() == global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            return;
        }

        AnimatedChannel added = new();
        s_channels.Add(added);
        added.Channel = channel;
        GameObject? @object = ObjectOf(channel.GetInstance());
        added.Target.Root = Hierarchy.GetRoot(@object);
        if (@object!.GetIndex() == channel.GetInstance())
        {
            added.Target.Objects.Add(@object);
        }
    }

    public static void Remove(AnimationDatabase.ManualChannel? channel)
    {
        int index = s_channels.FindIndex(listed => listed.Channel == channel);
        if (index >= 0)
        {
            s_channels.RemoveAt(index);
        }
    }

    public static void Add(int script)
    {
        AnimatedTarget entry = new();
        if (!s_scripts.TryAdd(script, entry))
        {
            return;
        }

        List<global::Liberty.Engine.Scene.Animation.ChannelObject?> channelList = [];
        EngineHost.Animation.EnumerateChannels(channel =>
        {
            channelList.Add(channel);
            return true;
        }, script);

        GameObject? @object = null;
        foreach (global::Liberty.Engine.Scene.Animation.ChannelObject? channel in channelList)
        {
            global::Liberty.Engine.Scene.Animation.Target target = EngineHost.Animation.GetChannelTarget(channel);
            if (target.Type == global::Liberty.Engine.Scene.Animation.TargetType.Joint)
            {
                @object = ObjectOf(target.Instance);
                if (@object!.GetIndex() == target.Instance)
                {
                    entry.Objects.Add(@object);
                }
            }
        }
        if (@object != null)
        {
            entry.Root = Hierarchy.GetRoot(@object);
        }
        else
        {
            s_scripts.Remove(script);
        }
    }

    public static void Remove(int script)
    {
        s_scripts.Remove(script);
    }

    public static void Update(float delta)
    {
        SortedSet<int> roots = [];
        List<AnimatedTarget?> moved = [];

        foreach (AnimatedTarget target in s_scripts.Values)
        {
            if (roots.Add(target.Root!.GetIndex()))
            {
                EngineHost.Animation.UpdateInstance(target.Root.GetIndex(), delta);
            }
            if (target.Root.Physical != null)
            {
                moved.Add(target);
            }
        }

        foreach (AnimatedChannel channel in s_channels)
        {
            channel.Channel!.Update(delta);
            roots.Add(channel.Target.Root!.GetIndex());
            if (channel.Target.Root.Physical != null)
            {
                moved.Add(channel.Target);
            }
        }

        foreach (int root in roots)
        {
            EngineHost.Engine.UpdateInstance(root, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
        }

        SortedSet<GameObject?> objects = new(GameObject.CreationOrder.Instance);
        foreach (AnimatedTarget? target in moved)
        {
            foreach (GameObject? @object in target!.Objects)
            {
                objects.Add(@object);
                CollectObjects(@object, @object!.GetIndex(), objects);
            }
        }
        foreach (GameObject? @object in objects)
        {
            MovePhysics(@object);
        }

        s_channels.Clear();

        foreach (int script in s_scripts.Keys.Where(EngineHost.Animation.ScriptIsDone).ToList())
        {
            s_scripts.Remove(script);
        }
    }

    internal static SortedDictionary<int, AnimatedTarget> s_scripts = [];

    internal static List<AnimatedChannel> s_channels = [];

    internal class AnimatedChannel
    {
        public AnimationDatabase.ManualChannel? Channel;
        public AnimatedTarget Target = new();
    }

    internal class AnimatedTarget
    {
        public GameObject? Root;
        public List<GameObject?> Objects = [];
    }

    internal static void CollectObjects(GameObject? @object, int instance, SortedSet<GameObject?> objects)
    {
        for (int child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
            child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
            child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            GameObject? childObject = ObjectOf(child);
            if (childObject == null || childObject == @object)
            {
                CollectObjects(@object, child, objects);
            }
            else
            {
                objects.Add(childObject);
                CollectObjects(childObject, child, objects);
            }
        }
    }

    internal static GameObject? ObjectOf(int instance)
    {
        return (GameObject?)EngineHost.Engine.GetUserObject(instance);
    }

    internal static void MovePhysics(GameObject? @object)
    {
        Vector position = @object!.GetPosition();
        Quaternion orientation = new(@object.GetOrientation());

        switch (@object.AnimTechnique)
        {
            case GameObject.AnimGolem:
                if (@object.Controller != null)
                {
                    Vector velocity = new(0.0f, 0.0f, 0.0f);
                    @object.Controller.Golem!.SetTarget(position, velocity, orientation);
                }
                break;

            case GameObject.AnimAttached:
                @object.Physical!.RepositionAttached(position, orientation);
                break;
        }
    }
}

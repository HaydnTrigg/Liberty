using System.Collections.Generic;
using System.Linq;

namespace Liberty.Game.Common;
using static Liberty.Game.Common.AnimDB_cpp;

public static partial class AnimDB
{
    public static void Add(AnimDB.VChannel? channel)
    {
        foreach (AnimChannel listed in channels)
        {
            if (listed.channel == channel)
            {
                return;
            }
        }
        if (channel!.GetInstance() == global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            return;
        }

        AnimChannel added = new();
        channels.Add(added);
        added.channel = channel;
        CObject? @object = object_of(channel.GetInstance());
        added.target.root = GetRoot(@object);
        if (@object!.get_index() == channel.GetInstance())
        {
            added.target.objects.Add(@object);
        }
    }

    public static void Rem(AnimDB.VChannel? channel)
    {
        int index = channels.FindIndex(listed => listed.channel == channel);
        if (index >= 0)
        {
            channels.RemoveAt(index);
        }
    }

    public static void Add(int script)
    {
        AnimTarget entry = new();
        if (!scripts.TryAdd(script, entry))
        {
            return;
        }

        List<global::Liberty.Engine.Scene.Animation.ChannelObject?> channel_list = [];
        EngineHost.Anim.EnumerateChannels(channel =>
        {
            channel_list.Add(channel);
            return true;
        }, script);

        CObject? @object = null;
        foreach (global::Liberty.Engine.Scene.Animation.ChannelObject? channel in channel_list)
        {
            global::Liberty.Engine.Scene.Animation.Target target = EngineHost.Anim.GetChannelTarget(channel);
            if (target.Type == global::Liberty.Engine.Scene.Animation.TargetType.Joint)
            {
                @object = object_of(target.Instance);
                if (@object!.get_index() == target.Instance)
                {
                    entry.objects.Add(@object);
                }
            }
        }
        if (@object != null)
        {
            entry.root = GetRoot(@object);
        }
        else
        {
            scripts.Remove(script);
        }
    }

    public static void Rem(int script)
    {
        scripts.Remove(script);
    }

    public static void Update(float delta)
    {
        SortedSet<int> roots = [];
        List<AnimTarget?> moved = [];

        foreach (AnimTarget target in scripts.Values)
        {
            if (roots.Add(target.root!.get_index()))
            {
                EngineHost.Anim.UpdateInstance(target.root.get_index(), delta);
            }
            if (target.root.physical != null)
            {
                moved.Add(target);
            }
        }

        foreach (AnimChannel channel in channels)
        {
            channel.channel!.Update(delta);
            roots.Add(channel.target.root!.get_index());
            if (channel.target.root.physical != null)
            {
                moved.Add(channel.target);
            }
        }

        foreach (int root in roots)
        {
            EngineHost.Engine.UpdateInstance(root, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
        }

        SortedSet<CObject?> objects = new(CObject.CreationOrder.Instance);
        foreach (AnimTarget? target in moved)
        {
            foreach (CObject? @object in target!.objects)
            {
                objects.Add(@object);
                collect_objects(@object, @object!.get_index(), objects);
            }
        }
        foreach (CObject? @object in objects)
        {
            move_physics(@object);
        }

        channels.Clear();

        foreach (int script in scripts.Keys.Where(EngineHost.Anim.ScriptIsDone).ToList())
        {
            scripts.Remove(script);
        }
    }
}

internal static partial class AnimDB_cpp
{
    public partial class AnimTarget
    {
        public CObject? root;
        public List<CObject?> objects = [];
    }

    public partial class AnimChannel
    {
        public AnimDB.VChannel? channel;
        public AnimTarget target = new();
    }

    internal static SortedDictionary<int, AnimTarget> scripts = [];
    internal static List<AnimChannel> channels = [];

    internal static CObject? object_of(int instance)
    {
        return (CObject?)EngineHost.Engine.GetUserObject(instance);
    }

    internal static void collect_objects(CObject? @object, int instance, SortedSet<CObject?> objects)
    {
        for (int child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
            child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
            child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            CObject? child_object = object_of(child);
            if (child_object == null || child_object == @object)
            {
                collect_objects(@object, child, objects);
            }
            else
            {
                objects.Add(child_object);
                collect_objects(child_object, child, objects);
            }
        }
    }

    internal static void move_physics(CObject? @object)
    {
        Vector position = @object!.get_position();
        Quaternion orientation = new(@object.get_orientation());

        switch (@object.animTechnique)
        {
            case CObject.ANIM_GOLEM:
                if (@object.controller != null)
                {
                    Vector velocity = new(0.0f, 0.0f, 0.0f);
                    @object.controller.golem!.SetTarget(position, velocity, orientation);
                }
                break;

            case CObject.ANIM_ATTACHED:
                @object.physical!.RepositionAttached(position, orientation);
                break;
        }
    }
}

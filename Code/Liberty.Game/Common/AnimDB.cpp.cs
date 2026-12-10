
namespace Liberty.Game.Common;
using static Liberty.Game.Common.AnimDB_cpp;

public static partial class AnimDB
{
    public static void Shutdown()
    {
    }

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

        AnimChannel added = channels.emplace_back();
        added.channel = channel;
        CObject? @object = object_of(channel.GetInstance());
        added.target.root = GetRoot(@object);
        if (@object!.get_index() == channel.GetInstance())
        {
            added.target.objects.push_back(@object);
        }
    }

    public static void Rem(AnimDB.VChannel? channel)
    {
        for (StdList<AnimChannel>.Iterator it = channels.begin(); it != channels.end(); ++it)
        {
            if (it.Value.channel == channel)
            {
                channels.erase(it);
                return;
            }
        }
    }

    public static void Add(int script)
    {
        StdPair<StdMap<int, AnimTarget>.Iterator, bool> emplaced = scripts.try_emplace(script);
        StdMap<int, AnimTarget>.Iterator entry = emplaced.first;
        bool added = emplaced.second;
        if (!added)
        {
            return;
        }

        StdVector<global::Liberty.Engine.Scene.Animation.ChannelObject?> channel_list = new();
        DALib.Anim.EnumerateChannels(channel =>
        {
            channel_list.push_back(channel);
            return true;
        }, script);

        CObject? @object = null;
        foreach (global::Liberty.Engine.Scene.Animation.ChannelObject? channel in channel_list)
        {
            global::Liberty.Engine.Scene.Animation.Target target = DALib.Channel.GetChannelTarget(channel);
            if (target.Type == global::Liberty.Engine.Scene.Animation.TargetType.Joint)
            {
                @object = object_of(target.Instance);
                if (@object!.get_index() == target.Instance)
                {
                    entry.Value.second.objects.push_back(@object);
                }
            }
        }
        if (@object != null)
        {
            entry.Value.second.root = GetRoot(@object);
        }
        else
        {
            scripts.erase(entry);
        }
    }

    public static void Rem(int script)
    {
        scripts.erase(script);
    }

    public static void Update(float delta)
    {
        StdSet<int> roots = new();
        StdVector<AnimTarget?> moved = new();

        foreach (ref var e in scripts)
        {
            AnimTarget target = e.second;
            if (roots.insert(target.root!.get_index()).second)
            {
                DALib.Anim.UpdateInstance(target.root.get_index(), delta);
            }
            if (target.root.physical != null)
            {
                moved.push_back(target);
            }
        }

        foreach (AnimChannel channel in channels)
        {
            channel.channel!.Update(delta);
            roots.insert(channel.target.root!.get_index());
            if (channel.target.root.physical != null)
            {
                moved.push_back(channel.target);
            }
        }

        foreach (int root in roots)
        {
            DALib.Engine.UpdateInstance(root, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
        }

        StdSet<CObject?> objects = new();
        foreach (AnimTarget? target in moved)
        {
            foreach (CObject? @object in target!.objects)
            {
                objects.insert(@object);
                collect_objects(@object, @object!.get_index(), objects);
            }
        }
        foreach (CObject? @object in objects)
        {
            move_physics(@object);
        }

        channels.clear();

        for (StdMap<int, AnimTarget>.Iterator it = scripts.begin(); it != scripts.end(); )
        {
            if (DALib.Anim.ScriptIsDone(it.Value.first))
            {
                it = scripts.erase(it);
            }
            else
            {
                ++it;
            }
        }
    }

    public static uint Count()
    {
        return (uint)(scripts.size() + channels.size());
    }
}

internal static partial class AnimDB_cpp
{
    public partial class AnimTarget : IClone<AnimTarget>
    {
        public CObject? root;
        public StdList<CObject?> objects = new();

        public AnimTarget Clone()
        {
            AnimTarget copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(AnimTarget other)
        {
            root = other.root;
            objects.CopyFrom(other.objects);
        }
    }

    public partial class AnimChannel : IClone<AnimChannel>
    {
        public AnimDB.VChannel? channel;
        public AnimTarget target = new();

        public AnimChannel Clone()
        {
            AnimChannel copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(AnimChannel other)
        {
            channel = other.channel;
            target.CopyFrom(other.target);
        }
    }

    internal static StdMap<int, AnimTarget> scripts = new(() => new AnimTarget());
    internal static StdList<AnimChannel> channels = new(() => new AnimChannel());

    internal static CObject? object_of(int instance)
    {
        return (CObject?)DALib.Engine.GetUserObject(instance);
    }

    internal static void collect_objects(CObject? @object, int instance, StdSet<CObject?> objects)
    {
        for (int child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
            child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
            child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            CObject? child_object = object_of(child);
            if (child_object == null || child_object == @object)
            {
                collect_objects(@object, child, objects);
            }
            else
            {
                objects.insert(child_object);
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

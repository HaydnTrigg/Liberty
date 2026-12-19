using System;
using System.Collections.Generic;
using Liberty.Engine.Scene;
using Liberty.Engine.Scene.Animation;

namespace Liberty.Game.Common;

public static class AnimationDatabase
{
    public abstract class ManualChannel
    {
        public abstract void Update(float delta);

        public abstract EngineInstance? GetInstance();

        internal AnimatedChannel? Entry;

        internal bool Listed;
    }

    public static void Add(AnimationDatabase.ManualChannel channel)
    {
        if (channel.Listed || channel.GetInstance() is not EngineInstance instance)
        {
            return;
        }

        AnimatedChannel added = channel.Entry ??= new() { Channel = channel };
        added.Target.Objects.Clear();
        channel.Listed = true;
        s_channels.Add(added);
        GameObject @object = Hierarchy.RequireObject(instance);
        added.Target.Root = Hierarchy.GetRoot(@object);
        if (@object.Instance == instance)
        {
            added.Target.Objects.Add(@object);
        }
    }

    public static void Remove(AnimationDatabase.ManualChannel? channel)
    {
        if (channel is { Listed: true })
        {
            channel.Listed = false;
            s_channels.Remove(channel.Entry!);
        }
    }

    public static void Add(ScriptInstance? script)
    {
        AnimatedTarget entry = new();
        if (script == null || !s_scripts.TryAdd(script.Id, (script, entry)))
        {
            return;
        }

        GameObject? @object = null;
        foreach (ChannelObject channel in script.Channels)
        {
            Target target = channel.Target;
            if (target.Type == TargetType.Joint)
            {
                EngineInstance? instance = target.Instance;
                @object = Hierarchy.RequireObject(instance);
                if (@object.Instance == instance)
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
            s_scripts.Remove(script.Id);
        }
    }

    public static void Remove(ScriptInstance? script)
    {
        if (script != null)
        {
            s_scripts.Remove(script.Id);
        }
    }

    public static void Update(float delta)
    {
        List<EngineInstance> roots = s_roots;
        List<AnimatedTarget> moved = s_moved;
        List<GameObject> objects = s_objects;
        moved.Clear();

        foreach ((_, AnimatedTarget target) in s_scripts.Values)
        {
            if (target.RequiredRoot.Instance is EngineInstance root && AddRoot(root))
            {
                EngineHost.Engine.Animation.UpdateInstance(root, delta);
            }
            if (target.RequiredRoot.Physical != null)
            {
                moved.Add(target);
            }
        }

        foreach (AnimatedChannel channel in s_channels)
        {
            channel.Channel.Update(delta);
            if (channel.Target.Objects.Count != 0 && channel.Target.RequiredRoot.Physical != null)
            {
                moved.Add(channel.Target);
            }
        }

        roots.Sort(s_byId);
        foreach (EngineInstance root in roots)
        {
            root?.UpdateJoints();
        }
        foreach (AnimatedChannel channel in s_channels)
        {
            channel.Channel.GetInstance()?.UpdateBranch();
        }
        roots.Clear();
        s_rootSet.Clear();

        foreach (AnimatedTarget target in moved)
        {
            foreach (GameObject @object in target.Objects)
            {
                AddObject(@object);
                CollectObjects(@object, @object.Instance);
            }
        }
        objects.Sort(GameObject.CreationOrder.Instance);
        foreach (GameObject @object in objects)
        {
            MovePhysics(@object);
        }

        foreach (AnimatedChannel channel in s_channels)
        {
            channel.Channel.Listed = false;
        }
        s_channels.Clear();
        moved.Clear();
        objects.Clear();
        s_objectSet.Clear();

        List<int> done = s_done;
        done.Clear();
        foreach ((int id, (ScriptInstance script, _)) in s_scripts)
        {
            if (script.IsDone)
            {
                done.Add(id);
            }
        }
        foreach (int id in done)
        {
            s_scripts.Remove(id);
        }
    }

    internal static SortedDictionary<int, (ScriptInstance Script, AnimatedTarget Target)> s_scripts = [];

    internal static List<AnimatedChannel> s_channels = [];

    private static readonly List<EngineInstance> s_roots = [];
    private static readonly HashSet<EngineInstance> s_rootSet = [];
    private static readonly Comparison<EngineInstance> s_byId = (left, right) => left.Id.CompareTo(right.Id);
    private static readonly List<AnimatedTarget> s_moved = [];
    private static readonly List<GameObject> s_objects = [];
    private static readonly HashSet<GameObject> s_objectSet = [];

    private static bool AddRoot(EngineInstance root)
    {
        if (!s_rootSet.Add(root))
        {
            return false;
        }
        s_roots.Add(root);
        return true;
    }

    private static void AddObject(GameObject @object)
    {
        if (s_objectSet.Add(@object))
        {
            s_objects.Add(@object);
        }
    }
    private static readonly List<int> s_done = [];

    internal class AnimatedChannel
    {
        public required AnimationDatabase.ManualChannel Channel;
        public AnimatedTarget Target = new();
    }

    internal class AnimatedTarget
    {
        public GameObject? Root;

        public GameObject RequiredRoot => Root ?? throw new InvalidOperationException("The animation has no root object.");
        public List<GameObject> Objects = [];
    }

    internal static void CollectObjects(GameObject? @object, EngineInstance? instance)
    {
        if (instance == null)
        {
            return;
        }
        foreach (EngineInstance child in instance.Children)
        {
            GameObject? childObject = child.Owner;
            if (childObject == null || childObject == @object)
            {
                CollectObjects(@object, child);
            }
            else
            {
                AddObject(childObject);
                CollectObjects(childObject, child);
            }
        }
    }

    internal static void MovePhysics(GameObject @object)
    {
        Vector position = @object.GetPosition();
        Quaternion orientation = new(@object.GetOrientation());

        switch (@object.AnimTechnique)
        {
            case GameObject.AnimGolem:
                if (@object.Controller != null)
                {
                    Vector velocity = new(0.0f, 0.0f, 0.0f);
                    @object.Controller.Golem.SetTarget(position, velocity, orientation);
                }
                break;

            case GameObject.AnimAttached:
                @object.RequiredPhysical.RepositionAttached(position, orientation);
                break;
        }
    }
}

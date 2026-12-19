using System;
using Liberty.Client.Common;
using Liberty.Engine.Scene;
using Liberty.Platform;
using static System.FormattableString;
using Liberty.Files.Ini;

namespace Liberty.Client.Flight;

public class GameLight : EngineLight
{
    internal const int MaxNearbyLights = 16;

    public GameLight() : base(LightType.Invalid) => ReferenceCount = 1;

    public override void Delete()
    {
        Animation.Stop();
        Instance?.Destroyed -= InstanceDestroyedHandler;
        base.Delete();
    }

    public override bool Enable()
    {
        bool enabled = Enabled;
        if (!enabled)
        {
            enabled = base.Enable();
            if (enabled)
            {
                Lights.Add(this);
                ReferenceCount++;
            }
        }
        return enabled;
    }

    public override void Disable()
    {
        if (Enabled)
        {
            base.Disable();
            Lights.Remove(this);
            Release();
        }
    }

    public void SetVelocity(in Vector velocity) => Velocity = velocity;

    public void Attach(EngineInstance? instance, in Transform offset)
    {
        Instance?.Destroyed -= InstanceDestroyedHandler;
        Instance = EngineInstance.Live(instance);
        Instance?.Destroyed += InstanceDestroyedHandler;
        Offset = offset;
        SetTransform((Instance?.Transform ?? Transform.Identity) * Offset);
        Velocity = new Vector(0.0f, 0.0f, 0.0f);
    }

    private Action<EngineInstance>? _instanceDestroyed;

    private Action<EngineInstance> InstanceDestroyedHandler => _instanceDestroyed ??= InstanceDestroyed;

    private void InstanceDestroyed(EngineInstance instance) => Instance = null;

    public virtual void Update(float seconds)
    {
        if (Enabled)
        {
            if (Instance != null)
            {
                SetTransform(Instance.Transform * Offset);
            }
            else
            {
                SetPosition(Transform.Translation + Velocity * seconds);
            }
            if (Animation.Frames != null)
            {
                Animation.Update(seconds, this);
            }
        }
    }

    public bool Play(LightAnimations.Animation? animation, float rangeScale, float timeScale, float startTime)
    {
        if (animation == null || animation.Frames.Count == 0)
        {
            return false;
        }
        Animation.Start(animation, GetRange(), rangeScale, timeScale, startTime);
        bool playing = Animation.Frames != null;
        if (playing)
        {
            ReferenceCount++;
        }
        return playing;
    }

    public void StopAnimation()
    {
        if (Animation.Frames != null)
        {
            Animation.Stop();
            Disable();
            Release();
        }
    }

    public void Read(IniReader ini)
    {
        while (ini.ReadValue())
        {
            string? value = ini.Value;
            string? name = ini.Name;
            base.ReadValue(name, value);
        }
        Enable();
    }

    public void AddReference() => ++ReferenceCount;

    public int Release()
    {
        int result = --ReferenceCount;
        if (result <= 0)
        {
            Delete();
        }
        return result;
    }

    public static GameLight? Create(in Vector position, Rgb color, float range)
    {
        GameLight? light = new GameLight();
        light.SetType(LightType.Point, true);
        light.SetPosition(position);
        light.SetColor(color);
        light.SetFalloff(range);
        if (!light.Enable())
        {
            light.Release();
            light = null;
            Log.Warning(Invariant($"Could not load light of range {(double)range:G6}"));
        }
        return light;
    }

    public static void UpdateLights(float seconds)
    {
        GameLight? next;
        for (GameLight? light = GameLight.Lights.Head; light != null; light = next)
        {
            next = light.Next;
            light.Update(seconds);
        }
    }

    public static void ReleaseLights()
    {
        GameLight? next;
        for (GameLight? light = GameLight.Lights.Head; light != null; light = next)
        {
            next = light.Next;
            light.Disable();
        }
    }

    public static void RestartLights()
    {
        GameLightList held = new GameLightList();
        GameLight? next;
        for (GameLight? light = GameLight.Lights.Head; light != null; light = next)
        {
            next = light.Next;
            light.AddReference();
            light.StopAnimation();
            light.Disable();
            if (light.Release() != 0)
            {
                held.Add(light);
            }
        }
        for (GameLight? light = held.Head; light != null; light = next)
        {
            next = light.Next;
            held.Remove(light);
            light.Enable();
        }
    }

    public static void BuildTree()
    {
        s_tree.RootSideLength = 200000;
        s_tree.Clear();

        GameLight? light = null;
        while (GameLight.Lights.Traverse(ref light))
        {
            if (light.Enabled)
            {
                LightTree.Entry entry = new LightTree.Entry();
                entry.Next = null;
                entry.Light = light;
                entry.X = FloatToInt(light.Transform.Translation.X);
                entry.Z = FloatToInt(light.Transform.Translation.Z);
                entry.Radius = FloatToInt(light.Light.Range);
                s_tree.Insert(s_tree.Root, entry);
            }
        }
    }

    public static void ClearTree() => s_tree.Clear();

    public static int FindNear(Span<EngineLight?> lights, int maxCount, in Vector position, float radius, bool includeEffectLights)
    {
        LightTree.Entry?[] entries = new LightTree.Entry?[LightTree.Capacity];
        LightTree.Node[] found = new LightTree.Node[LightTree.Capacity + 1];
        int count = 0;

        LightTree.Entry area = new LightTree.Entry();
        area.X = FloatToInt(position.X);
        area.Z = FloatToInt(position.Z);
        area.Radius = FloatToInt(radius);

        int nodeCount = s_tree.Collect(found, s_tree.Root, area);
        for (int nodeIndex = 0; nodeIndex < nodeCount; nodeIndex++)
        {
            for (LightTree.Entry? entry = found[nodeIndex].Entries; entry != null; entry = entry.Next)
            {
                if (FindEntry(entries, count, entry.Light) != -1)
                {
                    continue;
                }

                int entryRadius = entry.Radius;
                int low = 0;
                int high = count;
                while (low < high)
                {
                    int middle = (low + high) / 2;
                    if (entryRadius < Require(entries[middle]).Radius)
                    {
                        low = middle + 1;
                    }
                    else
                    {
                        high = middle;
                    }
                }
                if (count < LightTree.Capacity)
                {
                    count++;
                }
                LightTree.Entry? moving = entry;
                for (int slot = high; slot < count; slot++)
                {
                    LightTree.Entry? displaced = entries[slot];
                    entries[slot] = moving;
                    moving = displaced;
                }
            }
        }

        int overlapCount = 0;
        for (int entryIndex = 0; entryIndex < count && overlapCount < maxCount; entryIndex++)
        {
            LightTree.Entry nearby = Require(entries[entryIndex]);
            if (!includeEffectLights && Require(nearby.Light).EffectOwned)
            {
                continue;
            }
            float offsetX = position.X - nearby.X;
            float offsetZ = position.Z - nearby.Z;
            float reach = nearby.Radius + radius;
            if (offsetX * offsetX + offsetZ * offsetZ < reach * reach)
            {
                lights[overlapCount++] = nearby.Light;
            }
        }

        int result = 0;
        for (int lightIndex = 0; lightIndex < overlapCount; lightIndex++)
        {
            EngineLight light = Require(lights[lightIndex]);
            if (light.Reaches(position, radius))
            {
                lights[result++] = light;
            }
        }
        return result;
    }

    internal static readonly LightTree s_tree = new();

    internal static int FindEntry(Span<LightTree.Entry?> list, int count, GameLight? light)
    {
        for (int index = 0; index < count; index++)
        {
            if (Require(list[index]).Light == light)
            {
                return index;
            }
        }
        return -1;
    }

    public static readonly GameLightList Lights = new();

    public void Place(in Transform transform)
    {
        if (Instance != null)
        {
            Offset = transform;
        }
        else
        {
            SetTransform(transform);
        }
    }

    public new GameLight? Next;
    public new GameLight? Previous;
    public int ReferenceCount;
    public readonly GameLightAnimation Animation = new();
    public EngineInstance? Instance { get; private set; }
    public Transform Offset = Transform.Identity;
    public Vector Velocity;
}

using System;
using Liberty.Client.Common;
using Liberty.Platform;
using static System.FormattableString;

namespace Liberty.Client.Flight;

public class GameLight : EngineLight
{
    internal const int MaxNearbyLights = 16;

    public GameLight() : base(LightType.Invalid)
    {
        ReferenceCount = 1;
        Instance = -1;
        Velocity = new Vector(0.0f, 0.0f, 0.0f);
    }

    protected override void Destruct()
    {
        Animation.Stop();
        base.Destruct();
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

    public void SetVelocity(in Vector velocity)
    {
        Velocity = velocity;
    }

    public void Attach(int instance, in Transform offset)
    {
        Instance = instance;
        Offset = offset;
        SetTransform(EngineHost.Engine.GetTransform(Instance) * Offset);
        Velocity = new Vector(0.0f, 0.0f, 0.0f);
    }

    public virtual void Update(float seconds)
    {
        if (Enabled)
        {
            if (Instance != -1)
            {
                SetTransform(EngineHost.Engine.GetTransform(Instance) * Offset);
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

    public void Read(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            string? value = ini.GetValueString();
            string? name = ini.GetValueName();
            base.ReadValue(name, value);
        }
        Enable();
    }

    public void AddReference()
    {
        ++ReferenceCount;
    }

    public int Release()
    {
        int result = --ReferenceCount;
        if (result <= 0)
        {
            Delete();
        }
        return result;
    }

    public static GameLight? Create(in Vector position, global::Liberty.Client.Common.Rgb color, float range)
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
            GameLog.Warning(Invariant($"Could not load light of range {(double)range:G6}"));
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

    public static void ClearTree()
    {
        s_tree.Clear();
    }

    public static int FindNear(global::System.Span<EngineLight?> lights, int maxCount, in Vector position, float radius, bool includeEffectLights)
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

    internal static LightTree s_tree = new();

    internal static int FindEntry(global::System.Span<LightTree.Entry?> list, int count, GameLight? light)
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

    public static GameLightList Lights = new();

    public void Place(in Transform transform)
    {
        if (Instance != -1)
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
    public GameLightAnimation Animation = new();
    public int Instance;
    public Transform Offset = Transform.Identity;
    public Vector Velocity;
}

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Liberty.Client.Common;

namespace Liberty.Client.Bases;

public abstract class SupportObject
{
    public virtual bool IsAmbientLit()
    {
        return AmbientLit;
    }

    public virtual void SetFloorHeight(float height)
    {
        FloorHeight = height;
    }

    public virtual float GetFloorHeight()
    {
        return FloorHeight;
    }

    public abstract void Update(double elapsed);

    public virtual int GetInstance()
    {
        return -1;
    }

    public virtual void Draw(global::Liberty.Engine.Cameras.IRenderCamera camera)
    {
    }

    public virtual void DrawLights(global::Liberty.Engine.Cameras.IRenderCamera camera)
    {
    }

    public virtual void DrawEffects(global::Liberty.Engine.Cameras.IRenderCamera camera)
    {
    }

    public virtual void OnHotspotEnter()
    {
    }

    public virtual void OnHotspotLeave()
    {
    }

    public virtual void OnHotspotClick()
    {
    }

    public void SetAmbientLit(bool value)
    {
        AmbientLit = value;
    }

    public void SetLit(bool value)
    {
        Lit = value;
    }

    public void SetFog(bool value)
    {
        Fog = value;
    }

    public void SetRenderType(ThornRenderType type)
    {
        RenderType = type;
    }

    public void SetLightGroup(byte group)
    {
        LightGroup = group;
    }

    public void SetSortGroup(sbyte group)
    {
        SortGroup = group;
    }

    public void SetEnvmap(bool value)
    {
        Envmap = value;
    }

    public void SetRunningLights(bool value)
    {
        RunningLights = value;
    }

    public ThornRenderType GetRenderType()
    {
        return RenderType;
    }

    public sbyte GetSortGroup()
    {
        return SortGroup;
    }

    public bool SkipUpdate = false;
    public RoomObject? OwnerRoom;
    public RoomObject RequiredOwnerRoom => OwnerRoom ?? throw new InvalidOperationException("The object belongs to no room.");
    public ThornScene? Scene;
    public bool AmbientLit = true;
    public bool Lit = true;
    public bool Fog = true;
    public bool Envmap = false;
    public bool RunningLights = false;
    public byte LightGroup = 0;
    public sbyte SortGroup = 0;
    public ThornRenderType RenderType = ThornRenderType.Model;
    public float FloorHeight = 0.0f;
    public List<ModelLibraries?> Materials = [];

    public static void ClearAll()
    {
        Objects().Clear();
    }

    public static LinkedList<SupportObject> All()
    {
        return Objects();
    }

    public SupportObject(RoomObject? room)
    {
        this.OwnerRoom = room;
        Objects().AddLast(this);
    }

    protected virtual void Destruct()
    {
        foreach (ref ModelLibraries? material in CollectionsMarshal.AsSpan(Materials))
        {
            ModelLibraryRegister.Release(ref material);
        }
        Materials.Clear();
        Objects().Remove(this);
    }

    public void Delete() => Destruct();

    public global::Liberty.Engine.Thorn.LightRgb? GetAmbientColor()
    {
        return Scene?.Ambient;
    }

    public static void ApplyLods(ArchetypeClient.Root root, int archetype)
    {
        if (archetype != -1)
        {
            root.ApplyLodsTo(archetype, null);
        }
    }

    internal static LinkedList<SupportObject>? s_objects;

    internal static LinkedList<SupportObject> Objects()
    {
        s_objects ??= new LinkedList<SupportObject>();
        return s_objects;
    }
}

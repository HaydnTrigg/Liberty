using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Liberty.Client.Common;
using Liberty.Engine.Cameras;
using Liberty.Engine.Scene;
using Liberty.Engine.Thorn;

namespace Liberty.Client.Bases;

public abstract class SupportObject
{
    public virtual bool IsAmbientLit() => AmbientLit;

    public virtual void SetFloorHeight(float height) => FloorHeight = height;

    public virtual float GetFloorHeight() => FloorHeight;

    public abstract void Update(double elapsed);

    public virtual EngineInstance? GetInstance() => null;

    public virtual void Draw(IRenderCamera camera)
    {
    }

    public virtual void DrawLights(IRenderCamera camera)
    {
    }

    public virtual void DrawEffects(IRenderCamera camera)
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

    public bool SkipUpdate;
    public RoomObject? OwnerRoom;
    public RoomObject RequiredOwnerRoom => OwnerRoom ?? throw new InvalidOperationException("The object belongs to no room.");
    public ThornScene? Scene;
    public bool AmbientLit = true;
    public bool Lit = true;
    public bool Fog = true;
    public bool Envmap;
    public bool RunningLights;
    public byte LightGroup;
    public sbyte SortGroup;
    public ThornRenderType RenderType;
    public float FloorHeight;
    public readonly List<ModelLibraries?> Materials = [];

    public static void ClearAll() => Objects().Clear();

    public static LinkedList<SupportObject> All() => Objects();

    public SupportObject(RoomObject? room)
    {
        this.OwnerRoom = room;
        Objects().AddLast(this);
    }

    public virtual void Delete()
    {
        foreach (ref ModelLibraries? material in CollectionsMarshal.AsSpan(Materials))
        {
            ModelLibraryRegister.Release(ref material);
        }
        Materials.Clear();
        Objects().Remove(this);
    }

    public LightRgb? GetAmbientColor() => Scene?.Ambient;

    public static void ApplyLods(ArchetypeClient.Root root, EngineArchetype? archetype)
    {
        if (archetype != null)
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

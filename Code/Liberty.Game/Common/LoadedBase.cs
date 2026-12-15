namespace Liberty.Game.Common;

internal class LoadedBase : Universe.Base
{
    public IdString Id = new();
    public CacheString Nickname = new();
    public StringId IdsName = StringId.None;
    public CacheString File = new();
    public IdString System = new();
    public string BaseRunBy = "";
    public ObjectId SpaceObject = ObjectId.None;
    public VisitState Visit;
    public ArchetypeId SmallShip1 = ArchetypeId.None;
    public ArchetypeId SmallShip2 = ArchetypeId.None;
    public ArchetypeId SmallShip3 = ArchetypeId.None;
    public ArchetypeId MediumShip1 = ArchetypeId.None;
    public ArchetypeId MediumShip2 = ArchetypeId.None;
    public ArchetypeId MediumShip3 = ArchetypeId.None;
    public ArchetypeId LargeShip1 = ArchetypeId.None;
    public ArchetypeId LargeShip2 = ArchetypeId.None;
    public ArchetypeId LargeShip3 = ArchetypeId.None;
    public ArchetypeId TerrainTiny = ArchetypeId.None;
    public ArchetypeId TerrainSmall = ArchetypeId.None;
    public ArchetypeId TerrainMedium = ArchetypeId.None;
    public ArchetypeId TerrainLarge = ArchetypeId.None;
    public ArchetypeId TerrainDynamic1 = ArchetypeId.None;
    public ArchetypeId TerrainDynamic2 = ArchetypeId.None;
    public bool AutosaveForbidden = false;

    public override BaseId GetId()
    {
        return new BaseId(Id.Id);
    }

    public override string? GetNickname()
    {
        return Nickname.Value;
    }

    public override StringId GetName()
    {
        return IdsName;
    }

    public override string GetFile()
    {
        return File.Value;
    }

    public override SystemId GetSystem()
    {
        return new SystemId(System.Id);
    }

    public override string GetBaseRunBy()
    {
        return BaseRunBy;
    }

    public override ArchetypeId GetSmallShip1()
    {
        return SmallShip1;
    }

    public override ArchetypeId GetSmallShip2()
    {
        return SmallShip2;
    }

    public override ArchetypeId GetSmallShip3()
    {
        return SmallShip3;
    }

    public override ArchetypeId GetMediumShip1()
    {
        return MediumShip1;
    }

    public override ArchetypeId GetMediumShip2()
    {
        return MediumShip2;
    }

    public override ArchetypeId GetMediumShip3()
    {
        return MediumShip3;
    }

    public override ArchetypeId GetLargeShip1()
    {
        return LargeShip1;
    }

    public override ArchetypeId GetLargeShip2()
    {
        return LargeShip2;
    }

    public override ArchetypeId GetLargeShip3()
    {
        return LargeShip3;
    }

    public override ArchetypeId GetTerrainTiny()
    {
        return TerrainTiny;
    }

    public override ArchetypeId GetTerrainSmall()
    {
        return TerrainSmall;
    }

    public override ArchetypeId GetTerrainMedium()
    {
        return TerrainMedium;
    }

    public override ArchetypeId GetTerrainLarge()
    {
        return TerrainLarge;
    }

    public override ArchetypeId GetTerrainDynamic1()
    {
        return TerrainDynamic1;
    }

    public override ArchetypeId GetTerrainDynamic2()
    {
        return TerrainDynamic2;
    }

    public override bool IsAutosaveForbidden()
    {
        return AutosaveForbidden;
    }

    public override void SetSystem(SystemId systemId)
    {
        System.Id = systemId.Value;
    }

    public override ObjectId GetSpaceObject()
    {
        return SpaceObject;
    }

    public override VisitState GetVisit()
    {
        return Visit;
    }

    public override void SetSpaceObject(ObjectId @object)
    {
        SpaceObject = @object;
    }

    public override void SetVisit(VisitState baseVisit)
    {
        Visit = baseVisit;
    }
}

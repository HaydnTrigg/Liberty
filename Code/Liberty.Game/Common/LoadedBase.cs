namespace Liberty.Game.Common;

internal class LoadedBase : Universe.Base
{
    public IdString Id = new();
    public CacheString Nickname = new();
    public uint IdsName = 0;
    public CacheString File = new();
    public IdString System = new();
    public string BaseRunBy = "";
    public uint SpaceObject = 0;
    public VisitFlags Visit = VisitFlags.None;
    public uint SmallShip1 = 0;
    public uint SmallShip2 = 0;
    public uint SmallShip3 = 0;
    public uint MediumShip1 = 0;
    public uint MediumShip2 = 0;
    public uint MediumShip3 = 0;
    public uint LargeShip1 = 0;
    public uint LargeShip2 = 0;
    public uint LargeShip3 = 0;
    public uint TerrainTiny = 0;
    public uint TerrainSmall = 0;
    public uint TerrainMedium = 0;
    public uint TerrainLarge = 0;
    public uint TerrainDynamic1 = 0;
    public uint TerrainDynamic2 = 0;
    public bool AutosaveForbidden = false;

    public override uint GetId()
    {
        return Id.Id;
    }

    public override string? GetNickname()
    {
        return Nickname.Value;
    }

    public override uint GetName()
    {
        return IdsName;
    }

    public override string? GetFile()
    {
        return File.Value;
    }

    public override uint GetSystem()
    {
        return System.Id;
    }

    public override string? GetBaseRunBy()
    {
        return BaseRunBy;
    }

    public override uint GetSmallShip1()
    {
        return SmallShip1;
    }

    public override uint GetSmallShip2()
    {
        return SmallShip2;
    }

    public override uint GetSmallShip3()
    {
        return SmallShip3;
    }

    public override uint GetMediumShip1()
    {
        return MediumShip1;
    }

    public override uint GetMediumShip2()
    {
        return MediumShip2;
    }

    public override uint GetMediumShip3()
    {
        return MediumShip3;
    }

    public override uint GetLargeShip1()
    {
        return LargeShip1;
    }

    public override uint GetLargeShip2()
    {
        return LargeShip2;
    }

    public override uint GetLargeShip3()
    {
        return LargeShip3;
    }

    public override uint GetTerrainTiny()
    {
        return TerrainTiny;
    }

    public override uint GetTerrainSmall()
    {
        return TerrainSmall;
    }

    public override uint GetTerrainMedium()
    {
        return TerrainMedium;
    }

    public override uint GetTerrainLarge()
    {
        return TerrainLarge;
    }

    public override uint GetTerrainDynamic1()
    {
        return TerrainDynamic1;
    }

    public override uint GetTerrainDynamic2()
    {
        return TerrainDynamic2;
    }

    public override bool IsAutosaveForbidden()
    {
        return AutosaveForbidden;
    }

    public override void SetSystem(uint systemId)
    {
        System.Id = systemId;
    }

    public override uint GetSpaceObject()
    {
        return SpaceObject;
    }

    public override VisitFlags GetVisit()
    {
        return Visit;
    }

    public override void SetSpaceObject(uint @object)
    {
        SpaceObject = @object;
    }

    public override void SetVisit(VisitFlags baseVisit)
    {
        Visit = baseVisit;
    }
}

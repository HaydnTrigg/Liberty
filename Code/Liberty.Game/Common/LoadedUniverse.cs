using System;
using System.Collections.Generic;
using System.Linq;

namespace Liberty.Game.Common;

internal class LoadedUniverse
{
    public void Clear()
    {
        foreach (LoadedStarSystem system in Systems.Values)
        {
            system.Delete();
        }
        Systems.Clear();
        Bases.Clear();
        foreach (LoadedZone zone in Zones.Values)
        {
            zone.Delete();
        }
        Zones.Clear();
        Gates.Clear();
        LoadedStarSystem.s_systemFileOwner = null;
        SolarReputations.Clear();
    }

    public SortedDictionary<SystemId, LoadedStarSystem> Systems = [];
    public SortedDictionary<BaseId, LoadedBase> Bases = [];
    public SortedDictionary<uint, LoadedZone> Zones = [];
    public Dictionary<ObjectId, SystemId> Gates = [];

    internal static GateKind GetConnectionType(in IdString archetype)
    {
        Archetype.Solar? solar = Archetype.GetSolarByName(archetype);
        if (solar == null)
        {
            return GateKind.None;
        }
        if (solar.Type == ObjectType.JumpGate)
        {
            return GateKind.JumpGate;
        }
        if (solar.Type == ObjectType.JumpHole)
        {
            return GateKind.JumpHole;
        }
        if (solar.Type == ObjectType.AirlockGate)
        {
            return GateKind.AirlockGate;
        }
        return GateKind.None;
    }

    public int Create(string file)
    {
        Clear();

        IniFileReader ini = new();
        if (ini.Open(file))
        {
            Reputation.BeginStaticVibes();
            while (ini.ReadHeader())
            {
                if (ini.IsHeader("System"))
                {
                    ReadSystem(ini);
                }
                else if (ini.IsHeader("Base"))
                {
                    ReadBase(ini);
                }
            }
            Reputation.EndStaticVibes();
        }
        return Systems.Count;
    }

    private static string?[] s_readSystemSilentSystems =
    [
        "St01", "St02", "St03", "St02b", "St02c", "St03b", "Tut", "Ew05", "FP7_system", "Ew06",
    ];

    public void ReadSystem(IniFileReader ini)
    {
        LoadedStarSystem system = new();
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                string? name = ini.GetValueText();
                system.Id = new IdString(name);
                system.Nickname = new CacheString(name);
            }
            else if (((ICommReferrable)system).ReadCommIniData(ini))
            {
            }
            else if (ini.IsValue("file"))
            {
                system.File = new CacheString(ini.GetValueText());

                string path = "";
                Universe.GetFilename(ref path, system.File.Value);
                ReadSystemFile(system, path);
            }
            else if (ini.IsValue("strid_name"))
            {
                system.IdsName = (StringId)ini.GetValueInt(0);
            }
            else if (ini.IsValue("ids_info"))
            {
                system.IdsInfo = (StringId)ini.GetValueInt(0);
            }
            else if (ini.IsValue("visit"))
            {
                system.Visit = (VisitState)ini.GetValueInt(0);
            }
            else if (ini.IsValue("NavMapScale"))
            {
                system.NavMapScale = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("links"))
            {
            }
            else if (ini.IsValue("pos"))
            {
                system.Position.X = (float)ini.GetValueNumber(0);
                system.Position.Y = (float)ini.GetValueNumber(1);
                system.Position.Z = (float)(ini.IsValueEmpty(2) ? 0.0 : ini.GetValueNumber(2));
            }
            else if (ini.IsValue("real_pos"))
            {
                system.Position.X = (float)ini.GetValueNumber(0);
                system.Position.Y = (float)ini.GetValueNumber(1);
                system.Position.Z = (float)ini.GetValueNumber(2);
            }
        }

        if (system.GetId().IsValid)
        {
            if (!Systems.TryAdd(system.GetId(), system))
            {
                GameLog.Error("Failed to insert new system into system DB due to ID collision.");
            }
        }
        else
        {
            GameLog.Error($"Failed to insert system \"{system.Nickname.GetString()}\" into system DB due to invalid ID.");
        }

        if (system.GetMessageIdPrefix().Length == 0 && !s_readSystemSilentSystems.Contains(system.Nickname.GetString()))
        {
            GameLog.Error($"System \"{system.Nickname.GetString()}\" has no msg_id_prefix information, which it will need to be referred to by space GCS");
        }
    }

    public void ReadSystemFile(LoadedStarSystem system, string path)
    {
        IniFileReader ini = new();
        if (!ini.Open(path))
        {
            return;
        }

        SolarReputations.Load(ini);
        ini.Reset();
        while (ini.ReadHeader())
        {
            if (ini.IsHeader("Zone"))
            {

                IniFileReader.State entryState = new();
                ini.GetState(entryState);

                LoadedZone zone = new();
                zone.System = system.Id;
                zone.Read(ini);
                bool kept = false;
                if (!zone.Id.IsEmpty())
                {
                    if (Zones.TryAdd(zone.Id.Id, zone))
                    {
                        kept = true;
                        system.Zones.Add(new() { State = entryState, Zone = zone });
                    }
                }
                if (!kept)
                {
                    zone.Delete();
                }
            }
            else if (ini.IsHeader("Music"))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("space"))
                    {
                        system.SpaceMusic = NicknameId.Create(ini.GetValueText());
                    }
                }
            }
            else if (ini.IsHeader("Object"))
            {
                Vector position = new(-0.1f, -0.1f, -0.1f);
                VisitState visit = default;
                bool gate = false;
                IdString archetype = new();
                ObjectId @object = ObjectId.None;
                SystemId destination = SystemId.None;
                BaseId @base = BaseId.None;
                StringId idsName = StringId.None;
                while (ini.ReadValue())
                {
                    if (ini.IsValue("nickname"))
                    {
                        @object = ObjectId.FromNickname(ini.GetIndexedValue(0));
                    }
                    else if (ini.IsValue("base"))
                    {
                        @base = Universe.GetBaseId(ini.GetValueText());
                    }
                    else if (ini.IsValue("ids_name"))
                    {
                        idsName = (StringId)ini.GetValueInt(0);
                    }
                    else if (ini.IsValue("archetype"))
                    {
                        archetype.Id = NicknameId.Create(ini.GetIndexedValue(0));
                    }
                    else if (ini.IsValue("pos"))
                    {
                        float z = ini.GetValueFloat(2);
                        float y = ini.GetValueFloat(1);
                        float x = ini.GetValueFloat(0);
                        position = new Vector(x, y, z);
                    }
                    else if (ini.IsValue("visit"))
                    {
                        visit = (VisitState)ini.GetValueInt(0);
                    }
                    else if (ini.IsValue("goto"))
                    {
                        destination = SystemId.FromNickname(ini.GetIndexedValue(0));
                        gate = true;
                        Gates.TryAdd(@object, destination);
                    }
                }

                if (gate)
                {
                    Universe.StarSystem.Connection connection = new();
                    connection.Type = GetConnectionType(archetype);
                    connection.DestinationSystem = destination;
                    connection.GateNickname.Id = @object.Value;
                    connection.Gate = @object;
                    connection.Position = position;
                    connection.Visit = visit;
                    system.Connections.Add(connection);
                }

                if (@base != BaseId.None)
                {
                    Universe.Base? universeBase = GetBase(@base);
                    if (universeBase != null && idsName == universeBase.GetName())
                    {
                        universeBase.SetSpaceObject(@object);
                        universeBase.SetVisit(visit);
                    }
                }
            }
        }
    }

    public class ReadBaseIdValue
    {
        public string? Name;
        public required ReadBaseMember Member;
    }

    public delegate ref ArchetypeId ReadBaseMember(LoadedBase @base);

    private static ReadBaseIdValue[] s_readBaseIdValues =
    [
        new() { Name = "ship_sml_01", Member = (LoadedBase @base) => ref @base.SmallShip1 },
        new() { Name = "ship_sml_02", Member = (LoadedBase @base) => ref @base.SmallShip2 },
        new() { Name = "ship_sml_03", Member = (LoadedBase @base) => ref @base.SmallShip3 },
        new() { Name = "ship_mdm_01", Member = (LoadedBase @base) => ref @base.MediumShip1 },
        new() { Name = "ship_mdm_02", Member = (LoadedBase @base) => ref @base.MediumShip2 },
        new() { Name = "ship_mdm_03", Member = (LoadedBase @base) => ref @base.MediumShip3 },
        new() { Name = "ship_lrg_01", Member = (LoadedBase @base) => ref @base.LargeShip1 },
        new() { Name = "ship_lrg_02", Member = (LoadedBase @base) => ref @base.LargeShip2 },
        new() { Name = "ship_lrg_03", Member = (LoadedBase @base) => ref @base.LargeShip3 },
        new() { Name = "terrain_tiny", Member = (LoadedBase @base) => ref @base.TerrainTiny },
        new() { Name = "terrain_sml", Member = (LoadedBase @base) => ref @base.TerrainSmall },
        new() { Name = "terrain_mdm", Member = (LoadedBase @base) => ref @base.TerrainMedium },
        new() { Name = "terrain_lrg", Member = (LoadedBase @base) => ref @base.TerrainLarge },
        new() { Name = "terrain_dyna_01", Member = (LoadedBase @base) => ref @base.TerrainDynamic1 },
        new() { Name = "terrain_dyna_02", Member = (LoadedBase @base) => ref @base.TerrainDynamic2 },
    ];

    public void ReadBase(IniFileReader ini)
    {
        LoadedBase @base = new();
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                string? name = ini.GetValueString();
                @base.Id = new IdString(name);
                @base.Nickname = new CacheString(name);
            }
            else if (ini.IsValue("strid_name"))
            {
                @base.IdsName = (StringId)ini.GetValueInt(0);
            }
            else if (ini.IsValue("file"))
            {
                @base.File = new CacheString(ini.GetValueString());
            }
            else if (ini.IsValue("system"))
            {
                @base.System = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("BGCS_base_run_by"))
            {
                @base.BaseRunBy = ini.GetValueString();
            }
            else if (ini.IsValue("autosave_forbidden"))
            {
                @base.AutosaveForbidden = ini.GetValueBool(0);
            }
            else
            {
                foreach (ReadBaseIdValue value in s_readBaseIdValues)
                {
                    if (ini.IsValue(value.Name))
                    {
                        value.Member(@base) = ArchetypeId.FromNickname(ini.GetValueString());
                        break;
                    }
                }
            }
        }

        if (@base.GetId().IsValid)
        {
            if (!Bases.TryAdd(@base.GetId(), @base))
            {
                GameLog.Error("Failed to insert new base into system DB due to ID collision.");
            }
        }
        else
        {
            GameLog.Error($"Failed to insert base \"{(@base.Nickname.GetString())}\" into system DB due to invalid ID.");
        }
    }

    public Universe.StarSystem? GetSystem(SystemId id)
    {
        if (!id.IsValid)
        {
            return null;
        }
        if (!Systems.TryGetValue(id, out LoadedStarSystem? system))
        {
            GameLog.Warning($"GetSystem(0X{id:X}) failed.");
            return null;
        }
        return system;
    }

    public SystemId GetSystemId(string? name)
    {
        SystemId id = SystemId.FromNickname(name);
        if (!Systems.ContainsKey(id))
        {
            GameLog.Warning($"GetSystemId({name}) failed.");
            return SystemId.None;
        }
        return id;
    }

    public Universe.Base? GetBase(BaseId id)
    {
        if (!id.IsValid)
        {
            return null;
        }
        if (!Bases.TryGetValue(id, out LoadedBase? @base))
        {
            GameLog.Warning($"GetBase(0X{id:X}) failed.");
            return null;
        }
        return @base;
    }

    public BaseId GetBaseId(string? name)
    {
        BaseId id = BaseId.FromNickname(name);
        if (!Bases.ContainsKey(id))
        {
            GameLog.Warning($"GetBaseId({name}) failed.");
            return BaseId.None;
        }
        return id;
    }
}

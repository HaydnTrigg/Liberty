using Liberty.Game.Server.Players;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Server;

public static class GameApi
{
    public abstract class CargoEnumerator
    {
        public abstract void Cargo(GoodId good, ushort id);
    }

    public static global::Liberty.Game.Content.ContentModule? DllLoadLibrary(string file)
    {
        string path = file.StartsWith('\\') || (file.Length > 1 && file[1] == ':') ? file :
            global::System.IO.Path.GetFullPath(PlayerFiles.MakePath(ServerModule.Current._dllPath, file, null));

        if (Controllers.IsModule(path, "Content"))
        {
            return global::Liberty.Game.Content.ContentModule.Load();
        }
        GameLog.Warning($"failed to load mission DLL '{path}'");
        return null;
    }

    public static void TranslateGoodToMessageIdPrefix(GoodId good, ref string prefix)
    {
        GoodInfo? goodInfo = GoodList.FindById(good);
        if (goodInfo == null)
        {
            return;
        }
        prefix = ((ICommReferrable)goodInfo).GetMessageIdPrefix();
    }

    public static void TranslateShipToMessageIdPrefix(ArchetypeId archetypeId, ref string prefix)
    {
        Archetype.Ship? ship = Archetype.GetShip(archetypeId);
        if (ship == null)
        {
            return;
        }
        prefix = ((ICommReferrable)ship).GetMessageIdPrefix();
    }

    public static void TranslateSystemToMessageIdPrefix(SystemId system, ref string prefix)
    {
        Universe.StarSystem? universeSystem = Universe.GetSystem(system);
        if (universeSystem == null)
        {
            return;
        }
        prefix = universeSystem.GetMessageIdPrefix();
    }

    public static bool SinglePlayer()
    {
        return GameMode.IsSinglePlayer();
    }

    public static void GetShipNameId(ArchetypeId archetypeId, ref StringId name)
    {
        if (!archetypeId.IsValid)
        {
            return;
        }

        Archetype.Ship? ship = Archetype.GetShip(archetypeId);
        if (ship == null)
        {
            return;
        }
        name = ship.IdsName;
    }

    public static void FindHardpoint(string? name, ArchetypeId archetypeId, ref Vector position, ref Matrix3 orientation)
    {
        Archetype.Ship? ship = Archetype.GetShip(archetypeId);
        if (ship == null)
        {
            return;
        }

        int archetype = 0;
        if (!Archetype.Load(ship.ArchetypeFile, ref archetype))
        {
            return;
        }

        Hierarchy.ArchetypeHardpointPosition(archetype, name, ref position, ref orientation);
        EngineHost.Engine.ReleaseArchetype(archetype);
    }

    public static void GetShipId(ref ArchetypeId archetypeId, string? nickname)
    {
        if (nickname == null || nickname.Length == 0)
        {
            return;
        }
        archetypeId = Archetype.GetShipId(new IdString(nickname));
    }

    public static void GetType(ArchetypeId archetypeId, ref ObjectType type)
    {
        if (!archetypeId.IsValid)
        {
            return;
        }
        Archetype.Ship? ship = Archetype.GetShip(archetypeId);
        if (ship == null)
        {
            return;
        }
        type = ship.Type;
    }

    public static void GetMaxHitPoints(ArchetypeId archetypeId, ref int hitPts)
    {
        if (!archetypeId.IsValid)
        {
            return;
        }
        Archetype.Solar? solar = Archetype.GetSolar(archetypeId);
        if (solar == null)
        {
            return;
        }
        hitPts = FloatToInt(solar.HitPoints);
    }

    public static void GetGoodProperties(GoodId good, ref float volume)
    {
        if (!good.IsValid)
        {
            return;
        }

        Archetype.Equipment? equipment = Archetype.GetEquipment(GoodList.GetArchetypeId(good));
        if (equipment == null)
        {
            return;
        }
        volume = equipment.Volume;
    }

    public static void IsCommodity(GoodId good, ref bool commodity)
    {
        GoodInfo? goodInfo = GoodList.FindById(good);
        if (goodInfo == null)
        {
            return;
        }
        commodity = goodInfo.Type == GoodType.Commodity;
    }

    public static void GetCargoHoldSize(ArchetypeId archetypeId, ref uint volume)
    {
        volume = 0;
        if (!archetypeId.IsValid)
        {
            return;
        }
        Archetype.Ship? ship = Archetype.GetShip(archetypeId);
        if (ship == null)
        {
            return;
        }
        volume = (uint)FloatToInt(ship.HoldSize);
    }

    public static bool GetLoadoutId(ref uint loadout, string? nickname)
    {
        if (nickname == null || nickname.Length == 0)
        {
            return false;
        }
        uint id = Loadout.GetId(nickname);
        if (id == 0)
        {
            return false;
        }
        loadout = id;
        return true;
    }

    public static void GetLoadout(EquipmentItemVector equipment, uint loadout)
    {
        if (loadout == 0)
        {
            return;
        }
        Loadout.Map? map = Loadout.Get(loadout);
        if (map == null)
        {
            return;
        }
        equipment.CopyFrom(map.Equipment);
    }

    public static void GetEquipmentId(ref ArchetypeId archetypeId, string? nickname)
    {
        if (nickname == null || nickname.Length == 0)
        {
            return;
        }
        archetypeId = Archetype.GetEquipmentId(new IdString(nickname));
    }

    public static bool GetGoodId(ref GoodId good, string? nickname)
    {
        if (nickname == null || nickname.Length == 0)
        {
            return false;
        }
        GoodInfo? goodInfo = GoodList.FindByNickname(nickname);
        if (goodInfo == null)
        {
            return false;
        }
        good = goodInfo.GoodId;
        return good.IsValid;
    }

    public static void TranslateArchetypeToGood(ArchetypeId archetypeId, ref GoodId good)
    {
        if (archetypeId == ArchetypeId.None)
        {
            return;
        }
        good = GoodList.GetGoodId(archetypeId);
    }

    public static void GetVoiceId(ref uint voice, string? nickname)
    {
        if (nickname == null || nickname.Length == 0)
        {
            return;
        }
        voice = NicknameId.Create(nickname);
    }

    public static bool GetCostumeId(ref int costumeId, string? nickname)
    {
        if (nickname == null || nickname.Length == 0)
        {
            return false;
        }
        CostumeDescription? found = CostumeDescriptions.Required.FindCostume(nickname);
        costumeId = found != null ? (int)found.Id : 0;
        return costumeId != 0;
    }

    public static global::Liberty.Files.FileSystems.FileSystem GetDataPath()
    {
        return global::Liberty.Files.FileSystems.DataFolder.RequiredFiles;
    }

    public static void GetGameTime(ref double seconds)
    {
        seconds = GameServer.GetGameTime();
    }

    public static bool NextSystemId(ref SystemId system)
    {
        Universe.StarSystem? universeSystem = Universe.GetFirstSystem();
        if (system != SystemId.None)
        {
            while (universeSystem != null)
            {
                bool found = universeSystem.GetId() == system;
                universeSystem = Universe.GetNextSystem();
                if (found)
                {
                    break;
                }
            }
        }

        if (universeSystem == null)
        {
            return false;
        }
        system = universeSystem.GetId();
        return true;
    }

    public static bool NextBaseId(ref BaseId @base)
    {
        Universe.Base? universeBase = Universe.GetFirstBase();
        if (@base != BaseId.None)
        {
            while (universeBase != null)
            {
                bool found = universeBase.GetId() == @base;
                universeBase = Universe.GetNextBase();
                if (found)
                {
                    break;
                }
            }
        }

        if (universeBase == null)
        {
            return false;
        }
        @base = universeBase.GetId();
        return true;
    }

    public static bool GetSystemId(ref SystemId system, string? nickname)
    {
        if (nickname == null || nickname.Length == 0)
        {
            return false;
        }
        SystemId id = Universe.GetSystemId(nickname);
        if (!id.IsValid)
        {
            return false;
        }
        system = id;
        return true;
    }

    public static bool GetBaseId(ref BaseId @base, string? nickname)
    {
        @base = BaseId.None;
        if (nickname == null || nickname.Length == 0)
        {
            return false;
        }

        BaseId id = Universe.GetBaseId(nickname);
        if (!id.IsValid)
        {
            return false;
        }
        @base = id;
        return true;
    }

    public static void BuildSystemReader(IniFileReader ini, SystemId system)
    {
        ini.Close();

        Universe.StarSystem? universeSystem = Universe.GetSystem(system);
        if (universeSystem == null)
        {
            return;
        }

        string path = "";
        Universe.GetFilename(ref path, universeSystem.GetFile());
        if (!ini.Open(path))
        {
            GameLog.Error($"missing System file '{path}'");
            return;
        }
    }

    public static void GetBaseNickname(ref string nickname, uint size, BaseId @base)
    {
        Universe.Base? universeBase = Universe.GetBase(@base);
        if (universeBase == null)
        {
            return;
        }
        string text = universeBase.GetNickname() ?? throw new global::System.InvalidOperationException("The base has no nickname.");
        uint needed = (uint)text.Length + 1;
        if (size < needed)
        {
            return;
        }
        nickname = text;
    }

    public static void GetBases(SystemId system, global::System.Span<BaseId> bases, uint maxBases, ref uint count)
    {
        uint found = 0;
        for (Universe.Base? @base = Universe.GetFirstBase(); @base != null; @base = Universe.GetNextBase())
        {
            if (@base.GetSystem() == system && found < maxBases)
            {
                bases[(int)found++] = @base.GetId();
            }
        }
        count = found;
    }

    public static bool GetSystem(ref SystemId system, BaseId @base)
    {
        system = SystemId.None;
        Universe.Base? universeBase = Universe.GetBase(@base);
        if (universeBase == null)
        {
            return false;
        }
        system = universeBase.GetSystem();
        return true;
    }

    public static void SetTimer(uint controller, TimerExpiredMessage expired, float seconds)
    {
        if (seconds < 0.0f)
        {
            return;
        }

        ControllerTimer timer = new();
        timer.Controller = controller;
        timer.Expired.CopyFrom(expired);
        timer.SecondsLeft = seconds;
        ServerModule.Current._timers.AddLast(timer);
    }

    public static uint GetNicknameId(string? nickname)
    {
        return NicknameId.Create(nickname);
    }

    public static void Save(ClientId client, StringId description)
    {
        if (GameMode.IsSinglePlayer() && ServerModule.Current.Players.IsLoggedIn(client))
        {
            if (description == FormattedStringIds.IdsSpace)
            {
                ServerModule.Current.Players[client].Save();
            }
            else
            {
                ServerModule.Current.Players[client].Save(description);
            }
        }
    }

    public static void GetNavMapScale(SystemId system, ref float scale)
    {
        scale = 0.0f;
        Universe.StarSystem? universeSystem = Universe.GetSystem(system);
        if (universeSystem == null)
        {
            return;
        }
        scale = universeSystem.GetNavMapScale();
    }

    internal const uint MaxFiredTimers = 128;

    public static void UpdateTimers(float delta)
    {
        global::System.Collections.Generic.LinkedListNode<ControllerTimer>[] fired = new global::System.Collections.Generic.LinkedListNode<ControllerTimer>[MaxFiredTimers];
        uint count = 0;

        global::System.Collections.Generic.LinkedList<ControllerTimer> timers = ServerModule.Current._timers;
        for (global::System.Collections.Generic.LinkedListNode<ControllerTimer>? node = timers.First; node != null; node = node.Next)
        {
            node.Value.SecondsLeft -= delta;
            if (count < MaxFiredTimers && node.Value.SecondsLeft < 0.0f)
            {
                fired[count++] = node;
                if (count == MaxFiredTimers)
                {
                    GameLog.Warning($"{(uint)timers.Count:x} timers are trying to fire on the same frame.  Only 64 will fire now.  " +
                        "The next ones will fire on the next frame.");
                }
            }
        }

        for (uint firedIndex = 0; firedIndex < count; firedIndex++)
        {
            Controllers.SendMessage(fired[firedIndex].Value.Controller, fired[firedIndex].Value.Expired);
            timers.Remove(fired[firedIndex]);
        }
    }

    public static void ReportFreeTerminal(int terminal)
    {
        ServerModule.Current._freeTerminal = terminal;
    }
}

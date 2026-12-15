using System.Collections.Generic;
using System.Collections.Immutable;
using Liberty.Game.Server.Bases;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Server.Players;

public class PlayerData
{
    private const int UncountedStackSize = 1000000;

    private const int MaximumAccountNameLength = 39;

    private const float MaximumDamageScale = 2.0f;

    protected virtual void Destruct()
    {
        Clear();
        EquipmentWhenLanding.Delete();
        EquipmentDescriptionList.Delete();
    }

    public void Delete() => Destruct();

    public ClientId GetClientId()
    {
        return Client;
    }

    public int GetReputation()
    {
        return ReputationId;
    }

    public Costume GetCostume()
    {
        return BaseCostume;
    }

    public float GetDamageScale()
    {
        return DamageScale;
    }

    public string AccountName = "";
    public SortedDictionary<CharacterId, CharacterData> Characters = new();
    public CharacterId CharacterFile = new();
    public ArchetypeId ShipArchetype;
    public float RelativeHealth;
    public List<CollisionGroupState> CollisionGroups = new();
    public EquipmentItemList EquipmentDescriptionList = new();
    public int Rank;
    public int MoneyNeededToNextRank;
    public Costume CommCostume = new();
    public string Voice = "";
    public Costume BaseCostume = new();
    public int ReputationId;
    public int Money;
    public int Worth;
    public ArchetypeId ShipArchetypeWhenLanding;
    public EquipmentItemList EquipmentWhenLanding = new();
    public bool SkipAutosave;
    public uint FailedSaveCount;
    public ClientId Client;
    public bool CheatReported;
    public Vector Position;
    public Matrix3 Orientation;
    public string WeaponGroups = "";
    public List<FormattedText> MissionLog = new();
    public InterfaceState InterfaceState;
    public SortedDictionary<uint, VisitState> Visits = new();
    public List<VisitEntry> NewVisits = new();
    public float DamageScale;
    public SubObjectIds.EquipmentIdMaker EquipmentIdMaker = new();
    public PlayerTradeOffer? TradeOffer;
    public ClientId TradePartner;
    public List<ClientId> TradeRequests = new();
    public SystemId System;
    public ObjectId Ship;
    public ObjectId CreatedShip;
    public BaseId Base;
    public BaseId LastBase;
    public BaseId EnteredBase;
    public RoomId Location;
    public Account? Account;
    public PlayerGroup? Group;
    public uint MissionId;
    public ClientId MissionSetBy;
    public BaseId LaunchBase;
    public IdString StartingRing = new();

    public bool ReadCharacter(string path, CharacterData data)
    {
        byte[]? text = PlayerFiles.ReadSaveGame(path);
        if (text == null)
        {
            return false;
        }

        bool found = false;
        IniFileReader ini = new IniFileReader();
        ini.OpenMemory(text, (uint)text.Length);
        while (ini.ReadHeader())
        {
            LoadingProgress.Refresh();
            if (!ini.IsHeader("Player"))
            {
                continue;
            }

            found = true;
            data.Position = default;
            data.Orientation = Matrix3.Identity;
            data.System = SystemId.None;
            data.Base = BaseId.None;
            data.Room = RoomId.None;
            data.Description = "";
            data.DescriptionStringId = StringId.None;
            data.Money = 1968;
            data.InterfaceState = InterfaceState.Default;
            data.WeaponGroups = "";
            data.Visits.Clear();
            CostumeReader commCostume = new CostumeReader(ref data.CommCostume);
            CostumeReader baseCostume = new CostumeReader(ref data.BaseCostume);

            int commentDepth = 0;
            while (ini.ReadValue())
            {
                if (ini.IsValue("/*"))
                {
                    commentDepth++;
                }
                else if (ini.IsValue("*/"))
                {
                    commentDepth--;
                }
                if (commentDepth > 0)
                {
                    continue;
                }

                if (ini.IsValue("name"))
                {
                    data.Name = PlayerFiles.HexToText(ini.GetValueString());
                }
                else if (ini.IsValue("description"))
                {
                    data.Description = PlayerFiles.HexToText(ini.GetValueString());
                }
                else if (ini.IsValue("descrip_strid"))
                {
                    data.DescriptionStringId = (StringId)ini.GetValueInt(0);
                }
                else if (ini.IsValue("tstamp"))
                {
                    data.TimeStamp = ini.IsValueEmpty(0) || ini.IsValueEmpty(1) ? 0 :
                        (ulong)(uint)ini.GetValueInt(0) << 32 | (uint)ini.GetValueInt(1);
                }
                else if (ini.IsValue("ship_archetype"))
                {
                    data.ShipArchetype = new ArchetypeId(LeadingNumber.Unsigned(ini.GetValueString()));
                    if (data.ShipArchetype == ArchetypeId.None)
                    {
                        data.ShipArchetype = Archetype.GetShipId(new IdString(ini.GetValueString()));
                    }
                    Archetype.Ship? ship = Archetype.GetShip(data.ShipArchetype);
                    if (ship != null)
                    {
                        ship.GetUndamagedCollisionGroupList(data.CollisionGroups);
                        ship.GetUndamagedCollisionGroupList(data.BaseCollisionGroups);
                    }
                }
                else if (ini.IsValue("system"))
                {
                    data.System = Universe.GetSystemId(ini.GetValueString());
                    if (data.System == SystemId.None)
                    {
                        GameLog.Error($"game ({ini.GetFileName()}) has invalid system name ({ini.GetValueString()}) in player file ({path})");
                    }
                }
                else if (ini.IsValue("base"))
                {
                    data.Base = Universe.GetBaseId(ini.GetValueString());
                    if (data.Base == BaseId.None)
                    {
                        GameLog.Error($"game ({ini.GetFileName()}) has invalid base name ({ini.GetValueString()}) in player file ({path})");
                    }
                }
                else if (ini.IsValue("last_base"))
                {
                    data.LastBase = Universe.GetBaseId(ini.GetValueString());
                    if (data.LastBase == BaseId.None)
                    {
                        GameLog.Error($"game ({ini.GetFileName()}) has invalid last_base name ({ini.GetValueString()}) in player file ({path})");
                    }
                }
                else if (ini.IsValue("location"))
                {
                    data.Room = new RoomId((uint)ini.GetValueInt(0));
                }
                else if (ini.IsValue("rank"))
                {
                    data.Rank = ini.GetValueInt(0);
                }
                else if (ini.IsValue("group") || ini.IsValue("initial_rep"))
                {
                    CharacterRelationCopier copier = new CharacterRelationCopier(data, Reputation.GetId(ini.GetValueString()));
                    data.Relations.Clear();
                    Reputation.Enumerate(copier);
                }
                else if (ini.IsValue("rep_group"))
                {
                    data.Affiliation = Reputation.GetId(ini.IsValueEmpty(0) ? "" : ini.GetValueString(0));
                }
                else if (ini.IsValue("house"))
                {
                    Reputation.Relation relation = new Reputation.Relation();
                    relation.Feelings = ini.GetValueFloat(0);
                    relation.Group = Reputation.GetId(ini.GetValueString(1));
                    data.Relations.Add(relation);
                }
                else if (ini.IsValue("voice"))
                {
                    data.Voice = ini.GetValueString();
                }
                else if (commCostume.Read(ini, "com_") || baseCostume.Read(ini, null))
                {
                }
                else if (ini.IsValue("money"))
                {
                    data.Money = FloatToInt(ini.GetValueFloat(0));
                }
                else if (ini.IsValue("pos"))
                {
                    data.Position.X = ini.GetValueFloat(0);
                    data.Position.Y = ini.GetValueFloat(1);
                    data.Position.Z = ini.GetValueFloat(2);
                }
                else if (ini.IsValue("rotate"))
                {
                    Vector angles = default;
                    angles.X = ini.GetValueFloat(0);
                    angles.Y = ini.GetValueFloat(1);
                    angles.Z = ini.GetValueFloat(2);
                    data.Orientation = OrientationMatrices.FromEulerAngles(angles);
                }
                else if (ini.IsValue("starting_ring"))
                {
                    data.StartingRing = new IdString(ini.GetValueString());
                }
                else if (ini.IsValue("equip") || ini.IsValue("base_equip") || ini.IsValue("cargo") ||
                    ini.IsValue("base_cargo"))
                {
                    bool atBase = ini.IsValue("base_equip") || ini.IsValue("base_cargo");
                    bool cargo = ini.IsValue("cargo") || ini.IsValue("base_cargo");
                    EquipmentItemList list = atBase ? data.BaseEquipment : data.Equipment;
                    list.Equip.Add(new EquipmentItem());
                    if (cargo)
                    {
                        Loadout.ReadCargoLine(ini, list.Equip[^1]);
                    }
                    else
                    {
                        Loadout.ReadEquipLine(ini, list.Equip[^1]);
                    }
                    list.Equip[^1].SetId(data.EquipmentIdMaker.CreateEquipmentId());
                }
                else if (ini.IsValue("collision_group"))
                {
                    ReadCollisionGroup(ini, data.ShipArchetype, data.CollisionGroups);
                }
                else if (ini.IsValue("base_collision_group"))
                {
                    ReadCollisionGroup(ini, data.ShipArchetype, data.BaseCollisionGroups);
                }
                else if (ini.IsValue("wg"))
                {
                    data.WeaponGroups += ini.GetLine();
                    data.WeaponGroups += "\n";
                }
                else if (ini.IsValue("hull_status"))
                {
                    data.HullStatus = ini.GetValueFloat(0);
                }
                else if (ini.IsValue("base_hull_status"))
                {
                    data.BaseHullStatus = ini.GetValueFloat(0);
                }
                else if (ini.IsValue("visit"))
                {
                    uint id = (uint)ini.GetValueInt(0);
                    data.Visits[id] = (VisitState)ini.GetValueInt(1);
                }
                else if (ini.IsValue("interface"))
                {
                    data.InterfaceState = (InterfaceState)ini.GetValueInt(0);
                }
                else if (ini.IsValue("log"))
                {
                    int index = 0;
                    data.MissionLog.Add(ReadFormattedText(ini, ref index));
                }
            }
        }

        if (BaseData.MakeLocationId(data.Base, "Deck2") == data.Room)
        {
            data.Room = BaseData.MakeLocationId(data.Base, "Deck");
        }
        return found;
    }

    public FormattedText ReadFormattedText(IniFileReader ini, ref int index, int depth = 0)
    {
        int valueCount = (int)ini.GetParameterCount();
        StringId stringId = (StringId)ini.GetValueInt((uint)index++);
        int count = ini.GetValueInt((uint)index++);

        FormattedText text = new FormattedText();
        text.BeginMadLib(stringId);
        for (int remaining = count; remaining > 0 && index + 3 <= valueCount; remaining--)
        {
            uint number = (uint)ini.GetValueInt((uint)index++);
            FormattedArgumentType type = (FormattedArgumentType)ini.GetValueInt((uint)index++);
            byte flags = (byte)ini.GetValueInt((uint)index++);

            FormattedText.Argument argument;
            if (type == FormattedArgumentType.Text)
            {
                if (depth == FormattedText.MaxNesting)
                {
                    index = valueCount;
                    break;
                }
                argument = new(ReadFormattedText(ini, ref index, depth + 1), flags);
            }
            else if (type == FormattedArgumentType.NavigationMarker)
            {
                argument = new(new FormattedText.NavigationMarker(), flags);
            }
            else
            {
                argument = new(type, number, flags);
            }
            text.Append(argument);
        }
        return text;
    }

    internal const float DegreesPerRadian = 57.2957763671875f;

    internal static readonly ImmutableArray<BodyPartKey> s_bodyParts =
    [
        new() { Key = "body", Part = CostumePart.Body },
        new() { Key = "head", Part = CostumePart.Head },
        new() { Key = "lefthand", Part = CostumePart.LeftHand },
        new() { Key = "righthand", Part = CostumePart.RightHand },
    ];

    internal static void WriteCostume(ISave save, string? prefix, in Costume costume)
    {
        Costume parts = costume;
        foreach (BodyPartKey bodyPart in s_bodyParts)
        {
            uint id = parts.Part(bodyPart.Part);
            if (id == 0)
            {
                continue;
            }
            Bodypart? part = CostumeDescriptions.Required.FindBodypart(bodyPart.Part, id);
            string? name = part != null ? part.GetName() : null;
            if (name != null)
            {
                save.WriteString(prefix + bodyPart.Key, name);
            }
        }
    }

    internal static void ReadCollisionGroup(IniFileReader ini, ArchetypeId shipArchetype, List<CollisionGroupState> groups)
    {
        CacheString name = new CacheString(ini.GetValueString(0));
        if (shipArchetype == ArchetypeId.None)
        {
            GameLog.Warning($"collision_group {((string)name)} specified BEFORE ship. Skipping.");
            return;
        }

        Archetype.Ship? ship = Archetype.GetShip(shipArchetype);
        Archetype.CollisionGroup? group = ship != null ? ship.GetGroupByName(name) : null;
        if (group == null)
        {
            GameLog.Warning($"collision_group({((string)name)}) not found on ship({(ship != null ? ship.Nickname.GetString() : "")}). Skipping.");
            return;
        }

        foreach (ref CollisionGroupState groupDescription in global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(groups))
        {
            if (groupDescription.Id == group.Id)
            {
                groupDescription.Health = ini.GetValueFloat(1);
                break;
            }
        }
    }

    internal static void WriteEquipment(SaveGameWriter writer, EquipmentItemList list, string? cargoKey, string? equipmentKey, bool all)
    {
        foreach (EquipmentItem item in list.Equip)
        {
            if (!all && item.GetTemporary())
            {
                continue;
            }
            Archetype.Equipment? equipment = Archetype.GetEquipment(item.GetArchetypeId());
            if (equipment == null)
            {
                continue;
            }

            string line;
            if (!item.IsEquipped())
            {
                string status = item.GetStatus() == 1.0f ? "" : PlayerFiles.SaveNumber(item.GetStatus());
                line = global::System.FormattableString.Invariant(
                    $"{equipment.GetId()}, {item.GetCount()}, , {status}, {(item.GetTemporary() ? 1 : 0)}");
                writer.WriteString(cargoKey, line);
            }
            else
            {
                if (item.IsInternal())
                {
                    line = $"{equipment.GetId()}, , {PlayerFiles.SaveNumber(item.GetStatus())}";
                }
                else
                {
                    line = $"{equipment.GetId()}, {(string)item.GetHardpoint()}, {PlayerFiles.SaveNumber(item.GetStatus())}";
                }
                writer.WriteString(equipmentKey, line);
            }
        }
    }

    internal static void WriteCollisionGroups(SaveGameWriter writer, Archetype.Ship? ship, List<CollisionGroupState> groups, string? key, bool damaged)
    {
        foreach (ref CollisionGroupState groupDescription in global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(groups))
        {
            if (damaged && groupDescription.Health >= 1.0f)
            {
                continue;
            }
            Archetype.CollisionGroup? group = ship != null ? ship.GetGroupById(groupDescription.Id) : null;
            if (group != null)
            {
                writer.WriteString(key, $"{(string)group.Part}, {PlayerFiles.SaveNumber(groupDescription.Health)}");
            }
        }
    }

    public void WriteFormattedText(ref string line, FormattedText text)
    {
        int count = 0;
        for (FormattedText.Argument? value = text.Arguments; value != null; value = value.Next)
        {
            count++;
        }

        line += $"{(uint)text.StringId}, {(uint)count}";
        for (FormattedText.Argument? value = text.Arguments; value != null; value = value.Next)
        {
            line += $", {value.Number}, {(uint)value.Type}, {(uint)value.Index}";
            if (value.Type == FormattedArgumentType.Text)
            {
                line += ",";
                WriteFormattedText(ref line, value.RequiredText);
            }
        }
    }

    public bool WriteSave(string? file, string? description, StringId stringId)
    {
        if (!GameMode.IsSinglePlayer())
        {
            if (CheatReported)
            {
                return false;
            }
            CheatReason reason = FindCheat(this);
            if (reason != CheatReason.None)
            {
                ReportCheat(reason);
                CheatReported = true;
                SendNullPacket();
                return false;
            }
        }

        if (!GameMode.IsSinglePlayer() && RelativeHealth <= 0.0f)
        {
            ReloadShipData();
        }
        FlushVisits();

        string temporaryPath = PlayerFiles.GetAccountsPath() + "\\temp.fl";
        string path = PlayerFiles.MakePath(PlayerFiles.GetAccountPath(AccountName), file, GameMode.IsMultiplayerServer() ? null : PlayerFiles.FileExtension);
        string target = GameMode.IsSinglePlayer() ? path : temporaryPath;

        using SaveGameWriter? writer = SaveGameWriter.Open(target);
        if (writer == null)
        {
            GameLog.Warning($"Failed to open {target} for writing");
            return false;
        }
        ServerModule.Current._lastSaveFile = target;

        writer.WriteHeader("Player");
        if (description != null)
        {
            writer.WriteString("description", PlayerFiles.TextToHex(description));
        }
        if (stringId != StringId.None)
        {
            writer.WriteUint("descrip_strid", (uint)stringId);
        }
        writer.WriteLine(null);

        global::System.DateTime now = global::System.DateTime.Now;
        now = now.AddTicks(-(now.Ticks % global::System.TimeSpan.TicksPerMillisecond));
        ulong fileTime = (ulong)global::System.DateTime.SpecifyKind(now, global::System.DateTimeKind.Utc).ToFileTimeUtc();
        writer.WriteString("tstamp", $"{(uint)(fileTime >> 32)},{(uint)fileTime}");

        Reputation.Relation[] relations = new Reputation.Relation[Reputation.GroupCount() + 1];
        FormattedText firstName = new FormattedText();
        FormattedText lastName = new FormattedText();
        string? name = null;
        ReputationGroupId affiliation = ReputationGroupId.None;
        uint vibeRank = 0;
        byte relationCount = 0;
        Reputation.Vibe.Get(ReputationId, ref affiliation, ref vibeRank, ref relationCount, relations, firstName, lastName, ref name);
        writer.WriteString("name", PlayerFiles.TextToHex(name != null ? name : ""));
        if (GameMode.IsSinglePlayer())
        {
            vibeRank = (uint)Rank;
        }
        writer.WriteUint("rank", vibeRank);
        for (uint relationIndex = 0; relationIndex < relationCount; relationIndex++)
        {
            string nickname = "";
            Reputation.GetNickname(ref nickname, relations[(int)relationIndex].Group);
            writer.WriteString("house", $"{PlayerFiles.SaveNumber(relations[(int)relationIndex].Feelings)}, {nickname}");
        }
        if (affiliation != ReputationGroupId.None)
        {
            string nickname = "";
            Reputation.GetNickname(ref nickname, affiliation);
            writer.WriteString("rep_group", nickname);
        }

        writer.WriteInt("money", Money);
        writer.WriteLine(null);

        writer.WriteString("voice", Voice);
        WriteCostume(writer, "com_", CommCostume);
        WriteCostume(writer, "", BaseCostume);
        writer.WriteLine(null);

        Universe.StarSystem? systemInfo = Universe.GetSystem(System);
        if (systemInfo != null)
        {
            writer.WriteString("system", systemInfo.GetNickname());
        }

        if (Ship == ObjectId.None && !Base.IsValid)
        {
            Base = LastBase;
        }

        Vector shipPosition = new Vector(0.0f, 0.0f, 0.0f);
        Matrix3 shipOrientation = default;
        shipOrientation = Matrix3.Identity;

        Universe.Base? baseInfo = Universe.GetBase(Base);
        if (baseInfo != null)
        {
            writer.WriteString("base", baseInfo.GetNickname());
            writer.WriteLine(null);

            if (!GameMode.IsSinglePlayer())
            {
                CharacterData data = GetOrAddCharacter(CharacterFile);
                data.BaseHullStatus = RelativeHealth;
                data.BaseCollisionGroups.Clear();
                data.BaseCollisionGroups.AddRange(CollisionGroups);
                data.BaseEquipment.CopyFrom(EquipmentDescriptionList);
            }
        }
        else if (ServerSpace.GetLiveObject(Ship) is SpaceObject @object)
        {
            if (!GameMode.IsSinglePlayer())
            {
                Ship? shipObject = @object.GetCommonObject() as Ship;
                RemotePhysicsController? controller =
                    shipObject != null ? shipObject.Controller as RemotePhysicsController : null;
                if (controller != null)
                {
                    shipPosition = controller.SimulationState.SampleCount != 0 ? controller.SimulationState.Position.Samples[0] : @object.GetPosition();
                }
            }
            else
            {
                shipPosition = @object.GetPosition();
            }
            writer.WriteString("pos", $"{PlayerFiles.SaveNumber(shipPosition.X)},{PlayerFiles.SaveNumber(shipPosition.Y)},{PlayerFiles.SaveNumber(shipPosition.Z)}");

            shipOrientation = @object.GetOrientation();
            float x;
            float y;
            float z;
            EulerAngles.FromMatrix(out x, out y, out z, shipOrientation, false);
            writer.WriteString("rotate",
                $"{PlayerFiles.SaveNumber(x * DegreesPerRadian)},{PlayerFiles.SaveNumber(y * DegreesPerRadian)},{PlayerFiles.SaveNumber(z * DegreesPerRadian)}");
            writer.WriteLine(null);
        }

        if (Location != RoomId.None)
        {
            writer.WriteUint("location", Location.Value);
        }

        Archetype.Ship? shipArchetype = ShipArchetype != ArchetypeId.None ? Archetype.GetShip(ShipArchetype) : null;
        if (shipArchetype != null)
        {
            writer.WriteString("ship_archetype", $"{shipArchetype.GetId()}");
            if (RelativeHealth < 1.0f)
            {
                writer.WriteFloat("hull_status", RelativeHealth);
            }
            WriteCollisionGroups(writer, shipArchetype, CollisionGroups, "collision_group", true);
            writer.WriteLine(null);
        }
        WriteEquipment(writer, EquipmentDescriptionList, "cargo", "equip", GameMode.IsSinglePlayer());
        writer.WriteLine(null);

        Universe.Base? lastBaseObject = Universe.GetBase(LastBase);
        if (!GameMode.IsSinglePlayer() && lastBaseObject != null)
        {
            CharacterData data = GetOrAddCharacter(CharacterFile);
            writer.WriteString("last_base", lastBaseObject.GetNickname());
            writer.WriteLine(null);
            writer.WriteFloat("base_hull_status", data.BaseHullStatus);
            WriteCollisionGroups(writer, Archetype.GetShip(ShipArchetype), data.BaseCollisionGroups, "base_collision_group",
                false);
            writer.WriteLine(null);
            WriteEquipment(writer, data.BaseEquipment, "base_cargo", "base_equip", false);
            writer.WriteLine(null);
        }

        writer.WriteLine(WeaponGroups);
        writer.WriteLine(null);
        foreach ((uint id, VisitState visit) in Visits)
        {
            writer.WriteString("visit", $"{id}, {(byte)visit}");
        }
        writer.WriteLine(null);
        foreach (FormattedText text in MissionLog)
        {
            string line = "";
            WriteFormattedText(ref line, text);
            writer.WriteString("log", line);
        }
        writer.WriteLine(null);
        writer.WriteUint("interface", (uint)InterfaceState);
        writer.WriteLine(null);

        Controllers.SendToAll(new WriteSaveMessage { Client = Client, File = writer.File });
        if (GameMode.IsSinglePlayer())
        {
            GameServer.SaveGameTime(writer);
        }

        if (writer.Failed())
        {
            GameLog.Warning($"Error writing {target}");
            writer.Close();
            PlayerFiles.DeleteFile(target);
            return false;
        }

        writer.Close();

        if (!GameMode.IsSinglePlayer())
        {
            PlayerFiles.DeleteFile(path);
            try
            {
                global::System.IO.File.Move(temporaryPath, path);
            }
            catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException)
            {
            }

            CharacterData data = GetOrAddCharacter(CharacterFile);
            data.HullStatus = RelativeHealth;
            data.Equipment.CopyFrom(EquipmentDescriptionList);
            data.EquipmentIdMaker.CopyFrom(EquipmentIdMaker);
            data.CollisionGroups.Clear();
            data.CollisionGroups.AddRange(CollisionGroups);
            data.Money = Money;
            data.Rank = (int)vibeRank;
            CharacterData.CopyVisits(data.Visits, Visits);
            data.WeaponGroups = WeaponGroups;
            data.Base = Base;
            data.LastBase = LastBase;
            data.Position = shipPosition;
            data.Orientation = shipOrientation;
            data.ShipArchetype = ShipArchetype;
            data.Room = Location;
            data.System = System;
            CharacterData.CopyFormattedTextList(data.MissionLog, MissionLog);
            data.StartingRing = StartingRing;
            data.CommCostume = CommCostume;
            data.Voice = Voice;
            data.BaseCostume = BaseCostume;
            data.InterfaceState = InterfaceState;
            data.Relations.Clear();
            for (uint relationIndex = 0; relationIndex < relationCount; relationIndex++)
            {
                data.Relations.Add(relations[(int)relationIndex]);
            }

            if (Account != null)
            {
                foreach (ClientId other in Account.Clients)
                {
                    if (other != Client && ServerModule.Current.Players[other].Characters.TryGetValue(CharacterFile, out CharacterData? copy))
                    {
                        copy.CopyFrom(data);
                    }
                }
            }
        }
        return true;
    }

    public void Save()
    {
        if (GameMode.IsMultiplayerServer())
        {
            if (!HasCharacter() || System == SystemId.None)
            {
                return;
            }
            if (!Characters.TryGetValue(CharacterFile, out CharacterData? current))
            {
                return;
            }

            string text = global::System.DateTime.Now.ToString("MM'/'dd'/'yy HH':'mm':'ss", global::System.Globalization.CultureInfo.InvariantCulture);
            WriteSave(current.FileName, text, StringId.None);
            return;
        }

        bool allowed = true;
        if (Base.IsValid)
        {
            Universe.Base? baseInfo = Universe.GetBase(Base);
            if (baseInfo != null && baseInfo.IsAutosaveForbidden())
            {
                allowed = false;
            }
        }
        if (!SkipAutosave && allowed)
        {
            CharacterId name = new CharacterId(PlayerFiles.AutosaveName);
            SaveGame(name, null, PlayerFiles.AutosaveStringId);
            return;
        }
        SkipAutosave = false;
    }

    public void Save(StringId stringId)
    {
        CharacterId name = new CharacterId();
        if (SaveGame(name, null, stringId))
        {
            try
            {
                global::System.IO.File.Copy(ServerModule.Current._lastSaveFile, PlayerFiles.MakePath(PlayerFiles.GetAccountPath(AccountName), PlayerFiles.AutosaveName, PlayerFiles.FileExtension), overwrite: true);
            }
            catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException)
            {
            }
        }
    }

    public bool SaveGame(in CharacterId name, string? description, StringId stringId)
    {
        string file = "";
        if (name.IsValid())
        {
            file = name.FileName;
            int dot = file.IndexOf('.');
            if (dot != -1)
            {
                file = file.Substring(0, dot);
            }
        }
        else
        {
            string directory = PlayerFiles.GetAccountPath(AccountName);

            short number = (short)GameRandom.Next(0x8000);
            for (int tries = 1; tries <= 200; tries++, number++)
            {
                string candidate = $"Save{(int)number:x4}";
                string path = PlayerFiles.MakePath(directory, candidate, PlayerFiles.FileExtension);
                if (!global::System.IO.Path.Exists(path) && global::System.IO.Directory.Exists(global::System.IO.Path.GetDirectoryName(path)))
                {
                    file = candidate;
                    break;
                }
            }
        }

        if (!WriteSave(file, description, stringId))
        {
            FailedSaveCount++;
            return false;
        }
        ReloadCharacter(file);
        return true;
    }

    public void SetSkipAutosave()
    {
        SkipAutosave = true;
    }

    public void SendNullPacket()
    {
        if (!GameMode.IsSinglePlayer())
        {
            ServerModule.Current.Client.SendPacket(Client, null);
        }
    }

    public bool CheckPosition(in Vector position)
    {
        if (GameMode.IsSinglePlayer())
        {
            return true;
        }

        ServerObject? @object = (ServerObject?)ServerSpace.GetLiveObject(Ship);
        if (@object == null)
        {
            return true;
        }

        double x = position.X;
        double y = position.Y;
        double z = position.Z;
        if (x * x + y * y + z * z > MaxDistanceFromSystemCenter * MaxDistanceFromSystemCenter)
        {
            @object.ObjectDestroyed(DestroyType.Fuse, Ship);
            return false;
        }
        return true;
    }

    public void UpdateWorth()
    {
        Worth = GetAssetValue();
    }

    public int GetAssetValue()
    {
        ServerBaseInfo? baseInfo = GetPlayerBase(Base);
        if (baseInfo == null)
        {
            return 0;
        }

        int total = Money;
        foreach (EquipmentItem item in EquipmentDescriptionList.Equip)
        {
            ArchetypeId archetypeId = item.GetArchetypeId();
            GoodId good = GoodList.GetGoodId(archetypeId);
            if (good == GoodId.None)
            {
                continue;
            }

            float price = baseInfo.GetPrice(good);
            long each;
            if (GoodList.IsCombinable(archetypeId))
            {
                each = FloatToLong(price);
            }
            else
            {
                each = DoubleToLong((double)CargoValue * price + (double)0.499999f);
            }
            int amount = (int)(each * item.GetCount());
            if (amount > MaxMoney || total > MaxMoney)
            {
                total = MaxMoney;
            }
            else
            {
                total += amount;
            }
        }

        int shipPrice = 0;
        if (ShipArchetype.IsValid)
        {
            GoodInfo? shipGood = GoodList.Get().FindByShipArchetype(ShipArchetype);
            if (shipGood != null)
            {
                shipPrice = DoubleToInt((double)ShipValue * baseInfo.GetPrice(shipGood.GoodId));
            }
        }

        if (shipPrice > MaxMoney || total > MaxMoney)
        {
            return MaxMoney;
        }
        return total + shipPrice;
    }

    public bool IsOverloaded()
    {
        Archetype.Ship? archetype = Archetype.GetShip(ShipArchetype);
        if (archetype == null)
        {
            return false;
        }
        return EquipmentDescriptionList.GetCargoSpaceOccupied() > archetype.HoldSize;
    }

    public void StoreLandingEquipment()
    {
        ShipArchetypeWhenLanding = ShipArchetype;
        EquipmentWhenLanding.CopyFrom(EquipmentDescriptionList);
    }

    public bool NotSoldOnBase()
    {
        ServerBaseInfo? baseInfo = GetPlayerBase(Base);
        if (baseInfo == null)
        {
            return false;
        }

        EquipmentItemList shipEquipment = new EquipmentItemList();
        if (ShipArchetypeWhenLanding != ShipArchetype)
        {
            GoodInfo? shipGood = null;
            foreach (MarketGoodInfo entry in baseInfo.Data.Market.Values)
            {
                if (!MarketGoodInfo.IsSoldByBase(entry))
                {
                    continue;
                }
                GoodInfo? good = GoodList.FindById(entry.GoodId);
                if (good == null || good.Type != GoodType.Ship)
                {
                    continue;
                }
                GoodInfo? hull = GoodList.FindById(good.HullGoodId);
                if (hull != null && hull.ShipArchetypeId == ShipArchetype)
                {
                    shipGood = good;
                    break;
                }
            }
            if (shipGood == null)
            {
                return true;
            }
            shipEquipment.CopyFrom(shipGood.Loadout);
        }

        EquipmentItemList equipment = EquipmentDescriptionList.Clone();
        if (ShipArchetypeWhenLanding == ShipArchetype)
        {
            foreach (EquipmentItem item in EquipmentDescriptionList.Equip)
            {
                if (EquipmentWhenLanding.FindEquipmentItem(item.GetId()) != null)
                {
                    equipment.RemoveEquipmentItem(item.GetId(), -1);
                }
            }
        }

        foreach (EquipmentItem item in equipment.Equip)
        {
            ArchetypeId archetypeId = item.GetArchetypeId();
            if (Archetype.GetEquipment(archetypeId) == null)
            {
                return true;
            }

            GoodId good = GoodList.GetGoodId(archetypeId);
            MarketGoodInfo? market = good != GoodId.None ? baseInfo.GetMarketGood(good) : null;
            if (market != null && MarketGoodInfo.IsSoldByBase(market))
            {
                continue;
            }

            if (CountItems(EquipmentDescriptionList, archetypeId) > CountItems(EquipmentWhenLanding, archetypeId))
            {
                if (ShipArchetypeWhenLanding == ShipArchetype || CountItems(shipEquipment, archetypeId) <= 0)
                {
                    return true;
                }
            }
        }
        return false;
    }

    public bool EquipmentExceedsClass()
    {
        Archetype.Ship? ship = Archetype.GetShip(ShipArchetype);
        if (ship == null)
        {
            return false;
        }

        int shieldIndex = GetHardpointTypeIndex(ShieldClasses, GetBestHardpointType(ship, ShieldClasses));
        int gunIndex = GetHardpointTypeIndex(GunClasses, GetBestHardpointType(ship, GunClasses));

        foreach (EquipmentItem item in EquipmentDescriptionList.Equip)
        {
            if (item.GetHardpoint().Value == EquipmentItem.CargoBayHardpointName.Value)
            {
                continue;
            }
            Archetype.Equipment? equipment = Archetype.GetEquipment(item.GetArchetypeId());
            if (equipment == null)
            {
                continue;
            }

            Archetype.ClassType type = equipment.GetClassType();
            if (type == Archetype.ClassType.ShieldGenerator)
            {
                if (GetHardpointTypeIndex(ShieldClasses, equipment.GetHardpointType()) < shieldIndex)
                {
                    return true;
                }
            }
            if (type == Archetype.ClassType.Gun)
            {
                Archetype.Gun gun = (Archetype.Gun)equipment;
                HardpointType best = HardpointType.None;
                int count = gun.GetHardpointTypeCount();
                for (int typeIndex = 0; typeIndex < count; typeIndex++)
                {
                    if (gun.GetHardpointTypeByIndex(typeIndex) > best)
                    {
                        best = gun.GetHardpointTypeByIndex(typeIndex);
                    }
                }
                if (GetHardpointTypeIndex(GunClasses, best) < gunIndex)
                {
                    return true;
                }
            }
        }
        return false;
    }

    public void ReportCheat(CheatReason reason)
    {
        string name = Narrow(GetCharacterName());
        string accountText = Narrow(AccountName);
        string? reasonText = s_cheatReasons[(int)reason];

        GameLog.Write(Liberty.Platform.LogSeverity.Error, $"LOG: Possible cheating detected ({reasonText}) by {name} ({accountText})!");

        RenderDisplayList displayList = new RenderDisplayList();
        displayList.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Universe)));
        displayList.Nodes.Add(new RdlEntry(new TextNode(ServerModule.Current._cheatMessage, -1)));
        displayList.Nodes.Add(new RdlEntry(new TextNode(GetCharacterName(), -1)));
        BinaryRdlWriter writer = new BinaryRdlWriter();
        uint size = 0;
        byte[] cheatChat = ServerModule.Current._cheatChat;
        if (writer.WriteBuffer(displayList, cheatChat, (uint)cheatChat.Length, ref size))
        {
            ServerModule.Current.Server.SubmitChat(new ChatId(), size, cheatChat, ChatId.Universe, null);
        }

        global::System.DateTime time = global::System.DateTime.Now;
        try
        {
            global::System.IO.File.AppendAllText(PlayerFiles.MakePath(PlayerFiles.GetAccountsPath(), "cheaters.log", null),
                $"{time.Month}/{time.Day}/{time.Year} {time.Hour:D2}:{time.Minute:D2}:{time.Second:D2} Possible cheating detected ({reasonText}) by {name}({accountText})\r\n",
                global::System.Text.Encoding.Latin1);
        }
        catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException)
        {
        }
    }

    public static CheatReason FindCheat(PlayerData player)
    {
        if (player.Base == BaseId.None)
        {
            return CheatReason.None;
        }
        if (player.EquipmentExceedsClass())
        {
            return CheatReason.Class;
        }
        if (player.NotSoldOnBase())
        {
            return CheatReason.NotSold;
        }
        if (player.GetAssetValue() > player.Worth)
        {
            return CheatReason.Assets;
        }
        if (player.IsOverloaded())
        {
            return CheatReason.Overloaded;
        }
        return CheatReason.None;
    }

    internal const double MaxDistanceFromSystemCenter = 750000.0;

    internal static readonly ImmutableArray<string?> s_cheatReasons =
    [
        "None",
        "Ship Related",
        "Ship or Equipment not sold on base",
        "Equipment exceeds ship specs",
        "Ship capacity exceeded",
    ];

    internal static global::System.ReadOnlySpan<HardpointType> ShieldClasses =>
    [
        HardpointType.FighterShieldSpecial10, HardpointType.EliteShieldSpecial10, HardpointType.FreighterShieldSpecial10,
        HardpointType.FighterShieldSpecial9, HardpointType.EliteShieldSpecial9, HardpointType.FreighterShieldSpecial9,
        HardpointType.FighterShieldSpecial8, HardpointType.EliteShieldSpecial8, HardpointType.FreighterShieldSpecial8,
        HardpointType.FighterShieldSpecial7, HardpointType.EliteShieldSpecial7, HardpointType.FreighterShieldSpecial7,
        HardpointType.FighterShieldSpecial6, HardpointType.EliteShieldSpecial6, HardpointType.FreighterShieldSpecial6,
        HardpointType.FighterShieldSpecial5, HardpointType.EliteShieldSpecial5, HardpointType.FreighterShieldSpecial5,
        HardpointType.FighterShieldSpecial4, HardpointType.EliteShieldSpecial4, HardpointType.FreighterShieldSpecial4,
        HardpointType.FighterShieldSpecial3, HardpointType.EliteShieldSpecial3, HardpointType.FreighterShieldSpecial3,
        HardpointType.FighterShieldSpecial2, HardpointType.EliteShieldSpecial2, HardpointType.FreighterShieldSpecial2,
        HardpointType.FighterShieldSpecial1, HardpointType.EliteShieldSpecial1, HardpointType.FreighterShieldSpecial1,
        HardpointType.None
    ];

    internal static global::System.ReadOnlySpan<HardpointType> GunClasses =>
    [
        HardpointType.GunSpecial10, HardpointType.TurretSpecial10,
        HardpointType.GunSpecial9, HardpointType.TurretSpecial9,
        HardpointType.GunSpecial8, HardpointType.TurretSpecial8,
        HardpointType.GunSpecial7, HardpointType.TurretSpecial7,
        HardpointType.GunSpecial6, HardpointType.TurretSpecial6,
        HardpointType.GunSpecial5, HardpointType.TurretSpecial5,
        HardpointType.GunSpecial4, HardpointType.TurretSpecial4,
        HardpointType.GunSpecial3, HardpointType.TurretSpecial3,
        HardpointType.GunSpecial2, HardpointType.TurretSpecial2,
        HardpointType.GunSpecial1, HardpointType.TurretSpecial1,
        HardpointType.None
    ];

    internal static HardpointType GetBestHardpointType(Archetype.Ship ship, global::System.ReadOnlySpan<HardpointType> types)
    {
        for (int typeIndex = 0; types[typeIndex] != HardpointType.None; typeIndex++)
        {
            if (ship.GetLegalHardpoints(types[typeIndex]) != null)
            {
                return types[typeIndex];
            }
        }
        return HardpointType.None;
    }

    internal static int GetHardpointTypeIndex(global::System.ReadOnlySpan<HardpointType> types, HardpointType type)
    {
        int typeIndex = 0;
        while (types[typeIndex] != type && types[typeIndex] != HardpointType.None)
        {
            typeIndex++;
        }
        return typeIndex;
    }

    internal static int CountItems(EquipmentItemList list, ArchetypeId archetypeId)
    {
        int count = 0;
        foreach (EquipmentItem item in list.Equip)
        {
            if (item.GetArchetypeId() == archetypeId && item.GetCount() > 0 && item.GetCount() < UncountedStackSize)
            {
                count += item.GetCount();
            }
        }
        return count;
    }

    internal static string Narrow(string? text)
    {
        string narrow = "";
        foreach (char character in text ?? "")
        {
            if (character == '\0')
            {
                break;
            }
            narrow += (char)(byte)character;
        }
        return narrow;
    }

    internal static ServerBaseInfo? GetPlayerBase(BaseId @base)
    {
        if (@base == BaseId.None)
        {
            return null;
        }
        BaseDatabase? database = BaseDatabase.Get();
        return database != null ? database.GetBase(@base) : null;
    }

    public PlayerData()
    {
        ShipArchetype = ArchetypeId.None;
        RelativeHealth = 0.0f;
        Rank = 0;
        MoneyNeededToNextRank = 0;
        ReputationId = -1;
        Money = 0;
        Worth = 0;
        ShipArchetypeWhenLanding = ArchetypeId.None;
        SkipAutosave = false;
        FailedSaveCount = 0;
        Client = ClientId.None;
        CheatReported = false;
        InterfaceState = default;
        DamageScale = 1.0f;
        TradeOffer = null;
        TradePartner = ClientId.None;
        System = SystemId.None;
        Ship = ObjectId.None;
        CreatedShip = ObjectId.None;
        Base = BaseId.None;
        LastBase = BaseId.None;
        EnteredBase = BaseId.None;
        Location = RoomId.None;
        Account = null;
        Group = null;
        MissionId = 0;
        MissionSetBy = ClientId.None;
        LaunchBase = BaseId.None;
        AccountName = "";
        Position = default;
        Orientation = Matrix3.Identity;
    }

    public bool HasCharacter()
    {
        if (GameMode.IsMultiplayerServer())
        {
            return CharacterFile.IsValid();
        }
        return true;
    }

    public void Clear()
    {
        StopTradeRequest(true);
        foreach (ClientId requester in TradeRequests)
        {
            PlayerData other = ServerModule.Current.Players[requester];
            if (other.TradePartner != ClientId.None)
            {
                ServerModule.Current.Client.PlayerStopTradeRequest(other.TradePartner, ServerModule.Current.Players[other.Client].Ship);
                other.TradePartner = ClientId.None;
            }
        }
        TradeRequests.Clear();

        if (ReputationId != -1)
        {
            Reputation.Vibe.Free(ReputationId);
            ReputationId = -1;
        }

        AccountName = "";
        Characters.Clear();
        ShipArchetype = ArchetypeId.None;
        RelativeHealth = 0.0f;
        EquipmentDescriptionList.Equip.Clear();
        CollisionGroups.Clear();
        CommCostume = new Costume();
        Voice = "";
        BaseCostume = new Costume();
        Position = default;
        Orientation = Matrix3.Identity;
        Money = 666;
        SkipAutosave = false;
        FailedSaveCount = 0;
        if (Account != null)
        {
            Account.Clients.RemoveAll(other => other == Client);
        }
        Client = ClientId.None;
        CheatReported = false;

        EquipmentIdMaker.Reset();
        System = SystemId.None;
        Ship = ObjectId.None;
        CreatedShip = ObjectId.None;
        Base = BaseId.None;
        EnteredBase = BaseId.None;
        LastBase = BaseId.None;
        Location = RoomId.None;
        LaunchBase = BaseId.None;
        StartingRing = new IdString("NO WHERE");
        CharacterFile.Invalidate();
        Group = null;
        MissionSetBy = ClientId.None;
        Visits.Clear();
    }

    public LoginResponseCode Load(string? accountPath, LoginRequest request, ClientId clientId)
    {
        string accountId = request.Account;

        Account = ServerModule.Current.Players.FindAccountFromName(ref accountId);
        if (Account != null)
        {
            if (Account.Locked)
            {
                return LoginResponseCode.Locked;
            }
            if (!Account.Enabled)
            {
                return LoginResponseCode.Banned;
            }
        }

        Client = clientId;
        if (Account != null)
        {
            Account.Clients.Add(clientId);
        }

        AccountName = accountId.Length > MaximumAccountNameLength ? accountId[..MaximumAccountNameLength] : accountId;

        LoginResponseCode result = LoginResponseCode.NoFolder;
        if (global::System.IO.Path.Exists(accountPath))
        {
            string restartFile = SaveFileName(PlayerFiles.RestartName);
            bool restart = false;
            foreach (string file in PlayerFiles.ListFolder(accountPath, "*", PlayerFiles.FileExtension, ListKind.All))
            {
                if (LoadCharacter(accountPath, file))
                {
                    result = LoginResponseCode.Accepted;
                    if (!restart && global::Liberty.Files.Text.AsciiLowerCaseComparer.Instance.Equals(file, restartFile))
                    {
                        restart = true;
                    }
                }
            }

            if (GameMode.IsSinglePlayer())
            {
                if (!restart && ServerModule.Current.Players.CreateRestartFile(accountPath) && LoadCharacter(accountPath, restartFile))
                {
                    result = LoginResponseCode.Accepted;
                }
            }
            else
            {
                result = LoginResponseCode.Accepted;
                ServerReport.Log($"Login on account {accountId} (\"{accountPath}\")\n");

                if (Account != null)
                {
                    Account.Id = accountPath;
                }
            }
        }

        System = SystemId.None;
        Ship = ObjectId.None;
        CreatedShip = ObjectId.None;
        Base = BaseId.None;
        EnteredBase = BaseId.None;
        LastBase = BaseId.None;
        Location = RoomId.None;
        Account = ServerModule.Current.Players.FindAccountFromName(ref accountId);
        LaunchBase = BaseId.None;
        return result;
    }

    public bool LoadCharacter(string? directory, string file)
    {
        CharacterId id = new(file);
        CharacterData data = GetOrAddCharacter(id);

        string path = PlayerFiles.MakePath(directory, file, null);
        if (ReadCharacter(path, data))
        {
            data.FileName = file;
            return true;
        }

        GameLog.Warning($"Failed to load saved game {path}");
        Characters.Remove(id);
        return false;
    }

    public void ReloadCharacter(string? file)
    {
        string name = PlayerFiles.MakePath(null, file, GameMode.IsMultiplayerServer() ? null : PlayerFiles.FileExtension);
        string path = PlayerFiles.MakePath(PlayerFiles.GetAccountPath(AccountName), name, null);

        CharacterId id = new(name);
        CharacterData data = GetOrAddCharacter(id);
        if (ReadCharacter(path, data))
        {
            data.FileName = name;
            return;
        }
        Characters.Remove(id);
    }

    public void GetCharacterList(CharacterListPacket packet)
    {
        if (GameMode.IsMultiplayerServer() && HasCharacter())
        {
            Save();
            ServerModule.Current.Players.Cleanup(Client);
        }

        foreach ((CharacterId id, CharacterData data) in Characters)
        {
            CharacterSet.CharacterInfo character = new CharacterSet.CharacterInfo();

            character.Id = id;
            character.IsRestart = IsSaveFile(data.FileName, PlayerFiles.RestartName);
            character.IsAutoSave = IsSaveFile(data.FileName, PlayerFiles.AutosaveName);
            character.InUse = PlayedByOtherClient(id);
            character.Name = data.Name;
            character.Description = data.Description;
            character.DescriptionIds = data.DescriptionStringId;
            character.FileTimeLow = (uint)data.TimeStamp;
            character.FileTimeHigh = (uint)(data.TimeStamp >> 32);
            if (character.IsAutoSave)
            {
                character.Description = "";
                character.DescriptionIds = PlayerFiles.AutosaveStringId;
            }
            character.ShipArchetype = data.ShipArchetype;
            character.Money = (uint)data.Money;
            character.HullStatus = data.HullStatus;
            character.Equipment.CopyFrom(data.Equipment);
            character.CollisionGroups.Clear();
            character.CollisionGroups.AddRange(data.CollisionGroups);
            character.System = data.System;
            character.Base = data.Base;
            character.Room = data.Room;
            character.Voice = NicknameId.Create(data.Voice);
            character.Rank = (uint)data.Rank;
            character.CommCostume = data.CommCostume;
            character.BaseCostume = data.BaseCostume;

            MetaNode<CharacterSet.CharacterInfo>? previous = null;
            MetaNode<CharacterSet.CharacterInfo>? node = null;
            while (packet.Characters.Traverse(ref node))
            {
                if (IsListedBefore(character, node.RequiredData))
                {
                    break;
                }
                previous = node;
            }
            if (node != null)
            {
                packet.Characters.InsertAfter(previous, character);
            }
            else
            {
                packet.Characters.Append(character);
            }
        }

        packet.FailedSaves = FailedSaveCount;
        FailedSaveCount = 0;
    }

    public bool PlayedByOtherClient(in CharacterId id)
    {
        if (Account == null)
        {
            return false;
        }
        foreach (ClientId other in Account.Clients)
        {
            if (other != Client && ServerModule.Current.Players[other].CharacterFile == id)
            {
                return true;
            }
        }
        return false;
    }

    public void DestroyCharacter(in CharacterId id, ClientId clientId)
    {
        if (PlayedByOtherClient(id))
        {
            return;
        }

        if (CharacterFile == id)
        {
            DeselectCharacter(clientId);
        }

        if (!Characters.TryGetValue(id, out CharacterData? found))
        {
            return;
        }

        string file = found.FileName;
        if (IsSaveFile(file, PlayerFiles.RestartName))
        {
            return;
        }

        string path = PlayerFiles.MakePath(PlayerFiles.GetAccountPath(AccountName), file, null);
        file = PlayerFiles.AsciiLower(file);
        found.FileName = file;

        string fileName = file;
        ServerModule.Current.Players.DeleteCharacterFromId(ref fileName);
        PlayerFiles.DeleteFile(path);
        Characters.Remove(id);

        if (!GameMode.IsSinglePlayer())
        {
            ServerReport.Log($"Delete character on account {AccountName} (\"{path}\")\n");
        }
    }

    public void DeselectCharacter(ClientId clientId)
    {
        if (GameMode.IsSinglePlayer() || !CharacterFile.IsValid())
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[clientId];
        ServerModule.Current.Players.Cleanup(clientId);
        Controllers.SendToAll(new LogoutMessage { Client = clientId });
        if (player.Group != null)
        {
            player.Group.HandleClientLogout(clientId);
        }
        foreach (ClientId client in ServerModule.Current.Players.ClientIds)
        {
            if (ServerModule.Current.Players.IsLoggedIn(client) && client != clientId)
            {
                ServerModule.Current.Client.PlayerIsLeavingServer(client, clientId);
            }
        }
        Controllers.SendToAll(new LoginMessage { Client = clientId });
        CharacterFile.Invalidate();
    }

    public bool SelectCharacter(in CharacterId id, ClientId clientId)
    {
        PlayerData player = ServerModule.Current.Players[clientId];
        if (!Characters.TryGetValue(id, out CharacterData? data) || PlayedByOtherClient(id))
        {
            return false;
        }

        if (!GameMode.IsSinglePlayer())
        {
            uint groupId = ServerModule.Current.Players.GetGroupId(clientId);

            if (CharacterFile.IsValid())
            {
                ServerModule.Current.Players.Cleanup(clientId);
                if (id != CharacterFile)
                {
                    Controllers.SendToAll(new LogoutMessage { Client = clientId });
                    if (player.Group != null)
                    {
                        player.Group.HandleClientLogout(clientId);
                        groupId = 0;
                    }
                    foreach (ClientId client in ServerModule.Current.Players.ClientIds)
                    {
                        if (ServerModule.Current.Players.IsLoggedIn(client) && client != clientId)
                        {
                            ServerModule.Current.Client.PlayerIsLeavingServer(client, clientId);
                        }
                    }
                    Controllers.SendToAll(new LoginMessage { Client = clientId });
                }
            }

            CharacterFile = id;

            string name = data.Name;
            foreach (ClientId client in ServerModule.Current.Players.ClientIds)
            {
                if (!ServerModule.Current.Players.IsLoggedIn(client))
                {
                    continue;
                }
                PlayerData other = ServerModule.Current.Players[client];
                if (!other.HasCharacter())
                {
                    continue;
                }

                uint otherRank = 0;
                Reputation.Vibe.GetRank(other.GetReputation(), ref otherRank);
                uint otherGroupId = ServerModule.Current.Players.GetGroupId(client);
                if (client != clientId)
                {
                    ServerModule.Current.Client.SendPlayerList(clientId, other.GetCharacterName(), client, true);
                    ServerModule.Current.Client.SendPlayerGroup(clientId, client, otherGroupId);
                    ServerModule.Current.Client.SendPlayerRank(clientId, client, otherRank);
                    ServerModule.Current.Client.SendPlayerSystem(clientId, client, other.System);
                }
                ServerModule.Current.Client.SendPlayerList(client, name, clientId, false);
                ServerModule.Current.Client.SendPlayerGroup(client, clientId, groupId);
                ServerModule.Current.Client.SendPlayerRank(client, clientId, (uint)data.Rank);
                ServerModule.Current.Client.SendPlayerSystem(client, clientId, data.System);
            }
        }

        byte[] text = PlayerFiles.ReadSaveGame(PlayerFiles.MakePath(PlayerFiles.GetAccountPath(AccountName), data.FileName, null)) ?? [];
        IniFileReader ini = new IniFileReader();
        ini.OpenMemory(text, (uint)text.Length);
        if (GameMode.IsSinglePlayer())
        {
            GameServer.LoadGameTime(ini);
        }

        Base = data.Base;
        LastBase = data.LastBase;
        Location = data.Room;
        if (Base.IsValid)
        {
            LastBase = Base;
            Universe.Base? baseInfo = Universe.GetBase(Base);
            System = baseInfo != null ? baseInfo.GetSystem() : data.System;
        }
        else
        {
            System = data.System;
        }

        if (ReputationId != -1)
        {
            Reputation.Vibe.Free(ReputationId);
            ReputationId = -1;
        }
        Reputations.AllocateId(ref ReputationId);
        Reputation.Vibe.Alloc(ReputationId);
        Reputation.Vibe.SetClientId(ReputationId, clientId);
        FormattedText empty = new FormattedText();
        Reputation.Vibe.Set(ReputationId, data.Affiliation, (uint)data.Rank, (byte)data.Relations.Count,
            global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(data.Relations), empty, empty, data.Name);

        CommCostume = data.CommCostume;
        Voice = data.Voice;
        BaseCostume = data.BaseCostume;
        Position = data.Position;
        Orientation = data.Orientation;
        ShipArchetype = data.ShipArchetype;
        RelativeHealth = data.HullStatus;
        EquipmentDescriptionList.CopyFrom(data.Equipment);
        CollisionGroups.Clear();
        CollisionGroups.AddRange(data.CollisionGroups);
        Money = data.Money;
        EquipmentIdMaker.CopyFrom(data.EquipmentIdMaker);
        FailedSaveCount = 0;
        Location = RoomId.None;
        Ship = ObjectId.None;
        CreatedShip = ObjectId.None;
        LaunchBase = BaseId.None;
        SkipAutosave = false;
        StartingRing = data.StartingRing;
        Rank = data.Rank;
        WeaponGroups = data.WeaponGroups;
        CharacterData.CopyVisits(Visits, data.Visits);
        CharacterData.CopyFormattedTextList(MissionLog, data.MissionLog);
        InterfaceState = data.InterfaceState;

        SendVisits(clientId);
        ServerModule.Current.Client.SendSetWeaponGroup(clientId, WeaponGroups);
        SendMissionLog(clientId);
        ServerModule.Current.Client.SendSetInterfaceState(clientId, InterfaceState);

        CharacterLoadedMessage message = new CharacterLoadedMessage { Client = clientId, Ini = ini };
        Controllers.SendToAll(message);
        return true;
    }

    public bool CreateCharacter(NewCharacterRequest request)
    {
        string name = request.Name;
        string encoded = PlayerFiles.EncodeName(name);
        string fileName = encoded + "." + PlayerFiles.FileExtension;
        string path = PlayerFiles.MakePath(PlayerFiles.GetAccountPath(AccountName), encoded, PlayerFiles.FileExtension);

        NewCharacterOptions.Faction? faction = NewCharacterOptions.TheDatabase.FindFaction(request.Nickname);
        NewCharacterOptions.Package? package = NewCharacterOptions.TheDatabase.FindPackage(request.Package);
        NewCharacterOptions.Base? @base = NewCharacterOptions.TheDatabase.FindBase(request.Base);
        NewCharacterOptions.Pilot? pilot = NewCharacterOptions.TheDatabase.FindPilot(request.Pilot);
        if (faction == null && package == null && @base == null && pilot == null)
        {
            return false;
        }

        bool created = false;
        using SaveGameWriter? writer = SaveGameWriter.Open(path);
        if (writer != null)
        {
            string templatePath = global::System.IO.Path.Join(global::System.IO.Path.GetDirectoryName(global::System.Environment.ProcessPath),
                GameMode.IsSinglePlayer() ? "NewCharacter.fl" : "MPNewCharacter.fl");

            byte[]? templateText = PlayerFiles.ReadSaveGame(templatePath);
            IniFileReader ini = new IniFileReader();
            if (templateText != null)
            {
                ini.OpenMemory(templateText, (uint)templateText.Length);
                if (faction != null && package != null && @base != null && pilot != null)
                {
                    while (ini.ReadHeader())
                    {
                        writer.WriteHeader(ini.GetHeader());
                        while (ini.ReadValue())
                        {
                            string? key = ini.GetValueName();
                            if (string.Equals(key, "%%Package%%", global::System.StringComparison.OrdinalIgnoreCase))
                            {
                                writer.WriteString("ship_archetype", package.Ship);
                                Loadout.Map? loadout = Loadout.Get(Loadout.GetId(package.Loadout));
                                if (loadout == null)
                                {
                                    continue;
                                }
                                foreach (EquipmentItem item in loadout.Equipment.Equip)
                                {
                                    Archetype.Equipment? equipment = Archetype.GetEquipment(item.GetArchetypeId());
                                    if (equipment == null)
                                    {
                                        continue;
                                    }
                                    if (item.IsEquipped())
                                    {
                                        writer.WriteString("equip", $"{equipment.GetId()}, {(string)item.GetHardpoint()}");
                                    }
                                    else
                                    {
                                        writer.WriteString("cargo", global::System.FormattableString.Invariant($"{equipment.GetId()}, {item.GetCount()}"));
                                    }
                                }
                                continue;
                            }

                            string values = "";
                            uint count = ini.GetParameterCount();
                            for (uint parameterIndex = 0; parameterIndex < count; parameterIndex++)
                            {
                                if (parameterIndex != 0)
                                {
                                    values += ", ";
                                }

                                string? value = ini.GetValueString(parameterIndex);
                                string replaced = "";
                                if (value != null && value.StartsWith('%'))
                                {
                                    if (string.Equals(value, "%%Name%%", global::System.StringComparison.OrdinalIgnoreCase))
                                    {
                                        replaced = PlayerFiles.TextToHex(name);
                                        value = replaced;
                                    }
                                    else if (string.Equals(value, "%%Faction%%", global::System.StringComparison.OrdinalIgnoreCase))
                                    {
                                        value = faction.ReputationGroup;
                                    }
                                    else if (string.Equals(value, "%%Money%%", global::System.StringComparison.OrdinalIgnoreCase))
                                    {
                                        replaced = package.Money.ToString(global::System.Globalization.CultureInfo.InvariantCulture);
                                        value = replaced;
                                    }
                                    else if (string.Equals(value, "%%Base_Costume%%", global::System.StringComparison.OrdinalIgnoreCase))
                                    {
                                        value = pilot.BaseCostume;
                                    }
                                    else if (string.Equals(value, "%%Comm_Costume%%", global::System.StringComparison.OrdinalIgnoreCase))
                                    {
                                        value = pilot.CommCostume;
                                    }
                                    else if (string.Equals(value, "%%Voice%%", global::System.StringComparison.OrdinalIgnoreCase))
                                    {
                                        value = pilot.Voice;
                                    }
                                    else if (string.Equals(value, "%%Home_System%%", global::System.StringComparison.OrdinalIgnoreCase))
                                    {
                                        Universe.Base? home = Universe.GetBase(@base.Id);
                                        if (home != null)
                                        {
                                            Universe.StarSystem? homeSystem = Universe.GetSystem(home.GetSystem());
                                            if (homeSystem != null)
                                            {
                                                value = homeSystem.GetNickname();
                                            }
                                        }
                                    }
                                    else if (string.Equals(value, "%%Home_Base%%", global::System.StringComparison.OrdinalIgnoreCase))
                                    {
                                        value = @base.Nickname;
                                    }
                                }
                                values += value;
                            }
                            writer.WriteString(key, values);
                        }
                        writer.WriteLine(null);
                    }
                    created = true;
                }
                ini.Close();
            }
            writer.Close();
        }

        if (created)
        {
            ReloadCharacter(fileName);
            if (!GameMode.IsSinglePlayer())
            {
                ServerReport.Log($"Create character on account {AccountName} (\"{path}\")\n");
            }
        }
        return created;
    }

    public void ReloadShipData()
    {
        if (!GameMode.IsMultiplayerServer())
        {
            GameLog.Error("ReloadShipData is not valid in single player");
        }

        Base = LastBase;
        CharacterData data = GetOrAddCharacter(CharacterFile);
        RelativeHealth = data.BaseHullStatus;
        CollisionGroups.Clear();
        CollisionGroups.AddRange(data.BaseCollisionGroups);

        EquipmentItemList equipment = new EquipmentItemList();
        foreach (EquipmentItem item in data.BaseEquipment.Equip)
        {
            if (item.IsEquipped())
            {
                equipment.Equip.Add(item.Clone());
            }
        }
        foreach (EquipmentItem item in EquipmentDescriptionList.Equip)
        {
            if (item.IsEquipped())
            {
                continue;
            }
            Archetype.Equipment? archetype = Archetype.GetEquipment(item.GetArchetypeId());
            if (archetype == null)
            {
                continue;
            }
            Archetype.ClassType type = archetype.GetClassType();
            if (type == Archetype.ClassType.ShieldBattery || type == Archetype.ClassType.RepairKit || type == Archetype.ClassType.Munition ||
                type == Archetype.ClassType.Mine || type == Archetype.ClassType.CounterMeasure)
            {
                equipment.Equip.Add(item.Clone());
            }
        }

        EquipmentDescriptionList.CopyFrom(equipment);
        data.BaseEquipment.CopyFrom(EquipmentDescriptionList);
        data.Equipment.CopyFrom(EquipmentDescriptionList);
    }

    public void SetDifficultyScale(float scale)
    {
        DamageScale = scale > 0.0f ? scale : 0.0f;
        DamageScale = DamageScale < MaximumDamageScale ? DamageScale : MaximumDamageScale;
    }

    public ArchetypeId GetShipArchetype()
    {
        return ShipArchetype;
    }

    public void SetShipArchetype(ArchetypeId archetypeId)
    {
        if (archetypeId != ArchetypeId.None && Archetype.GetShip(archetypeId) == null)
        {
            return;
        }

        if (ShipArchetype != archetypeId)
        {
            CollisionGroups.Clear();
            if (archetypeId.IsValid)
            {
                Archetype.Ship? archetype = Archetype.GetShip(archetypeId);
                if (archetype != null)
                {
                    archetype.GetUndamagedCollisionGroupList(CollisionGroups);
                }
                else
                {
                    GameLog.Error($"Error retrieving ship type {archetypeId}");
                }
            }
        }

        ShipArchetype = archetypeId;
        ServerModule.Current.Client.SendSetShipArchetype(Client, archetypeId);
        Controllers.SendToAll(new ShipChangedMessage { Client = Client });
    }

    public float GetRelativeHealth()
    {
        return RelativeHealth;
    }

    public void SetHullStatus(float status, bool notify)
    {
        RelativeHealth = status;
        if (notify)
        {
            ServerModule.Current.Client.SendSetHullStatus(Client, status);
        }
    }

    public ref readonly Vector GetPosition()
    {
        return ref Position;
    }

    public ref readonly Matrix3 GetOrientation()
    {
        return ref Orientation;
    }

    public EquipmentItemList GetEquipmentDescriptionList()
    {
        return EquipmentDescriptionList;
    }

    public void SetEquipment(EquipmentItemList list)
    {
        if (!HasCharacter())
        {
            return;
        }

        EquipmentDescriptionList.CopyFrom(list);
        foreach (EquipmentItem item in EquipmentDescriptionList.Equip)
        {
            if (item.GetId() == SubObjectIds.None)
            {
                item.SetId(EquipmentIdMaker.CreateEquipmentId());
            }
        }

        EquipmentItemVector equipment = new EquipmentItemVector(EquipmentDescriptionList);
        ServerModule.Current.Client.SendSetEquipment(Client, equipment);
        Controllers.SendToAll(new PlayerChangedMessage { Client = Client });
    }

    public List<CollisionGroupState> GetCollisionGroups()
    {
        return CollisionGroups;
    }

    public void SetCollisionGroups(List<CollisionGroupState> groups)
    {
        CollisionGroups.Clear();
        CollisionGroups.AddRange(groups);
        ServerModule.Current.Client.SendSetCollisionGroups(Client, CollisionGroups);
    }

    public void SetGroupHealth(ushort id, float health)
    {
        foreach (ref CollisionGroupState group in global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(CollisionGroups))
        {
            if (group.Id == id)
            {
                group.Health = health;
                return;
            }
        }
    }

    public ushort AddItem(ArchetypeId archetypeId, in CacheString hardpoint, int count, float status, bool equipped, bool mission, bool notify)
    {
        if (!HasCharacter())
        {
            return SubObjectIds.None;
        }

        bool combine = GoodList.IsCombinable(archetypeId) && !mission;
        EquipmentItem? stack = combine ? EquipmentDescriptionList.FindMatchingCargo(archetypeId, 0, 1.0f) : null;
        ushort id = stack != null ? stack.GetId() : EquipmentIdMaker.CreateEquipmentId();

        EquipmentItem item = new EquipmentItem();
        item.SetArchetypeId(archetypeId);
        item.SetId(id);
        item.SetHardpoint(hardpoint);
        item.SetCount(count);
        item.SetStatus(status);
        item.SetEquipped(equipped);
        item.SetTemporary(mission);
        bool combined = EquipmentDescriptionList.AddEquipmentItem(item, combine);

        if (notify)
        {
            ServerModule.Current.Client.SendAddItem(Client, combined, item);
        }
        Controllers.SendToAll(new PlayerChangedMessage { Client = Client });
        return id;
    }

    public void ModifyItem(ushort id, in CacheString hardpoint, int count, float status, bool equipped)
    {
        if (!HasCharacter())
        {
            return;
        }

        EquipmentItem? item = EquipmentDescriptionList.FindEquipmentItem(id);
        if (item == null)
        {
            GameLog.Error(global::System.FormattableString.Invariant(
                $"PlayerData.ModifyItem: CLI({Client}) ID(0x{id:X}) NEW_STATUS({status:F6}). Couldn't find item, expect strange inventory behavior"));
            return;
        }

        item.SetHardpoint(hardpoint);
        item.SetCount(count);
        item.SetStatus(status);
        item.SetEquipped(equipped);
        Controllers.SendToAll(new PlayerChangedMessage { Client = Client });
    }

    public void RemoveItem(ushort id, int count, bool notify)
    {
        if (!HasCharacter())
        {
            return;
        }

        ItemRemoval result = EquipmentDescriptionList.RemoveEquipmentItem(id, count);
        if (notify)
        {
            ServerModule.Current.Client.SendRemoveItem(Client, result, id, (uint)count);
        }
        Controllers.SendToAll(new PlayerChangedMessage { Client = Client });
    }

    public ushort AddCargo(ArchetypeId archetypeId, int count, float status, bool mission, bool notify)
    {
        return AddItem(archetypeId, EquipmentItem.CargoBayHardpointName, count, status, false, mission, notify);
    }

    public void RemoveCargo(ArchetypeId good, int count, float health, bool notify)
    {
        EquipmentItem? cargo = EquipmentDescriptionList.FindMatchingCargo(good, count, health);
        if (cargo != null)
        {
            RemoveItem(cargo.GetId(), count, notify);
        }
        else
        {
            GameLog.Warning("Tried to remove cargo player doesn't have!");
        }
    }

    public void PrepareLaunch()
    {
    }

    public int GetMoney()
    {
        if (Money < 0)
        {
            return 0;
        }
        return Money > MaxMoney ? MaxMoney : Money;
    }

    public void SetMoney(int amount)
    {
        if (!HasCharacter())
        {
            return;
        }

        if (amount < 0)
        {
            amount = 0;
        }
        else if (amount > MaxMoney)
        {
            amount = MaxMoney;
        }
        Money = amount;
        ServerModule.Current.Client.SendSetCash(Client, (uint)amount);
        Controllers.SendToAll(new PlayerChangedMessage { Client = Client });
    }

    public void AdjustCash(int amount, bool earned)
    {
        if (earned)
        {
            Worth += amount;
        }

        int cash = Money + amount;
        if (!HasCharacter())
        {
            return;
        }

        if (cash < 0)
        {
            cash = 0;
        }
        else if (cash > MaxMoney)
        {
            cash = MaxMoney;
        }
        Money = cash;
        ServerModule.Current.Client.SendSetCash(Client, (uint)cash);
        Controllers.SendToAll(new PlayerChangedMessage { Client = Client });
    }

    public int GetRank()
    {
        return Rank;
    }

    private const string GetCharacterNameBadName = ">>>BAD   NAME<<<";

    public string GetCharacterName()
    {
        FormattedText first = new FormattedText();
        FormattedText second = new FormattedText();
        string? name = GetCharacterNameBadName;
        if (!Reputation.Vibe.GetName(ReputationId, first, second, ref name))
        {
            name = GetCharacterNameBadName;
        }
        return name;
    }

    public void AddVisit(uint id, VisitState visit)
    {
        NewVisits.Add(new VisitEntry() { Id = id, Visit = visit });
    }

    public CharacterData GetOrAddCharacter(in CharacterId id)
    {
        if (!Characters.TryGetValue(id, out CharacterData? data))
        {
            data = new CharacterData();
            Characters.Add(id, data);
        }
        return data;
    }

    public void SetVisit(uint id, VisitState visit)
    {
        Visits[id] = visit | Visits.GetValueOrDefault(id);
    }

    public bool VisitAllowed(uint id, VisitState visit)
    {
        VisitState state = visit | Visits.GetValueOrDefault(id);
        return !state.HasFlag(VisitState.Wreck | VisitState.WreckLooted);
    }

    public void FlushVisits()
    {
        foreach (VisitEntry visit in NewVisits)
        {
            SetVisit(visit.Id, visit.Visit | VisitState.WreckLooted);
        }
        NewVisits.Clear();
    }

    public void SendVisits(ClientId recipient)
    {
        List<VisitEntry> visits = new(Visits.Count);
        foreach ((uint id, VisitState visit) in Visits)
        {
            visits.Add(new VisitEntry() { Id = id, Visit = visit });
        }
        ServerModule.Current.Client.SendSetVisitedState(recipient, visits);
    }

    public void SetWeaponGroups(string groups)
    {
        WeaponGroups = groups;
    }

    public void SetMissionLog(MissionLogData log)
    {
        if (log.Change == MissionLogChange.Clear)
        {
            MissionLog.Clear();
        }
        else if (log.Change == MissionLogChange.Prepend)
        {
            foreach (FormattedText text in log.Entries)
            {
                MissionLog.Insert(0, text.Clone());
            }
        }
    }

    public void SendMissionLog(ClientId recipient)
    {
        MissionLogData log = new MissionLogData();
        log.Change = MissionLogChange.Prepend;
        CharacterData.CopyFormattedTextList(log.Entries, MissionLog);
        ServerModule.Current.Client.SendSetMissionLog(recipient, log);
    }

    public void RequestTrade(ClientId other)
    {
        StopTradeRequest(true);

        PlayerData partner = ServerModule.Current.Players[other];
        if (partner.Client != ClientId.None)
        {
            partner.TradeRequests.Add(Client);
            TradePartner = other;
            ServerModule.Current.Client.PlayerRequestTrade(other, Ship);
        }
    }

    public void StopTradeRequest(bool remove)
    {
        if (TradePartner == ClientId.None)
        {
            return;
        }

        ServerModule.Current.Client.PlayerStopTradeRequest(TradePartner, ServerModule.Current.Players[Client].Ship);
        if (remove)
        {
            ServerModule.Current.Players[TradePartner].TradeRequests.RemoveAll(requester => requester == Client);
        }
        TradePartner = ClientId.None;
    }

    public void TerminateTrade()
    {
        if (TradeOffer != null)
        {
            ServerModule.Current.Server.TerminateTrade(Client, TradeResult.Stopped);
        }
    }

    public const int MaxMoney = 999999999;

    public const float ShipValue = 0.8f;

    public const float CargoValue = 0.3f;

    internal static bool IsListedBefore(CharacterSet.CharacterInfo first, CharacterSet.CharacterInfo second)
    {
        if (first.IsRestart != second.IsRestart)
        {
            return first.IsRestart;
        }
        if (first.IsAutoSave != second.IsAutoSave)
        {
            return first.IsAutoSave;
        }
        return ((ulong)first.FileTimeHigh << 32 | first.FileTimeLow) > ((ulong)second.FileTimeHigh << 32 | second.FileTimeLow);
    }

    internal static string SaveFileName(string? name)
    {
        return name + "." + PlayerFiles.FileExtension;
    }

    internal static bool IsSaveFile(string? file, string? name)
    {
        return global::Liberty.Files.Text.AsciiLowerCaseComparer.Instance.Equals(SaveFileName(name), file);
    }
}

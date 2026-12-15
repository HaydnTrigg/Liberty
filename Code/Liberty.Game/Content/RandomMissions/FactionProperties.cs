using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Liberty.Game.Server.Bases;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.RandomMissions;

public class FactionProperties : ICommReferrable
{
    public List<uint> NpcShips = new();

    public ConnectionType JumpPreference;

    public ScanParameters Scan = new();

    public List<GoodId> Goods = new();

    public FactionLegality Legality;

    public bool Singular;

    public SortedDictionary<uint, uint> Formations = new();

    public List<Costume> Costumes = new();

    public List<uint> Voices = new();

    public int McCostume;

    public CommReferrableState CommReferrableState { get; } = new();

    public FactionProperties()
    {
        JumpPreference = ConnectionType.Any;
        Legality = FactionLegality.Unknown;
        Singular = true;
        McCostume = 0;
    }

    public void GetFormation(uint id, ref uint formation)
    {
        if (Formations.TryGetValue(id, out uint found))
        {
            formation = found;
        }
    }

    public void PickCostume(Gender gender, ref Costume costume)
    {
        List<uint> matches = new();
        for (uint costumeIndex = 0; costumeIndex < (uint)Costumes.Count; costumeIndex++)
        {
            Gender costumeGender = Gender.None;
            Gameflow.GetCostumeSkeletonGender(Costumes[(int)costumeIndex], ref costumeGender);
            if (gender == costumeGender)
            {
                matches.Add(costumeIndex);
            }
        }

        if (matches.Count == 0)
        {
            return;
        }

        costume = Costumes[(int)matches[GameRandom.Index(matches.Count)]];
    }

    public void PickVoice(VoiceFlags flags, ref uint voice)
    {
        List<uint> candidates = new(Voices);
        while (candidates.Count != 0)
        {
            int candidateIndex = GameRandom.ElementIndex(candidates);
            VoiceInfo? info = VoiceProperties.FindVoice(candidates[candidateIndex]);
            if (info != null && info.Has(flags))
            {
                voice = candidates[candidateIndex];
                return;
            }

            candidates.RemoveAt(candidateIndex);
        }
    }

    public void PickGender(ref Gender gender)
    {
        uint males = 0;
        foreach (uint voice in Voices)
        {
            VoiceInfo? info = VoiceProperties.FindVoice(voice);
            if (info != null && info.Has(VoiceFlags.Male))
            {
                males++;
            }
        }

        if (Voices.Count == 0)
        {
            return;
        }

        gender = (uint)GameRandom.Index(Voices.Count) < males ? Gender.Male : Gender.Female;
    }

    public static void Load(IniFileReader ini)
    {
        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("FactionProps"))
            {
                continue;
            }

            FactionProperties properties = new();
            FactionNames names = new();
            ReputationGroupId group = ReputationGroupId.None;

            while (ini.ReadValue())
            {
                if (ini.IsValue("affiliation"))
                {
                    Reputations.GetReputationGroup(ref group, ini.GetValueString());
                    names.Read(ini);
                }
                else if (ini.IsValue("scan_announce"))
                {
                    properties.Scan.Announce = ini.GetValueBool(0);
                }
                else if (ini.IsValue("formation"))
                {
                    uint id = NicknameId.Create(ini.GetValueString(0));
                    uint formation = NicknameId.Create(ini.GetValueString(1));
                    properties.Formations.TryAdd(id, formation);
                }
                else if (ini.IsValue("scan_chance"))
                {
                    properties.Scan.Chance = ini.GetValueFloat(0);
                }
                else if (ini.IsValue("npc_ship"))
                {
                    properties.NpcShips.Add(NicknameId.Create(ini.GetValueString()));
                }
                else if (ini.IsValue("scan_for_cargo"))
                {
                    ScanCargo cargo = new();
                    GoodId good = GoodId.None;
                    GameApi.GetGoodId(ref good, ini.GetValueString(0));
                    SpaceObjects.GetArchetypeId(good, ref cargo.Archetype);

                    int level = ini.GetValueInt(1);
                    if (level >= 0 && level <= 2)
                    {
                        cargo.Level = level;
                    }

                    properties.Scan.Cargo.AddUnique(cargo);
                }
                else if (((ICommReferrable)properties).ReadCommIniData(ini))
                {
                }
                else if (ini.IsValue("mc_costume"))
                {
                    GameApi.GetCostumeId(ref properties.McCostume, ini.GetValueString(0));
                }
                else if (ini.IsValue("space_costume"))
                {
                    Costume costume = new();
                    SpaceNpc.ReadCostume(ref costume, ini);
                    properties.Costumes.Add(costume);
                }
                else if (ini.IsValue("voice"))
                {
                    uint voice = 0;
                    GameApi.GetVoiceId(ref voice, ini.GetValueString());
                    properties.Voices.Add(voice);
                }
                else if (names.Read(ini))
                {
                }
                else if (ini.IsValue("jump_preference"))
                {
                    string preference = ini.GetValueString(0) ?? "";
                    if (preference == "jumpgate")
                    {
                        properties.JumpPreference = ConnectionType.JumpGate;
                    }
                    else
                    {
                        properties.JumpPreference = preference == "jumphole" ? ConnectionType.JumpHole : ConnectionType.Any;
                    }
                }
                else if (ini.IsValue("Legality"))
                {
                    if (string.Equals(ini.GetValueString(0), "lawful", StringComparison.OrdinalIgnoreCase))
                    {
                        properties.Legality = FactionLegality.Lawful;
                    }
                    else if (string.Equals(ini.GetValueString(0), "unlawful", StringComparison.OrdinalIgnoreCase))
                    {
                        properties.Legality = FactionLegality.Unlawful;
                    }
                }
                else if (ini.IsValue("nickname_plurality"))
                {
                    if (string.Equals(ini.GetValueString(0), "singular", StringComparison.OrdinalIgnoreCase))
                    {
                        properties.Singular = true;
                    }
                    else if (string.Equals(ini.GetValueString(0), "plural", StringComparison.OrdinalIgnoreCase))
                    {
                        properties.Singular = false;
                    }
                }
            }

            if (properties.Legality == FactionLegality.Lawful || properties.Legality == FactionLegality.Unlawful)
            {
                StringId text = properties.Legality == FactionLegality.Lawful ? TextLawful : TextUnlawful;
                names.Texts[7] = text;
                names.Texts[3] = text;
                names.Texts[2] = TextLegality;
                names.Texts[4] = text;
            }

            if (group != ReputationGroupId.None)
            {
                ContentModule.Current._factionNames.TryAdd(group, names);
                ContentModule.Current._factionProperties.TryAdd(group, properties);
            }
        }

        GroupCollector collector = new();
        Reputations.EnumerateGroups(collector);
    }

    public static void LoadGoods(IniFileReader ini)
    {
        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("FactionGood"))
            {
                continue;
            }

            FactionProperties? properties = null;
            ReputationGroupId group = ReputationGroupId.None;
            while (ini.ReadValue())
            {
                if (ini.IsValue("faction"))
                {
                    Reputations.GetReputationGroup(ref group, ini.GetValueString(0));
                    properties = Find(group);
                }
                else if (ini.IsValue("MarketGood") && properties != null)
                {
                    GoodId good = GoodId.None;
                    GameApi.GetGoodId(ref good, ini.GetValueString(0));
                    properties.Goods.Add(good);
                }
            }
        }
    }

    public static FactionProperties? Find(ReputationGroupId group)
    {
        return ContentModule.Current._factionProperties.GetValueOrDefault(group);
    }

    public static FactionProperties Require(ReputationGroupId group) =>
        Find(group) ?? throw new InvalidOperationException($"The faction {group} has no properties.");

    public static void Clear()
    {
        ContentModule.Current._factionProperties.Clear();
    }

    public static VectorSet<ReputationGroupId> GetGroups()
    {
        return ContentModule.Current._factionGroups;
    }

    internal const StringId TextLawful = (StringId)16500;

    internal const StringId TextUnlawful = (StringId)16501;

    internal const StringId TextLegality = (StringId)16502;
}

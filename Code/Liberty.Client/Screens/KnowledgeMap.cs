using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Liberty.Files;
using Liberty.Files.Ini;

namespace Liberty.Client.Screens;

public static class KnowledgeMap
{
    public static void Learn(StringId stringId) => s_map?.Learn(stringId);

    public static void LearnText(FormattedText text)
    {
        if (s_map == null)
        {
            return;
        }

        s_map.Learn(text.StringId);
        for (FormattedText.Argument? argument = text.Arguments; argument != null; argument = argument.Next)
        {
            uint value = argument.Number;
            switch (argument.Type)
            {
                case FormattedArgumentType.String:
                    s_map.Learn(argument.StringId);
                    break;
                case FormattedArgumentType.System:
                {
                    if (Universe.GetSystem(new SystemId(value)) is { } system)
                    {
                        s_map.Learn(system.GetName());
                    }
                    break;
                }
                case FormattedArgumentType.Base:
                {
                    if (Universe.GetBase(new BaseId(value)) is { } @base)
                    {
                        s_map.Learn(@base.GetName());
                    }
                    break;
                }
                case FormattedArgumentType.ReputationGroup:
                    s_map.Learn(Reputation.GetName(new ReputationGroupId(value)));
                    break;
                case FormattedArgumentType.Zone:
                {
                    if (Universe.GetZone(value) is { } zone)
                    {
                        s_map.Learn(zone.GetName());
                    }
                    break;
                }
                case FormattedArgumentType.Text:
                    LearnText(argument.RequiredText);
                    break;
            }
        }
    }

    public static bool FindObject(FormattedText text, ref uint id, ref VisitState visit)
    {
        if (s_map != null)
        {
            return s_map.Find(text, ref id, ref visit);
        }
        return false;
    }

    public static void WriteCensus(CensusWriter census)
    {
        bool createdForCensus = s_map == null;
        Create();
        census.Section("client.knowledge_map");
        SortedDictionary<StringId, List<KnowledgeEntry>> entries = s_map.Entries;
        foreach ((StringId stringId, List<KnowledgeEntry> objects) in entries)
        {
            using CensusScope scope = new(census, $"knowledge_map {stringId:d}");
            census.Integer("object.count", objects.Count);
            for (int objectIndex = 0; objectIndex < objects.Count; objectIndex++)
            {
                using CensusScope element = new(census, $"object[{(uint)objectIndex}]");
                census.Hex("id", objects[objectIndex].Id);
                census.Hex("flags", (byte)objects[objectIndex].Visit);
            }
        }
        census.Integer("knowledge_map.count", entries.Count);
        if (createdForCensus)
        {
            Destroy();
        }
    }

    [MemberNotNull(nameof(s_map))]
    public static void Create()
    {
        if (s_map == null)
        {
            s_map = new Map();
        }
    }

    public static void Destroy() => s_map = null;

    internal static Map? s_map;

    public class KnowledgeEntry
    {
        public uint Id;
        public VisitState Visit;
    }

    public class Map
    {
        public Map() => Load();

        public void Learn(StringId stringId)
        {
            if (!Entries.TryGetValue(stringId, out List<KnowledgeEntry>? objects))
            {
                return;
            }

            foreach (KnowledgeEntry entry in objects)
            {
                VisitState state = default;
                if (!Player.GetVisitedState(entry.Id, ref state))
                {
                    Player.SetVisitedState(entry.Id, entry.Visit, true);
                }
                else if (!state.HasFlag(entry.Visit))
                {
                    Player.SetVisitedState(entry.Id, state | entry.Visit, true);
                }
            }
        }

        public bool Find(FormattedText text, ref uint id, ref VisitState visit)
        {
            if (FindFirstObject(text.StringId, ref id, ref visit))
            {
                return true;
            }

            for (FormattedText.Argument? argument = text.Arguments; argument != null; argument = argument.Next)
            {
                uint value = argument.Number;
                switch (argument.Type)
                {
                    case FormattedArgumentType.String:
                        Learn(argument.StringId);
                        if (FindFirstObject(argument.StringId, ref id, ref visit))
                        {
                            return true;
                        }
                        break;
                    case FormattedArgumentType.System:
                    {
                        Universe.StarSystem? system = Universe.GetSystem(new SystemId(value));
                        if (system != null && FindFirstObject(system.GetName(), ref id, ref visit))
                        {
                            return true;
                        }
                        break;
                    }
                    case FormattedArgumentType.Base:
                    {
                        Universe.Base? @base = Universe.GetBase(new BaseId(value));
                        if (@base != null && FindFirstObject(@base.GetName(), ref id, ref visit))
                        {
                            return true;
                        }
                        break;
                    }
                    case FormattedArgumentType.ReputationGroup:
                        if (FindFirstObject(Reputation.GetName(new ReputationGroupId(value)), ref id, ref visit))
                        {
                            return true;
                        }
                        break;
                }
            }
            return false;
        }

        private bool FindFirstObject(StringId stringId, ref uint id, ref VisitState visit)
        {
            if (!Entries.TryGetValue(stringId, out List<KnowledgeEntry>? objects))
            {
                return false;
            }

            id = objects[0].Id;
            visit = objects[0].Visit;
            return true;
        }

        private void Load()
        {
            string path = DataFolder.Path("interface\\KnowledgeMap.ini");

            IniReader ini = new();
            if (!ini.Open(path))
            {
                return;
            }

            while (ini.ReadHeader())
            {
                if (!ini.IsHeader("KnowledgeMapTable"))
                {
                    continue;
                }

                while (ini.ReadValue())
                {
                    if (!ini.IsValue("map"))
                    {
                        continue;
                    }

                    StringId stringId = (StringId)FloatToInt(ini.GetFloat(0));
                    KnowledgeEntry entry = new();
                    entry.Id = NicknameId.Create(ini.GetString(1));
                    entry.Visit = (VisitState)FloatToInt(ini.GetFloat(2));
                    if (entry.Visit.HasFlag(VisitState.Faction))
                    {
                        string name = ini.GetString(1) ?? "";
                        entry.Id = Reputation.GetId(name.Length > ReputationNameLength ? name[..ReputationNameLength] : name).Value;
                    }

                    if (!Entries.TryGetValue(stringId, out List<KnowledgeEntry>? objects))
                    {
                        Entries[stringId] = objects = [];
                    }
                    objects.Insert(objects.Count == 0 ? 0 : 1, entry);
                }
            }
        }

        internal SortedDictionary<StringId, List<KnowledgeEntry>> Entries { get; private set; } = [];
    }

    internal const int ReputationNameLength = 15;
}

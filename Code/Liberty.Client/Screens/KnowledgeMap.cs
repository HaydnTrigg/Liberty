using System.Collections.Generic;

namespace Liberty.Client.Screens;

public static class KnowledgeMap
{
    public static void Learn(uint stringId)
    {
        if (s_map != null)
        {
            s_map.Learn(stringId);
        }
    }

    public static void LearnText(FormattedText text)
    {
        if (s_map == null)
        {
            return;
        }

        s_map.Learn(text.StringId);
        for (FormattedText.Argument? argument = text.Arguments; argument != null; argument = argument.Next)
        {
            uint value = argument.Value is uint bits ? bits : 0;
            switch (argument.Type)
            {
                case 's':
                    s_map.Learn(value);
                    break;
                case 'S':
                {
                    Universe.StarSystem? system = Universe.GetSystem(value);
                    if (system != null)
                    {
                        s_map.Learn(system.GetName());
                    }
                    break;
                }
                case 'B':
                {
                    Universe.Base? @base = Universe.GetBase(value);
                    if (@base != null)
                    {
                        s_map.Learn(@base.GetName());
                    }
                    break;
                }
                case 'F':
                    s_map.Learn(Reputation.GetName(value));
                    break;
                case 'Z':
                {
                    Universe.Zone? zone = Universe.GetZone(value);
                    if (zone != null)
                    {
                        s_map.Learn(zone.GetName());
                    }
                    break;
                }
                case '!':
                    LearnText((FormattedText)argument.Value!);
                    break;
            }
        }
    }

    public static bool FindObject(FormattedText text, ref int id, ref VisitFlags visit)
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
        SortedDictionary<uint, List<KnowledgeEntry>> entries = s_map!.GetEntries();
        foreach ((uint stringId, List<KnowledgeEntry> objects) in entries)
        {
            using CensusScope scope = new(census, $"knowledge_map {stringId}");
            census.Integer("object.count", objects.Count);
            for (int objectIndex = 0; objectIndex < objects.Count; objectIndex++)
            {
                using CensusScope element = new(census, $"object[{(uint)objectIndex}]");
                census.Hex("id", objects[objectIndex].Id);
                census.Hex("flags", (byte)objects[objectIndex].Flags);
            }
        }
        census.Integer("knowledge_map.count", entries.Count);
        if (createdForCensus)
        {
            Destroy();
        }
    }

    public static void Create()
    {
        if (s_map == null)
        {
            s_map = new Map();
        }
    }

    public static void Destroy()
    {
        s_map = null;
    }

    internal static Map? s_map;

    public class KnowledgeEntry
    {
        public uint Id;
        public VisitFlags Flags;
    }

    public class Map
    {
        public Map()
        {
            Load();
        }

        public void Learn(uint stringId)
        {
            if (!_entries.TryGetValue(stringId, out List<KnowledgeEntry>? objects))
            {
                return;
            }

            foreach (KnowledgeEntry entry in objects)
            {
                VisitFlags state = VisitFlags.None;
                if (!Player.GetVisitedState(entry.Id, ref state))
                {
                    Player.SetVisitedState(entry.Id, entry.Flags, true);
                }
                else if ((entry.Flags & state) != entry.Flags)
                {
                    Player.SetVisitedState(entry.Id, state | entry.Flags, true);
                }
            }
        }

        public bool Find(FormattedText text, ref int id, ref VisitFlags visit)
        {
            if (FindFirstObject(text.StringId, ref id, ref visit))
            {
                return true;
            }

            for (FormattedText.Argument? argument = text.Arguments; argument != null; argument = argument.Next)
            {
                uint value = argument.Value is uint bits ? bits : 0;
                switch (argument.Type)
                {
                    case 's':
                        Learn(value);
                        if (FindFirstObject(value, ref id, ref visit))
                        {
                            return true;
                        }
                        break;
                    case 'S':
                    {
                        Universe.StarSystem? system = Universe.GetSystem(value);
                        if (system != null && FindFirstObject(system.GetName(), ref id, ref visit))
                        {
                            return true;
                        }
                        break;
                    }
                    case 'B':
                    {
                        Universe.Base? @base = Universe.GetBase(value);
                        if (@base != null && FindFirstObject(@base.GetName(), ref id, ref visit))
                        {
                            return true;
                        }
                        break;
                    }
                    case 'F':
                        if (FindFirstObject(Reputation.GetName(value), ref id, ref visit))
                        {
                            return true;
                        }
                        break;
                }
            }
            return false;
        }

        internal SortedDictionary<uint, List<KnowledgeEntry>> GetEntries()
        {
            return _entries;
        }

        private bool FindFirstObject(uint stringId, ref int id, ref VisitFlags visit)
        {
            if (!_entries.TryGetValue(stringId, out List<KnowledgeEntry>? objects))
            {
                return false;
            }

            id = (int)objects[0].Id;
            visit = objects[0].Flags;
            return true;
        }

        private void Load()
        {
            string path = "";
            GamePaths.GetFileSystemPath(ref path, "interface\\KnowledgeMap.ini", null);

            IniFileReader ini = new();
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

                    uint stringId = (uint)FloatToInt(ini.GetValueFloat(0));
                    KnowledgeEntry entry = new();
                    entry.Id = NicknameId.Create(ini.GetValueString(1));
                    entry.Flags = (VisitFlags)(byte)FloatToInt(ini.GetValueFloat(2));
                    if ((entry.Flags & VisitFlags.Faction) != 0)
                    {
                        string name = ini.GetValueString(1) ?? "";
                        entry.Id = Reputation.GetId(name.Length > 15 ? name[..15] : name);
                    }

                    if (!_entries.TryGetValue(stringId, out List<KnowledgeEntry>? objects))
                    {
                        _entries[stringId] = objects = [];
                    }
                    objects.Insert(objects.Count == 0 ? 0 : 1, entry);
                }
            }
        }

        private SortedDictionary<uint, List<KnowledgeEntry>> _entries = [];
    }
}

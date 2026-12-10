
namespace Liberty.Client;
using static Liberty.Client.KnowledgeMap_cpp;

public static partial class Globals
{
    public static void KnowledgeMap_Create()
    {
        if (knowledgeMap == null)
        {
            knowledgeMap = new KnowledgeMap();
        }
    }

    public static void KnowledgeMap_Destroy()
    {
        knowledgeMap = null;
    }

    public static void KnowledgeMap_Learn(uint @string)
    {
        if (knowledgeMap != null)
        {
            knowledgeMap.learn(@string);
        }
    }

    public static void KnowledgeMap_LearnText(FmtStr text)
    {
        if (knowledgeMap == null)
        {
            return;
        }

        knowledgeMap.learn(text.strid);
        for (FmtStr.Val? val = text.vals; val != null; val = val.next)
        {
            uint value = val.value is uint bits ? bits : 0;
            switch (val.type)
            {
                case 's':
                    knowledgeMap.learn(value);
                    break;
                case 'S':
                {
                    Universe.ISystem? system = Universe.get_system(value);
                    if (system != null)
                    {
                        knowledgeMap.learn(system.get_name());
                    }
                    break;
                }
                case 'B':
                {
                    Universe.IBase? @base = Universe.get_base(value);
                    if (@base != null)
                    {
                        knowledgeMap.learn(@base.get_name());
                    }
                    break;
                }
                case 'F':
                    knowledgeMap.learn(Reputation.get_name(value));
                    break;
                case 'Z':
                {
                    Universe.IZone? zone = Universe.get_zone(value);
                    if (zone != null)
                    {
                        knowledgeMap.learn(zone.get_name());
                    }
                    break;
                }
                case '!':
                    KnowledgeMap_LearnText((FmtStr)val.value!);
                    break;
            }
        }
    }

    public static bool KnowledgeMap_FindObject(FmtStr text, ref int id, ref byte flags)
    {
        if (knowledgeMap != null)
        {
            return knowledgeMap.find(text, ref id, ref flags);
        }
        return false;
    }

    public static void CensusKnowledgeMap(CensusWriter census)
    {
        bool made = knowledgeMap == null;
        KnowledgeMap_Create();
        census.section("client.knowledge_map");
        StdMap<uint, StdVector<KnowledgeEntry>> entries = knowledgeMap!.get_entries();
        foreach (ref var e in entries)
        {
            var @string = e.first;
            var objects = e.second;
            using CensusScope scope = new(census, "knowledge_map %u", @string);
            census.integer("object.count", (long)objects.size());
            for (int i = 0; i < objects.size(); i++)
            {
                using CensusScope element = new(census, "object[%u]", (uint)i);
                census.hex("id", objects[i].id);
                census.hex("flags", objects[i].flags);
            }
        }
        census.integer("knowledge_map.count", (long)entries.size());
        if (made)
        {
            KnowledgeMap_Destroy();
        }
    }
}

internal static partial class KnowledgeMap_cpp
{
    public partial class KnowledgeEntry
    {
        public uint id;
        public byte flags;
    }

    public partial class KnowledgeMap
    {
        public KnowledgeMap()
        {
            load();
        }

        public void learn(uint @string)
        {
            var it = entries.find(@string);
            if (it == entries.end())
            {
                return;
            }

            foreach (KnowledgeEntry entry in it.Value.second)
            {
                byte state = 0;
                if (!Player_GetVisitedState(entry.id, ref state))
                {
                    Player_SetVisitedState(entry.id, entry.flags, true);
                }
                else if ((entry.flags & state) != entry.flags)
                {
                    Player_SetVisitedState(entry.id, (byte)(state | entry.flags), true);
                }
            }
        }

        public bool find(FmtStr text, ref int id, ref byte flags)
        {
            if (lookup(text.strid, ref id, ref flags))
            {
                return true;
            }

            for (FmtStr.Val? val = text.vals; val != null; val = val.next)
            {
                uint value = val.value is uint bits ? bits : 0;
                switch (val.type)
                {
                    case 's':
                        learn(value);
                        if (lookup(value, ref id, ref flags))
                        {
                            return true;
                        }
                        break;
                    case 'S':
                    {
                        Universe.ISystem? system = Universe.get_system(value);
                        if (system != null && lookup(system.get_name(), ref id, ref flags))
                        {
                            return true;
                        }
                        break;
                    }
                    case 'B':
                    {
                        Universe.IBase? @base = Universe.get_base(value);
                        if (@base != null && lookup(@base.get_name(), ref id, ref flags))
                        {
                            return true;
                        }
                        break;
                    }
                    case 'F':
                        if (lookup(Reputation.get_name(value), ref id, ref flags))
                        {
                            return true;
                        }
                        break;
                }
            }
            return false;
        }

        internal StdMap<uint, StdVector<KnowledgeEntry>> get_entries()
        {
            return entries;
        }

        private bool lookup(uint @string, ref int id, ref byte flags)
        {
            var it = entries.find(@string);
            if (it == entries.end())
            {
                return false;
            }

            id = (int)it.Value.second.front().id;
            flags = it.Value.second.front().flags;
            return true;
        }

        private void load()
        {
            string path = "";
            GetFileSysPath(ref path, "interface\\KnowledgeMap.ini", null);

            using INI_Reader ini = new();
            if (!ini.open(path, false))
            {
                return;
            }

            while (ini.read_header())
            {
                if (!ini.is_header("KnowledgeMapTable"))
                {
                    continue;
                }

                while (ini.read_value())
                {
                    if (!ini.is_value("map"))
                    {
                        continue;
                    }

                    uint @string = (uint)FloatToInt(ini.get_value_float(0));
                    KnowledgeEntry entry = new();
                    entry.id = CreateID(ini.get_value_string(1));
                    entry.flags = (byte)FloatToInt(ini.get_value_float(2));
                    if ((entry.flags & VISITED_FACTION) != 0)
                    {
                        entry.id = Reputation.get_id(Text.Fit(ini.get_value_string(1) ?? "", 15));
                    }

                    StdVector<KnowledgeEntry> objects = entries[@string];
                    objects.insert(objects.empty() ? objects.end() : objects.begin() + 1, entry);
                }
            }
        }

        private StdMap<uint, StdVector<KnowledgeEntry>> entries = new(() => new StdVector<KnowledgeEntry>());
    }

    internal static KnowledgeMap? knowledgeMap;
}

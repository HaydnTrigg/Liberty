
namespace Liberty.Game.Content;
using static Liberty.Game.Content.News_cpp;

public static partial class Globals
{
    public static void LoadNews(INI_Reader ini)
    {
        foreach (NewsItem news in s_news)
        {
            news.Delete();
        }
        s_news.clear();
        while (ini.read_header())
        {
            if (ini.is_header("NewsItem"))
            {
                NewsItem item = new();
                ReadNewsItem(ini, item);
                s_news.push_back(item);
            }
        }
    }

    public static void AddBaseNews(BaseVisit visit, uint @base, MPlayer? player)
    {
        foreach (NewsItem item in s_news)
        {
            if (item.bases.contains(@base) && player!.story_state >= item.min_rank && player.story_state <= item.max_rank)
            {
                item.desc.@base = @base;
                visit.news.push_back(Pub.GF.NewsBroadcastCreate(item.desc));
            }
        }
    }

    public static void CensusNews(CensusWriter census)
    {
        for (int i = 0; i < s_news.size(); i++)
        {
            NewsItem item = s_news[i];
            using CensusScope scope = new(census, "news[%u]", (uint)i);
            {
                using CensusScope bases = new(census, "base");
                census.integer("count", (long)item.bases.size());
                for (int b = 0; b < item.bases.size(); b++)
                {
                    string key = Text.Fit(CFormat.Sprintf("[%u]", (uint)b), 15);
                    census.hex(key, item.bases[b]);
                }
            }
            census.integer("min_rank", item.min_rank);
            census.integer("max_rank", item.max_rank);
            census.hex("desc.base", item.desc.@base);
            census.flag("desc.breaking", item.desc.breaking);
            census.flag("desc.autoselect", item.desc.autoselect);
            census.integer("desc.icon", item.desc.icon);
            CensusFmtStr(census, "desc.category", item.desc.category);
            CensusFmtStr(census, "desc.headline", item.desc.headline);
            CensusFmtStr(census, "desc.text", item.desc.text);
            census.text("desc.logo", item.desc.logo);
            census.text("desc.audio", item.desc.audio);
            census.integer("desc.client", item.desc.client);
        }
        using CensusScope scope2 = new(census, "news");
        census.integer("count", (long)s_news.size());
    }
}

internal static partial class News_cpp
{
    public partial class NewsItem
    {
        public NewsItem()
        {
            min_rank = 0;
            max_rank = STORY_STATE_END;
        }

        public VectorSet<uint> bases = new();
        public int min_rank;
        public int max_rank;
        public NewsBroadcastDescription desc = new();

        protected virtual void Destruct()
        {
            desc.Delete();
        }

        public void Delete() => Destruct();
    }

    internal static NamedValue[] NEWS_ICONS =
    [
        new NamedValue { name = "critical", value = 1 },
        new NamedValue { name = "world", value = 2 },
        new NamedValue { name = "mission", value = 3 },
        new NamedValue { name = "system", value = 4 },
        new NamedValue { name = "faction", value = 5 },
        new NamedValue { name = "universe", value = 6 },
    ];
    internal static StdVector<NewsItem> s_news = new(() => new NewsItem());

    internal static void ReadMadLib(INI_Reader ini, FmtStr text)
    {
        text.begin_mad_lib((uint)ini.get_value_int(0));
        text.end_mad_lib();
    }

    internal static void ReadNewsItem(INI_Reader ini, NewsItem item)
    {
        while (ini.read_value())
        {
            if (ini.is_value("base"))
            {
                uint @base = 0;
                Pub.GetBaseID(ref @base, ini.get_value_string());
                item.bases.insert(@base);
            }
            else if (ini.is_value("rank"))
            {
                FindNamedValue(g_story_state_names, 43, ini.get_value_string(0), ref item.min_rank);
                FindNamedValue(g_story_state_names, 43, ini.get_value_string(1), ref item.max_rank);
            }
            else if (ini.is_value("breaking"))
            {
                item.desc.breaking = true;
            }
            else if (ini.is_value("autoselect"))
            {
                item.desc.autoselect = true;
            }
            else if (ini.is_value("icon"))
            {
                FindNamedValue(NEWS_ICONS, (uint)NEWS_ICONS.Length, ini.get_value_string(), ref item.desc.icon);
            }
            else if (ini.is_value("category"))
            {
                ReadMadLib(ini, item.desc.category);
            }
            else if (ini.is_value("headline"))
            {
                ReadMadLib(ini, item.desc.headline);
            }
            else if (ini.is_value("text"))
            {
                item.desc.text.begin_mad_lib((uint)ini.get_value_int(0));
                for (uint i = 1; !ini.is_value_empty(i); i++)
                {
                    item.desc.text.append_string((uint)ini.get_value_int(i));
                }
                item.desc.text.end_mad_lib();
            }
            else if (ini.is_value("logo"))
            {
                item.desc.logo = new CacheString(ini.get_value_string()).get_string();
            }
            else if (ini.is_value("audio"))
            {
                item.desc.audio = new CacheString(ini.get_value_string()).get_string();
            }
        }
    }
}

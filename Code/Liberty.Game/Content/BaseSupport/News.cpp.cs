
namespace Liberty.Game.Content;
using System.Collections.Generic;
using System.Collections.Immutable;
using static Liberty.Game.Content.News_cpp;

public static partial class Globals
{
    public static void LoadNews(INI_Reader ini)
    {
        List<NewsItem> news = ContentModule.Current.s_news;
        foreach (NewsItem item in news)
        {
            item.Delete();
        }
        news.Clear();
        while (ini.read_header())
        {
            if (ini.is_header("NewsItem"))
            {
                NewsItem item = new();
                ReadNewsItem(ini, item);
                news.Add(item);
            }
        }
    }

    public static void AddBaseNews(BaseVisit visit, uint @base, MPlayer? player)
    {
        foreach (NewsItem item in ContentModule.Current.s_news)
        {
            if (item.bases.Contains(@base) && player!.story_state >= item.min_rank && player.story_state <= item.max_rank)
            {
                item.desc.@base = @base;
                visit.news.Add(Pub.GF.NewsBroadcastCreate(item.desc));
            }
        }
    }

    public static void CensusNews(CensusWriter census)
    {
        List<NewsItem> news = ContentModule.Current.s_news;
        for (int i = 0; i < news.Count; i++)
        {
            NewsItem item = news[i];
            using CensusScope scope = new(census, $"news[{(uint)i}]");
            {
                using CensusScope bases = new(census, "base");
                census.integer("count", (long)item.bases.Count);
                for (int b = 0; b < item.bases.Count; b++)
                {
                    string key = $"[{b}]";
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
        }
        using CensusScope scope2 = new(census, "news");
        census.integer("count", (long)news.Count);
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

    internal static readonly ImmutableArray<NamedValue> NEWS_ICONS =
    [
        new NamedValue { name = "critical", value = 1 },
        new NamedValue { name = "world", value = 2 },
        new NamedValue { name = "mission", value = 3 },
        new NamedValue { name = "system", value = 4 },
        new NamedValue { name = "faction", value = 5 },
        new NamedValue { name = "universe", value = 6 },
    ];

    internal static void ReadMadLib(INI_Reader ini, FmtStr text)
    {
        text.begin_mad_lib((uint)ini.get_value_int(0));
    }

    internal static void ReadNewsItem(INI_Reader ini, NewsItem item)
    {
        while (ini.read_value())
        {
            if (ini.is_value("base"))
            {
                uint @base = 0;
                Pub.GetBaseID(ref @base, ini.get_value_string());
                item.bases.AddUnique(@base);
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

public sealed partial class ContentModule
{
    internal readonly List<NewsItem> s_news = new();
}

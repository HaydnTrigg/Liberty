using System.Collections.Generic;
using System.Collections.Immutable;
using Liberty.Game.Content.Players;
using Liberty.Game.Server.Bases;

namespace Liberty.Game.Content.Bases;

public static class News
{
    public static void Load(IniFileReader ini)
    {
        List<NewsItem> news = ContentModule.Current._news;
        foreach (NewsItem item in news)
        {
            item.Delete();
        }
        news.Clear();
        while (ini.ReadHeader())
        {
            if (ini.IsHeader("NewsItem"))
            {
                NewsItem item = new();
                ReadNewsItem(ini, item);
                news.Add(item);
            }
        }
    }

    public static void AddBaseNews(BaseVisit visit, uint @base, ContentPlayer? player)
    {
        foreach (NewsItem news in ContentModule.Current._news)
        {
            if (news.Bases.Contains(@base) && player!.StoryState >= news.FirstStoryState && player.StoryState <= news.LastStoryState)
            {
                news.Description.Base = @base;
                visit.News.Add(Gameflow.NewsBroadcastCreate(news.Description));
            }
        }
    }

    public static void Census(CensusWriter census)
    {
        List<NewsItem> news = ContentModule.Current._news;
        for (int newsIndex = 0; newsIndex < news.Count; newsIndex++)
        {
            NewsItem item = news[newsIndex];
            using CensusScope scope = new(census, $"news[{(uint)newsIndex}]");
            {
                using CensusScope bases = new(census, "base");
                census.Integer("count", (long)item.Bases.Count);
                for (int baseIndex = 0; baseIndex < item.Bases.Count; baseIndex++)
                {
                    string key = $"[{baseIndex}]";
                    census.Hex(key, item.Bases[baseIndex]);
                }
            }
            census.Integer("min_rank", item.FirstStoryState);
            census.Integer("max_rank", item.LastStoryState);
            census.Hex("desc.base", item.Description.Base);
            census.Flag("desc.breaking", item.Description.Breaking);
            census.Flag("desc.autoselect", item.Description.Autoselect);
            census.Integer("desc.icon", item.Description.Icon);
            ContentCensus.WriteFormattedText(census, "desc.category", item.Description.Category);
            ContentCensus.WriteFormattedText(census, "desc.headline", item.Description.Headline);
            ContentCensus.WriteFormattedText(census, "desc.text", item.Description.Text);
            census.Text("desc.logo", item.Description.Logo);
            census.Text("desc.audio", item.Description.Audio);
        }
        using CensusScope newsScope = new(census, "news");
        census.Integer("count", (long)news.Count);
    }

    internal static readonly ImmutableArray<NamedValue> s_newsIcons =
    [
        new NamedValue { Name = "critical", Value = 1 },
        new NamedValue { Name = "world", Value = 2 },
        new NamedValue { Name = "mission", Value = 3 },
        new NamedValue { Name = "system", Value = 4 },
        new NamedValue { Name = "faction", Value = 5 },
        new NamedValue { Name = "universe", Value = 6 },
    ];

    internal static void ReadMadLib(IniFileReader ini, FormattedText text)
    {
        text.BeginMadLib((uint)ini.GetValueInt(0));
    }

    internal static void ReadNewsItem(IniFileReader ini, NewsItem news)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("base"))
            {
                uint @base = 0;
                GameApi.GetBaseId(ref @base, ini.GetValueString());
                news.Bases.AddUnique(@base);
            }
            else if (ini.IsValue("rank"))
            {
                NamedValue.Find(StoryStates.Names, 43, ini.GetValueString(0), ref news.FirstStoryState);
                NamedValue.Find(StoryStates.Names, 43, ini.GetValueString(1), ref news.LastStoryState);
            }
            else if (ini.IsValue("breaking"))
            {
                news.Description.Breaking = true;
            }
            else if (ini.IsValue("autoselect"))
            {
                news.Description.Autoselect = true;
            }
            else if (ini.IsValue("icon"))
            {
                NamedValue.Find(s_newsIcons, (uint)s_newsIcons.Length, ini.GetValueString(), ref news.Description.Icon);
            }
            else if (ini.IsValue("category"))
            {
                ReadMadLib(ini, news.Description.Category);
            }
            else if (ini.IsValue("headline"))
            {
                ReadMadLib(ini, news.Description.Headline);
            }
            else if (ini.IsValue("text"))
            {
                news.Description.Text.BeginMadLib((uint)ini.GetValueInt(0));
                for (uint valueIndex = 1; !ini.IsValueEmpty(valueIndex); valueIndex++)
                {
                    news.Description.Text.AppendString((uint)ini.GetValueInt(valueIndex));
                }
            }
            else if (ini.IsValue("logo"))
            {
                news.Description.Logo = new CacheString(ini.GetValueString()).GetString();
            }
            else if (ini.IsValue("audio"))
            {
                news.Description.Audio = new CacheString(ini.GetValueString()).GetString();
            }
        }
    }
}

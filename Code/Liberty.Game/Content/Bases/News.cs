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

    public static void AddBaseNews(BaseVisit visit, BaseId @base, ContentPlayer player)
    {
        foreach (NewsItem news in ContentModule.Current._news)
        {
            if (news.Bases.Contains(@base) && player.StoryState >= news.FirstStoryState && player.StoryState <= news.LastStoryState)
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
                    census.Hex(key, item.Bases[baseIndex].Value);
                }
            }
            census.Integer("min_rank", (int)item.FirstStoryState);
            census.Integer("max_rank", (int)item.LastStoryState);
            census.Hex("desc.base", item.Description.Base.Value);
            census.Flag("desc.breaking", item.Description.Breaking);
            census.Flag("desc.autoselect", item.Description.Autoselect);
            census.Integer("desc.icon", (long)item.Description.Icon);
            ContentCensus.WriteFormattedText(census, "desc.category", item.Description.Category);
            ContentCensus.WriteFormattedText(census, "desc.headline", item.Description.Headline);
            ContentCensus.WriteFormattedText(census, "desc.text", item.Description.Text);
            census.Text("desc.logo", item.Description.Logo);
            census.Text("desc.audio", item.Description.Audio);
        }
        using CensusScope newsScope = new(census, "news");
        census.Integer("count", (long)news.Count);
    }

    internal static readonly ImmutableArray<Archetype.NameValue<NewsIcon>> s_newsIcons =
    [
        new() { Name = "critical", Value = NewsIcon.Critical },
        new() { Name = "world", Value = NewsIcon.World },
        new() { Name = "mission", Value = NewsIcon.Mission },
        new() { Name = "system", Value = NewsIcon.System },
        new() { Name = "faction", Value = NewsIcon.Faction },
        new() { Name = "universe", Value = NewsIcon.Universe },
    ];

    internal static void ReadMadLib(IniFileReader ini, FormattedText text)
    {
        text.BeginMadLib((StringId)ini.GetValueInt(0));
    }

    internal static void ReadNewsItem(IniFileReader ini, NewsItem news)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("base"))
            {
                BaseId @base = BaseId.None;
                GameApi.GetBaseId(ref @base, ini.GetValueString());
                news.Bases.AddUnique(@base);
            }
            else if (ini.IsValue("rank"))
            {
                StoryStates.Find(ini.GetValueString(0), ref news.FirstStoryState);
                StoryStates.Find(ini.GetValueString(1), ref news.LastStoryState);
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
                Archetype.FindName(s_newsIcons.AsSpan(), ini.GetValueString(), ref news.Description.Icon);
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
                news.Description.Text.BeginMadLib((StringId)ini.GetValueInt(0));
                for (uint valueIndex = 1; !ini.IsValueEmpty(valueIndex); valueIndex++)
                {
                    news.Description.Text.AppendString((StringId)ini.GetValueInt(valueIndex));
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

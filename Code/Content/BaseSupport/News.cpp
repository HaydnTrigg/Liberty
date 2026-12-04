#include <Common/CacheString.h>
#include <Common/CharacterDescriptions.h>
#include <Common/INI_Reader.h>

#include "PlayerClasses.h"
#include "BaseSupport/BaseSupport.h"

/*
 * News.cpp
 *
 * The news of the bases: the NewsItem sections of missions\news.ini, each
 * shown at its bases to the players whose story state is in its range.
 */

namespace
{
	// A NewsItem section.
	struct NewsItem
	{
		NewsItem() : min_rank(0), max_rank(STORY_STATE_END)
		{
		}

		VectorSet<unsigned int> bases;		// "base": the bases that show it
		int min_rank;						// "rank": the range of the player's story state
		int max_rank;
		NewsBroadcastDescription desc;		// its logo and audio are in Common's string cache
	};

	// The "icon" names, 1 - 6.
	const NamedValue NEWS_ICONS[] =
	{
		{ "critical", 1 },
		{ "world", 2 },
		{ "mission", 3 },
		{ "system", 4 },
		{ "faction", 5 },
		{ "universe", 6 },
	};

	std::vector<NewsItem> s_news;

	// A mad lib of one string id.
	void ReadMadLib(INI_Reader& ini, FmtStr& text)
	{
		text.begin_mad_lib(ini.get_value_int(0));
		text.end_mad_lib();
	}

	// The values of a NewsItem section.
	void ReadNewsItem(INI_Reader& ini, NewsItem& item)
	{
		while (ini.read_value())
		{
			if (ini.is_value("base"))
			{
				unsigned int base;
				pub::GetBaseID(base, ini.get_value_string());
				item.bases.insert(base);
			}
			else if (ini.is_value("rank"))
			{
				// An unknown state name leaves the bound as it was. (The
				// shipped reader stored an uninitialised value then.)
				FindNamedValue(g_story_state_names, 43, ini.get_value_string(0), item.min_rank);
				FindNamedValue(g_story_state_names, 43, ini.get_value_string(1), item.max_rank);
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
				FindNamedValue(NEWS_ICONS, sizeof(NEWS_ICONS) / sizeof(NEWS_ICONS[0]), ini.get_value_string(), item.desc.icon);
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
				item.desc.text.begin_mad_lib(ini.get_value_int(0));
				for (unsigned int i = 1; !ini.is_value_empty(i); i++)
				{
					item.desc.text.append_string(ini.get_value_int(i));
				}
				item.desc.text.end_mad_lib();
			}
			else if (ini.is_value("logo"))
			{
				item.desc.logo = CacheString(ini.get_value_string()).get_string();
			}
			else if (ini.is_value("audio"))
			{
				item.desc.audio = CacheString(ini.get_value_string()).get_string();
			}
		}
	}
}

void LoadNews(INI_Reader& ini)
{
	s_news.clear();
	while (ini.read_header())
	{
		if (ini.is_header("NewsItem"))
		{
			NewsItem item;
			ReadNewsItem(ini, item);
			s_news.push_back(item);
		}
	}
}

void AddBaseNews(BaseVisit& visit, unsigned int base, const MPlayer* player)
{
	for (NewsItem& item : s_news)
	{
		if (item.bases.contains(base) && player->story_state >= item.min_rank && player->story_state <= item.max_rank)
		{
			item.desc.base = base;
			visit.news.push_back(pub::GF::NewsBroadcastCreate(item.desc));
		}
	}
}

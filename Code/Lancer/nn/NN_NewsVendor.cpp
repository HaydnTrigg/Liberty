#include <math.h>
#include <stdio.h>
#include <stdlib.h>
#include <wchar.h>
#include <wctype.h>

#include <bit>
#include <list>
#include <memory>
#include <optional>
#include <string>
#include <vector>

#include <Common/Common.h>
#include <Common/GoodInfo.h>
#include <Common/GoodList.h>
#include <Common/ID_String.h>
#include <Common/MarketGoodInfo.h>
#include <Common/NewsBroadcastProperties.h>
#include <Common/RenderDisplayList.h>
#include <Common/StyleNode.h>
#include <DALib/DALib.h>
#include <Shading/IMaterialLibrary.h>

#include "cmn/Font.h"
#include "cmn/MiscUtil.h"
#include "cmn/RenderMgr.h"
#include "cmn/ResourceString.h"
#include "cmn/Sound.h"
#include "cmn/SoundArch.h"
#include "cmn/SwappedMaterial.h"
#include "cmn/Timing.h"
#include "gf/LocationController.h"
#include "gf/LocationMarket.h"
#include "gf/MirrorDatabase.h"
#include "gf/NavBar.h"
#include "Interface/ButtonControl.h"
#include "Interface/Event.h"
#include "Interface/KeyMap.h"
#include "Interface/RichTextWin.h"
#include "Interface/StaticControl.h"
#include "Interface/TextControl.h"
#include "Interface/UIScroll.h"
#include "Interface/Win3D.h"
#include "Interface/WinControl.h"
#include "Interface/WinFactory.h"
#include "Interface/WireControls.h"
#include "nn/KnowledgeMap.h"

/*
 * nn/NN_NewsVendor.cpp
 *
 * The base's news vendor window of the neural net: the headlines of the
 * base's news in five rows (an icon, its frame, a box, the headline) with a
 * scroll bar, the story chosen (its icon, headline and text, and on the video
 * screen the story's logo on MV_vidmaterial, a swapped material of
 * NewsVendor.txm) and a ticker running along the bottom with the breaking
 * news and the prices of the goods the base sells. The window's type is
 * "NN_News" (gf/RoomVendorButtons opens it, gf/NavBar closes it).
 */

namespace
{
	// The rows of the list.
	const int ROW_COUNT = 5;

	// The string resources of the window.
	const unsigned int IDS_TITLE = 0x4AB;
	const unsigned int IDS_CLOSE_TIP = 0x42A;
	const unsigned int IDS_HEADLINE_TIP = 0x42B;	// a headline's tool tip when its icon has none

	// The ticker: its font, its font size, its speed (pixels a second) and its
	// width (a share of the screen's).
	const char* const TICKER_FONT = "NewsTicker";
	const float TICKER_SIZE = 2.7f;
	const float TICKER_SPEED = 50.0f;
	const float TICKER_WIDTH = 0.73125f;
	// The ticker's text is repeated until it is this long.
	const int TICKER_MIN_LENGTH = 128;
	// Its characters shown at most.
	const int TICKER_SHOWN = 256;

	// The icon models of the news items' icons (NewsBroadcastProperties::icon)
	// and their tool tips (string resources).
	const char* const NEWS_ICONS[] =
	{
		"Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db",
		"Interface\\NeuroNet\\NewsVendor\\NEWS_missioncriticalnews.3db",
		"Interface\\NeuroNet\\NewsVendor\\NEWS_worldnews.3db",
		"Interface\\NeuroNet\\NewsVendor\\NEWS_missionlead.3db",
		"Interface\\NeuroNet\\NewsVendor\\NEWS_system.3db",
		"Interface\\NeuroNet\\NewsVendor\\NEWS_faction.3db",
		"Interface\\NeuroNet\\NewsVendor\\NEWS_universe.3db"
	};
	const unsigned int NEWS_ICON_TIPS[] = { 0x4AE, 0x4AF, 0x4B0, 0x4B1, 0x67C, 0x67D, 0x67E };
	const unsigned int NEWS_ICON_COUNT = sizeof(NEWS_ICONS) / sizeof(NEWS_ICONS[0]);

	// The news item icon that is mission critical news.
	const int ICON_MISSION_CRITICAL = 1;

	// The draw orders of the window's parts: the background, the controls, the
	// row under the mouse, the row of the story shown, the text.
	const unsigned int ORDER_BACKGROUND = 99;
	const unsigned int ORDER_CONTROLS = 100;
	const unsigned int ORDER_HOVER = 101;
	const unsigned int ORDER_SELECTED = 102;
	const unsigned int ORDER_TEXT = 103;

	class NN_News : public WinControl, public Event::Handler
	{
	public:
		~NN_News() override;

		// The background, the frames, the title, the video screen, the close
		// button, the rows, the scroll bar, the ticker and the story's parts;
		// the list and the ticker built, the first story shown, the vendor's
		// sound played.
		bool setup(Win3D* parent, MsgArg param) override;
		// Every frame: the ticker moved on.
		void update() override;
		// The rows' highlights, the window, the buttons' icons.
		void draw() override;
		// The buttons (close; a headline: its story shown), the mouse over a
		// row, the scroll bar, the window's place, the window closed.
		int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

		// USER_STACKABLE_CANCEL closes the window.
		bool handle(int event) override;

	private:
		// The base's news in the order they are listed: the ones selected
		// first, then the mission critical news, the breaking news, the rest.
		void build_list();
		// The rows from the scroll bar's position.
		void refresh();
		// The story chosen: its headline, text, video and icon.
		void show_story();
		// The rows and the story shown, its texts learnt by the knowledge map.
		void select_story();
		// The story's logo on the video screen, when it is another one.
		void show_video();
		// The ticker's text: the breaking news and the base's goods with their
		// prices, repeated until it is long enough; each character's width.
		void build_ticker();
		// The ticker's characters from start that fit its width, the first
		// moved left by shift pixels.
		void draw_ticker(int start, float shift);

		// The material given its own texture back, the logo's name forgotten.
		void release_video()
		{
			video.release();
			videoName.reset();
			video.reset();
		}

		// The vendor's sound stopped if it was played.
		void stop_sound()
		{
			if (soundPlaying)
				Sound_StopAll(SoundArch_Find(sound));
		}

		// Closed: the navigation bar told, the window destroyed.
		void close()
		{
			NavBar_ResumePendingEntry(false);
			Win3D_Destroy(this);
		}

		// The icon and tool tip of a news item's icon (the first ones for an
		// icon there is none of).
		static void get_icon(const NewsBroadcastProperties& item, const char*& model, unsigned int& tip)
		{
			model = NEWS_ICONS[0];
			tip = IDS_HEADLINE_TIP;
			if (static_cast<unsigned int>(item.icon) < NEWS_ICON_COUNT)
			{
				model = NEWS_ICONS[item.icon];
				tip = NEWS_ICON_TIPS[item.icon];
			}
		}

		Vector origin;							// the frame's place
		std::wstring tickerText;
		std::vector<int> tickerWidths;			// each character's width
		float tickerOffset = 0.0f;				// how far the first character has moved out
		int tickerStart = 0;					// the first character shown
		wchar_t tickerBuffer[TICKER_SHOWN + 2];	// the characters shown
		int materials = -1;						// MV_videoscreen's material library
		std::optional<std::string> videoName;	// the logo on the video screen
		SwappedMaterial video;					// MV_vidmaterial
		int firstRow = 0;						// the scroll bar's position
		int story = 0;							// the story shown
		std::unique_ptr<NewsBroadcastProperties[]> news;
		int newsCount = 0;
		ButtonControl* closeButton = nullptr;
		TextControl* ticker = nullptr;
		StaticControl* rowIcons[ROW_COUNT];
		WireButtonControl* rowIconFrames[ROW_COUNT];
		WireButtonControl* rowBoxes[ROW_COUNT];
		TextControl* rowHeadlines[ROW_COUNT];
		Vector rowPositions[ROW_COUNT];			// where a headline of two lines is
		UIScroll* scroll = nullptr;
		TextControl* storyHeadline = nullptr;
		RichTextWin* storyText = nullptr;
		StaticControl* storyIcon = nullptr;
		int hoverRow = -1;						// the story under the mouse (-1: none)
		int selectedRow = 0;					// the row clicked last (-1: none)
		ID_String sound;						// the vendor's sound
		bool soundPlaying = false;
		StaticControl* background = nullptr;
	};

	WINFACTORY<NN_News> factory("NN_News");

	NN_News::~NN_News()
	{
		stop_sound();
		release_video();
		DALib::MaterialLib->free_library(materials);
		materials = -1;
	}

	bool NN_News::setup(Win3D* parent, MsgArg param)
	{
		char name[256];

		size = Vector(0.43f, 0.3f, 0.0f);
		mouseAreaOffset = Vector(0.0f, 0.033f, -1.0f);
		origin = Vector(0.0f, -0.1f, -1.498f);
		const Vector zero(0.0f, 0.0f, 0.0f);
		background = create_static("NewsBackground", "Interface\\NeuroNet\\NewsVendor\\NEWS_background.cmp", origin,
			nullptr, zero, false, false, false, true, true, false, true, 0, 0, false, zero);
		create_static("NewsHeadlinesFrame", "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineframe.3db",
			origin + Vector(-0.215f, 0.217f, 0.0f), nullptr, zero, false, false, false, true, true, false, true, 0, 0,
			false, zero);
		create_static("NewsStoryFrame", "Interface\\NeuroNet\\NewsVendor\\NEWS_textframe.3db",
			origin + Vector(-0.006f, -0.149f, 0.0f), nullptr, zero, false, false, false, true, true, false, true, 0, 0,
			false, zero);
		create_static("NewsVideoFrame", "Interface\\NeuroNet\\NewsVendor\\NEWS_videowindow.3db",
			origin + Vector(0.364f, 0.24f, 0.0f), nullptr, zero, false, false, false, true, true, false, true, 0, 0,
			false, zero);
		create_text("NewsTitle", "PageHeader", origin + Vector(-0.003f, 0.471f, 0.0f), nullptr, 1.22f, 0.03f, 2.0f,
			IDS_TITLE, 1, 0, false);
		materials = LoadMaterialLibrary("Interface\\NeuroNet\\MissionVendor\\MV_videoscreen.3db");
		create_static("NewsVideoScreen", "Interface\\NeuroNet\\MissionVendor\\MV_videoscreen.3db",
			origin + Vector(0.364f, 0.24f, 0.0f), nullptr, zero, false, false, false, true, true, false, true, 0, 0,
			false, zero);
		closeButton = create_button_control("NewsCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", nullptr,
			"ui_select_item", nullptr, origin + Vector(0.591f, 0.461f, 0.0f), nullptr, Vector(0.02f, 0.02f, 0.0f),
			false, false, false, false, IDS_CLOSE_TIP, 0, 0);

		// The rows, from the top.
		const Vector top = origin + Vector(-0.39f, 0.36f, 0.0f);
		for (int i = 0; i < ROW_COUNT; i++)
		{
			const Vector row = top - Vector(0.0f, i * 0.0615f, 0.0f);
			sprintf(name, "NewsHeadlineIcon%d", i);
			rowIcons[i] = create_static(name, "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db",
				row + Vector(-0.125f, 0.0f, 0.0f), nullptr, zero, false, false, false, true, false, false, true, 0, 0,
				false, zero);
			sprintf(name, "NewsHeadlineIconFrame%d", i);
			rowIconFrames[i] = create_button(name, "ui_select_item", row + Vector(-0.125f, 0.0f, 0.0f),
				Vector(0.03f, 0.03f, 0.0f), false, false, IDS_HEADLINE_TIP, 0, 0);
			sprintf(name, "NewsHeadlineBox%d", i);
			rowBoxes[i] = create_button(name, nullptr, row + Vector(0.19f, 0.0f, 0.0f), Vector(0.245f, 0.031f, 0.0f),
				false, false, IDS_HEADLINE_TIP, 0, 0);
			sprintf(name, "NewsHeadlineHeadline%d", i);
			rowPositions[i] = row + Vector(-0.045f, 0.036f, 0.0f);
			rowHeadlines[i] = create_text(name, "NewsMission", rowPositions[i], nullptr, 0.475f, 0.03f, 1.5f, 0, 0, 0,
				true);
			rowHeadlines[i]->block->set_wrap(true);
		}

		scroll = create_scroll("NewsHeadlineScroll", origin + Vector(0.09f, 0.39699998f, 0.0f), 0.019f, 0.317f, 0, 5,
			5, false);
		ticker = create_text("NewsTicker", TICKER_FONT, origin + Vector(0.10500002f, -0.342f, 0.0f), nullptr, 1.35f,
			0.03f, TICKER_SIZE, 0, 0, 0, false);
		storyIcon = create_static("NewsStoryIcon", "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db",
			Vector(-0.535f, -0.111f, origin.z), nullptr, Vector(0.03f, 0.03f, 0.0f), false, false, false, true, false,
			false, true, 0, 0, false, zero);
		storyHeadline = create_text("NewsStoryHeadline", "Normal", origin + Vector(0.02f, -0.006f, 0.0f), nullptr,
			1.18f, 0.03f, 1.8f, 0, 1, 0, false);
		storyText = create_rich_text("NewsStoryText", 1.08f, 0.27f, origin + Vector(-0.556f, -0.051f, 0.0f), true);
		zOrder = ORDER_CONTROLS;
		set_offset(zero);
		move_to(transform.translation);

		build_list();
		build_ticker();
		select_story();
		add_cancel(0);

		stop_sound();
		sound = ID_String("news_vendor_open");
		Sound_Play(SoundArch_Find(sound), nullptr, nullptr, false);
		soundPlaying = true;
		return WinControl::setup(parent, param);
	}

	int NN_News::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
	{
		switch (message)
		{
		case WIN_VENDOR_CLOSE:
			Win3D_Destroy(this);
			return 0;

		case SCROLL_CHANGED:
			if (arg1 == reinterpret_cast<MsgArg>(scroll) && static_cast<int>(arg2) != firstRow)
			{
				firstRow = static_cast<int>(arg2);
				refresh();
			}
			return 0;

		case WIN_MOUSE_ENTER:
		case WIN_MOUSE_LEAVE:
			// The row's icon frame and box light up together.
			for (int i = 0; i < ROW_COUNT; i++)
			{
				if (message == WIN_MOUSE_ENTER)
					hoverRow = firstRow + i;
				else if (hoverRow == firstRow + i)
					hoverRow = -1;
				if (arg1 == reinterpret_cast<MsgArg>(rowIconFrames[i])
					|| arg1 == reinterpret_cast<MsgArg>(rowBoxes[i]))
				{
					if (arg1 != reinterpret_cast<MsgArg>(rowIconFrames[i]))
						rowIconFrames[i]->handle_message(message, 0, 0);
					if (arg1 != reinterpret_cast<MsgArg>(rowBoxes[i]))
						rowBoxes[i]->handle_message(message, 0, 0);
					return 0;
				}
			}
			return 0;

		case WIN_VENDOR_SHOW_AT:
			set_offset(*reinterpret_cast<const Vector*>(arg1));
			move_to(transform.translation);
			return 0;

		case WIN_CLICKED:
			if (arg1 == reinterpret_cast<MsgArg>(closeButton))
			{
				close();
				return 0;
			}

			// A headline: its story shown.
			selectedRow = -1;
			for (int i = 0; i < ROW_COUNT; i++)
			{
				if (arg1 == reinterpret_cast<MsgArg>(rowIconFrames[i])
					|| arg1 == reinterpret_cast<MsgArg>(rowBoxes[i]))
				{
					selectedRow = i;
					break;
				}
			}
			story = firstRow + selectedRow;
			select_story();
			return 0;
		}
		return 0;
	}

	void NN_News::build_list()
	{
		MirrorDatabase<NewsBroadcastProperties>* list = locationController.get_news(locationController.base);
		const int count = list->count();
		news.reset(new NewsBroadcastProperties[count]);
		newsCount = count;

		// Four passes over the base's news, each taking what the earlier ones
		// left and the pass wants.
		std::vector<bool> used(count, false);
		int n = 0;
		auto take = [&](auto wanted)
		{
			for (int i = 0; i < count; i++)
			{
				const NewsBroadcastProperties* item = list->at(i);
				if (!used[i] && wanted(*item))
				{
					news[n++] = *item;
					used[i] = true;
				}
			}
		};
		take([](const NewsBroadcastProperties& item) { return item.autoselect; });
		take([](const NewsBroadcastProperties& item) { return item.icon == ICON_MISSION_CRITICAL; });
		take([](const NewsBroadcastProperties& item) { return item.breaking; });
		take([](const NewsBroadcastProperties&) { return true; });

		firstRow = 0;
		story = newsCount > 0 ? 0 : -1;
		scroll->handle_message(SCROLL_SET_RANGE, 0, newsCount - 1);
	}

	void NN_News::refresh()
	{
		wchar_t text[1024];
		int row = 0;

		// The news from the scroll position.
		for (int index = firstRow; index < newsCount; index++)
		{
			const NewsBroadcastProperties& item = news[index];
			rowIcons[row]->handle_message(WIN_DISABLE, 0, 0);
			rowIconFrames[row]->handle_message(WIN_DISABLE, 0, 0);
			rowBoxes[row]->handle_message(WIN_DISABLE, 0, 0);
			rowHeadlines[row]->handle_message(WIN_DISABLE, 0, 0);
			rowIcons[row]->handle_message(WIN_HIDE, 0, 0);
			rowIconFrames[row]->handle_message(WIN_HIDE, 0, 0);
			rowBoxes[row]->handle_message(WIN_HIDE, 0, 0);
			rowHeadlines[row]->handle_message(WIN_HIDE, 0, 0);

			const char* model;
			unsigned int tip;
			get_icon(item, model, tip);
			rowIcons[row]->handle_message(WIN_SET_MODEL, reinterpret_cast<MsgArg>(model), 0);
			rowIconFrames[row]->handle_message(WIN_SET_TOOLTIP, tip, 0);

			// A headline of one line a little lower.
			item.headline.sprintf(reinterpret_cast<unsigned short*>(text), 1024);
			rowHeadlines[row]->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(text), 0);
			Vector offset = rowPositions[row];
			if (static_cast<unsigned int>(rowHeadlines[row]->get_block()->get_line_count()) < 2)
				offset.y -= 0.016f;
			rowHeadlines[row]->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&offset), 0);

			const unsigned int shown = index == story ? 1 : 0;
			rowIconFrames[row]->handle_message(WIN_SET_SELECTED, shown, 0);
			rowBoxes[row]->handle_message(WIN_SET_SELECTED, shown, 0);

			if (++row >= ROW_COUNT)
				return;
		}

		// The rows left: empty and hidden.
		for (; row < ROW_COUNT; row++)
		{
			rowIcons[row]->handle_message(WIN_DISABLE, 1, 0);
			rowIconFrames[row]->handle_message(WIN_DISABLE, 1, 0);
			rowBoxes[row]->handle_message(WIN_DISABLE, 1, 0);
			rowHeadlines[row]->handle_message(WIN_DISABLE, 1, 0);
			rowIcons[row]->handle_message(WIN_HIDE, 1, 0);
			rowIconFrames[row]->handle_message(WIN_HIDE, 1, 0);
			rowBoxes[row]->handle_message(WIN_HIDE, 1, 0);
			rowHeadlines[row]->handle_message(WIN_HIDE, 1, 0);
			rowIcons[row]->handle_message(WIN_SET_MODEL, reinterpret_cast<MsgArg>(NEWS_ICONS[0]), 0);
			rowBoxes[row]->handle_message(TEXT_SET_IDS, 0, 0);
			rowHeadlines[row]->handle_message(TEXT_SET_IDS, 0, 0);
		}
	}

	void NN_News::show_story()
	{
		wchar_t text[4096];

		if (story == -1)
			return;

		const NewsBroadcastProperties& item = news[story];
		item.headline.sprintf(reinterpret_cast<unsigned short*>(text), 4096);
		storyHeadline->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(text), 0);
		item.text.sprintf(reinterpret_cast<unsigned short*>(text), 4096);

		RenderDisplayList list;
		list.nodes.push_back(StyleNode(RICHTEXT_TEXT_STYLE));
		RichText_Read(text, static_cast<unsigned int>(wcslen(text)), list, false);
		storyText->set_scroll(0, 0);
		storyText->clear();
		storyText->append(list);

		show_video();

		const char* model;
		unsigned int tip;
		get_icon(item, model, tip);
		storyIcon->handle_message(WIN_SET_MODEL, reinterpret_cast<MsgArg>(model), 0);
		storyIcon->handle_message(WIN_SET_TOOLTIP, tip, 0);
	}

	void NN_News::select_story()
	{
		refresh();
		show_story();
		if (story == -1)
			return;
		const NewsBroadcastProperties& item = news[story];
		KnowledgeMap_LearnText(item.headline);
		KnowledgeMap_LearnText(item.text);
	}

	void NN_News::show_video()
	{
		const char* logo = news[story].get_logo_texture();
		if (videoName && *videoName == logo)
			return;

		release_video();
		videoName = logo;
		if (!video.set_material("MV_vidmaterial"))
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Cannot find material %s in News Vendor",
				__FILE__, __LINE__, "MV_vidmaterial");
		video.swap(videoName->c_str(), "Interface\\NeuroNet\\NewsVendor\\NewsVendor.txm");
	}

	void NN_News::build_ticker()
	{
		std::wstring text;
		wchar_t name[256];
		wchar_t number[256];

		LocationMarket* market = locationController.get_market(locationController.base);
		std::list<const LocationMarketGood*> goods;
		market->find_goods(goods, GoodInfo::COMMODITY);

		// The pieces are added while the text stays below 1024 characters.
		auto append = [&text](std::initializer_list<const wchar_t*> pieces)
		{
			size_t length = 0;
			for (const wchar_t* piece : pieces)
				length += wcslen(piece);
			if (text.size() + length < 1024)
			{
				for (const wchar_t* piece : pieces)
					text += piece;
			}
		};

		do
		{
			// The breaking news' headlines.
			for (int i = 0; i < newsCount; i++)
			{
				const NewsBroadcastProperties& item = news[i];
				if (item.breaking)
				{
					item.headline.sprintf(reinterpret_cast<unsigned short*>(name), 256);
					append({ name, L" --- " });
				}
			}

			// The goods the base sells, in capitals, and their prices.
			for (const LocationMarketGood* good : goods)
			{
				if (!IsSoldByBase(good->info))
					continue;
				const unsigned int id = good->info.goodID;
				const int price = static_cast<int>(floor(market->get_price(id)));
				const GoodInfo* info = GoodList::find_by_id(id);
				if (price <= 0 || info->idsName == 0)
					continue;
				if (!LoadResourceString(resourceModule, info->idsName, name, 256))
				{
					ID_String nickname;
					nickname.id = info->goodID;
					(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING),
						"%s(%d) : *** WARNING: Failed to find string resource %d for good %s\n", __FILE__, __LINE__,
						info->idsName, nickname.get_string());
				}
				for (wchar_t* c = name; *c != 0; c++)
					*c = towupper(*c);
				_itow(price, number, 10);
				append({ name, L" ", number, L" --- " });
			}
		}
		while (!text.empty() && text.size() < TICKER_MIN_LENGTH);

		tickerText = text;
		tickerWidths.assign(tickerText.size(), 0);
		Font::FindFont(TICKER_FONT)->get_widths(tickerText.c_str(), -1, tickerWidths.data());
		draw_ticker(0, 0.0f);
	}

	void NN_News::draw_ticker(int start, float shift)
	{
		const int length = static_cast<int>(tickerText.size());
		if (length == 0)
			return;

		float x = -shift;
		const float limit = screenWidth * TICKER_WIDTH;
		int i;
		for (i = 0; i < length; i++)
		{
			const int c = (i + start) % length;
			if (i >= TICKER_SHOWN || x >= limit)
				break;
			tickerBuffer[i] = tickerText[c];
			x += tickerWidths[c];
		}
		tickerBuffer[i] = 0;
		const float rest = x - limit;
		ticker->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(tickerBuffer), 0);
		ticker->handle_message(TEXT_SET_CUT, std::bit_cast<unsigned int>(shift), std::bit_cast<unsigned int>(rest));
	}

	void NN_News::draw()
	{
		// The row under the mouse and the row of the story shown over the
		// other controls (when in view).
		const int shown = story - firstRow;
		const int hover = hoverRow - firstRow;
		for (Win3D* window = child; window != nullptr; window = window->next)
		{
			window->zOrder = ORDER_CONTROLS;
			if (hover >= 0 && hover < ROW_COUNT)
			{
				const WinControl* control = window->as_control();
				if (control == rowIconFrames[hover] || control == rowBoxes[hover])
					window->zOrder = ORDER_HOVER;
			}
			if (selectedRow >= 0 && shown >= 0 && shown < ROW_COUNT)
			{
				const WinControl* control = window->as_control();
				if (control == rowIconFrames[shown] || control == rowBoxes[shown])
					window->zOrder = ORDER_SELECTED;
			}
		}
		WireControls_ShareSides(rowBoxes, ROW_COUNT);
		background->zOrder = ORDER_BACKGROUND;
		storyText->zOrder = ORDER_TEXT;
		WinControl::draw();
		ButtonControl_Flush();
		ButtonControl_Load();
	}

	void NN_News::update()
	{
		const float dt = static_cast<float>(Timing_GetDelta());
		if (!tickerText.empty())
		{
			tickerOffset += dt * TICKER_SPEED;
			while (tickerOffset >= tickerWidths[tickerStart])
			{
				tickerOffset -= tickerWidths[tickerStart];
				if (++tickerStart >= static_cast<int>(tickerText.size()))
					tickerStart = 0;
			}
			draw_ticker(tickerStart, static_cast<float>(static_cast<int>(floor(tickerOffset + 0.5))));
		}
		WinControl::update();
	}

	bool NN_News::handle(int event)
	{
		if (event == USER_STACKABLE_CANCEL)
		{
			close();
			return true;
		}
		return false;
	}
}

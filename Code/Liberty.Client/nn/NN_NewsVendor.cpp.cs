
namespace Liberty.Client;
using static Liberty.Client.NN_NewsVendor_cpp;

internal static partial class NN_NewsVendor_cpp
{
    internal const int ROW_COUNT = 5;
    internal const uint IDS_TITLE = 0x4AB;
    internal const uint IDS_CLOSE_TIP = 0x42A;
    internal const uint IDS_HEADLINE_TIP = 0x42B;
    internal static readonly string? TICKER_FONT = "NewsTicker";
    internal const float TICKER_SIZE = 2.7f;
    internal const float TICKER_SPEED = 50.0f;
    internal const float TICKER_WIDTH = 0.73125f;
    internal const int TICKER_MIN_LENGTH = 128;
    internal const int TICKER_SHOWN = 256;
    internal static string?[] NEWS_ICONS = new string?[] { "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db", "Interface\\NeuroNet\\NewsVendor\\NEWS_missioncriticalnews.3db", "Interface\\NeuroNet\\NewsVendor\\NEWS_worldnews.3db", "Interface\\NeuroNet\\NewsVendor\\NEWS_missionlead.3db", "Interface\\NeuroNet\\NewsVendor\\NEWS_system.3db", "Interface\\NeuroNet\\NewsVendor\\NEWS_faction.3db", "Interface\\NeuroNet\\NewsVendor\\NEWS_universe.3db" };
    internal static uint[] NEWS_ICON_TIPS = new uint[] { 0x4AE, 0x4AF, 0x4B0, 0x4B1, 0x67C, 0x67D, 0x67E };
    internal const uint NEWS_ICON_COUNT = 7;
    internal const int ICON_MISSION_CRITICAL = 1;
    internal const uint ORDER_BACKGROUND = 99;
    internal const uint ORDER_CONTROLS = 100;
    internal const uint ORDER_HOVER = 101;
    internal const uint ORDER_SELECTED = 102;
    internal const uint ORDER_TEXT = 103;

    public partial class NN_News : WinControl, Event.Handler
    {
        private void release_video()
        {
            video.release();
            videoName = null;
            video.reset();
        }

        private void stop_sound()
        {
            if (soundPlaying)
            {
                Sound_StopAll(SoundArch_Find(sound));
            }
        }

        private void close()
        {
            NavBar_ResumePendingEntry(false);
            Win3D_Destroy(this);
        }

        private static void get_icon(NewsBroadcastProperties item, ref string? model, ref uint tip)
        {
            model = NEWS_ICONS[0];
            tip = IDS_HEADLINE_TIP;
            if ((uint)item.icon < NEWS_ICON_COUNT)
            {
                model = NEWS_ICONS[item.icon];
                tip = NEWS_ICON_TIPS[item.icon];
            }
        }

        private Vector origin;
        private string tickerText = "";
        private StdVector<int> tickerWidths = new();
        private float tickerOffset = 0.0f;
        private int tickerStart = 0;
        private string tickerBuffer { get; set => field = Text.Fit(value, 257); } = "";
        private int materials = -1;
        private string? videoName;
        private SwappedMaterial video = new();
        private int firstRow = 0;
        private int story = 0;
        private NewsBroadcastProperties[] news;
        private int newsCount = 0;
        private ButtonControl? closeButton;
        private TextControl? ticker;
        private StaticControl?[] rowIcons = new StaticControl?[5];
        private WireButtonControl?[] rowIconFrames = new WireButtonControl?[5];
        private WireButtonControl?[] rowBoxes = new WireButtonControl?[5];
        private TextControl?[] rowHeadlines = new TextControl?[5];
        private Vector[] rowPositions = new Vector[5];
        private UIScroll? scroll;
        private TextControl? storyHeadline;
        private RichTextWin? storyText;
        private StaticControl? storyIcon;
        private int hoverRow = -1;
        private int selectedRow = 0;
        private ID_String sound = new();
        private bool soundPlaying = false;
        private StaticControl? background;
    }

    internal static WINFACTORY<NN_News> factory;

    public partial class NN_News
    {
        protected override void Destruct()
        {
            stop_sound();
            release_video();
            ClientDALib.MaterialLib!.FreeLibrary((uint)materials);
            materials = -1;
            if (news != null)
            {
                for (int i = news.Length - 1; i >= 0; i--)
                {
                    news[i].Delete();
                }
            }
            video.Delete();
            Event.Handler.Destruct(this);
            base.Destruct();
        }

        public override bool setup(Win3D? parent, MsgArg param)
        {
            string name;

            size = new Vector(0.43f, 0.3f, 0.0f);
            mouseAreaOffset = new Vector(0.0f, 0.033f, -1.0f);
            origin = new Vector(0.0f, -0.1f, -1.498f);
            Vector zero = new Vector(0.0f, 0.0f, 0.0f);
            background = create_static("NewsBackground", "Interface\\NeuroNet\\NewsVendor\\NEWS_background.cmp", origin,
                null, zero, false, false, false, true, true, false, true, 0, 0, false, zero);
            create_static("NewsHeadlinesFrame", "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineframe.3db",
                origin + new Vector(-0.215f, 0.217f, 0.0f), null, zero, false, false, false, true, true, false, true, 0, 0,
                false, zero);
            create_static("NewsStoryFrame", "Interface\\NeuroNet\\NewsVendor\\NEWS_textframe.3db",
                origin + new Vector(-0.006f, -0.149f, 0.0f), null, zero, false, false, false, true, true, false, true, 0, 0,
                false, zero);
            create_static("NewsVideoFrame", "Interface\\NeuroNet\\NewsVendor\\NEWS_videowindow.3db",
                origin + new Vector(0.364f, 0.24f, 0.0f), null, zero, false, false, false, true, true, false, true, 0, 0,
                false, zero);
            create_text("NewsTitle", "PageHeader", origin + new Vector(-0.003f, 0.471f, 0.0f), null, 1.22f, 0.03f, 2.0f,
                (int)IDS_TITLE, 1, 0, false);
            materials = LoadMaterialLibrary("Interface\\NeuroNet\\MissionVendor\\MV_videoscreen.3db");
            create_static("NewsVideoScreen", "Interface\\NeuroNet\\MissionVendor\\MV_videoscreen.3db",
                origin + new Vector(0.364f, 0.24f, 0.0f), null, zero, false, false, false, true, true, false, true, 0, 0,
                false, zero);
            closeButton = create_button_control("NewsCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", null,
                "ui_select_item", null, origin + new Vector(0.591f, 0.461f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f),
                false, false, false, false, (int)IDS_CLOSE_TIP, 0, 0);

            Vector top = origin + new Vector(-0.39f, 0.36f, 0.0f);
            for (int i = 0; i < ROW_COUNT; i++)
            {
                Vector row = top - new Vector(0.0f, i * 0.0615f, 0.0f);
                name = CFormat.Sprintf("NewsHeadlineIcon%d", i);
                rowIcons[i] = create_static(name, "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db",
                    row + new Vector(-0.125f, 0.0f, 0.0f), null, zero, false, false, false, true, false, false, true, 0, 0,
                    false, zero);
                name = CFormat.Sprintf("NewsHeadlineIconFrame%d", i);
                rowIconFrames[i] = create_button(name, "ui_select_item", row + new Vector(-0.125f, 0.0f, 0.0f),
                    new Vector(0.03f, 0.03f, 0.0f), false, false, (int)IDS_HEADLINE_TIP, 0, 0);
                name = CFormat.Sprintf("NewsHeadlineBox%d", i);
                rowBoxes[i] = create_button(name, null, row + new Vector(0.19f, 0.0f, 0.0f), new Vector(0.245f, 0.031f, 0.0f),
                    false, false, (int)IDS_HEADLINE_TIP, 0, 0);
                name = CFormat.Sprintf("NewsHeadlineHeadline%d", i);
                rowPositions[i] = row + new Vector(-0.045f, 0.036f, 0.0f);
                rowHeadlines[i] = create_text(name, "NewsMission", rowPositions[i], null, 0.475f, 0.03f, 1.5f, 0, 0, 0,
                    true);
                rowHeadlines[i]!.block!.set_wrap(true);
            }

            scroll = create_scroll("NewsHeadlineScroll", origin + new Vector(0.09f, 0.39699998f, 0.0f), 0.019f, 0.317f, 0, 5,
                5, false);
            ticker = create_text("NewsTicker", TICKER_FONT, origin + new Vector(0.10500002f, -0.342f, 0.0f), null, 1.35f,
                0.03f, TICKER_SIZE, 0, 0, 0, false);
            storyIcon = create_static("NewsStoryIcon", "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db",
                new Vector(-0.535f, -0.111f, origin.Z), null, new Vector(0.03f, 0.03f, 0.0f), false, false, false, true, false,
                false, true, 0, 0, false, zero);
            storyHeadline = create_text("NewsStoryHeadline", "Normal", origin + new Vector(0.02f, -0.006f, 0.0f), null,
                1.18f, 0.03f, 1.8f, 0, 1, 0, false);
            storyText = create_rich_text("NewsStoryText", 1.08f, 0.27f, origin + new Vector(-0.556f, -0.051f, 0.0f), true);
            zOrder = ORDER_CONTROLS;
            set_offset(zero);
            move_to(transform.Translation);

            build_list();
            build_ticker();
            select_story();
            ((Event.Handler)this).add_cancel(0);

            stop_sound();
            sound = new ID_String("news_vendor_open");
            Sound_Play(SoundArch_Find(sound), null, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<Sound.Source?>(), false);
            soundPlaying = true;
            return base.setup(parent, param);
        }

        public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
        {
            switch (message)
            {
                case WIN_VENDOR_CLOSE:
                    Win3D_Destroy(this);
                    return 0;

                case SCROLL_CHANGED:
                    if (arg1 == MsgArg.Of(scroll) && arg2.AsInt() != firstRow)
                    {
                        firstRow = arg2.AsInt();
                        refresh();
                    }
                    return 0;

                case WIN_MOUSE_ENTER:
                case WIN_MOUSE_LEAVE:
                    for (int i = 0; i < ROW_COUNT; i++)
                    {
                        if (message == WIN_MOUSE_ENTER)
                        {
                            hoverRow = firstRow + i;
                        }
                        else if (hoverRow == firstRow + i)
                        {
                            hoverRow = -1;
                        }
                        if (arg1 == MsgArg.Of(rowIconFrames[i])
                            || arg1 == MsgArg.Of(rowBoxes[i]))
                        {
                            if (arg1 != MsgArg.Of(rowIconFrames[i]))
                            {
                                rowIconFrames[i]!.handle_message(message, 0, 0);
                            }
                            if (arg1 != MsgArg.Of(rowBoxes[i]))
                            {
                                rowBoxes[i]!.handle_message(message, 0, 0);
                            }
                            return 0;
                        }
                    }
                    return 0;

                case WIN_VENDOR_SHOW_AT:
                    set_offset((Vector)arg1.Ref!);
                    move_to(transform.Translation);
                    return 0;

                case WIN_CLICKED:
                    if (arg1 == MsgArg.Of(closeButton))
                    {
                        close();
                        return 0;
                    }

                    selectedRow = -1;
                    for (int i = 0; i < ROW_COUNT; i++)
                    {
                        if (arg1 == MsgArg.Of(rowIconFrames[i])
                            || arg1 == MsgArg.Of(rowBoxes[i]))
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

        private void build_list()
        {
            MirrorDatabase<NewsBroadcastProperties>? list = locationController.get_news(locationController.@base);
            int count = list!.count();
            NewsBroadcastProperties[]? old = news;
            news = Arrays.New<NewsBroadcastProperties>(count);
            if (old != null)
            {
                for (int i = old.Length - 1; i >= 0; i--)
                {
                    old[i].Delete();
                }
            }
            newsCount = count;

            bool[] used = new bool[count];
            int n = 0;
            global::System.Action<global::System.Func<NewsBroadcastProperties, bool>> take = wanted =>
            {
                for (int i = 0; i < count; i++)
                {
                    NewsBroadcastProperties item = list.at(i)!;
                    if (!used[i] && wanted(item))
                    {
                        news[n++].CopyFrom(item);
                        used[i] = true;
                    }
                }
            };
            take((NewsBroadcastProperties item) => item.autoselect);
            take((NewsBroadcastProperties item) => item.icon == ICON_MISSION_CRITICAL);
            take((NewsBroadcastProperties item) => item.breaking);
            take((NewsBroadcastProperties item) => true);

            firstRow = 0;
            story = newsCount > 0 ? 0 : -1;
            scroll!.handle_message(SCROLL_SET_RANGE, 0, newsCount - 1);
        }

        private void refresh()
        {
            string text = "";
            int row = 0;

            for (int index = firstRow; index < newsCount; index++)
            {
                NewsBroadcastProperties item = news[index];
                rowIcons[row]!.handle_message(WIN_DISABLE, 0, 0);
                rowIconFrames[row]!.handle_message(WIN_DISABLE, 0, 0);
                rowBoxes[row]!.handle_message(WIN_DISABLE, 0, 0);
                rowHeadlines[row]!.handle_message(WIN_DISABLE, 0, 0);
                rowIcons[row]!.handle_message(WIN_HIDE, 0, 0);
                rowIconFrames[row]!.handle_message(WIN_HIDE, 0, 0);
                rowBoxes[row]!.handle_message(WIN_HIDE, 0, 0);
                rowHeadlines[row]!.handle_message(WIN_HIDE, 0, 0);

                string? model = null;
                uint tip = 0;
                get_icon(item, ref model, ref tip);
                rowIcons[row]!.handle_message(WIN_SET_MODEL, model, 0);
                rowIconFrames[row]!.handle_message(WIN_SET_TOOLTIP, tip, 0);

                item.headline.sprintf(ref text, 1024);
                rowHeadlines[row]!.handle_message(TEXT_SET_TEXT, text, 0);
                Vector offset = rowPositions[row];
                if ((uint)rowHeadlines[row]!.get_block()!.get_line_count() < 2)
                {
                    offset.Y -= 0.016f;
                }
                rowHeadlines[row]!.handle_message(WIN_SET_OFFSET, MsgArg.Of(offset), 0);

                uint shown = index == story ? 1u : 0u;
                rowIconFrames[row]!.handle_message(WIN_SET_SELECTED, shown, 0);
                rowBoxes[row]!.handle_message(WIN_SET_SELECTED, shown, 0);

                if (++row >= ROW_COUNT)
                {
                    return;
                }
            }

            for (; row < ROW_COUNT; row++)
            {
                rowIcons[row]!.handle_message(WIN_DISABLE, 1, 0);
                rowIconFrames[row]!.handle_message(WIN_DISABLE, 1, 0);
                rowBoxes[row]!.handle_message(WIN_DISABLE, 1, 0);
                rowHeadlines[row]!.handle_message(WIN_DISABLE, 1, 0);
                rowIcons[row]!.handle_message(WIN_HIDE, 1, 0);
                rowIconFrames[row]!.handle_message(WIN_HIDE, 1, 0);
                rowBoxes[row]!.handle_message(WIN_HIDE, 1, 0);
                rowHeadlines[row]!.handle_message(WIN_HIDE, 1, 0);
                rowIcons[row]!.handle_message(WIN_SET_MODEL, NEWS_ICONS[0], 0);
                rowBoxes[row]!.handle_message(TEXT_SET_IDS, 0, 0);
                rowHeadlines[row]!.handle_message(TEXT_SET_IDS, 0, 0);
            }
        }

        private void show_story()
        {
            string text = "";

            if (story == -1)
            {
                return;
            }

            NewsBroadcastProperties item = news[story];
            item.headline.sprintf(ref text, 4096);
            storyHeadline!.handle_message(TEXT_SET_TEXT, text, 0);
            item.text.sprintf(ref text, 4096);

            RenderDisplayList list = new();
            list.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_TEXT_STYLE)));
            RichText_Read(text, (uint)text.Length, list, false);
            storyText!.set_scroll(0, 0);
            storyText.clear();
            storyText.append(list);

            show_video();

            string? model = null;
            uint tip = 0;
            get_icon(item, ref model, ref tip);
            storyIcon!.handle_message(WIN_SET_MODEL, model, 0);
            storyIcon.handle_message(WIN_SET_TOOLTIP, tip, 0);
            list.Delete();
        }

        private void select_story()
        {
            refresh();
            show_story();
            if (story == -1)
            {
                return;
            }
            NewsBroadcastProperties item = news[story];
            KnowledgeMap_LearnText(item.headline);
            KnowledgeMap_LearnText(item.text);
        }

        private void show_video()
        {
            string? logo = news[story].get_logo_texture();
            if (videoName != null && videoName == logo)
            {
                return;
            }

            release_video();
            videoName = logo;
            if (!video.set_material("MV_vidmaterial"))
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Cannot find material %s in News Vendor",
                    "Lancer/nn/NN_NewsVendor.cpp", 508, "MV_vidmaterial");
            }
            video.swap(videoName, "Interface\\NeuroNet\\NewsVendor\\NewsVendor.txm");
        }

        private void build_ticker()
        {
            string text = "";
            string name = "";
            string number = "";

            LocationMarket? market = locationController.get_market(locationController.@base);
            StdList<LocationMarketGood?> goods = new();
            market!.find_goods(goods, GoodInfo.COMMODITY);

            global::System.Action<string[]> append = pieces =>
            {
                int length = 0;
                foreach (string piece in pieces)
                {
                    length += piece.Length;
                }
                if (text.Length + length < 1024)
                {
                    foreach (string piece in pieces)
                    {
                        text += piece;
                    }
                }
            };

            do
            {
                for (int i = 0; i < newsCount; i++)
                {
                    NewsBroadcastProperties item = news[i];
                    if (item.breaking)
                    {
                        item.headline.sprintf(ref name, 256);
                        append(new string[] { name, " --- " });
                    }
                }

                foreach (LocationMarketGood? good in goods)
                {
                    if (!IsSoldByBase(good!.info))
                    {
                        continue;
                    }
                    uint id = good.info.goodID;
                    int price = DoubleToInt(global::System.Math.Floor((double)market.get_price(id)));
                    GoodInfo? info = GoodList.find_by_id(id);
                    if (price <= 0 || info!.idsName == 0)
                    {
                        continue;
                    }
                    if (LoadResourceString((uint)info.idsName, ref name, 256) == 0)
                    {
                        ID_String nickname = new ID_String();
                        nickname.id = info.goodID;
                        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING),
                            "%s(%d) : *** WARNING: Failed to find string resource %d for good %s\n", "Lancer/nn/NN_NewsVendor.cpp", 563,
                            info.idsName, nickname.get_string());
                    }
                    char[] chars = name.ToCharArray();
                    for (int c = 0; c < chars.Length; c++)
                    {
                        chars[c] = CRuntime.toupper(chars[c]);
                    }
                    name = new string(chars);
                    number = CRuntime._itoa(price, 10);
                    append(new string[] { name, " ", number, " --- " });
                }
            }
            while (text.Length != 0 && text.Length < TICKER_MIN_LENGTH);

            tickerText = text;
            tickerWidths.assign(tickerText.Length, 0);
            Font.FindFont(TICKER_FONT)!.get_widths(tickerText, -1, tickerWidths.data());
            draw_ticker(0, 0.0f);
        }

        private void draw_ticker(int start, float shift)
        {
            int length = tickerText.Length;
            if (length == 0)
            {
                return;
            }

            float x = -shift;
            float limit = screenWidth * TICKER_WIDTH;
            char[] shownChars = new char[TICKER_SHOWN + 2];
            int i;
            for (i = 0; i < length; i++)
            {
                int c = (i + start) % length;
                if (i >= TICKER_SHOWN || x >= limit)
                {
                    break;
                }
                shownChars[i] = tickerText[c];
                x += tickerWidths[c];
            }
            shownChars[i] = '\0';
            tickerBuffer = new string(shownChars, 0, i);
            float rest = x - limit;
            ticker!.handle_message(TEXT_SET_TEXT, tickerBuffer, 0);
            uint restBits = global::System.BitConverter.SingleToUInt32Bits(rest);
            uint shiftBits = global::System.BitConverter.SingleToUInt32Bits(shift);
            ticker.handle_message(TEXT_SET_CUT, shiftBits, restBits);
        }

        public override void draw()
        {
            int shown = story - firstRow;
            int hover = hoverRow - firstRow;
            for (Win3D? window = child; window != null; window = window.next)
            {
                window.zOrder = ORDER_CONTROLS;
                if (hover >= 0 && hover < ROW_COUNT)
                {
                    WinControl? control = window.as_control();
                    if (control == rowIconFrames[hover] || control == rowBoxes[hover])
                    {
                        window.zOrder = ORDER_HOVER;
                    }
                }
                if (selectedRow >= 0 && shown >= 0 && shown < ROW_COUNT)
                {
                    WinControl? control = window.as_control();
                    if (control == rowIconFrames[shown] || control == rowBoxes[shown])
                    {
                        window.zOrder = ORDER_SELECTED;
                    }
                }
            }
            WireControls_ShareSides(rowBoxes, ROW_COUNT);
            background!.zOrder = ORDER_BACKGROUND;
            storyText!.zOrder = ORDER_TEXT;
            base.draw();
            ButtonControl_Flush();
            ButtonControl_Load();
        }

        public override void update()
        {
            float dt = (float)Timing_GetDelta();
            if (tickerText.Length != 0)
            {
                tickerOffset += dt * TICKER_SPEED;
                while (tickerOffset >= tickerWidths[tickerStart])
                {
                    tickerOffset -= tickerWidths[tickerStart];
                    if (++tickerStart >= tickerText.Length)
                    {
                        tickerStart = 0;
                    }
                }
                draw_ticker(tickerStart, (float)DoubleToInt(global::System.Math.Floor(tickerOffset + 0.5)));
            }
            base.update();
        }

        public virtual bool handle(int @event)
        {
            if (@event == USER_STACKABLE_CANCEL)
            {
                close();
                return true;
            }
            return false;
        }
    }
}

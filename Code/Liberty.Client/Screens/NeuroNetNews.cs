using System;
using System.Collections.Generic;
using System.Globalization;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Game.Common;

namespace Liberty.Client.Screens;

public class NeuroNetNews : WindowControl, Event.IHandler
{
    private void ReleaseVideo()
    {
        _videoMaterial.Release();
        _videoLogo = null;
        _videoMaterial.Reset();
    }

    private void StopSound()
    {
        if (_soundPlaying)
        {
            Sound.StopAll(ArchetypeClient.IniSound.Find(_vendorSound));
        }
    }

    private void Close()
    {
        NavBar.ResumePendingEntry(false);
        WindowManager.Destroy(this);
    }

    private static void GetIcon(NewsBroadcastProperties item, out string model, out StringId tip)
    {
        model = s_newsIcons[0];
        tip = IdsHeadlineTip;
        if ((uint)item.Icon < NewsIconCount)
        {
            model = s_newsIcons[(int)item.Icon];
            tip = s_newsIconTips[(int)item.Icon];
        }
    }

    private Vector _framePosition;
    private string _tickerText = "";
    private int[] _tickerCharacterWidths = [];
    private float _tickerShift = 0.0f;
    private int _tickerFirstCharacter = 0;
    private string _tickerShownText = "";
    private int _videoScreenMaterialLibrary = -1;
    private string? _videoLogo;
    private SwappedMaterial _videoMaterial = new();
    private int _firstRow = 0;
    private int _shownStory = 0;
    private NewsBroadcastProperties[] _news = [];
    private int _newsCount = 0;
    private Vector[] _rowHeadlinePositions = new Vector[RowCount];
    private int _hoveredStory = -1;
    private int _selectedRow = 0;
    private IdString _vendorSound = new();
    private bool _soundPlaying = false;

    private ControlSet Controls { get => field ?? throw new InvalidOperationException("The news window has no controls."); set; }

    protected override void Destruct()
    {
        StopSound();
        ReleaseVideo();
        RenderHost.Batcher.FreeLibrary((uint)_videoScreenMaterialLibrary);
        _videoScreenMaterialLibrary = -1;
        for (int newsIndex = _news.Length - 1; newsIndex >= 0; newsIndex--)
        {
            _news[newsIndex].Delete();
        }
        _videoMaterial.Delete();
        Event.IHandler.Destruct(this);
        base.Destruct();
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        Size = new Vector(0.43f, 0.3f, 0.0f);
        MouseAreaOffset = new Vector(0.0f, 0.033f, -1.0f);
        _framePosition = new Vector(0.0f, -0.1f, -1.498f);
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        Controls = new ControlSet(this);
        ZOrder = NeuroNet.OrderControls;
        SetOffset(zero);
        MoveTo(Transform.Translation);

        BuildList();
        BuildTicker();
        SelectStory();
        ((Event.IHandler)this).AddCancel();

        StopSound();
        _vendorSound = new IdString("news_vendor_open");
        Sound.Play(ArchetypeClient.IniSound.Find(_vendorSound), null, false);
        _soundPlaying = true;
        return base.Setup(parent, setup);
    }

    public override void CloseVendorWindow()
    {
        WindowManager.Destroy(this);
    }

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.ScrollChanged:
                if (sender == Controls.Scroll && value != _firstRow)
                {
                    _firstRow = value;
                    RefreshRows();
                }
                return false;

            case ControlNotification.MouseEnter:
            case ControlNotification.MouseLeave:
                for (int rowIndex = 0; rowIndex < RowCount; rowIndex++)
                {
                    if (message == ControlNotification.MouseEnter)
                    {
                        _hoveredStory = _firstRow + rowIndex;
                    }
                    else if (_hoveredStory == _firstRow + rowIndex)
                    {
                        _hoveredStory = -1;
                    }
                    if (sender == Controls.RowIconFrames[rowIndex]
                        || sender == Controls.RowBoxes[rowIndex])
                    {
                        if (sender != Controls.RowIconFrames[rowIndex])
                        {
                            Controls.RowIconFrames[rowIndex].HandleMessage(message, null, 0);
                        }
                        if (sender != Controls.RowBoxes[rowIndex])
                        {
                            Controls.RowBoxes[rowIndex].HandleMessage(message, null, 0);
                        }
                        return false;
                    }
                }
                return false;

            case ControlNotification.Clicked:
                if (sender == Controls.CloseButton)
                {
                    Close();
                    return false;
                }

                _selectedRow = -1;
                for (int rowIndex = 0; rowIndex < RowCount; rowIndex++)
                {
                    if (sender == Controls.RowIconFrames[rowIndex]
                        || sender == Controls.RowBoxes[rowIndex])
                    {
                        _selectedRow = rowIndex;
                        break;
                    }
                }
                _shownStory = _firstRow + _selectedRow;
                SelectStory();
                return false;
        }
        return false;
    }

    private void BuildList()
    {
        MirrorDatabase<NewsBroadcastProperties> baseNews = LocationController.Instance.GetNews(LocationController.Instance.CurrentBase);
        int count = baseNews.Count();
        NewsBroadcastProperties[] oldNews = _news;
        _news = Arrays.New<NewsBroadcastProperties>(count);
        for (int oldIndex = oldNews.Length - 1; oldIndex >= 0; oldIndex--)
        {
            oldNews[oldIndex].Delete();
        }
        _newsCount = count;

        bool[] used = new bool[count];
        int takenCount = 0;
        global::System.Action<global::System.Func<NewsBroadcastProperties, bool>> takeNews = isWanted =>
        {
            for (int newsIndex = 0; newsIndex < count; newsIndex++)
            {
                NewsBroadcastProperties item = baseNews.Records[newsIndex];
                if (!used[newsIndex] && isWanted(item))
                {
                    _news[takenCount++].CopyFrom(item);
                    used[newsIndex] = true;
                }
            }
        };
        takeNews((NewsBroadcastProperties item) => item.Autoselect);
        takeNews((NewsBroadcastProperties item) => item.Icon == NewsIcon.Critical);
        takeNews((NewsBroadcastProperties item) => item.Breaking);
        takeNews((NewsBroadcastProperties item) => true);

        _firstRow = 0;
        _shownStory = _newsCount > 0 ? 0 : -1;
        Controls.Scroll.SetScrollRange(0, _newsCount - 1);
    }

    private void RefreshRows()
    {
        string text = "";
        int row = 0;

        for (int newsIndex = _firstRow; newsIndex < _newsCount; newsIndex++)
        {
            NewsBroadcastProperties item = _news[newsIndex];
            Controls.RowIcons[row].Active = true;
            Controls.RowIconFrames[row].Active = true;
            Controls.RowBoxes[row].Active = true;
            Controls.RowHeadlines[row].Active = true;
            Controls.RowIcons[row].Show();
            Controls.RowIconFrames[row].Show();
            Controls.RowBoxes[row].Show();
            Controls.RowHeadlines[row].Show();

            GetIcon(item, out string model, out StringId tip);
            Controls.RowIcons[row].SetModel(model, null);
            Controls.RowIconFrames[row].SetToolTip(tip);

            item.Headline.Format(ref text, 1024);
            Controls.RowHeadlines[row].ReplaceText(text);
            Vector headlinePosition = _rowHeadlinePositions[row];
            if ((uint)Controls.RowHeadlines[row].Block.GetLineCount() < 2)
            {
                headlinePosition.Y -= 0.016f;
            }
            Controls.RowHeadlines[row].SetModelOffset(headlinePosition);

            bool shown = newsIndex == _shownStory;
            Controls.RowIconFrames[row].SetSelected(shown);
            Controls.RowBoxes[row].SetSelected(shown);

            if (++row >= RowCount)
            {
                return;
            }
        }

        for (; row < RowCount; row++)
        {
            Controls.RowIcons[row].Active = false;
            Controls.RowIconFrames[row].Active = false;
            Controls.RowBoxes[row].Active = false;
            Controls.RowHeadlines[row].Active = false;
            Controls.RowIcons[row].Hide();
            Controls.RowIconFrames[row].Hide();
            Controls.RowBoxes[row].Hide();
            Controls.RowHeadlines[row].Hide();
            Controls.RowIcons[row].SetModel(s_newsIcons[0], null);
            Controls.RowBoxes[row].ReplaceTextIds(StringId.None);
            Controls.RowHeadlines[row].ReplaceTextIds(StringId.None);
        }
    }

    private void ShowStory()
    {
        string text = "";

        if (_shownStory == -1)
        {
            return;
        }

        NewsBroadcastProperties item = _news[_shownStory];
        item.Headline.Format(ref text, 4096);
        Controls.StoryHeadline.ReplaceText(text);
        item.Text.Format(ref text, 4096);

        RenderDisplayList list = new();
        list.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Text)));
        RichText.Read(text, (uint)text.Length, list, false);
        Controls.StoryText.SetScroll(0, 0);
        Controls.StoryText.Clear();
        Controls.StoryText.Append(list);

        ShowVideo();

        GetIcon(item, out string model, out StringId tip);
        Controls.StoryIcon.SetModel(model, null);
        Controls.StoryIcon.SetToolTip(tip);
        list.Delete();
    }

    private void SelectStory()
    {
        RefreshRows();
        ShowStory();
        if (_shownStory == -1)
        {
            return;
        }
        NewsBroadcastProperties item = _news[_shownStory];
        KnowledgeMap.LearnText(item.Headline);
        KnowledgeMap.LearnText(item.Text);
    }

    private void ShowVideo()
    {
        string? logo = _news[_shownStory].GetLogoTexture();
        if (_videoLogo != null && _videoLogo == logo)
        {
            return;
        }

        ReleaseVideo();
        _videoLogo = logo;
        if (!_videoMaterial.SetMaterial("MV_vidmaterial"))
        {
            GameLog.Error("Cannot find material MV_vidmaterial in News Vendor");
        }
        _videoMaterial.Swap(_videoLogo, "Interface\\NeuroNet\\NewsVendor\\NewsVendor.txm");
    }

    private void BuildTicker()
    {
        string text = "";
        string name = "";
        string number = "";

        LocationMarket market = LocationController.Instance.RequireMarket(LocationController.Instance.CurrentBase);
        List<LocationMarketGood> goods = [];
        market.FindGoods(goods, GoodType.Commodity);

        global::System.Action<string[]> appendIfRoom = pieces =>
        {
            int length = 0;
            foreach (string piece in pieces)
            {
                length += piece.Length;
            }
            if (text.Length + length < TickerTextLimit)
            {
                foreach (string piece in pieces)
                {
                    text += piece;
                }
            }
        };

        do
        {
            for (int newsIndex = 0; newsIndex < _newsCount; newsIndex++)
            {
                NewsBroadcastProperties item = _news[newsIndex];
                if (item.Breaking)
                {
                    item.Headline.Format(ref name, 256);
                    appendIfRoom(new string[] { name, " --- " });
                }
            }

            foreach (LocationMarketGood good in goods)
            {
                if (!MarketGoodInfo.IsSoldByBase(good.Entry))
                {
                    continue;
                }
                GoodId id = good.Entry.GoodId;
                int price = DoubleToInt(global::System.Math.Floor((double)market.GetPrice(id)));
                GoodInfo goodInfo = GoodList.Require(id);
                if (price <= 0 || goodInfo.IdsName == StringId.None)
                {
                    continue;
                }
                if (ResourceStrings.Load(goodInfo.IdsName, ref name, 256) == 0)
                {
                    IdString nickname = new IdString();
                    nickname.Id = goodInfo.GoodId.Value;
                    GameLog.Warning(
                        $"Failed to find string resource {goodInfo.IdsName:d} for good {nickname.GetString()}");
                }
                char[] characters = name.ToCharArray();
                for (int letterIndex = 0; letterIndex < characters.Length; letterIndex++)
                {
                    if (char.IsAsciiLetterLower(characters[letterIndex]))
                    {
                        characters[letterIndex] = (char)(characters[letterIndex] - ('a' - 'A'));
                    }
                }
                name = new string(characters);
                number = price.ToString(CultureInfo.InvariantCulture);
                appendIfRoom(new string[] { name, " ", number, " --- " });
            }
        }
        while (text.Length != 0 && text.Length < TickerMinLength);

        _tickerText = text;
        _tickerCharacterWidths = new int[_tickerText.Length];
        Font.RequireFont(s_tickerFont).GetWidths(_tickerText, -1, _tickerCharacterWidths);
        DrawTicker(0, 0.0f);
    }

    private void DrawTicker(int start, float shift)
    {
        int length = _tickerText.Length;
        if (length == 0)
        {
            return;
        }

        float shownWidth = -shift;
        float widthLimit = DisplayManager.ScreenWidth * TickerScreenWidthShare;
        char[] shownChars = new char[TickerMaxShownCharacters + 2];
        int shownCount;
        for (shownCount = 0; shownCount < length; shownCount++)
        {
            int textIndex = (shownCount + start) % length;
            if (shownCount >= TickerMaxShownCharacters || shownWidth >= widthLimit)
            {
                break;
            }
            shownChars[shownCount] = _tickerText[textIndex];
            shownWidth += _tickerCharacterWidths[textIndex];
        }
        shownChars[shownCount] = '\0';
        _tickerShownText = new string(shownChars, 0, shownCount);
        float rightCut = shownWidth - widthLimit;
        Controls.Ticker.ReplaceText(_tickerShownText);
        Controls.Ticker.SetCut(shift, rightCut);
    }

    public override void Draw()
    {
        int shownRow = _shownStory - _firstRow;
        int hoveredRow = _hoveredStory - _firstRow;
        for (Window3D? window = Child; window != null; window = window.Next)
        {
            window.ZOrder = NeuroNet.OrderControls;
            if (hoveredRow >= 0 && hoveredRow < RowCount)
            {
                WindowControl? control = window.AsControl();
                if (control == Controls.RowIconFrames[hoveredRow] || control == Controls.RowBoxes[hoveredRow])
                {
                    window.ZOrder = NeuroNet.OrderHover;
                }
            }
            if (_selectedRow >= 0 && shownRow >= 0 && shownRow < RowCount)
            {
                WindowControl? control = window.AsControl();
                if (control == Controls.RowIconFrames[shownRow] || control == Controls.RowBoxes[shownRow])
                {
                    window.ZOrder = NeuroNet.OrderSelected;
                }
            }
        }
        WireControls.ShareSides(Controls.RowBoxes, RowCount);
        Controls.Background.ZOrder = NeuroNet.OrderBackground;
        Controls.StoryText.ZOrder = NeuroNet.OrderText;
        base.Draw();
        ButtonIcons.Flush();
        ButtonIcons.Load();
    }

    public override void Update()
    {
        float deltaTime = (float)FrameTiming.GetDelta();
        if (_tickerText.Length != 0)
        {
            _tickerShift += deltaTime * TickerPixelsPerSecond;
            while (_tickerShift >= _tickerCharacterWidths[_tickerFirstCharacter])
            {
                _tickerShift -= _tickerCharacterWidths[_tickerFirstCharacter];
                if (++_tickerFirstCharacter >= _tickerText.Length)
                {
                    _tickerFirstCharacter = 0;
                }
            }
            DrawTicker(_tickerFirstCharacter, (float)DoubleToInt(global::System.Math.Floor(_tickerShift + 0.5)));
        }
        base.Update();
    }

    public virtual bool Handle(UserCommand @event)
    {
        if (@event == UserCommand.StackableCancel)
        {
            Close();
            return true;
        }
        return false;
    }

    internal const int RowCount = 5;
    internal const StringId IdsTitle = (StringId)0x4AB;
    internal const StringId IdsCloseTip = (StringId)0x42A;
    internal const StringId IdsHeadlineTip = (StringId)0x42B;
    internal static readonly string s_tickerFont = "NewsTicker";
    internal const float TickerPixelsPerSecond = 50.0f;
    internal const float TickerScreenWidthShare = 0.73125f;
    internal const int TickerMinLength = 128;
    internal const int TickerMaxShownCharacters = 256;
    internal static string[] s_newsIcons = new string[] { "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db", "Interface\\NeuroNet\\NewsVendor\\NEWS_missioncriticalnews.3db", "Interface\\NeuroNet\\NewsVendor\\NEWS_worldnews.3db", "Interface\\NeuroNet\\NewsVendor\\NEWS_missionlead.3db", "Interface\\NeuroNet\\NewsVendor\\NEWS_system.3db", "Interface\\NeuroNet\\NewsVendor\\NEWS_faction.3db", "Interface\\NeuroNet\\NewsVendor\\NEWS_universe.3db" };
    internal static StringId[] s_newsIconTips = [(StringId)0x4AE, (StringId)0x4AF, (StringId)0x4B0, (StringId)0x4B1, (StringId)0x67C, (StringId)0x67D, (StringId)0x67E];
    internal const uint NewsIconCount = 7;

    internal const int TickerTextLimit = 1024;

    private sealed class ControlSet
    {
        public readonly StaticControl Background;
        public readonly ButtonControl CloseButton;
        public readonly StaticControl[] RowIcons = new StaticControl[RowCount];
        public readonly WireButtonControl[] RowIconFrames = new WireButtonControl[RowCount];
        public readonly WireButtonControl[] RowBoxes = new WireButtonControl[RowCount];
        public readonly TextControl[] RowHeadlines = new TextControl[RowCount];
        public readonly UIScroll Scroll;
        public readonly TextControl Ticker;
        public readonly StaticControl StoryIcon;
        public readonly TextControl StoryHeadline;
        public readonly RichTextWindow StoryText;

        public ControlSet(NeuroNetNews window)
        {
            Vector zero = new Vector(0.0f, 0.0f, 0.0f);
            string name;

            Background = window.CreateStatic("NewsBackground", "Interface\\NeuroNet\\NewsVendor\\NEWS_background.cmp", window._framePosition,
                null, zero, false, false, false, true, true, false, 0);
            window.CreateStatic("NewsHeadlinesFrame", "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineframe.3db",
                window._framePosition + new Vector(-0.215f, 0.217f, 0.0f), null, zero, false, false, false, true, true, false, 0);
            window.CreateStatic("NewsStoryFrame", "Interface\\NeuroNet\\NewsVendor\\NEWS_textframe.3db",
                window._framePosition + new Vector(-0.006f, -0.149f, 0.0f), null, zero, false, false, false, true, true, false, 0);
            window.CreateStatic("NewsVideoFrame", "Interface\\NeuroNet\\NewsVendor\\NEWS_videowindow.3db",
                window._framePosition + new Vector(0.364f, 0.24f, 0.0f), null, zero, false, false, false, true, true, false, 0);
            window.CreateText("NewsTitle", "PageHeader", window._framePosition + new Vector(-0.003f, 0.471f, 0.0f), null, 1.22f, 0.03f, IdsTitle, TextAlignment.Center, StringId.None, false);
            window._videoScreenMaterialLibrary = ModelLoader.LoadMaterialLibrary("Interface\\NeuroNet\\MissionVendor\\MV_videoscreen.3db");
            window.CreateStatic("NewsVideoScreen", "Interface\\NeuroNet\\MissionVendor\\MV_videoscreen.3db",
                window._framePosition + new Vector(0.364f, 0.24f, 0.0f), null, zero, false, false, false, true, true, false, 0);
            CloseButton = window.CreateButtonControl("NewsCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", null,
                "ui_select_item", null, window._framePosition + new Vector(0.591f, 0.461f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f),
                false, false, IdsCloseTip, StringId.None, UserCommand.None);

            Vector topRowPosition = window._framePosition + new Vector(-0.39f, 0.36f, 0.0f);
            for (int rowIndex = 0; rowIndex < RowCount; rowIndex++)
            {
                Vector rowPosition = topRowPosition - new Vector(0.0f, rowIndex * 0.0615f, 0.0f);
                name = $"NewsHeadlineIcon{rowIndex}";
                RowIcons[rowIndex] = window.CreateStatic(name, "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db",
                    rowPosition + new Vector(-0.125f, 0.0f, 0.0f), null, zero, false, false, false, true, false, false, 0);
                name = $"NewsHeadlineIconFrame{rowIndex}";
                RowIconFrames[rowIndex] = window.CreateButton(name, "ui_select_item", rowPosition + new Vector(-0.125f, 0.0f, 0.0f),
                    new Vector(0.03f, 0.03f, 0.0f), false, IdsHeadlineTip, UserCommand.None);
                name = $"NewsHeadlineBox{rowIndex}";
                RowBoxes[rowIndex] = window.CreateButton(name, null, rowPosition + new Vector(0.19f, 0.0f, 0.0f), new Vector(0.245f, 0.031f, 0.0f),
                    false, IdsHeadlineTip, UserCommand.None);
                name = $"NewsHeadlineHeadline{rowIndex}";
                window._rowHeadlinePositions[rowIndex] = rowPosition + new Vector(-0.045f, 0.036f, 0.0f);
                RowHeadlines[rowIndex] = window.CreateText(name, "NewsMission", window._rowHeadlinePositions[rowIndex], null, 0.475f, 0.03f, StringId.None, TextAlignment.Near, StringId.None,
                    true);
                RowHeadlines[rowIndex].Block.SetWrap(true);
            }

            Scroll = window.CreateScroll("NewsHeadlineScroll", window._framePosition + new Vector(0.09f, 0.39699998f, 0.0f), 0.019f, 0.317f, 0, 5,
                5, false);
            Ticker = window.CreateText("NewsTicker", s_tickerFont, window._framePosition + new Vector(0.10500002f, -0.342f, 0.0f), null, 1.35f,
                0.03f, StringId.None, TextAlignment.Near, StringId.None, false);
            StoryIcon = window.CreateStatic("NewsStoryIcon", "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db",
                new Vector(-0.535f, -0.111f, window._framePosition.Z), null, new Vector(0.03f, 0.03f, 0.0f), false, false, false, true, false,
                false, 0);
            StoryHeadline = window.CreateText("NewsStoryHeadline", "Normal", window._framePosition + new Vector(0.02f, -0.006f, 0.0f), null,
                1.18f, 0.03f, StringId.None, TextAlignment.Center, StringId.None, false);
            StoryText = window.CreateRichText("NewsStoryText", 1.08f, 0.27f, window._framePosition + new Vector(-0.556f, -0.051f, 0.0f), true);
        }
    }
}

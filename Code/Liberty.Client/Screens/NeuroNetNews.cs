using System.Collections.Generic;
using System.Globalization;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Interface;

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

    private static void GetIcon(NewsBroadcastProperties item, ref string? model, ref uint tip)
    {
        model = s_newsIcons[0];
        tip = IdsHeadlineTip;
        if ((uint)item.Icon < NewsIconCount)
        {
            model = s_newsIcons[item.Icon];
            tip = s_newsIconTips[item.Icon];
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
    private NewsBroadcastProperties[] _news;
    private int _newsCount = 0;
    private ButtonControl? _closeButton;
    private TextControl? _ticker;
    private StaticControl?[] _rowIcons = new StaticControl?[5];
    private WireButtonControl?[] _rowIconFrames = new WireButtonControl?[5];
    private WireButtonControl?[] _rowBoxes = new WireButtonControl?[5];
    private TextControl?[] _rowHeadlines = new TextControl?[5];
    private Vector[] _rowHeadlinePositions = new Vector[5];
    private UIScroll? _scroll;
    private TextControl? _storyHeadline;
    private RichTextWindow? _storyText;
    private StaticControl? _storyIcon;
    private int _hoveredStory = -1;
    private int _selectedRow = 0;
    private IdString _vendorSound = new();
    private bool _soundPlaying = false;
    private StaticControl? _background;

    protected override void Destruct()
    {
        StopSound();
        ReleaseVideo();
        RenderHost.Batcher.FreeLibrary((uint)_videoScreenMaterialLibrary);
        _videoScreenMaterialLibrary = -1;
        if (_news != null)
        {
            for (int newsIndex = _news.Length - 1; newsIndex >= 0; newsIndex--)
            {
                _news[newsIndex].Delete();
            }
        }
        _videoMaterial.Delete();
        Event.IHandler.Destruct(this);
        base.Destruct();
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        string name;

        Size = new Vector(0.43f, 0.3f, 0.0f);
        MouseAreaOffset = new Vector(0.0f, 0.033f, -1.0f);
        _framePosition = new Vector(0.0f, -0.1f, -1.498f);
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        _background = CreateStatic("NewsBackground", "Interface\\NeuroNet\\NewsVendor\\NEWS_background.cmp", _framePosition,
            null, zero, false, false, false, true, true, false, 0);
        CreateStatic("NewsHeadlinesFrame", "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineframe.3db",
            _framePosition + new Vector(-0.215f, 0.217f, 0.0f), null, zero, false, false, false, true, true, false, 0);
        CreateStatic("NewsStoryFrame", "Interface\\NeuroNet\\NewsVendor\\NEWS_textframe.3db",
            _framePosition + new Vector(-0.006f, -0.149f, 0.0f), null, zero, false, false, false, true, true, false, 0);
        CreateStatic("NewsVideoFrame", "Interface\\NeuroNet\\NewsVendor\\NEWS_videowindow.3db",
            _framePosition + new Vector(0.364f, 0.24f, 0.0f), null, zero, false, false, false, true, true, false, 0);
        CreateText("NewsTitle", "PageHeader", _framePosition + new Vector(-0.003f, 0.471f, 0.0f), null, 1.22f, 0.03f, (int)IdsTitle, 1, 0, false);
        _videoScreenMaterialLibrary = ModelLoader.LoadMaterialLibrary("Interface\\NeuroNet\\MissionVendor\\MV_videoscreen.3db");
        CreateStatic("NewsVideoScreen", "Interface\\NeuroNet\\MissionVendor\\MV_videoscreen.3db",
            _framePosition + new Vector(0.364f, 0.24f, 0.0f), null, zero, false, false, false, true, true, false, 0);
        _closeButton = CreateButtonControl("NewsCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", null,
            "ui_select_item", null, _framePosition + new Vector(0.591f, 0.461f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f),
            false, false, (int)IdsCloseTip, 0, 0);

        Vector topRowPosition = _framePosition + new Vector(-0.39f, 0.36f, 0.0f);
        for (int rowIndex = 0; rowIndex < RowCount; rowIndex++)
        {
            Vector rowPosition = topRowPosition - new Vector(0.0f, rowIndex * 0.0615f, 0.0f);
            name = $"NewsHeadlineIcon{rowIndex}";
            _rowIcons[rowIndex] = CreateStatic(name, "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db",
                rowPosition + new Vector(-0.125f, 0.0f, 0.0f), null, zero, false, false, false, true, false, false, 0);
            name = $"NewsHeadlineIconFrame{rowIndex}";
            _rowIconFrames[rowIndex] = CreateButton(name, "ui_select_item", rowPosition + new Vector(-0.125f, 0.0f, 0.0f),
                new Vector(0.03f, 0.03f, 0.0f), false, (int)IdsHeadlineTip, 0, 0);
            name = $"NewsHeadlineBox{rowIndex}";
            _rowBoxes[rowIndex] = CreateButton(name, null, rowPosition + new Vector(0.19f, 0.0f, 0.0f), new Vector(0.245f, 0.031f, 0.0f),
                false, (int)IdsHeadlineTip, 0, 0);
            name = $"NewsHeadlineHeadline{rowIndex}";
            _rowHeadlinePositions[rowIndex] = rowPosition + new Vector(-0.045f, 0.036f, 0.0f);
            _rowHeadlines[rowIndex] = CreateText(name, "NewsMission", _rowHeadlinePositions[rowIndex], null, 0.475f, 0.03f, 0, 0, 0,
                true);
            _rowHeadlines[rowIndex]!.Block!.SetWrap(true);
        }

        _scroll = CreateScroll("NewsHeadlineScroll", _framePosition + new Vector(0.09f, 0.39699998f, 0.0f), 0.019f, 0.317f, 0, 5,
            5, false);
        _ticker = CreateText("NewsTicker", s_tickerFont, _framePosition + new Vector(0.10500002f, -0.342f, 0.0f), null, 1.35f,
            0.03f, 0, 0, 0, false);
        _storyIcon = CreateStatic("NewsStoryIcon", "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db",
            new Vector(-0.535f, -0.111f, _framePosition.Z), null, new Vector(0.03f, 0.03f, 0.0f), false, false, false, true, false,
            false, 0);
        _storyHeadline = CreateText("NewsStoryHeadline", "Normal", _framePosition + new Vector(0.02f, -0.006f, 0.0f), null,
            1.18f, 0.03f, 0, 1, 0, false);
        _storyText = CreateRichText("NewsStoryText", 1.08f, 0.27f, _framePosition + new Vector(-0.556f, -0.051f, 0.0f), true);
        ZOrder = OrderControls;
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
        return base.Setup(parent, argument);
    }

    public override void CloseVendorWindow()
    {
        WindowManager.Destroy(this);
    }

    public override bool HandleMessage(uint message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.ScrollChanged:
                if (sender == _scroll && value != _firstRow)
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
                    if (sender == _rowIconFrames[rowIndex]
                        || sender == _rowBoxes[rowIndex])
                    {
                        if (sender != _rowIconFrames[rowIndex])
                        {
                            _rowIconFrames[rowIndex]!.HandleMessage(message, null, 0);
                        }
                        if (sender != _rowBoxes[rowIndex])
                        {
                            _rowBoxes[rowIndex]!.HandleMessage(message, null, 0);
                        }
                        return false;
                    }
                }
                return false;

            case ControlNotification.Clicked:
                if (sender == _closeButton)
                {
                    Close();
                    return false;
                }

                _selectedRow = -1;
                for (int rowIndex = 0; rowIndex < RowCount; rowIndex++)
                {
                    if (sender == _rowIconFrames[rowIndex]
                        || sender == _rowBoxes[rowIndex])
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
        MirrorDatabase<NewsBroadcastProperties>? baseNews = LocationController.Instance.GetNews(LocationController.Instance.CurrentBase);
        int count = baseNews!.Count();
        NewsBroadcastProperties[]? oldNews = _news;
        _news = Arrays.New<NewsBroadcastProperties>(count);
        if (oldNews != null)
        {
            for (int oldIndex = oldNews.Length - 1; oldIndex >= 0; oldIndex--)
            {
                oldNews[oldIndex].Delete();
            }
        }
        _newsCount = count;

        bool[] used = new bool[count];
        int takenCount = 0;
        global::System.Action<global::System.Func<NewsBroadcastProperties, bool>> takeNews = isWanted =>
        {
            for (int newsIndex = 0; newsIndex < count; newsIndex++)
            {
                NewsBroadcastProperties item = baseNews.RecordAt(newsIndex)!;
                if (!used[newsIndex] && isWanted(item))
                {
                    _news[takenCount++].CopyFrom(item);
                    used[newsIndex] = true;
                }
            }
        };
        takeNews((NewsBroadcastProperties item) => item.Autoselect);
        takeNews((NewsBroadcastProperties item) => item.Icon == IconMissionCritical);
        takeNews((NewsBroadcastProperties item) => item.Breaking);
        takeNews((NewsBroadcastProperties item) => true);

        _firstRow = 0;
        _shownStory = _newsCount > 0 ? 0 : -1;
        _scroll!.SetScrollRange(0, _newsCount - 1);
    }

    private void RefreshRows()
    {
        string text = "";
        int row = 0;

        for (int newsIndex = _firstRow; newsIndex < _newsCount; newsIndex++)
        {
            NewsBroadcastProperties item = _news[newsIndex];
            _rowIcons[row]!.Active = true;
            _rowIconFrames[row]!.Active = true;
            _rowBoxes[row]!.Active = true;
            _rowHeadlines[row]!.Active = true;
            _rowIcons[row]!.Show();
            _rowIconFrames[row]!.Show();
            _rowBoxes[row]!.Show();
            _rowHeadlines[row]!.Show();

            string? model = null;
            uint tip = 0;
            GetIcon(item, ref model, ref tip);
            _rowIcons[row]!.SetModel(model, null);
            _rowIconFrames[row]!.SetToolTip((int)tip);

            item.Headline.Format(ref text, 1024);
            _rowHeadlines[row]!.ReplaceText(text);
            Vector headlinePosition = _rowHeadlinePositions[row];
            if ((uint)_rowHeadlines[row]!.GetBlock()!.GetLineCount() < 2)
            {
                headlinePosition.Y -= 0.016f;
            }
            _rowHeadlines[row]!.SetModelOffset(headlinePosition);

            bool shown = newsIndex == _shownStory;
            _rowIconFrames[row]!.SetSelected(shown);
            _rowBoxes[row]!.SetSelected(shown);

            if (++row >= RowCount)
            {
                return;
            }
        }

        for (; row < RowCount; row++)
        {
            _rowIcons[row]!.Active = false;
            _rowIconFrames[row]!.Active = false;
            _rowBoxes[row]!.Active = false;
            _rowHeadlines[row]!.Active = false;
            _rowIcons[row]!.Hide();
            _rowIconFrames[row]!.Hide();
            _rowBoxes[row]!.Hide();
            _rowHeadlines[row]!.Hide();
            _rowIcons[row]!.SetModel(s_newsIcons[0], null);
            _rowBoxes[row]!.ReplaceTextIds(0);
            _rowHeadlines[row]!.ReplaceTextIds(0);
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
        _storyHeadline!.ReplaceText(text);
        item.Text.Format(ref text, 4096);

        RenderDisplayList list = new();
        list.Nodes.Add(new RdlEntry(new StyleNode(RichTextStyle.Text)));
        RichText.Read(text, (uint)text.Length, list, false);
        _storyText!.SetScroll(0, 0);
        _storyText.Clear();
        _storyText.Append(list);

        ShowVideo();

        string? model = null;
        uint tip = 0;
        GetIcon(item, ref model, ref tip);
        _storyIcon!.SetModel(model, null);
        _storyIcon.SetToolTip((int)tip);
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

        LocationMarket? market = LocationController.Instance.GetMarket(LocationController.Instance.CurrentBase);
        List<LocationMarketGood> goods = [];
        market!.FindGoods(goods, GoodInfo.Commodity);

        global::System.Action<string[]> appendIfRoom = pieces =>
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
            for (int newsIndex = 0; newsIndex < _newsCount; newsIndex++)
            {
                NewsBroadcastProperties item = _news[newsIndex];
                if (item.Breaking)
                {
                    item.Headline.Format(ref name, 256);
                    appendIfRoom(new string[] { name, " --- " });
                }
            }

            foreach (LocationMarketGood? good in goods)
            {
                if (!MarketGoodInfo.IsSoldByBase(good!.Entry))
                {
                    continue;
                }
                uint id = good.Entry.GoodId;
                int price = DoubleToInt(global::System.Math.Floor((double)market.GetPrice(id)));
                GoodInfo? goodInfo = GoodList.FindById(id);
                if (price <= 0 || goodInfo!.IdsName == 0)
                {
                    continue;
                }
                if (ResourceStrings.Load((uint)goodInfo.IdsName, ref name, 256) == 0)
                {
                    IdString nickname = new IdString();
                    nickname.Id = goodInfo.GoodId;
                    GameLog.Warning(
                        $"Failed to find string resource {goodInfo.IdsName} for good {nickname.GetString()}");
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
        Font.FindFont(s_tickerFont)!.GetWidths(_tickerText, -1, _tickerCharacterWidths);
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
        _ticker!.ReplaceText(_tickerShownText);
        _ticker.SetCut(shift, rightCut);
    }

    public override void Draw()
    {
        int shownRow = _shownStory - _firstRow;
        int hoveredRow = _hoveredStory - _firstRow;
        for (Window3D? window = Child; window != null; window = window.Next)
        {
            window.ZOrder = OrderControls;
            if (hoveredRow >= 0 && hoveredRow < RowCount)
            {
                WindowControl? control = window.AsControl();
                if (control == _rowIconFrames[hoveredRow] || control == _rowBoxes[hoveredRow])
                {
                    window.ZOrder = OrderHover;
                }
            }
            if (_selectedRow >= 0 && shownRow >= 0 && shownRow < RowCount)
            {
                WindowControl? control = window.AsControl();
                if (control == _rowIconFrames[shownRow] || control == _rowBoxes[shownRow])
                {
                    window.ZOrder = OrderSelected;
                }
            }
        }
        WireControls.ShareSides(_rowBoxes, RowCount);
        _background!.ZOrder = OrderBackground;
        _storyText!.ZOrder = OrderText;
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

    public virtual bool Handle(int @event)
    {
        if (@event == UserCommand.StackableCancel)
        {
            Close();
            return true;
        }
        return false;
    }

    internal const int RowCount = 5;
    internal const uint IdsTitle = 0x4AB;
    internal const uint IdsCloseTip = 0x42A;
    internal const uint IdsHeadlineTip = 0x42B;
    internal static readonly string? s_tickerFont = "NewsTicker";
    internal const float TickerPixelsPerSecond = 50.0f;
    internal const float TickerScreenWidthShare = 0.73125f;
    internal const int TickerMinLength = 128;
    internal const int TickerMaxShownCharacters = 256;
    internal static string?[] s_newsIcons = new string?[] { "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db", "Interface\\NeuroNet\\NewsVendor\\NEWS_missioncriticalnews.3db", "Interface\\NeuroNet\\NewsVendor\\NEWS_worldnews.3db", "Interface\\NeuroNet\\NewsVendor\\NEWS_missionlead.3db", "Interface\\NeuroNet\\NewsVendor\\NEWS_system.3db", "Interface\\NeuroNet\\NewsVendor\\NEWS_faction.3db", "Interface\\NeuroNet\\NewsVendor\\NEWS_universe.3db" };
    internal static uint[] s_newsIconTips = new uint[] { 0x4AE, 0x4AF, 0x4B0, 0x4B1, 0x67C, 0x67D, 0x67E };
    internal const uint NewsIconCount = 7;
    internal const int IconMissionCritical = 1;
    internal const uint OrderBackground = 99;
    internal const uint OrderControls = 100;
    internal const uint OrderHover = 101;
    internal const uint OrderSelected = 102;
    internal const uint OrderText = 103;
}

using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Game.Common;

namespace Liberty.Client.Interface;

public static class Intro
{
    internal static void CloseChildren(Window3D window)
    {
        Window3D? next;
        for (Window3D? child = window.Child; child != null; child = next)
        {
            next = child.Next;
            string? type = child.Type;
            child.OnClose();
            if (string.CompareOrdinal(type, "StaticControl") == 0)
            {
                child.Delete();
            }
        }
    }

    internal static IntroFocus GetIntroFocus()
    {
        s_introFocus ??= new IntroFocus();
        return s_introFocus;
    }

    internal static PageAccountSelect GetPageAccountSelect()
    {
        s_pageAccountSelect ??= new PageAccountSelect();
        return s_pageAccountSelect;
    }

    internal static PageCharacterSelect GetPageCharacterSelect()
    {
        s_pageCharacterSelect ??= new PageCharacterSelect();
        return s_pageCharacterSelect;
    }

    internal static PageCharacterSelectSingle GetPageCharacterSelectSingle()
    {
        s_pageCharacterSelectSingle ??= new PageCharacterSelectSingle();
        return s_pageCharacterSelectSingle;
    }

    internal static PageOptions GetPageOptions()
    {
        s_pageOptions ??= new PageOptions();
        return s_pageOptions;
    }

    internal static PagePilotSelect GetPagePilotSelect()
    {
        s_pagePilotSelect ??= new PagePilotSelect(PageCharacterSelect.s_createCharacter);
        return s_pagePilotSelect;
    }

    internal static PageServerSelect GetPageServerSelect()
    {
        s_pageServerSelect ??= new PageServerSelect();
        return s_pageServerSelect;
    }

    internal static TypeSelect GetTypeSelect()
    {
        s_typeSelect ??= new TypeSelect();
        return s_typeSelect;
    }

    internal static void ReadIni(string? file)
    {
        string path = "";
        GamePaths.GetFileSystemPath(ref path, file, global::Liberty.Files.FileSystems.DataFolder.Files);

        IniFileReader ini = new();
        if (!ini.Open(path))
        {
            return;
        }

        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("Images"))
            {
                continue;
            }

            while (ini.ReadValue())
            {
                if (ini.IsValue("TgaPath"))
                {
                    Image.s_tgaPath = ini.GetValueText();
                }
                else if (ini.IsValue("ScreenType") || ini.IsValue("ScreenExit") || ini.IsValue("ScreenReset") ||
                    ini.IsValue("Screen1") || ini.IsValue("Screen2") || ini.IsValue("Screen3") || ini.IsValue("Screen4"))
                {
                }
                else if (ini.IsValue("bDrawScripts"))
                {
                    s_drawScripts = ini.GetBool(0);
                }
            }
        }
        s_screenLogo = "FRONT_freelancerlogo.tga";
        s_introScene = GameRandom.Next(3);
        if (s_chosenScene != -1)
        {
            s_introScene = s_chosenScene;
        }
    }

    internal static bool LoadTableState(UITableState state, string? name)
    {
        bool result = false;
        using RegistryKeyStack keys = new();
        keys.SetRoot(global::Microsoft.Win32.Registry.CurrentUser);
        if (keys.Open(ClientConfig.RegistryKey) != null && keys.Open(name) != null)
        {
            result = state.Load(keys);
            keys.CloseTop();
        }
        keys.CloseTop();
        return result;
    }

    internal static void ReadInfocard(StringId ids, RenderDisplayList list)
    {
        if (RichText.ReadInfocard(ids, list))
        {
            RichText.RemoveLastParagraph(list);
        }
    }

    internal static void SaveTableState(UITableState state, string? name)
    {
        using RegistryKeyStack keys = new();
        keys.SetRoot(global::Microsoft.Win32.Registry.CurrentUser);
        if (keys.Create(ClientConfig.RegistryKey) != null && keys.Create(name) != null)
        {
            state.Save(keys);
            keys.CloseTop();
        }
    }

    internal static void SetOffset(WindowControl control, in Vector offset)
    {
        control.SetModelOffset(offset);
    }

    internal static void SetTableCell(UIFastTable table, uint row, uint column, RenderDisplayList list, bool active, bool selected, uint sortColumn, bool ascending, TextRenderContext.Image? sortImage, TextRenderContext.Image? sortImageAscending)
    {
        RenderDisplayList? cell = null;
        if (!table.GetCell(row, column, ref cell))
        {
            return;
        }

        cell.Nodes.Clear();
        bool sorted = false;
        if (row == 0)
        {
            if (column == sortColumn)
            {
                cell.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.ColumnSorted)));
                sorted = true;
            }
            else
            {
                cell.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Column)));
            }
            cell.Nodes.Add(new RdlEntry(new JustifyNode(TextJustify.Center)));
        }
        else
        {
            if (!active)
            {
                cell.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.RowInactive)));
            }
            else if (selected)
            {
                cell.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.RowSelected)));
            }
            else
            {
                cell.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Row)));
            }
            cell.Nodes.Add(new RdlEntry(new JustifyNode(column == 0 ? TextJustify.Left : TextJustify.Center)));
        }

        foreach (RdlEntry node in list.Nodes)
        {
            cell.Nodes.Add(node.Clone());
        }

        if (sorted)
        {
            cell.Nodes.Add(new RdlEntry(new ImageNode(ascending ? sortImageAscending : sortImage)));
        }
        table.UpdateCell(row, column);
    }

    internal static void SlideIn(ref double time, double speed)
    {
        double deltaTime = FrameTiming.GetDelta();
        if (deltaTime > 0.5)
        {
            deltaTime = 0.5;
        }
        time += deltaTime * speed;
    }

    internal static RenderDisplayList TextList(string text)
    {
        RenderDisplayList list = new();
        list.Nodes.Add(new RdlEntry(new TextNode(text, -1)));
        return list;
    }

    internal static int s_chosenScene = -1;

    internal static bool s_drawScripts = true;

    internal static IntroFocus? s_introFocus;

    internal static PageAccountSelect? s_pageAccountSelect;

    internal static PageCharacterSelect? s_pageCharacterSelect;

    internal static PageCharacterSelectSingle? s_pageCharacterSelectSingle;

    internal static PageOptions? s_pageOptions;

    internal static PagePilotSelect? s_pagePilotSelect;

    internal static PageServerSelect? s_pageServerSelect;

    internal static TypeSelect? s_typeSelect;

    internal static int s_introScene;

    internal static readonly CharacterId s_noCharacter = new();

    internal static IntroReturnMode s_returnMode;

    internal static string s_screenLogo = "";

    internal static bool s_serverSelectOpen;

    public static void WriteCensus(CensusWriter census)
    {
        census.Section("client.intro");
        using CensusScope scope = new(census, "intro");
        census.Text("tga_path", Image.s_tgaPath);
        census.Text("screen_logo", s_screenLogo);
        census.Flag("draw_scripts", s_drawScripts);
    }

    public static void BeginMultiplayer()
    {
        ListServer.Disconnect();
        Player.ClearGroupMission();
        LoginManager.Instance.Reset();
        GameMode.SetMultiplayer(true);
        GetIntroFocus().Multiplayer = true;
        Chat.CreateMessageWindow();
    }

    public static void ChooseMenuButton(IntroState state)
    {
        GetTypeSelect().HandleCommand(WindowCommand.TextMessageButtonClicked, null, (int)state);
    }

    public static void ChooseScene(int scene)
    {
        s_chosenScene = scene;
    }

    public static void ClearScreen(in Rgba color)
    {
        OpenGl.ClearColor(color.R / 255.0f, color.G / 255.0f, color.B / 255.0f, color.A / 255.0f);
        OpenGl.Clear(color: true, depth: true);
    }

    public static void ClickCharacterSelect(CharacterPageButton button)
    {
        GetPageCharacterSelect().HandleCommand(WindowCommand.TextMessageButtonClicked, null, (int)button);
    }

    public static void ClickPilotSelect(PilotPageButton button)
    {
        GetPagePilotSelect().HandleCommand(WindowCommand.TextMessageButtonClicked, null, (int)button);
    }

    public static void ClosePage()
    {
        IntroFocus intro = GetIntroFocus();
        intro.CloseWindow();
        intro.State = IntroState.CharacterMade;
    }

    public static ImageBase? CreateImage()
    {
        return new Image();
    }

    public static GameEnvironment Get()
    {
        return GetIntroFocus();
    }

    public static bool GetMenuButtonCenter(IntroState state, ref global::Liberty.Platform.Interop.Point center)
    {
        TypeSelect menu = GetTypeSelect();
        foreach (TextMessageButton button in menu.Buttons)
        {
            if (button.Message == (int)state)
            {
                ref readonly Vector corner = ref button.Transform.Translation;
                return MouseRay.WorldToPixel(new Vector(corner.X + button.GetWidth() * 0.5f, corner.Y - button.GetHeight() * 0.5f, corner.Z),
                    ref center);
            }
        }
        return false;
    }

    public static NeuroNetPreferences? GetOptions()
    {
        return GetPageOptions().Preferences;
    }

    public static PagePilotSelect? GetPilotSelect()
    {
        IntroFocus intro = GetIntroFocus();
        PagePilotSelect page = GetPagePilotSelect();
        bool shown = intro.State == IntroState.NewCharacter && intro.PreviousState == IntroState.NewCharacter && intro.OpenPage == page &&
            !page.Closing && page.Time >= 2.0;
        return shown ? page : null;
    }

    public static bool InServerSelect()
    {
        return s_serverSelectOpen;
    }

    public static bool IsCharacterSelectIdle()
    {
        IntroFocus intro = GetIntroFocus();
        PageCharacterSelect page = GetPageCharacterSelect();
        return ClientMain.CurrentEnvironment == intro && intro.State == IntroState.Characters && intro.PreviousState == IntroState.Characters &&
            intro.OpenPage == page && !page.Closing && page.Time >= 2.0;
    }

    public static bool IsMenuIdle()
    {
        IntroFocus intro = GetIntroFocus();
        TypeSelect menu = GetTypeSelect();
        return ClientMain.CurrentEnvironment == intro && intro.State == IntroState.Menu && intro.PreviousState == IntroState.Menu &&
            menu.Selection == IntroState.None && !menu.Closing && menu.Time > 1.0;
    }

    public static bool IsReturnPending()
    {
        return s_returnMode != IntroReturnMode.None;
    }

    public static void LoadIni(string? file)
    {
        ReadIni(file);
    }

    public static UIPage.MasterWindow? OpenPage(string file)
    {
        UIPage.PageLoader loader = new();
        if (!loader.Load(file))
        {
            return null;
        }
        UIPage.MasterWindow page = new(loader.GetPage());
        IntroFocus intro = GetIntroFocus();
        intro.CloseWindow();
        intro.OpenWindow(page);
        return page;
    }

    public static void SetReturnMode(IntroReturnMode mode)
    {
        s_returnMode = mode;
    }

    public static void ShowCharacters()
    {
        GetIntroFocus().State = IntroState.Characters;
    }

    public static void StartGame(in CharacterId id)
    {
        IntroFocus intro = GetIntroFocus();
        intro.Character = id;
        intro.CharacterSet = true;
        intro.State = IntroState.StartingGame;
    }
}

using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Interface;

public class IntroFocus : GameEnvironment
{
    public override int GetKind()
    {
        return 2;
    }

    public override void Init()
    {
    }

    public override void Shutdown()
    {
    }

    public override void RefreshView(uint width, uint height)
    {
        BaseSupport.RefreshView();
    }

    public override bool Enter(bool skipArrival)
    {
        ListServer.Disconnect();
        Player.ClearGroupMission();
        LoginManager.Instance.Reset();
        CharacterSet = false;
        PreviousState = Intro.None;
        EnteredMode = Intro.s_returnMode;
        Intro.s_returnMode = Intro.ReturnNone;
        if (EnteredMode == Intro.ReturnNone)
        {
            State = Intro.Menu;
            if (!StartSinglePlayer())
            {
                State = Intro.Quit;
            }
        }
        else if (EnteredMode == Intro.ReturnCharacters || EnteredMode == Intro.ReturnRespawn)
        {
            State = Intro.Return;
        }
        else if (EnteredMode == Intro.ReturnServerList)
        {
            State = Intro.Servers;
        }
        else if (!StartSinglePlayer())
        {
            State = Intro.Quit;
        }

        OpenPage = null;
        Image.Load(Intro.s_screenLogo);

        if (!Intro.s_drawScripts || EnteredMode == Intro.ReturnRespawn)
        {
            return true;
        }
        LocationController.Instance.Offline = true;
        switch (Intro.s_introScene)
        {
            case 1:
                StartScene("Intro2_Base");
                break;
            case 2:
                StartScene("Intro3_Base");
                break;
            default:
                StartScene("Intro1_Base");
                break;
        }
        return true;
    }

    public bool StartSinglePlayer()
    {
        GameMode.SetMultiplayer(false);
        Multiplayer = false;
        Chat.DestroyMessageWindow();
        LoginManager.Instance.AccountName = "SinglePlayer";
        LoginManager.Instance.ServerPassword = "";
        if (!ListServer.Join(ClientConfig.Current.IniFile))
        {
            return false;
        }
        if (!ListServer.Login())
        {
            return false;
        }
        LoginManager.Instance.Reset();
        LoginManager.Instance.LoadNewCharacters();
        return LoginManager.Instance.RequestCharacters() != WaitResult.None;
    }

    public void StartScene(string? name)
    {
        uint baseId = Universe.GetBaseId(name);
        Mouse.SetCursor("Arrow", true);
        Mouse.SetEnabled(true);
        BarMade = false;
        Sound.SetViewMode(SoundViewCutScene);
        ScreenFade.SetAlpha(1.0f);
        ScreenFade.Fade(0.0f, (float)(1.0 / ScreenFade.Duration));
        ScriptSequenceController.Instance.Init();
        SceneTime = 0.0f;
        LocationController.Instance.Reset();
        LocationController.Instance.EnterBaseAtStart(baseId);
        NavBar.Close();
    }

    public void StopScene()
    {
        LocationController.Instance.LeaveCurrentBase();
        ScriptSequenceController.Instance.Shutdown();
        uint baseId = 0;
        Player.SetBase(baseId);
        Player.SetLocation(0);
        ScreenFade.SetAlpha(1.0f);
        ScreenFade.Fade(0.0f, (float)(1.0 / ScreenFade.Duration));
        LocationController.Instance.Offline = false;
    }

    public void CloseWindow()
    {
        if (OpenPage != null)
        {
            OpenPage.OnClose();
            OpenPage = null;
        }
    }

    public void OpenWindow(Window3D? page)
    {
        page.Setup(null, 0);
        OpenPage = page;
    }

    public override void Leave()
    {
        CloseWindow();
        Intro.GetTypeSelect().OnClose();
        Intro.GetPageCharacterSelect().OnClose();
        Intro.GetPageCharacterSelectSingle().OnClose();
        Intro.GetPagePilotSelect().OnClose();
        Intro.GetPageServerSelect().OnClose();
        Intro.GetPageAccountSelect().OnClose();
        Intro.GetPageOptions().OnClose();
        Image.Release();
    }

    public void ExitState(int left)
    {
        switch (left)
        {
            case Intro.Servers:
                Intro.s_serverSelectOpen = false;
                break;

            case Intro.Options:
                this.State = Intro.Menu;
                break;
        }
    }

    public override int Update(float deltaTime)
    {
        int result = 0;
        bool changed = false;
        while (State != PreviousState)
        {
            changed = true;
            LoadingProgress.Refresh();
            ExitState(PreviousState);
            LoadingProgress.Refresh();
            PreviousState = State;
            EnterState(State);
            LoadingProgress.Refresh();
        }

        switch (State)
        {
            case Intro.Menu:
            {
                int selection = Intro.GetTypeSelect().Selection;
                if (selection != 0)
                {
                    State = selection;
                }
                break;
            }

            case Intro.Options:
            {
                PageOptions page = Intro.GetPageOptions();
                if (page.IsDone())
                {
                    State = page.GetNext();
                    page.NextState = Intro.None;
                }
                break;
            }

            case Intro.Game:
                result = Player.IsDocked() ? 3 : 2;
                break;

            case Intro.Servers:
            {
                PageServerSelect page = Intro.GetPageServerSelect();
                if (page.NextState != Intro.None)
                {
                    State = page.NextState;
                    page.NextState = Intro.None;
                }
                break;
            }

            case Intro.Account:
            {
                PageAccountSelect page = Intro.GetPageAccountSelect();
                if (page.NextState != Intro.None)
                {
                    State = page.NextState;
                    page.NextState = Intro.None;
                }
                break;
            }

            case Intro.Characters:
            {
                PageCharacterSelect page = Intro.GetPageCharacterSelect();
                if (page.Gone)
                {
                    if (Intro.s_drawScripts)
                    {
                        StopScene();
                    }
                    if (EnteredMode == Intro.ReturnRespawn)
                    {
                        LocationController.Instance.Offline = false;
                    }
                    page.LoadNow = true;
                }
                if (page.NextState != Intro.None)
                {
                    State = page.NextState;
                    Character = page.Selected;
                    CharacterSet = true;
                }
                break;
            }

            case Intro.SingleCharacters:
            {
                PageCharacterSelectSingle page = Intro.GetPageCharacterSelectSingle();
                if (page.Gone)
                {
                    if (Intro.s_drawScripts)
                    {
                        StopScene();
                    }
                    page.LoadNow = true;
                }
                if (page.NextState != Intro.None)
                {
                    State = page.NextState;
                    Character = page.Character;
                    CharacterSet = true;
                }
                break;
            }

            case Intro.NewCharacter:
                if (Intro.GetPagePilotSelect().IsDone())
                {
                    State = Intro.GetPagePilotSelect().GetNext();
                }
                break;

            case Intro.Quit:
                result = 1;
                break;
        }

        Sound.SetViewMode(SoundViewCutScene);
        Sound.UpdateAll(null, deltaTime);
        if (!changed && Intro.s_drawScripts)
        {
            UpdateScene(deltaTime);
        }
        return result;
    }

    public void UpdateScene(float deltaTime)
    {
        double step = deltaTime;
        if (step > 0.2)
        {
            step = 0.2;
        }
        float time = (float)(SceneTime + step);
        double milliseconds = global::System.Math.Floor(time * 1000.0);
        SceneTime = (float)(time - milliseconds * 0.001);
        ScriptSequenceController.Instance.Update(DoubleToInt(milliseconds));
        float stepSeconds = (float)step;
        LocationController.Instance.Update(stepSeconds);
        foreach (SupportObject? supportObject in SupportObject.All())
        {
            if (!supportObject.SkipUpdate)
            {
                supportObject.Update(step);
            }
        }
        Letterbox.Update(LocationController.GetCamera(), stepSeconds);
        ScreenFade.Update(stepSeconds);
        ModelLibraryRegister.Update(deltaTime);
        if (DisplayManager.BeginScene())
        {
            LoadingScreen.Start();
            OpenGl.SetViewportToCamera(null);
            OpenGl.ClearColor(0.0f, 0.0f, 0.0f, 1.0f);
            OpenGl.Clear(global::Liberty.Graphics.ClearFlags.Color | global::Liberty.Graphics.ClearFlags.Depth);
            LocationController.Instance.DrawCurrentRoom();
            Image.Draw();
            OpenGl.Clear(global::Liberty.Graphics.ClearFlags.Depth);
            WindowManager.Draw();
            if (!FrameTiming.IsSuspended())
            {
                ScreenFade.Draw(LocationController.GetCamera());
            }
            global::System.Threading.Thread.Sleep(0);
            DisplayManager.EndScene();
            DisplayManager.SwapBuffers();
        }
        if (!BarMade)
        {
            LoadingScreen.CreateBar();
            LoadingScreen.ReleaseImage();
            LoadingScreen.SetClear(false);
            BarMade = true;
        }
    }

    public void StartGame()
    {
        bool selected = false;
        LoadingScreen.SetClear(true);
        LoadingScreen.Show();
        if (Intro.s_drawScripts && EnteredMode != Intro.ReturnRespawn)
        {
            StopScene();
        }
        if (CharacterSet)
        {
            selected = LoginManager.Instance.SelectCharacter(Character);
        }
        else
        {
            CharacterSet.CharacterInfo? autosave = LoginManager.Instance.GetAutosaveCharacter();
            if (autosave != null)
            {
                CharacterId id = autosave.Id;
                selected = LoginManager.Instance.SelectCharacter(id);
            }
        }
        LoadingProgress.Refresh();
        if (selected)
        {
            State = Intro.Game;
        }
        else if (!GameMode.IsSinglePlayer() && LoginManager.Instance.CharacterRefused())
        {
            State = Intro.Characters;
        }
        else
        {
            State = Intro.Servers;
        }
    }

    public void Login()
    {
        if (GameMode.IsSinglePlayer())
        {
            State = Intro.SingleCharacters;
            return;
        }

        LoadingScreen.Show();
        PlayerAccount account = new();
        account.LoadAccount();
        if (!account.VerifyAccount())
        {
            State = Intro.Servers;
            return;
        }

        LoginManager.Instance.NewPlayer = true;
        string signature = account.GetServerSignature(LoginManager.Instance.GetServer().Key);
        LoginManager.Instance.AccountName = signature;
        if (ListServer.Login())
        {
            LoginManager.Instance.Reset();
            State = Intro.Characters;
        }
        else
        {
            State = Intro.Multiplayer;
        }
    }

    public void EnterState(int entered)
    {
        LoadingProgress.Refresh();
        switch (entered)
        {
            case Intro.Menu:
                if (Multiplayer)
                {
                    ListServer.Disconnect();
                    Player.ClearGroupMission();
                    LoginManager.Instance.Reset();
                    if (!StartSinglePlayer())
                    {
                        this.State = Intro.Quit;
                    }
                }
                Mouse.SetEnabled(true);
                CloseWindow();
                Intro.GetTypeSelect().Open();
                OpenPage = Intro.GetTypeSelect();
                Intro.GetPageCharacterSelect().Character = Intro.s_noCharacter;
                break;

            case Intro.Return:
                if (LoginManager.Instance.RequestCharacters() != WaitResult.None)
                {
                    if (EnteredMode == Intro.ReturnCharacters)
                    {
                        this.State = Intro.Characters;
                    }
                    else if (LoginManager.Instance.SelectCharacter(LoginManager.Instance.FindCharacter(Player.Name)))
                    {
                        this.State = Intro.Game;
                    }
                }
                break;

            case Intro.LoadGame:
                this.State = Intro.Login;
                break;

            case Intro.Multiplayer:
            {
                Intro.BeginMultiplayer();
                this.State = Intro.Servers;
                PlayerAccount account = new();
                if (!account.LoadAccount() || !account.VerifyAccount())
                {
                    this.State = Intro.Account;
                }
                LoadingScreen.Show();
                break;
            }

            case Intro.Options:
                CloseWindow();
                OpenWindow(Intro.GetPageOptions());
                break;

            case Intro.StartingGame:
                StartGame();
                break;

            case Intro.Servers:
            {
                Intro.GetPageCharacterSelect().Character = Intro.s_noCharacter;
                LoadingScreen.Show();
                ListServer.Disconnect();
                CloseWindow();
                Mouse.SetEnabled(true);
                if (!GameMode.IsSinglePlayer())
                {
                    Chat.ShowMessageWindow(false);
                }
                PageServerSelect page = Intro.GetPageServerSelect();
                if (OpenPage != page)
                {
                    LoginManager.Instance.ResetServerLists();
                    CloseWindow();
                    if (page.Loader.Load("Interface\\intro\\PAGE_ServerSelect.page"))
                    {
                        OpenWindow(page);
                        Intro.s_serverSelectOpen = true;
                    }
                    else
                    {
                        this.State = Intro.Menu;
                    }
                }
                break;
            }

            case Intro.Account:
            {
                CloseWindow();
                Mouse.SetEnabled(true);
                if (!GameMode.IsSinglePlayer())
                {
                    Chat.ShowMessageWindow(false);
                }
                PageAccountSelect page = Intro.GetPageAccountSelect();
                if (OpenPage != page)
                {
                    CloseWindow();
                    if (page.Loader.Load("Interface\\intro\\PAGE_AccountSelect.page"))
                    {
                        OpenWindow(page);
                    }
                    else
                    {
                        this.State = Intro.Menu;
                    }
                }
                break;
            }

            case Intro.Login:
                Login();
                break;

            case Intro.Characters:
            {
                Player.Reset();
                CloseWindow();
                if (!GameMode.IsSinglePlayer())
                {
                    Chat.ShowMessageWindow(false);
                }
                PageCharacterSelect page = Intro.GetPageCharacterSelect();
                if (page.Loader.Load("Interface\\intro\\PAGE_CharacterSelect.page"))
                {
                    OpenWindow(page);
                }
                else
                {
                    this.State = Intro.Menu;
                }
                break;
            }

            case Intro.SingleCharacters:
            {
                CloseWindow();
                PageCharacterSelectSingle page = Intro.GetPageCharacterSelectSingle();
                if (page.Load("Interface\\intro\\PAGE_CharSelectSingle.page"))
                {
                    OpenWindow(page);
                }
                else
                {
                    page.Time = -2.0;
                    this.State = Intro.Menu;
                }
                break;
            }

            case Intro.NewCharacter:
                CloseWindow();
                if (!Intro.GetPagePilotSelect().Load("Interface\\intro\\PAGE_CharacterCreate.page"))
                {
                    this.State = Intro.Characters;
                }
                else
                {
                    OpenPage = Intro.GetPagePilotSelect();
                }
                break;

            case Intro.CharacterMade:
                this.State = Intro.Characters;
                break;

            case Intro.NewGame:
            {
                CharacterSet.CharacterInfo? newGame = LoginManager.Instance.GetNewGameCharacter();
                if (newGame == null)
                {
                    GameLog.Error("New game character file not found");
                    this.State = Intro.Menu;
                }
                else
                {
                    Character = newGame.Id;
                    CharacterSet = true;
                    this.State = Intro.StartingGame;
                }
                break;
            }
        }
        LoadingProgress.Refresh();
    }

    public int State = Intro.None;

    public int PreviousState = Intro.None;

    public CharacterId Character = new();

    public bool CharacterSet = false;

    public Image Image = new();

    public Window3D? OpenPage;

    public bool BarMade = false;

    public bool Multiplayer = false;

    public float SceneTime = 0.0f;

    public int EnteredMode = Intro.ReturnNone;

    internal const int SoundViewCutScene = 3;
}

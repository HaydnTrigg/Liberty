using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Interface;

public class IntroFocus : GameEnvironment
{
    public override GameEnvironmentKind GetKind()
    {
        return GameEnvironmentKind.Intro;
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
        PreviousState = IntroState.None;
        EnteredMode = Intro.s_returnMode;
        Intro.s_returnMode = IntroReturnMode.None;
        if (EnteredMode == IntroReturnMode.None)
        {
            State = IntroState.Menu;
            if (!StartSinglePlayer())
            {
                State = IntroState.Quit;
            }
        }
        else if (EnteredMode == IntroReturnMode.Characters || EnteredMode == IntroReturnMode.Respawn)
        {
            State = IntroState.Return;
        }
        else if (EnteredMode == IntroReturnMode.ServerList)
        {
            State = IntroState.Servers;
        }
        else if (!StartSinglePlayer())
        {
            State = IntroState.Quit;
        }

        OpenPage = null;
        Image.Load(Intro.s_screenLogo);

        if (!Intro.s_drawScripts || EnteredMode == IntroReturnMode.Respawn)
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
        BaseId baseId = Universe.GetBaseId(name);
        Mouse.SetCursor("Arrow", true);
        Mouse.SetEnabled(true);
        BarMade = false;
        Sound.SetViewMode(SoundViewMode.CutScene);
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
        BaseId baseId = BaseId.None;
        Player.SetBase(baseId);
        Player.SetLocation(RoomId.None);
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

    public void OpenWindow(Window3D page)
    {
        page.Setup(null, null);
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

    public void ExitState(IntroState left)
    {
        switch (left)
        {
            case IntroState.Servers:
                Intro.s_serverSelectOpen = false;
                break;

            case IntroState.Options:
                this.State = IntroState.Menu;
                break;
        }
    }

    public override GameState Update(float deltaTime)
    {
        GameState result = GameState.None;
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
            case IntroState.Menu:
            {
                IntroState selection = Intro.GetTypeSelect().Selection;
                if (selection != IntroState.None)
                {
                    State = selection;
                }
                break;
            }

            case IntroState.Options:
            {
                PageOptions page = Intro.GetPageOptions();
                if (page.IsDone())
                {
                    State = page.GetNext();
                    page.NextState = IntroState.None;
                }
                break;
            }

            case IntroState.Game:
                result = Player.IsDocked() ? GameState.Base : GameState.Space;
                break;

            case IntroState.Servers:
            {
                PageServerSelect page = Intro.GetPageServerSelect();
                if (page.NextState != IntroState.None)
                {
                    State = page.NextState;
                    page.NextState = IntroState.None;
                }
                break;
            }

            case IntroState.Account:
            {
                PageAccountSelect page = Intro.GetPageAccountSelect();
                if (page.NextState != IntroState.None)
                {
                    State = page.NextState;
                    page.NextState = IntroState.None;
                }
                break;
            }

            case IntroState.Characters:
            {
                PageCharacterSelect page = Intro.GetPageCharacterSelect();
                if (page.Gone)
                {
                    if (Intro.s_drawScripts)
                    {
                        StopScene();
                    }
                    if (EnteredMode == IntroReturnMode.Respawn)
                    {
                        LocationController.Instance.Offline = false;
                    }
                    page.LoadNow = true;
                }
                if (page.NextState != IntroState.None)
                {
                    State = page.NextState;
                    Character = page.Selected;
                    CharacterSet = true;
                }
                break;
            }

            case IntroState.SingleCharacters:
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
                if (page.NextState != IntroState.None)
                {
                    State = page.NextState;
                    Character = page.Character;
                    CharacterSet = true;
                }
                break;
            }

            case IntroState.NewCharacter:
                if (Intro.GetPagePilotSelect().IsDone())
                {
                    State = Intro.GetPagePilotSelect().GetNext();
                }
                break;

            case IntroState.Quit:
                result = GameState.Quit;
                break;
        }

        Sound.SetViewMode(SoundViewMode.CutScene);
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
        foreach (SupportObject supportObject in SupportObject.All())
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
            OpenGl.Clear(color: true, depth: true);
            LocationController.Instance.DrawCurrentRoom();
            Image.Draw();
            OpenGl.Clear(color: false, depth: true);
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
        if (Intro.s_drawScripts && EnteredMode != IntroReturnMode.Respawn)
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
            State = IntroState.Game;
        }
        else if (!GameMode.IsSinglePlayer() && LoginManager.Instance.CharacterRefused())
        {
            State = IntroState.Characters;
        }
        else
        {
            State = IntroState.Servers;
        }
    }

    public void Login()
    {
        if (GameMode.IsSinglePlayer())
        {
            State = IntroState.SingleCharacters;
            return;
        }

        LoadingScreen.Show();
        PlayerAccount account = new();
        account.LoadAccount();
        if (!account.VerifyAccount())
        {
            State = IntroState.Servers;
            return;
        }

        LoginManager.Instance.NewPlayer = true;
        string signature = account.GetServerSignature(LoginManager.Instance.GetServer().Key);
        LoginManager.Instance.AccountName = signature;
        if (ListServer.Login())
        {
            LoginManager.Instance.Reset();
            State = IntroState.Characters;
        }
        else
        {
            State = IntroState.Multiplayer;
        }
    }

    public void EnterState(IntroState entered)
    {
        LoadingProgress.Refresh();
        switch (entered)
        {
            case IntroState.Menu:
                if (Multiplayer)
                {
                    ListServer.Disconnect();
                    Player.ClearGroupMission();
                    LoginManager.Instance.Reset();
                    if (!StartSinglePlayer())
                    {
                        this.State = IntroState.Quit;
                    }
                }
                Mouse.SetEnabled(true);
                CloseWindow();
                Intro.GetTypeSelect().Open();
                OpenPage = Intro.GetTypeSelect();
                Intro.GetPageCharacterSelect().Character = Intro.s_noCharacter;
                break;

            case IntroState.Return:
                if (LoginManager.Instance.RequestCharacters() != WaitResult.None)
                {
                    if (EnteredMode == IntroReturnMode.Characters)
                    {
                        this.State = IntroState.Characters;
                    }
                    else if (LoginManager.Instance.SelectCharacter(LoginManager.Instance.FindCharacter(Player.Name)))
                    {
                        this.State = IntroState.Game;
                    }
                }
                break;

            case IntroState.LoadGame:
                this.State = IntroState.Login;
                break;

            case IntroState.Multiplayer:
            {
                Intro.BeginMultiplayer();
                this.State = IntroState.Servers;
                PlayerAccount account = new();
                if (!account.LoadAccount() || !account.VerifyAccount())
                {
                    this.State = IntroState.Account;
                }
                LoadingScreen.Show();
                break;
            }

            case IntroState.Options:
                CloseWindow();
                OpenWindow(Intro.GetPageOptions());
                break;

            case IntroState.StartingGame:
                StartGame();
                break;

            case IntroState.Servers:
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
                        this.State = IntroState.Menu;
                    }
                }
                break;
            }

            case IntroState.Account:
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
                        this.State = IntroState.Menu;
                    }
                }
                break;
            }

            case IntroState.Login:
                Login();
                break;

            case IntroState.Characters:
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
                    this.State = IntroState.Menu;
                }
                break;
            }

            case IntroState.SingleCharacters:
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
                    this.State = IntroState.Menu;
                }
                break;
            }

            case IntroState.NewCharacter:
                CloseWindow();
                if (!Intro.GetPagePilotSelect().Load("Interface\\intro\\PAGE_CharacterCreate.page"))
                {
                    this.State = IntroState.Characters;
                }
                else
                {
                    OpenPage = Intro.GetPagePilotSelect();
                }
                break;

            case IntroState.CharacterMade:
                this.State = IntroState.Characters;
                break;

            case IntroState.NewGame:
            {
                CharacterSet.CharacterInfo? newGame = LoginManager.Instance.GetNewGameCharacter();
                if (newGame == null)
                {
                    GameLog.Error("New game character file not found");
                    this.State = IntroState.Menu;
                }
                else
                {
                    Character = newGame.Id;
                    CharacterSet = true;
                    this.State = IntroState.StartingGame;
                }
                break;
            }
        }
        LoadingProgress.Refresh();
    }

    public IntroState State = IntroState.None;

    public IntroState PreviousState = IntroState.None;

    public CharacterId Character = new();

    public bool CharacterSet = false;

    public Image Image = new();

    public Window3D? OpenPage;

    public bool BarMade = false;

    public bool Multiplayer = false;

    public float SceneTime = 0.0f;

    public IntroReturnMode EnteredMode = IntroReturnMode.None;

}

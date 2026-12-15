using System;
using System.Collections.Generic;
using System.Globalization;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public class NeuroNetLoadSave : WindowControl, Event.IHandler
{
    private void Close()
    {
        NeuroNetPause.Resume(_mouseShownBeforePause);
        _descriptionList.OnClose();
        _timeList.OnClose();
        ReleaseMouse();
        WindowManager.Destroy(this);
    }

    private TextControl? GetButtonText(WindowControl? button) => Array.Find(Controls.Buttons, candidate => candidate.Button == button)?.Text;

    private void Ask(LoadSaveQuestion question, string text, bool lockLists)
    {
        _question = question;
        if (Controls.DescriptionEdit != null)
        {
            Controls.DescriptionEdit.Unfocus(false);
        }
        if (lockLists)
        {
            _descriptionList.Selectable = false;
            _timeList.Selectable = false;
        }
        Confirm(this, text, null);
    }

    private void ClearLists()
    {
        _entries.Clear();
        _descriptionList.Count = 0;
        _descriptionList.Selected = -1;
        _timeList.Count = 0;
        _timeList.Selected = -1;
        ShowEntry(-1);
    }

    private bool _mouseShownBeforePause = false;
    private LoadSaveMode _mode = LoadSaveMode.None;
    private LoadSaveQuestion _question = LoadSaveQuestion.QuestionNone;
    private bool _exitRequested = false;
    private bool _enterSaves = true;
    private bool _saveIdle = true;
    private List<LoadSaveEntry> _entries = [];
    private string _defaultSaveName = "";
    private int _defaultSaveNameLength = 0;
    private int _nextSaveNumber = 1;
    private CharacterId _overwrittenSaveId = new();
    private string _saveDescription = "";
    private ListBox _descriptionList = new();
    private Vector _descriptionListOffset;
    private ListBox _timeList = new();
    private Vector _timeListOffset;
    private int _visibleLineCount = 0;
    private ControlSet Controls { get => field ?? throw new InvalidOperationException("The load and save window has no controls."); set; }

    protected override void Destruct()
    {
        _timeList.Delete();
        _descriptionList.Delete();
        Event.IHandler.Destruct(this);
        base.Destruct();
    }

    private static readonly string[] s_informationTitleNames =
    {
        "LoadSave_InfoLocationTitle", "LoadSave_InfoCreditsTitle", "LoadSave_InfoRankTitle", "LoadSave_InfoShipTitle"
    };

    private static readonly string[] s_informationValueNames =
    {
        "LoadSave_InfoLocationData", "LoadSave_InfoCreditsData", "LoadSave_InfoRankData", "LoadSave_InfoShipData"
    };

    private static readonly StringId[] s_informationTitleIds = { ResourceStrings.IdsLocationLabel, ResourceStrings.IdsCreditsLabel, ResourceStrings.IdsLevelLabel, ResourceStrings.IdsShipLabel };

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        _mode = RequireSetup<LoadSaveSetup>(setup).Mode;
        Controls = new ControlSet(this);

        string name = "";
        if (ResourceStrings.Load(IdsSaveGameName, ref name, 256) == 0)
        {
            GameLog.Error($"Failed to find string resource {IdsSaveGameName:d}");
        }
        _defaultSaveName = name;
        _defaultSaveNameLength = _defaultSaveName.Length;
        _nextSaveNumber = 1;

        if (_mode == LoadSaveMode.Load)
        {
            Controls.Title.ReplaceTextIds(IdsLoadGame);
            Controls.Save.Hide();
            Controls.Load.Show();
        }
        else if (_mode == LoadSaveMode.Save)
        {
            Controls.Title.ReplaceTextIds(IdsSaveGame);
            Controls.Save.Show();
            Controls.Load.Hide();
        }
        else if (_mode == LoadSaveMode.StoryLoad)
        {
            Controls.Title.ReplaceTextIds(IdsLoadGame);
            Controls.Save.Hide();
            Controls.Load.Show();
            Controls.Delete.Hide();
            Controls.Resume.Hide();
            Controls.CloseButton.Hide();
        }
        else
        {
            GameLog.Error($"Invalid load/save mode {(int)_mode}");
        }
        ZOrder = GeneralDialogs.DialogZOrder;
        Layer = GeneralDialogs.DialogLayer;
        _mouseShownBeforePause = NeuroNetPause.Suspend();
        ((Event.IHandler)this).Add(UserCommand.Cancel);
        ReloadSaveGames();
        ShowEntry(-1);
        return base.Setup(parent, setup);
    }

    public virtual bool Handle(UserCommand @event)
    {
        if (@event != UserCommand.Cancel)
        {
            return false;
        }
        if (_mode != LoadSaveMode.StoryLoad)
        {
            Close();
        }
        return true;
    }

    public override void Draw()
    {
        if (!Mouse.IsEnabled())
        {
            Mouse.SetEnabled(true);
        }
        NeuroNet.FlushControls();
        base.Draw();
        if (_saveIdle)
        {
            _enterSaves = true;
        }
    }

    public override bool HandleCommand(WindowCommand command, WindowControl? sender, int value)
    {
        switch (command)
        {
            case WindowCommand.ConfirmAccepted:
            case WindowCommand.ConfirmDeclined:
                bool accepted = command == WindowCommand.ConfirmAccepted;
                switch (_question)
                {
                    case LoadSaveQuestion.QuestionDelete:
                        if (accepted && _descriptionList.Selected != -1)
                        {
                            DeleteSelected();
                        }
                        break;
                    case LoadSaveQuestion.QuestionMainMenu:
                        if (accepted)
                        {
                            _exitRequested = true;
                        }
                        break;
                    case LoadSaveQuestion.QuestionError:
                        break;
                    case LoadSaveQuestion.QuestionOverwrite:
                        if (accepted)
                        {
                            WriteSave();
                        }
                        break;
                    default:
                        GameLog.Error($"Invalid confirmation mode {(int)_question}");
                        break;
                }
                _question = LoadSaveQuestion.QuestionNone;
                if (Controls.DescriptionEdit != null)
                {
                    Controls.DescriptionEdit.Focus();
                }
                _descriptionList.Selectable = true;
                _timeList.Selectable = true;
                break;

            case WindowCommand.ItemClicked:
            {
                _descriptionList.SetSelected(value);
                int line = _descriptionList.Selected;
                _timeList.SetSelected(line);
                ShowEntry(line);
                break;
            }

            case WindowCommand.ItemDoubleClicked:
                if (_mode == LoadSaveMode.Load || _mode == LoadSaveMode.StoryLoad)
                {
                    _descriptionList.SetSelected(value);
                    int line = _descriptionList.Selected;
                    _timeList.SetSelected(line);
                    ShowEntry(line);
                    if (line != -1)
                    {
                        Load(line);
                    }
                }
                break;

            case WindowCommand.EditCancelled:
                Handle(UserCommand.Cancel);
                break;

            case WindowCommand.EditEntered:
                if (_enterSaves && _mode == LoadSaveMode.Save)
                {
                    Save();
                }
                break;
        }
        return false;
    }

    public override void ShowAt(Vector offset)
    {
        SetOffset(offset);
        MoveTo(Transform.Translation);
        _descriptionList.MoveTo(Transform.Translation + _descriptionListOffset);
        _timeList.MoveTo(Transform.Translation + _timeListOffset);
    }

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.Clicked:
                if (sender == Controls.Save.Button)
                {
                    if (Controls.Save.Enabled)
                    {
                        Save();
                    }
                }
                else if (sender == Controls.Load.Button)
                {
                    if (Controls.Load.Enabled && _descriptionList.Selected != -1)
                    {
                        Load(_descriptionList.Selected);
                    }
                }
                else if (sender == Controls.Delete.Button)
                {
                    if (Controls.Delete.Enabled && _descriptionList.Selected != -1)
                    {
                        string name = _entries[_descriptionList.Selected].Description;
                        _question = LoadSaveQuestion.QuestionDelete;
                        if (Controls.DescriptionEdit != null)
                        {
                            Controls.DescriptionEdit.Unfocus(false);
                        }
                        ConfirmDelete(this, name, null);
                    }
                }
                else if (sender == Controls.MainMenu.Button)
                {
                    if (Controls.MainMenu.Enabled)
                    {
                        string text = "";
                        ResourceStrings.Load(ResourceStrings.IdsQuitToMainMenu, ref text, 1024);
                        Ask(LoadSaveQuestion.QuestionMainMenu, text, true);
                    }
                }
                else if (sender == Controls.Resume.Button)
                {
                    if (Controls.Resume.Enabled)
                    {
                        Close();
                    }
                }
                else if (sender != Controls.DescriptionButton)
                {
                    if (sender == Controls.CloseButton)
                    {
                        Close();
                    }
                    else
                    {
                        GameLog.Error("Unknown button");
                    }
                }
                break;

            case ControlNotification.MouseEnter:
            {
                TextControl? text = GetButtonText(sender);
                if (text != null && text.Active)
                {
                    text.SetBlink(true);
                }
                break;
            }

            case ControlNotification.MouseLeave:
            {
                TextControl? text = GetButtonText(sender);
                if (text != null && text.Active)
                {
                    text.SetBlink(false);
                    text.SetCustomColor(InterfaceColors.LightBlueAlpha, false);
                }
                break;
            }

            case ControlNotification.ScrollChanged:
                _descriptionList.Top = value;
                _timeList.Top = value;
                break;
        }
        return false;
    }

    private void Save()
    {
        LoadSaveEntry? entry = null;
        _overwrittenSaveId.Invalidate();
        if (_descriptionList.Selected != -1)
        {
            entry = _entries[_descriptionList.Selected];
            _overwrittenSaveId = entry.Character.Id;
        }
        if (Controls.DescriptionEdit != null)
        {
            Controls.DescriptionEdit.GetText(ref _saveDescription, MaxDescriptionLength + 1);
        }
        else
        {
            _saveDescription = "";
        }
        if (entry != null && !string.Equals(entry.Description, _saveDescription, StringComparison.Ordinal))
        {
            _overwrittenSaveId.Invalidate();
        }
        if (_saveDescription.Length == 0)
        {
            _saveDescription = $"{_defaultSaveName}{_nextSaveNumber}";
            if (_saveDescription.Length > MaxSavedDescriptionLength)
            {
                _saveDescription = _saveDescription[..MaxSavedDescriptionLength];
            }
        }
        if (_overwrittenSaveId.IsValid())
        {
            string text = "";
            ResourceStrings.Load(IdsOverwrite, ref text, 1024);
            Ask(LoadSaveQuestion.QuestionOverwrite, text, true);
            return;
        }
        WriteSave();
    }

    private void WriteSave()
    {
        CharacterId id = _overwrittenSaveId;
        ClearLists();
        _enterSaves = false;
        _saveIdle = false;
        if (ClientMain.HasServer)
        {
            ClientMain.Server.SaveGame(id, _saveDescription, Player.ClientId);
        }
        else
        {
            GameLog.Error("No server, cannot save");
        }
        ReloadSaveGames();
        _saveIdle = true;
    }

    private void DeleteSelected()
    {
        CharacterId id = _entries[_descriptionList.Selected].Character.Id;
        ClearLists();
        if (LoginManager.Instance.DestroyCharacter(id) != WaitResult.Received)
        {
            GameLog.Error("Failed to delete character");
        }
        ReloadSaveGames();
    }

    private void ReloadSaveGames()
    {
        _entries.Clear();
        if (LoginManager.Instance.RequestCharacters() == WaitResult.Received)
        {
            int count = LoginManager.Instance.GetCharacterCount();
            for (int characterIndex = 0; characterIndex < count; characterIndex++)
            {
                CharacterSet.CharacterInfo character = LoginManager.Instance.RequireCharacter(characterIndex);
                if (!character.IsRestart)
                {
                    _entries.Add(new LoadSaveEntry(character));
                }
            }
            if (LoginManager.Instance.FailedSaves != 0)
            {
                _question = LoadSaveQuestion.QuestionError;
                if (Controls.DescriptionEdit != null)
                {
                    Controls.DescriptionEdit.Unfocus(false);
                }
                GeneralDialogs.OpenError(IdsLoadFailed, this);
            }
        }
        else
        {
            GameLog.Error("Failed to retrieve available save games");
        }

        int highestSaveNumber = 0;
        foreach (LoadSaveEntry entry in _entries)
        {
            string name = entry.Description;
            if (name.StartsWith(_defaultSaveName, StringComparison.Ordinal) &&
                int.TryParse(name.AsSpan(_defaultSaveNameLength), NumberStyles.AllowLeadingWhite | NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out int number) &&
                number <= 1000000000 && number > highestSaveNumber)
            {
                highestSaveNumber = number;
            }
        }
        _nextSaveNumber = highestSaveNumber + 1;

        int shownCount = _entries.Count;
        if (shownCount > ListBox.MaxItems)
        {
            shownCount = ListBox.MaxItems;
        }
        _descriptionList.Count = shownCount;
        _timeList.Count = shownCount;
        for (int line = 0; line < shownCount; line++)
        {
            _descriptionList.SetText(line, _entries[line].Description);
            _timeList.SetText(line, _entries[line].Time);
        }
        if (shownCount - _visibleLineCount + 1 <= 1)
        {
            Controls.Scroll.SetRange(0.0f, 1.0f);
            Controls.Scroll.Hide();
        }
        else
        {
            Controls.Scroll.SetRange(0.0f, (float)shownCount);
            Controls.Scroll.Show();
        }
    }

    private void ShowEntry(int index)
    {
        if (index == -1)
        {
            foreach (TextControl valueText in Controls.InformationValues)
            {
                valueText.ReplaceTextIds(IdsNoSelection);
            }
            if (Controls.DescriptionEdit != null)
            {
                Controls.DescriptionEdit.ClearText();
            }
            Controls.Save.Enabled = true;
            Controls.Load.Enabled = false;
            Controls.Delete.Enabled = false;
            Controls.MainMenu.Enabled = true;
            Controls.Resume.Enabled = true;
            return;
        }
        if (index >= 0 && index < _entries.Count)
        {
            CharacterSet.CharacterInfo character = _entries[index].Character;
            Universe.StarSystem? system = Universe.GetSystem(character.System);
            if (system != null)
            {
                Controls.InformationValues[LocationField].ReplaceTextIds(system.GetName());
            }
            else
            {
                Controls.InformationValues[LocationField].ReplaceText("");
            }
            Controls.InformationValues[CreditsField].ReplaceText(((int)character.Money).ToString(CultureInfo.InvariantCulture));
            Controls.InformationValues[RankField].ReplaceText(((int)character.Rank).ToString(CultureInfo.InvariantCulture));
            Archetype.Ship? ship = character.ShipArchetype != ArchetypeId.None ? Archetype.GetShip(character.ShipArchetype) : null;
            if (ship != null)
            {
                Controls.InformationValues[ShipField].ReplaceTextIds(ship.IdsName);
            }
            else
            {
                Controls.InformationValues[ShipField].ReplaceText("");
            }
            if (Controls.DescriptionEdit != null)
            {
                Controls.DescriptionEdit.ResetText(GetDescription(character));
            }
            bool isRestartOrAutoSave = character.IsRestart || character.IsAutoSave;
            Controls.Save.Enabled = !isRestartOrAutoSave;
            Controls.Load.Enabled = true;
            Controls.Delete.Enabled = !isRestartOrAutoSave;
            Controls.MainMenu.Enabled = true;
            Controls.Resume.Enabled = true;
            return;
        }
        GameLog.Error($"Invalid index {index} for savegame");
    }

    private void Load(int index)
    {
        if (index >= 0 && index < _entries.Count)
        {
            CharacterSet.CharacterInfo character = _entries[index].Character;
            ClientMain.SetCharacter(character.Id, character.IsAutoSave);
            Close();
            ScreenFade.FadeIn(true);
            return;
        }
        GameLog.Error($"Invalid index {index} for savegame");
    }

    public override void Update()
    {
        base.Update();
        if (_question != LoadSaveQuestion.QuestionMainMenu)
        {
            int line = -1;
            if (_descriptionList.MouseOver != -1)
            {
                line = _descriptionList.MouseOver;
            }
            if (_timeList.MouseOver != -1)
            {
                line = _timeList.MouseOver;
            }
            _descriptionList.SetBlinkLine(line);
            _timeList.SetBlinkLine(line);
        }
        if (_exitRequested)
        {
            _exitRequested = false;
            KeyMap.SendEvent(UserCommand.ExitGame, false);
            Close();
        }
    }

    public static void Open(LoadSaveMode mode)
    {
        if (WindowManager.FindByType("NN_LoadSave") == null)
        {
            Window3D? window = WindowManager.CreateWindow("NN_LoadSave", "NN_LoadSave", null, new LoadSaveSetup(mode));
            if (window != null)
            {
                WindowControl control = (WindowControl)window;
                Vector position = new Vector(0.0f, 0.0f, 0.0f);
                control.ShowAt(position);
                control.CaptureMouse();
            }
        }
    }

    public static void Confirm(Window3D? parent, string text, string? style)
    {
        NeuroNetConfirm.ConfirmSetup setup = new NeuroNetConfirm.ConfirmSetup { Text = text, QuestionStyle = style != null ? style : "ConfirmText" };
        if (WindowManager.FindByType("NN_Confirm") != null)
        {
            return;
        }
        Window3D? dialog = WindowManager.CreateWindow("NN_Confirm", "NN_Confirm", parent, setup);
        if (dialog == null)
        {
            return;
        }
        WindowControl control = (WindowControl)dialog;
        Vector position = new Vector(0.0f, 0.0f, 0.0f);
        control.ShowAt(position);
        control.CaptureMouse();
    }

    public static void ConfirmDelete(Window3D? parent, string name, string? style)
    {
        string format = "";
        ResourceStrings.Load(IdsAskDelete, ref format, 1024);
        Confirm(parent, ResourceFormat.FormatWide(format, name), style ?? "ConfirmPlayerText");
    }

    public static string GetDescription(CharacterSet.CharacterInfo character)
    {
        if (character.DescriptionIds != StringId.None)
        {
            int found = ResourceStrings.Load(character.DescriptionIds, ref s_descriptionResourceText, 256);
            if (found == 0)
            {
                GameLog.Error($"Failed to find string resource {character.DescriptionIds:d}");
            }
            return s_descriptionResourceText;
        }
        return character.Description;
    }

    public enum LoadSaveQuestion
    {
        QuestionNone,
        QuestionDelete,
        QuestionMainMenu,
        QuestionError,
        QuestionOverwrite,
    }

    internal const StringId IdsLoadSaveTitle = (StringId)0x586;
    internal const StringId IdsSaveGame = (StringId)0x587;
    internal const StringId IdsLoadGame = (StringId)0x588;
    internal const StringId IdsDelete = (StringId)0x589;
    internal const StringId IdsMainMenu = (StringId)0x58A;
    internal const StringId IdsDescription = (StringId)0x592;
    internal const StringId IdsNoSelection = (StringId)0x595;
    internal const StringId IdsLoadFailed = (StringId)0x5CD;
    internal const StringId IdsSaveGameName = (StringId)0x65D;
    internal const StringId IdsOverwrite = (StringId)0x706;
    internal const StringId IdsAskDelete = (StringId)0x75C;
    internal const StringId TipSaveGame = (StringId)0x58C;
    internal const StringId TipLoadGame = (StringId)0x58D;
    internal const StringId TipDelete = (StringId)0x58E;
    internal const StringId TipMainMenu = (StringId)0x58F;
    internal const StringId TipResumeGame = (StringId)0x590;
    internal const StringId TipDescription = (StringId)0x596;
    internal const int MaxDescriptionLength = 30;
    private const int MaxSavedDescriptionLength = 31;

    public class LoadSaveEntry
    {
        public LoadSaveEntry(CharacterSet.CharacterInfo character)
        {
            this.Character = character;
            Description = GetDescription(character);
            Time = TextConversions.FileTimeToText((long)((ulong)character.FileTimeHigh << 32 | character.FileTimeLow));
        }

        public CharacterSet.CharacterInfo Character;
        public string Time = "";
        public string Description = "";
    }

    internal static string s_descriptionResourceText = "";

    internal const int LocationField = 0;
    internal const int CreditsField = 1;
    internal const int RankField = 2;
    internal const int ShipField = 3;
    internal const int InformationFieldCount = 4;

    private sealed class LabeledButton(ButtonControl button, TextControl text)
    {
        public readonly ButtonControl Button = button;
        public readonly TextControl Text = text;

        public bool Enabled
        {
            get;
            set => Text.Active = field = value;
        } = true;

        public void Show()
        {
            Button.Show();
            Text.Show();
        }

        public void Hide()
        {
            Button.Hide();
            Text.Hide();
        }
    }

    private sealed class ControlSet
    {
        public readonly TextControl Title;
        public readonly LabeledButton Save;
        public readonly LabeledButton Load;
        public readonly LabeledButton Delete;
        public readonly LabeledButton MainMenu;
        public readonly LabeledButton Resume;
        public readonly LabeledButton[] Buttons;
        public readonly UIScroll Scroll;
        public readonly ButtonControl? DescriptionButton;
        public readonly RichTextEditWindow? DescriptionEdit;
        public readonly TextControl[] InformationTitles = new TextControl[InformationFieldCount];
        public readonly TextControl[] InformationValues = new TextControl[InformationFieldCount];
        public readonly ButtonControl CloseButton;

        public ControlSet(NeuroNetLoadSave window)
        {
            Vector zero = new Vector(0.0f, 0.0f, 0.0f);
            window.CreateStatic("LoadSave_BlackPlane", "Interface\\NeuroNet\\MISC_bigblackplane.3db", new Vector(0.0f, 0.0f, -1.0f),
                null, zero, false, false, false, true, true, false, 0);
            Vector framePosition = new Vector(0.14f, 0.0f, -1.05f);
            window.CreateStatic("LoadSave_Frame", "Interface\\LoadSave\\LS_background.cmp", framePosition, null, zero, false, false, false,
                true, true, false, 0);
            Title = window.CreateText("LoadSave_Title", "PageHeader", framePosition + new Vector(0.005f, 0.25f, 0.0f), null, 0.27f, 0.03f,
                StringId.None, TextAlignment.Center, StringId.None, false);
            Title.ReplaceTextIds(IdsLoadSaveTitle);

            Vector buttonPosition = framePosition + new Vector(-0.47f, 0.27f, 0.0f);
            Vector buttonSize = new Vector(0.089f, 0.021f, 0.0f);
            string buttonModel = "Interface\\LoadSave\\FRONT_button.cmp";
            ButtonControl saveButton = window.CreateButtonControl("LoadSave_SaveGame", buttonModel, null, null, null, buttonPosition,
                null, buttonSize, false, true, TipSaveGame, StringId.None, UserCommand.None);
            ButtonControl loadButton = window.CreateButtonControl("LoadSave_LoadGame", buttonModel, null, null, null, buttonPosition,
                null, buttonSize, false, true, TipLoadGame, StringId.None, UserCommand.None);
            ButtonControl deleteButton = window.CreateButtonControl("LoadSave_Delete", buttonModel, null, null, null,
                buttonPosition - new Vector(0.0f, 0.0916f, 0.0f), null, buttonSize, false, true, TipDelete, StringId.None, UserCommand.None);
            ButtonControl mainMenuButton = window.CreateButtonControl("LoadSave_MainMenu", buttonModel, null, null, null,
                buttonPosition - new Vector(0.0f, 0.1832f, 0.0f), null, buttonSize, false, true, TipMainMenu, StringId.None, UserCommand.None);
            ButtonControl resumeButton = window.CreateButtonControl("LoadSave_ResumeGame", buttonModel, null, null, null,
                buttonPosition - new Vector(0.0f, 0.2748f, 0.0f), null, buttonSize, false, true, TipResumeGame, StringId.None, UserCommand.None);
            Save = new(saveButton, window.CreateText("LoadSave_SaveGameText", "ButtonText",
                buttonPosition + new Vector(0.0f, 0.0018f, 0.0f), null, 0.27f, 0.03f, StringId.None, TextAlignment.Center, StringId.None, false));
            Load = new(loadButton, window.CreateText("LoadSave_LoadGameText", "ButtonText",
                buttonPosition + new Vector(0.0f, 0.0018f, 0.0f), null, 0.27f, 0.03f, StringId.None, TextAlignment.Center, StringId.None, false));
            Delete = new(deleteButton, window.CreateText("LoadSave_DeleteText", "ButtonText",
                buttonPosition - new Vector(0.0f, 0.0898f, 0.0f), null, 0.27f, 0.03f, StringId.None, TextAlignment.Center, StringId.None, false));
            MainMenu = new(mainMenuButton, window.CreateText("LoadSave_MainMenuText", "ButtonText",
                buttonPosition - new Vector(0.0f, 0.1814f, 0.0f), null, 0.27f, 0.03f, StringId.None, TextAlignment.Center, StringId.None, false));
            Resume = new(resumeButton, window.CreateText("LoadSave_ResumeGameText", "ButtonText",
                buttonPosition - new Vector(0.0f, 0.273f, 0.0f), null, 0.27f, 0.03f, StringId.None, TextAlignment.Center, StringId.None, false));
            Save.Text.ReplaceTextIds(IdsSaveGame);
            Load.Text.ReplaceTextIds(IdsLoadGame);
            Delete.Text.ReplaceTextIds(IdsDelete);
            MainMenu.Text.ReplaceTextIds(IdsMainMenu);
            Resume.Text.ReplaceTextIds(ResourceStrings.IdsReturnToGame);
            Buttons = [Save, Load, Delete, MainMenu, Resume];
            foreach (LabeledButton button in Buttons)
            {
                button.Text.BlinkOnColor = InterfaceColors.LightBlueAlpha;
                button.Text.BlinkOffColor = InterfaceColors.Yellow;
            }

            window.CreateStatic("LoadSave_InfoFrame", "Interface\\LoadSave\\FRONT_infowindow.cmp",
                framePosition + new Vector(-0.47f, -0.2f, 0.0f), null, zero, false, false, false, true, true, false, 0);
            Vector informationPosition = framePosition + new Vector(-0.46f, -0.125f, 0.0f);
            for (int fieldIndex = 0; fieldIndex < InformationFieldCount; fieldIndex++)
            {
                float fieldOffset = (float)fieldIndex * 0.0425f;
                InformationTitles[fieldIndex] = window.CreateText(s_informationTitleNames[fieldIndex], "Normal", informationPosition - new Vector(0.0f, fieldOffset, 0.0f), null, 0.25f, 0.02f,
                    StringId.None, TextAlignment.Near, StringId.None, false);
                InformationValues[fieldIndex] = window.CreateText(s_informationValueNames[fieldIndex], "Normal", informationPosition - new Vector(0.0f, fieldOffset + 0.02f, 0.0f), null, 0.25f,
                    0.02f, StringId.None, TextAlignment.Near, StringId.None, false);
            }
            for (int fieldIndex = 0; fieldIndex < InformationFieldCount; fieldIndex++)
            {
                InformationTitles[fieldIndex].ReplaceTextIds(s_informationTitleIds[fieldIndex]);
                InformationValues[fieldIndex].ReplaceText("");
            }

            window._visibleLineCount = window._mode == LoadSaveMode.Save ? 16 : 20;
            float lines = (float)window._visibleLineCount;
            float height = lines * 0.032538f;
            float listY = window._mode == LoadSaveMode.Save ? 0.11f : 0.21f;
            window._descriptionList.Setup(window, null);
            window._descriptionList.Height = height;
            window._descriptionList.Lines = window._visibleLineCount;
            window._descriptionList.Frame = false;
            window._descriptionList.Grid = true;
            window._descriptionList.Width = 0.4f;
            window._descriptionListOffset = framePosition + new Vector(-0.282f, listY, 0.0f);
            window._timeList.Setup(window, null);
            window._timeList.Height = height;
            window._timeList.Frame = false;
            window._timeList.Grid = true;
            window._timeList.Width = 0.14f;
            window._timeList.Lines = window._visibleLineCount;
            window._timeListOffset = framePosition + new Vector(0.118f, listY, 0.0f);

            if (window._mode == LoadSaveMode.Save)
            {
                Vector editPosition = framePosition + new Vector(-0.015f, 0.158f, 0.0f);
                DescriptionEdit = window.CreateTextEdit("LoadSave_Edit2", editPosition + new Vector(-0.26f, 0.015f, 0.0f), 0.52f, 0.03f, "");
                DescriptionEdit.SetMaxLength(MaxDescriptionLength);
                DescriptionEdit.Focus();
                DescriptionButton = window.CreateButtonControl("LoadSave_DescripButton", "Interface\\LoadSave\\LS_bottomframe.3db",
                    null, null, null, editPosition, null, new Vector(0.27f, 0.029f, 0.0f), false, true, TipDescription, StringId.None, UserCommand.None);
                DescriptionButton.SetNoMeshRender(true);
                TextControl descriptionTitle = window.CreateText("LoadSave_DescripText", "ListText", new Vector(-0.009f, 0.204f, -1.05f), null,
                    0.27f, 0.03f, StringId.None, TextAlignment.Near, StringId.None, false);
                descriptionTitle.ReplaceTextIds(IdsDescription);
            }

            Vector scrollPosition;
            float scrollHeight;
            if (window._mode == LoadSaveMode.Save)
            {
                scrollPosition = framePosition + new Vector(0.266f, 0.107f, 0.0f);
                scrollHeight = 0.37f;
            }
            else
            {
                scrollPosition = framePosition + new Vector(0.266f, 0.21f, 0.0f);
                scrollHeight = 0.465f;
            }
            Scroll = window.CreateScroll("LoadSave_Scroll", scrollPosition, 0.02f, scrollHeight, 0, 100, window._visibleLineCount, false);
            CloseButton = window.CreateButtonControl("LoadSave_Close", "Interface\\NeuroNet\\Inventory\\x.3db", null, null,
                null, framePosition + new Vector(0.275f, 0.26f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f), false, false, ResourceStrings.IdsClose, StringId.None, UserCommand.None);
        }
    }
}

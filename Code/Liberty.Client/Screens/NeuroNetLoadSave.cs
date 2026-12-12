using System;
using System.Collections.Generic;
using System.Globalization;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public class NeuroNetLoadSave : WindowControl, Event.IHandler
{
    public const int ModeLoad = 1;
    public const int ModeSave = 2;
    public const int ModeStoryLoad = 3;

    private void Close()
    {
        NeuroNetPause.Resume(_mouseShownBeforePause);
        _descriptionList.OnClose();
        _timeList.OnClose();
        ReleaseMouse();
        WindowManager.Destroy(this);
    }

    private TextControl? GetButtonText(WindowControl? button)
    {
        for (int buttonIndex = 0; buttonIndex < (int)LoadSaveButton.ButtonCount; buttonIndex++)
        {
            if (button == _buttons[buttonIndex])
            {
                return _buttonTexts[buttonIndex];
            }
        }
        return null;
    }

    private void EnableButton(int button, bool enabled)
    {
        _buttonTexts[button]!.Active = enabled;
        _buttonEnabled[button] = enabled;
    }

    private void Ask(LoadSaveQuestion question, string? text, bool lockLists)
    {
        _question = (int)question;
        if (_descriptionEdit != null)
        {
            _descriptionEdit.Unfocus(false);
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
    private int _mode = 0;
    private int _question = (int)LoadSaveQuestion.QuestionNone;
    private bool _exitRequested = false;
    private bool _enterSaves = true;
    private bool _saveIdle = true;
    private List<LoadSaveEntry> _entries = [];
    private string _defaultSaveName = "";
    private int _defaultSaveNameLength = 0;
    private int _nextSaveNumber = 1;
    private CharacterId _overwrittenSaveId = new();
    private string _saveDescription = "";
    private TextControl? _title;
    private ButtonControl?[] _buttons = new ButtonControl?[5];
    private TextControl?[] _buttonTexts = new TextControl?[5];
    private bool[] _buttonEnabled = new bool[5];
    private ListBox _descriptionList = new();
    private Vector _descriptionListOffset;
    private ListBox _timeList = new();
    private Vector _timeListOffset;
    private int _visibleLineCount = 0;
    private UIScroll? _scroll;
    private TextControl? _descriptionTitle;
    private ButtonControl? _descriptionButton;
    private RichTextEditWindow? _descriptionEdit;
    private TextControl?[] _informationTitles = new TextControl?[4];
    private TextControl?[] _informationValues = new TextControl?[4];
    private ButtonControl? _closeButton;

    protected override void Destruct()
    {
        _timeList.Delete();
        _descriptionList.Delete();
        Event.IHandler.Destruct(this);
        base.Destruct();
    }

    private static readonly string?[] s_informationTitleNames =
    {
        "LoadSave_InfoLocationTitle", "LoadSave_InfoCreditsTitle", "LoadSave_InfoRankTitle", "LoadSave_InfoShipTitle"
    };

    private static readonly string?[] s_informationValueNames =
    {
        "LoadSave_InfoLocationData", "LoadSave_InfoCreditsData", "LoadSave_InfoRankData", "LoadSave_InfoShipData"
    };

    private static readonly uint[] s_informationTitleIds = { IdsInfoLocation, IdsInfoCredits, IdsInfoRank, IdsInfoShip };

    public override bool Setup(Window3D? parent, object? argument)
    {
        _mode = (int)argument!;
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        CreateStatic("LoadSave_BlackPlane", "Interface\\NeuroNet\\MISC_bigblackplane.3db", new Vector(0.0f, 0.0f, -1.0f),
            null, zero, false, false, false, true, true, false, 0);
        Vector framePosition = new Vector(0.14f, 0.0f, -1.05f);
        CreateStatic("LoadSave_Frame", "Interface\\LoadSave\\LS_background.cmp", framePosition, null, zero, false, false, false,
            true, true, false, 0);
        _title = CreateText("LoadSave_Title", "PageHeader", framePosition + new Vector(0.005f, 0.25f, 0.0f), null, 0.27f, 0.03f,
            0, 1, 0, false);
        _title!.ReplaceTextIds(IdsLoadSaveTitle);

        Vector buttonPosition = framePosition + new Vector(-0.47f, 0.27f, 0.0f);
        Vector buttonSize = new Vector(0.089f, 0.021f, 0.0f);
        string buttonModel = "Interface\\LoadSave\\FRONT_button.cmp";
        _buttons[(int)LoadSaveButton.ButtonSave] = CreateButtonControl("LoadSave_SaveGame", buttonModel, null, null, null, buttonPosition,
            null, buttonSize, false, true, TipSaveGame, 0, 0);
        _buttons[(int)LoadSaveButton.ButtonLoad] = CreateButtonControl("LoadSave_LoadGame", buttonModel, null, null, null, buttonPosition,
            null, buttonSize, false, true, TipLoadGame, 0, 0);
        _buttons[(int)LoadSaveButton.ButtonDelete] = CreateButtonControl("LoadSave_Delete", buttonModel, null, null, null,
            buttonPosition - new Vector(0.0f, 0.0916f, 0.0f), null, buttonSize, false, true, TipDelete, 0, 0);
        _buttons[(int)LoadSaveButton.ButtonMainMenu] = CreateButtonControl("LoadSave_MainMenu", buttonModel, null, null, null,
            buttonPosition - new Vector(0.0f, 0.1832f, 0.0f), null, buttonSize, false, true, TipMainMenu, 0, 0);
        _buttons[(int)LoadSaveButton.ButtonResume] = CreateButtonControl("LoadSave_ResumeGame", buttonModel, null, null, null,
            buttonPosition - new Vector(0.0f, 0.2748f, 0.0f), null, buttonSize, false, true, TipResumeGame, 0, 0);
        _buttonTexts[(int)LoadSaveButton.ButtonSave] = CreateText("LoadSave_SaveGameText", "ButtonText",
            buttonPosition + new Vector(0.0f, 0.0018f, 0.0f), null, 0.27f, 0.03f, 0, 1, 0, false);
        _buttonTexts[(int)LoadSaveButton.ButtonLoad] = CreateText("LoadSave_LoadGameText", "ButtonText",
            buttonPosition + new Vector(0.0f, 0.0018f, 0.0f), null, 0.27f, 0.03f, 0, 1, 0, false);
        _buttonTexts[(int)LoadSaveButton.ButtonDelete] = CreateText("LoadSave_DeleteText", "ButtonText",
            buttonPosition - new Vector(0.0f, 0.0898f, 0.0f), null, 0.27f, 0.03f, 0, 1, 0, false);
        _buttonTexts[(int)LoadSaveButton.ButtonMainMenu] = CreateText("LoadSave_MainMenuText", "ButtonText",
            buttonPosition - new Vector(0.0f, 0.1814f, 0.0f), null, 0.27f, 0.03f, 0, 1, 0, false);
        _buttonTexts[(int)LoadSaveButton.ButtonResume] = CreateText("LoadSave_ResumeGameText", "ButtonText",
            buttonPosition - new Vector(0.0f, 0.273f, 0.0f), null, 0.27f, 0.03f, 0, 1, 0, false);
        _buttonTexts[(int)LoadSaveButton.ButtonSave]!.ReplaceTextIds(IdsSaveGame);
        _buttonTexts[(int)LoadSaveButton.ButtonLoad]!.ReplaceTextIds(IdsLoadGame);
        _buttonTexts[(int)LoadSaveButton.ButtonDelete]!.ReplaceTextIds(IdsDelete);
        _buttonTexts[(int)LoadSaveButton.ButtonMainMenu]!.ReplaceTextIds(IdsMainMenu);
        _buttonTexts[(int)LoadSaveButton.ButtonResume]!.ReplaceTextIds(ResourceStrings.IdsReturnToGame);
        for (int buttonIndex = 0; buttonIndex < (int)LoadSaveButton.ButtonCount; buttonIndex++)
        {
            _buttonEnabled[buttonIndex] = true;
            _buttonTexts[buttonIndex]!.BlinkOnColor = InterfaceColors.LightBlueAlpha;
            _buttonTexts[buttonIndex]!.BlinkOffColor = InterfaceColors.Yellow;
        }

        CreateStatic("LoadSave_InfoFrame", "Interface\\LoadSave\\FRONT_infowindow.cmp",
            framePosition + new Vector(-0.47f, -0.2f, 0.0f), null, zero, false, false, false, true, true, false, 0);
        Vector informationPosition = framePosition + new Vector(-0.46f, -0.125f, 0.0f);
        for (int fieldIndex = 0; fieldIndex < 4; fieldIndex++)
        {
            float fieldOffset = (float)fieldIndex * 0.0425f;
            _informationTitles[fieldIndex] = CreateText(s_informationTitleNames[fieldIndex], "Normal", informationPosition - new Vector(0.0f, fieldOffset, 0.0f), null, 0.25f, 0.02f,
                0, 0, 0, false);
            _informationValues[fieldIndex] = CreateText(s_informationValueNames[fieldIndex], "Normal", informationPosition - new Vector(0.0f, fieldOffset + 0.02f, 0.0f), null, 0.25f,
                0.02f, 0, 0, 0, false);
        }
        for (int fieldIndex = 0; fieldIndex < 4; fieldIndex++)
        {
            _informationTitles[fieldIndex]!.ReplaceTextIds(s_informationTitleIds[fieldIndex]);
            _informationValues[fieldIndex]!.ReplaceText("");
        }

        _visibleLineCount = _mode == ModeSave ? 16 : 20;
        float lines = (float)_visibleLineCount;
        float height = lines * 0.032538f;
        float listY = _mode == ModeSave ? 0.11f : 0.21f;
        _descriptionList.Setup(this, 0);
        _descriptionList.Height = height;
        _descriptionList.Lines = _visibleLineCount;
        _descriptionList.Frame = false;
        _descriptionList.Grid = true;
        _descriptionList.Width = 0.4f;
        _descriptionListOffset = framePosition + new Vector(-0.282f, listY, 0.0f);
        _timeList.Setup(this, 0);
        _timeList.Height = height;
        _timeList.Frame = false;
        _timeList.Grid = true;
        _timeList.Width = 0.14f;
        _timeList.Lines = _visibleLineCount;
        _timeListOffset = framePosition + new Vector(0.118f, listY, 0.0f);

        if (_mode == ModeSave)
        {
            Vector editPosition = framePosition + new Vector(-0.015f, 0.158f, 0.0f);
            _descriptionEdit = CreateTextEdit("LoadSave_Edit2", editPosition + new Vector(-0.26f, 0.015f, 0.0f), 0.52f, 0.03f, "");
            _descriptionEdit!.SetMaxLength(MaxDescriptionLength);
            _descriptionEdit.Focus();
            _descriptionButton = CreateButtonControl("LoadSave_DescripButton", "Interface\\LoadSave\\LS_bottomframe.3db",
                null, null, null, editPosition, null, new Vector(0.27f, 0.029f, 0.0f), false, true, TipDescription, 0, 0);
            _descriptionButton.SetNoMeshRender(true);
            _descriptionTitle = CreateText("LoadSave_DescripText", "ListText", new Vector(-0.009f, 0.204f, -1.05f), null,
                0.27f, 0.03f, 0, 0, 0, false);
            _descriptionTitle!.ReplaceTextIds(IdsDescription);
        }
        else
        {
            _descriptionEdit = null;
            _descriptionButton = null;
            _descriptionTitle = null;
        }

        Vector scrollPosition;
        float scrollHeight;
        if (_mode == ModeSave)
        {
            scrollPosition = framePosition + new Vector(0.266f, 0.107f, 0.0f);
            scrollHeight = 0.37f;
        }
        else
        {
            scrollPosition = framePosition + new Vector(0.266f, 0.21f, 0.0f);
            scrollHeight = 0.465f;
        }
        _scroll = CreateScroll("LoadSave_Scroll", scrollPosition, 0.02f, scrollHeight, 0, 100, _visibleLineCount, false);
        _closeButton = CreateButtonControl("LoadSave_Close", "Interface\\NeuroNet\\Inventory\\x.3db", null, null,
            null, framePosition + new Vector(0.275f, 0.26f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f), false, false, (int)ResourceStrings.IdsClose, 0, 0);

        string name = "";
        if (ResourceStrings.Load(IdsSaveGameName, ref name, 256) == 0)
        {
            GameLog.Error($"Failed to find string resource {IdsSaveGameName}");
        }
        _defaultSaveName = name;
        _defaultSaveNameLength = _defaultSaveName.Length;
        _nextSaveNumber = 1;

        if (_mode == ModeLoad)
        {
            _title.ReplaceTextIds(IdsLoadGame);
            _buttons[(int)LoadSaveButton.ButtonSave]!.Hide();
            _buttons[(int)LoadSaveButton.ButtonLoad]!.Show();
            _buttonTexts[(int)LoadSaveButton.ButtonSave]!.Hide();
            _buttonTexts[(int)LoadSaveButton.ButtonLoad]!.Show();
        }
        else if (_mode == ModeSave)
        {
            _title.ReplaceTextIds(IdsSaveGame);
            _buttons[(int)LoadSaveButton.ButtonSave]!.Show();
            _buttons[(int)LoadSaveButton.ButtonLoad]!.Hide();
            _buttonTexts[(int)LoadSaveButton.ButtonSave]!.Show();
            _buttonTexts[(int)LoadSaveButton.ButtonLoad]!.Hide();
        }
        else if (_mode == ModeStoryLoad)
        {
            _title.ReplaceTextIds(IdsLoadGame);
            _buttons[(int)LoadSaveButton.ButtonSave]!.Hide();
            _buttons[(int)LoadSaveButton.ButtonLoad]!.Show();
            _buttonTexts[(int)LoadSaveButton.ButtonSave]!.Hide();
            _buttonTexts[(int)LoadSaveButton.ButtonLoad]!.Show();
            _buttons[(int)LoadSaveButton.ButtonDelete]!.Hide();
            _buttons[(int)LoadSaveButton.ButtonResume]!.Hide();
            _buttonTexts[(int)LoadSaveButton.ButtonDelete]!.Hide();
            _buttonTexts[(int)LoadSaveButton.ButtonResume]!.Hide();
            _closeButton.Hide();
        }
        else
        {
            GameLog.Error($"Invalid load/save mode {_mode}");
        }
        ZOrder = 110;
        Layer = 6;
        _mouseShownBeforePause = NeuroNetPause.Suspend();
        ((Event.IHandler)this).Add(UserCommand.Cancel);
        ReloadSaveGames();
        ShowEntry(-1);
        return base.Setup(parent, argument);
    }

    public virtual bool Handle(int @event)
    {
        if (@event != UserCommand.Cancel)
        {
            return false;
        }
        if (_mode != ModeStoryLoad)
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

    public override bool HandleCommand(int command, WindowControl? sender, int value)
    {
        switch (command)
        {
            case ControlNotification.ListBoxClicked:
            case ControlNotification.ListBoxDoubleClicked:
            case ControlNotification.ConfirmAnswered:
            case ControlNotification.EditCancelled:
            case ControlNotification.EditEntered:
                HandleMessage((uint)command, sender, value);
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

    public override bool HandleMessage(uint message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.Clicked:
                if (sender == _buttons[(int)LoadSaveButton.ButtonSave])
                {
                    if (_buttonEnabled[(int)LoadSaveButton.ButtonSave])
                    {
                        Save();
                    }
                }
                else if (sender == _buttons[(int)LoadSaveButton.ButtonLoad])
                {
                    if (_buttonEnabled[(int)LoadSaveButton.ButtonLoad] && _descriptionList.Selected != -1)
                    {
                        Load(_descriptionList.Selected);
                    }
                }
                else if (sender == _buttons[(int)LoadSaveButton.ButtonDelete])
                {
                    if (_buttonEnabled[(int)LoadSaveButton.ButtonDelete] && _descriptionList.Selected != -1)
                    {
                        string name = _entries[_descriptionList.Selected].Description;
                        _question = (int)LoadSaveQuestion.QuestionDelete;
                        if (_descriptionEdit != null)
                        {
                            _descriptionEdit.Unfocus(false);
                        }
                        ConfirmDelete(this, name, null);
                    }
                }
                else if (sender == _buttons[(int)LoadSaveButton.ButtonMainMenu])
                {
                    if (_buttonEnabled[(int)LoadSaveButton.ButtonMainMenu])
                    {
                        string text = "";
                        ResourceStrings.Load(ResourceStrings.IdsQuitToMainMenu, ref text, 1024);
                        Ask(LoadSaveQuestion.QuestionMainMenu, text, true);
                    }
                }
                else if (sender == _buttons[(int)LoadSaveButton.ButtonResume])
                {
                    if (_buttonEnabled[(int)LoadSaveButton.ButtonResume])
                    {
                        Close();
                    }
                }
                else if (sender != _descriptionButton)
                {
                    if (sender == _closeButton)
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

            case ControlNotification.ConfirmAnswered:
                switch (_question)
                {
                    case (int)LoadSaveQuestion.QuestionDelete:
                        if (value == 1 && _descriptionList.Selected != -1)
                        {
                            DeleteSelected();
                        }
                        break;
                    case (int)LoadSaveQuestion.QuestionMainMenu:
                        if (value == 1)
                        {
                            _exitRequested = true;
                        }
                        break;
                    case (int)LoadSaveQuestion.QuestionError:
                        break;
                    case (int)LoadSaveQuestion.QuestionOverwrite:
                        if (value == 1)
                        {
                            WriteSave();
                        }
                        break;
                    default:
                        GameLog.Error($"Invalid confirmation mode {_question}");
                        break;
                }
                _question = (int)LoadSaveQuestion.QuestionNone;
                if (_descriptionEdit != null)
                {
                    _descriptionEdit.Focus();
                }
                _descriptionList.Selectable = true;
                _timeList.Selectable = true;
                break;

            case ControlNotification.ListBoxClicked:
            {
                _descriptionList.SetSelected(value);
                int line = _descriptionList.Selected;
                _timeList.SetSelected(line);
                ShowEntry(line);
                break;
            }

            case ControlNotification.ListBoxDoubleClicked:
                if (_mode == ModeLoad || _mode == ModeStoryLoad)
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

            case ControlNotification.EditCancelled:
                Handle(UserCommand.Cancel);
                break;

            case ControlNotification.EditEntered:
                if (_enterSaves && _mode == ModeSave)
                {
                    Save();
                }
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
            _overwrittenSaveId = entry.Character!.Id;
        }
        if (_descriptionEdit != null)
        {
            _descriptionEdit.GetText(ref _saveDescription, MaxDescriptionLength + 1);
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
        if (ClientMain.Server != null)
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
        CharacterId id = _entries[_descriptionList.Selected].Character!.Id;
        ClearLists();
        if (LoginManager.Instance.DestroyCharacter(id) != 1)
        {
            GameLog.Error("Failed to delete character");
        }
        ReloadSaveGames();
    }

    private void ReloadSaveGames()
    {
        _entries.Clear();
        if (LoginManager.Instance.RequestCharacters() == 1)
        {
            int count = LoginManager.Instance.GetCharacterCount();
            for (int characterIndex = 0; characterIndex < count; characterIndex++)
            {
                CharacterSet.CharacterInfo? character = LoginManager.Instance.GetCharacter(characterIndex);
                if (!character!.IsRestart)
                {
                    _entries.Add(new LoadSaveEntry(character));
                }
            }
            if (LoginManager.Instance.FailedSaves != 0)
            {
                _question = (int)LoadSaveQuestion.QuestionError;
                if (_descriptionEdit != null)
                {
                    _descriptionEdit.Unfocus(false);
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
            _scroll!.SetRange(0.0f, 1.0f);
            _scroll.Hide();
        }
        else
        {
            _scroll!.SetRange(0.0f, (float)shownCount);
            _scroll.Show();
        }
    }

    private void ShowEntry(int index)
    {
        if (index == -1)
        {
            foreach (TextControl? valueText in _informationValues)
            {
                valueText!.ReplaceTextIds(IdsNoSelection);
            }
            if (_descriptionEdit != null)
            {
                _descriptionEdit.ClearText();
            }
            EnableButton((int)LoadSaveButton.ButtonSave, true);
            EnableButton((int)LoadSaveButton.ButtonLoad, false);
            EnableButton((int)LoadSaveButton.ButtonDelete, false);
            EnableButton((int)LoadSaveButton.ButtonMainMenu, true);
            EnableButton((int)LoadSaveButton.ButtonResume, true);
            return;
        }
        if (index >= 0 && index < _entries.Count)
        {
            CharacterSet.CharacterInfo? character = _entries[index].Character;
            Universe.StarSystem? system = Universe.GetSystem(character!.System);
            if (system != null)
            {
                _informationValues[0]!.ReplaceTextIds(system.GetName());
            }
            else
            {
                _informationValues[0]!.ReplaceText("");
            }
            _informationValues[1]!.ReplaceText(((int)character.Money).ToString(CultureInfo.InvariantCulture));
            _informationValues[2]!.ReplaceText(((int)character.Rank).ToString(CultureInfo.InvariantCulture));
            Archetype.Ship? ship = character.ShipArchetype != 0 ? Archetype.GetShip(character.ShipArchetype) : null;
            if (ship != null)
            {
                _informationValues[3]!.ReplaceTextIds(ship.IdsName);
            }
            else
            {
                _informationValues[3]!.ReplaceText("");
            }
            if (_descriptionEdit != null)
            {
                _descriptionEdit.ResetText(GetDescription(character));
            }
            bool isRestartOrAutoSave = character.IsRestart || character.IsAutoSave;
            EnableButton((int)LoadSaveButton.ButtonSave, !isRestartOrAutoSave);
            EnableButton((int)LoadSaveButton.ButtonLoad, true);
            EnableButton((int)LoadSaveButton.ButtonDelete, !isRestartOrAutoSave);
            EnableButton((int)LoadSaveButton.ButtonMainMenu, true);
            EnableButton((int)LoadSaveButton.ButtonResume, true);
            return;
        }
        GameLog.Error($"Invalid index {index} for savegame");
    }

    private void Load(int index)
    {
        if (index >= 0 && index < _entries.Count)
        {
            CharacterSet.CharacterInfo? character = _entries[index].Character;
            ClientMain.SetCharacter(character!.Id, character.IsAutoSave);
            Close();
            ScreenFade.FadeIn(true);
            return;
        }
        GameLog.Error($"Invalid index {index} for savegame");
    }

    public override void Update()
    {
        base.Update();
        if (_question != (int)LoadSaveQuestion.QuestionMainMenu)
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

    public static void Open(int mode)
    {
        if (WindowManager.FindByType("NN_LoadSave") == null)
        {
            Window3D? window = WindowManager.CreateWindow("NN_LoadSave", "NN_LoadSave", null, mode);
            if (window != null)
            {
                WindowControl? control = window.AsControl();
                Vector position = new Vector(0.0f, 0.0f, 0.0f);
                control!.ShowAt(position);
                control.CaptureMouse();
            }
        }
    }

    public static void Confirm(Window3D? parent, string? text, string? style)
    {
        NeuroNetConfirm.ConfirmSetup setup = new NeuroNetConfirm.ConfirmSetup();
        setup.Text = text;
        setup.QuestionStyle = style != null ? style : "ConfirmText";
        if (WindowManager.FindByType("NN_Confirm") != null)
        {
            return;
        }
        Window3D? dialog = WindowManager.CreateWindow("NN_Confirm", "NN_Confirm", parent, setup);
        if (dialog == null)
        {
            return;
        }
        WindowControl? control = dialog.AsControl();
        Vector position = new Vector(0.0f, 0.0f, 0.0f);
        control!.ShowAt(position);
        control.CaptureMouse();
    }

    public static void ConfirmDelete(Window3D? parent, string? name, string? style)
    {
        string format = "";
        ResourceStrings.Load(IdsAskDelete, ref format, 1024);
        Confirm(parent, ResourceFormat.FormatWide(format, name), style ?? "ConfirmPlayerText");
    }

    public static string? GetDescription(CharacterSet.CharacterInfo? character)
    {
        if (character!.DescriptionIds != 0)
        {
            int found = ResourceStrings.Load(character.DescriptionIds, ref s_descriptionResourceText, 256);
            if (found == 0)
            {
                GameLog.Error($"Failed to find string resource {character.DescriptionIds}");
            }
            return s_descriptionResourceText;
        }
        return character.Description;
    }

    public enum LoadSaveQuestion
    {
        QuestionNone = 0,
        QuestionDelete = 1,
        QuestionMainMenu = 2,
        QuestionError = 3,
        QuestionOverwrite = 4,
    }

    public enum LoadSaveButton
    {
        ButtonSave = 0,
        ButtonLoad = 1,
        ButtonDelete = 2,
        ButtonMainMenu = 3,
        ButtonResume = 4,
        ButtonCount = 5,
    }

    internal const uint IdsLoadSaveTitle = 0x586;
    internal const uint IdsSaveGame = 0x587;
    internal const uint IdsLoadGame = 0x588;
    internal const uint IdsDelete = 0x589;
    internal const uint IdsMainMenu = 0x58A;
    internal const uint IdsInfoShip = 0x591;
    internal const uint IdsDescription = 0x592;
    internal const uint IdsInfoLocation = 0x593;
    internal const uint IdsInfoCredits = 0x594;
    internal const uint IdsNoSelection = 0x595;
    internal const uint IdsLoadFailed = 0x5CD;
    internal const uint IdsInfoRank = 0x5EC;
    internal const uint IdsSaveGameName = 0x65D;
    internal const uint IdsOverwrite = 0x706;
    internal const uint IdsAskDelete = 0x75C;
    internal const int TipSaveGame = 0x58C;
    internal const int TipLoadGame = 0x58D;
    internal const int TipDelete = 0x58E;
    internal const int TipMainMenu = 0x58F;
    internal const int TipResumeGame = 0x590;
    internal const int TipDescription = 0x596;
    internal const int MaxDescriptionLength = 30;
    private const int MaxSavedDescriptionLength = 31;

    public class LoadSaveEntry
    {
        public LoadSaveEntry(CharacterSet.CharacterInfo? character)
        {
            this.Character = character;
            Description = GetDescription(character);
            Time = TextConversions.FileTimeToText((long)((ulong)character!.FileTimeHigh << 32 | character.FileTimeLow));
        }

        public CharacterSet.CharacterInfo? Character;
        public string Time = "";
        public string Description = "";
    }

    internal static string s_descriptionResourceText = "";
}

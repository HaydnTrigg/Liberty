using System;
using System.Collections.Generic;
using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public class RichTextEditWindow : RichTextWindow, Event.IHandler
{
    public virtual void OnFocus()
    {
    }

    public virtual void OnUnfocus()
    {
    }

    public RenderDisplayList GetPrefix()
    {
        return Prefix;
    }

    public RenderDisplayList GetStyle()
    {
        return Style;
    }

    public bool HasText()
    {
        return Text.GetElementCount() != 0;
    }

    public void ResetText(string? value)
    {
        ClearText();
        SetText(value);
    }

    public int Cursor;

    public bool CursorOn;

    public float BlinkTime;

    public Rgba CursorColor = new();

    public bool PassCancel;

    public List<RichTextEditCharacter> Chars = [];

    public TextRenderAttributes Attributes = new();

    public RenderDisplayList Prefix = new();

    public RenderDisplayList Text = new();

    public bool UseStyle;

    public RenderDisplayList Style = new();

    public bool Password;

    public int CaseMode;

    public int MaxLength;

    public HashSet<char> FilterCharacters = [];

    public char Replacement;

    public bool Whitelist;

    public bool ImeEnabled;

    public const int CaseNone = 0;

    public const int CaseUpper = 1;

    public const int CaseLower = 2;

    public RichTextEditWindow()
    {
        Cursor = 0;
        CursorOn = true;
        BlinkTime = CursorBlinkTime;
        CursorColor = new Rgba(255, 255, 255, 255);
        Attributes.CopyFrom(new TextRenderAttributes(0, 0xFFFFFF));
        Password = false;
        UseStyle = false;
        MaxLength = 0;
        PassCancel = true;
        Replacement = '_';
        Whitelist = false;
        CaseMode = CaseNone;
        ImeEnabled = true;
    }

    protected override void Destruct()
    {
        Style.Delete();
        Text.Delete();
        Prefix.Delete();
        Event.IHandler.Destruct(this);
        base.Destruct();
    }

    public void SetMaxLength(int length)
    {
        if (length >= 0)
        {
            MaxLength = length;
        }
    }

    public void SetUseStyle(bool value)
    {
        bool changed = value != UseStyle;
        UseStyle = value;
        if (changed)
        {
            Rebuild();
        }
    }

    public void SetPassword(bool value)
    {
        bool changed = value != Password;
        Password = value;
        if (changed)
        {
            Rebuild();
        }
    }

    public void SetIme(bool value)
    {
        ImeEnabled = value;
        if (KeyMap.GetHandler() == this)
        {
            global::Liberty.Platform.Ime.Enable(value);
        }
    }

    public void SetPassCancel(bool value)
    {
        if (PassCancel == value)
        {
            return;
        }

        PassCancel = value;
        if (KeyMap.GetHandler() == this)
        {
            if (PassCancel)
            {
                ((Event.IHandler)this).Remove(UserCommand.Cancel);
            }
            else
            {
                ((Event.IHandler)this).Add(UserCommand.Cancel);
            }
        }
    }

    public void ClearText()
    {
        Chars.Clear();
        Cursor = 0;
        Rebuild();
    }

    public void SetText(string? text)
    {
        Chars.Clear();
        RichTextEditCharacter editCharacter = new();
        editCharacter.Attributes.CopyFrom(Attributes);
        for (int textIndex = 0; textIndex < text!.Length && text[textIndex] != 0; textIndex++)
        {
            if (MaxLength != 0 && (uint)Chars.Count >= (uint)MaxLength)
            {
                break;
            }
            editCharacter.Character = ConvertCharacter(this, text[textIndex]);
            Chars.Add(editCharacter.Clone());
        }
        Cursor = Chars.Count;
        Rebuild();
    }

    public int GetLength()
    {
        return Chars.Count;
    }

    public int GetText(ref string buffer, int size)
    {
        int length = Chars.Count;
        if (size <= 0)
        {
            return length;
        }

        int count = size - 1 < length ? size - 1 : length;
        char[] copy = new char[count];
        for (int characterIndex = 0; characterIndex < count; characterIndex++)
        {
            copy[characterIndex] = Chars[characterIndex].Character;
        }
        buffer = new string(copy);
        return count + 1;
    }

    public override void Update()
    {
        base.Update();
        BlinkTime -= (float)FrameTiming.GetDelta();
        if (BlinkTime <= 0.0f)
        {
            CursorOn = !CursorOn;
            while (BlinkTime < 0.0f)
            {
                BlinkTime += CursorBlinkTime;
            }
        }
    }

    public override void Draw()
    {
        base.Draw();
        if (!Visible || KeyMap.GetHandler() != this)
        {
            return;
        }

        OpenGl.DepthMask(0);
        OpenGl.Disable(OpenGl.DepthTest);
        OpenGl.Disable(OpenGl.CullFace);
        OpenGl.Disable(OpenGl.Blend);
        OpenGl.PushProjection();
        OpenGl.OrthoScreen();
        TextContext.ResetToDefault();
        TextContext.SetPositionY(0);
        TextContext.SetPositionX(0);
        float cursorX = 0.0f;
        float cursorY = 0.0f;
        float cursorHeight = 0.0f;
        if (Lines.GetElementPosition(TextContext, Prefix.GetElementCount() + Cursor, ref cursorX, ref cursorY, ref cursorHeight))
        {
            int scrollLeft = 0;
            int scrollTop = 0;
            GetScroll(ref scrollLeft, ref scrollTop);
            cursorX -= scrollLeft;
            cursorHeight = cursorHeight * CursorScale - CursorInset * 2;
            cursorY = cursorY - scrollTop + CursorInset;
            if (cursorX >= 0.0f && PixelWidth > cursorX && cursorY < PixelHeight && -cursorHeight < cursorY)
            {
                if (cursorY < 0.0f)
                {
                    cursorHeight += cursorY;
                    cursorY = 0.0f;
                }
                else if (cursorY + cursorHeight >= PixelHeight)
                {
                    cursorHeight = PixelHeight - cursorY;
                }
                cursorX += ScreenRectangle.Left;
                cursorY += ScreenRectangle.Top;
                if (ImeEnabled)
                {
                    global::Liberty.Platform.Ime.SetCaret(FloatToInt(cursorX), FloatToInt(cursorY), FloatToInt(cursorHeight));
                }
                if (CursorOn)
                {
                    OpenGl.Color4ubv(stackalloc byte[] { CursorColor.R, CursorColor.G, CursorColor.B, CursorColor.A });
                    OpenGl.Disable(OpenGl.Texture2D);
                    OpenGl.Begin(OpenGl.Lines);
                    OpenGl.Vertex3f(cursorX, cursorY, 0.0f);
                    OpenGl.Vertex3f(cursorX, cursorY + cursorHeight, 0.0f);
                    OpenGl.End();
                }
            }
        }
        OpenGl.PopProjection();
        OpenGl.Enable(OpenGl.DepthTest);
        OpenGl.DepthMask(1);
    }

    public void Focus()
    {
        Show();
        KeyMap.PushHandler(this);
        ((Event.IHandler)this).Add(UserCommand.Key);
        ((Event.IHandler)this).Add(UserCommand.Character);
        if (PassCancel)
        {
            ((Event.IHandler)this).Remove(UserCommand.Cancel);
        }
        else
        {
            ((Event.IHandler)this).Add(UserCommand.Cancel);
        }
        global::Liberty.Platform.Ime.Enable(ImeEnabled);
        OnFocus();
    }

    public void Unfocus(bool hide)
    {
        OnUnfocus();
        ((Event.IHandler)this).Remove(UserCommand.Key);
        ((Event.IHandler)this).Remove(UserCommand.Character);
        ((Event.IHandler)this).Remove(UserCommand.Cancel);
        KeyMap.RemoveHandler(this);
        if (hide)
        {
            base.Hide();
        }
        global::Liberty.Platform.Ime.Enable(false);
    }

    public void SetCaseMode(int mode)
    {
        CaseMode = mode;
    }

    public void SetWhitelist(bool value)
    {
        Whitelist = value;
    }

    public void AddFilterCharacters(string? characters, int count)
    {
        if (characters != null)
        {
            while (count-- != 0)
            {
                FilterCharacters.Add(count < characters.Length ? characters[count] : '\0');
            }
        }
    }

    public void SetReplacement(char replacement)
    {
        Replacement = replacement;
    }

    public virtual bool Handle(int @event)
    {
        switch (@event)
        {
            case UserCommand.Cancel:
                if (KeyMap.GetState()!.Message != 0)
                {
                    KeyMap.SendEvent(UserCommand.Cancel, false);
                    return true;
                }
                return false;
            case UserCommand.Character:
                return HandleCharacter(KeyMap.GetState());
            case UserCommand.Key:
                return HandleKey(KeyMap.GetState());
            default:
                return false;
        }
    }

    public virtual bool HandleKey(KeyMapState? state)
    {
        if (!Active)
        {
            return false;
        }
        if (!state.Down)
        {
            return false;
        }

        bool handled = false;
        bool styleKey = !UseStyle && (state.Modifiers & KeyModifiers.Control) != 0;
        handled = true;
        switch (state.Key)
        {
            case 'B':
                if (styleKey)
                {
                    Attributes.Bold = (byte)(Attributes.Bold == 0 ? 1 : 0);
                }
                else
                {
                    handled = false;
                }
                break;
            case 'I':
                if (styleKey)
                {
                    Attributes.Italic = (byte)(Attributes.Italic == 0 ? 1 : 0);
                }
                else
                {
                    handled = false;
                }
                break;
            case 'U':
                if (styleKey)
                {
                    Attributes.Underline = (byte)(Attributes.Underline == 0 ? 1 : 0);
                }
                else
                {
                    handled = false;
                }
                break;
            case VirtualKeys.Add:
                if (styleKey)
                {
                    if (Attributes.Face < 31)
                    {
                        Attributes.Face++;
                    }
                }
                else
                {
                    handled = false;
                }
                break;
            case VirtualKeys.Subtract:
                if (styleKey)
                {
                    if (Attributes.Face > 0)
                    {
                        Attributes.Face--;
                    }
                }
                else
                {
                    handled = false;
                }
                break;
            case VirtualKeys.Left:
                SetCursor(Cursor - 1);
                break;
            case VirtualKeys.Right:
                SetCursor(Cursor + 1);
                break;
            case VirtualKeys.Back:
                if (Cursor > 0)
                {
                    SetCursor(Cursor - 1);
                    Chars.RemoveAt(CharacterIndex(Chars, Cursor));
                    Rebuild();
                }
                break;
            case VirtualKeys.Tab:
            case VirtualKeys.Insert:
                handled = false;
                break;
            case VirtualKeys.Home:
                SetCursor(0);
                break;
            case VirtualKeys.End:
                SetCursor(Chars.Count);
                break;
            case VirtualKeys.Delete:
            {
                int index = CharacterIndex(Chars, Cursor);
                if (index != Chars.Count)
                {
                    Chars.RemoveAt(index);
                    SetCursor(Cursor);
                    Rebuild();
                }
                break;
            }
            case VirtualKeys.Escape:
                if (Parent != null)
                {
                    Parent.HandleCommand(ControlNotification.EditCancelled, this, 0);
                }
                return true;
            case VirtualKeys.Return:
                if (Parent != null)
                {
                    Parent.HandleCommand(ControlNotification.EditEntered, this, 0);
                }
                return true;
            default:
                handled = false;
                break;
        }
        return handled;
    }

    public virtual bool HandleCharacter(KeyMapState? state)
    {
        if (!Active)
        {
            return false;
        }

        char character = (char)state.MessageParameter;
        if (IsControl(character))
        {
            return true;
        }

        character = ConvertCharacter(this, character);
        if (MaxLength == 0 || (uint)Chars.Count < (uint)MaxLength)
        {
            RichTextEditCharacter editCharacter = new();
            editCharacter.Attributes.CopyFrom(Attributes);
            editCharacter.Character = character;
            Chars.Insert(CharacterIndex(Chars, Cursor), editCharacter);
            SetCursor(Cursor + 1);
            Rebuild();
        }
        return true;
    }

    public override bool OnMouseButton(WindowEvent? mouseEvent)
    {
        if (Parent != null)
        {
            return Parent.OnMouseButton(mouseEvent);
        }
        return base.OnMouseButton(mouseEvent);
    }

    public void AppendText(int start, int count)
    {
        if (count <= 0)
        {
            return;
        }

        char[] buffer = new char[count + 1];
        for (int characterIndex = 0; characterIndex < count; characterIndex++)
        {
            buffer[characterIndex] = Password ? '*' : Chars[start + characterIndex].Character;
        }
        Text.Nodes.Add(new RdlEntry(new TextNode(new string(buffer, 0, global::System.Array.IndexOf(buffer, '\0')), -1)));
    }

    public void Rebuild()
    {
        Clear();
        Append(new RdlReferenceNode(Prefix));
        Append(new RdlReferenceNode(Text));
        Text.Nodes.Clear();
        if (Chars.Count == 0)
        {
            return;
        }

        TextRenderAttributes current = Chars[0].Attributes.Clone();
        if (UseStyle)
        {
            Text.Nodes.Add(new RdlEntry(new RdlReferenceNode(Style)));
        }
        else
        {
            Text.Nodes.Add(new RdlEntry(new TextAttributesNode(current, 0xFFFFFFFF, 0)));
        }

        int start = 0;
        if (!UseStyle)
        {
            for (int characterIndex = 0; characterIndex < Chars.Count; characterIndex++)
            {
                if (Chars[characterIndex].Attributes.Value != current.Value)
                {
                    AppendText(start, characterIndex - start);
                    current.CopyFrom(Chars[characterIndex].Attributes);
                    Text.Nodes.Add(new RdlEntry(new TextAttributesNode(current, 0xFFFFFFFF, 0)));
                    start = characterIndex;
                }
            }
        }
        if (start < Chars.Count)
        {
            AppendText(start, Chars.Count - start);
        }
    }

    public void SetCursor(int position)
    {
        int upper = Chars.Count < position ? Chars.Count : position;
        Cursor = 0 < upper ? upper : 0;
        if (Chars.Count == 0)
        {
            return;
        }
        if (Cursor == Chars.Count)
        {
            Attributes.CopyFrom(Chars[^1].Attributes);
        }
        else if (Cursor > 0)
        {
            Attributes.CopyFrom(Chars[Cursor - 1].Attributes);
        }
        else
        {
            Attributes.CopyFrom(Chars[0].Attributes);
        }
    }

    internal const float CursorBlinkTime = 0.5f;

    internal const float CursorScale = 1.0f;

    internal const float CursorInset = 2.0f;

    internal static char ConvertCharacter(RichTextEditWindow? edit, char character)
    {
        if (edit.CaseMode == CaseUpper && char.IsAsciiLetterLower(character))
        {
            character = (char)(character - ('a' - 'A'));
        }
        else if (edit.CaseMode == CaseLower && char.IsAsciiLetterUpper(character))
        {
            character = (char)(character + ('a' - 'A'));
        }

        bool inSet = edit.FilterCharacters.Contains(character);
        if (edit.Whitelist ? !inSet : inSet)
        {
            character = edit.Replacement;
        }
        return character;
    }

    internal static int CharacterIndex(global::System.Collections.Generic.List<global::Liberty.Client.Interface.RichTextEditCharacter> chars, int index)
    {
        return Math.Clamp(index, 0, chars.Count);
    }

    internal static bool IsControl(char character) =>
        character is <= (char)0x1F or >= (char)0x7F and <= (char)0x9F or (char)0xAD or >= (char)0x600 and <= (char)0x603 or (char)0x6DD or (char)0x70F or
            (char)0x17B4 or (char)0x17B5 or >= (char)0x200B and <= (char)0x200F or >= (char)0x202A and <= (char)0x202E or
            >= (char)0x2060 and <= (char)0x2064 or >= (char)0x206A and <= (char)0x206F or (char)0xFEFF or >= (char)0xFFF9 and <= (char)0xFFFB;
}

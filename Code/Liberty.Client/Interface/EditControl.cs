using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public class EditControl : TextControl
{
    public void TellParent(string? text)
    {
        if (Parent == null)
        {
            return;
        }
        WindowControl? control = Parent.AsControl();
        if (control != null)
        {
            control.OnEditChanged(text);
        }
    }

    public void AppendCharacter(char character)
    {
        WString text = new();
        text.CopyFrom(GetText());
        uint length = text.Length();
        text.Reserve(length + 2);
        text.Value += character;
        SetText(text.Value);
    }

    public float CursorTime = 0.0f;

    public bool CursorShown = false;

    public int MaxLength = -1;

    public bool Editing = true;

    public bool DigitsOnly = false;

    public override bool OnKey(int key, in WindowKey state)
    {
        if (!Active || !Editing)
        {
            return false;
        }

        if (key == VirtualKeys.Return)
        {
            if (state.Released)
            {
                if (Parent != null)
                {
                    HideCursor();
                    CursorTime = 0.0f;
                    TellParent(Block.Text.Value);
                }
                return true;
            }
        }
        else if (key == VirtualKeys.Back)
        {
            if (state.Down)
            {
                return true;
            }
            HideCursor();
            CursorTime = 0.0f;

            WString text = new();
            text.CopyFrom(GetText());
            int length = (int)text.Length();
            if (length > 0)
            {
                text.Value = text.RequiredText.Substring(0, length - 1);
                SetText(text.Value);
            }
            TellParent(length - 1 > 0 ? Block.Text.Value : null);
            return true;
        }

        char character = (char)0;
        if (key >= VirtualKeys.Numpad0 && key <= VirtualKeys.Numpad9)
        {
            character = (char)('0' + (key - VirtualKeys.Numpad0));
        }
        else
        {
            global::System.Span<byte> keys = stackalloc byte[256];
            global::System.Span<char> chars = stackalloc char[2];
            if (global::Liberty.Platform.Keyboard.GetKeyboardState(keys) &&
                global::Liberty.Platform.Keyboard.ToUnicode((uint)key,
                    global::Liberty.Platform.Keyboard.MapVirtualKey((uint)key, VirtualKeys.MapToScanCode), keys, chars, 4) == 1 &&
                chars[0] >= ' ')
            {
                character = chars[0];
            }
        }

        if (DigitsOnly && (character < '0' || character > '9'))
        {
            return false;
        }
        if (state.Down)
        {
            return true;
        }
        if (MaxLength > 0)
        {
            WString text = new(GetText());
            if (text.RequiredText.Length + 1 > MaxLength)
            {
                return true;
            }
        }

        if (character != 0)
        {
            HideCursor();
            CursorTime = 0.0f;
            AppendCharacter(character);
            TellParent(Block.Text.Value);
        }
        return true;
    }

    public void HideCursor()
    {
        if (!CursorShown)
        {
            return;
        }

        WString text = new();
        text.CopyFrom(GetText());
        uint length = text.Length();
        if (length > 0)
        {
            text.Value = text.RequiredText.Substring(0, (int)length - 1);
            SetText(text.Value);
        }
        CursorShown = false;
    }

    public override void Update()
    {
        if (!Editing)
        {
            return;
        }

        CursorTime = (float)(CursorTime + FrameTiming.GetDelta());
        while (CursorTime >= 0.5f)
        {
            CursorTime -= 0.5f;
            if (!CursorShown)
            {
                AppendCharacter('|');
                CursorShown = true;
            }
            else
            {
                HideCursor();
            }
        }
        base.Update();
    }

    public void SetDigitsOnly()
    {
        DigitsOnly = true;
    }

    public void StartEditing(int maxLength)
    {
        Editing = true;
        this.MaxLength = maxLength;
    }

    public void StopEditing()
    {
        Editing = false;
        HideCursor();
    }

    public override void ReplaceText(string? text)
    {
        CursorShown = false;
        base.ReplaceText(text);
    }
}

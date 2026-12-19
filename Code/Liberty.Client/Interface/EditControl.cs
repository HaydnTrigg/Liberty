using Liberty.Client.Common;
using Liberty.Platform;

namespace Liberty.Client.Interface;

public class EditControl : TextControl
{
    public void TellParent(string? text)
    {
        if (Parent == null)
        {
            return;
        }
        Parent.AsControl()?.OnEditChanged(text);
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

    public float CursorTime;

    public bool CursorShown;

    public int MaxLength = -1;

    public bool Editing = true;

    public bool DigitsOnly;

    public override bool OnKey(VirtualKey key, in WindowKey state)
    {
        if (!Active || !Editing)
        {
            return false;
        }

        if (key == VirtualKey.Return)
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
        else if (key == VirtualKey.Back)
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
        if (key >= VirtualKey.Numpad0 && key <= VirtualKey.Numpad9)
        {
            character = (char)('0' + (key - VirtualKey.Numpad0));
        }
        else
        {
            char typed = Keyboard.Character(key);
            if (typed >= ' ')
            {
                character = typed;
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

    public void SetDigitsOnly() => DigitsOnly = true;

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

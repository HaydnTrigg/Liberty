using System;
using System.Collections.Generic;

namespace Liberty.Game.Common;

public abstract class TextRenderContext
{
    public class FontDescription
    {
        public string? Name;


        public int Height;
        public bool Bold;
        public bool Italic;
        public bool Underline;

        public FontDescription Clone()
        {
            TextRenderContext.FontDescription copy = new();
            copy.Name = Name;
            copy.Height = Height;
            copy.Bold = Bold;
            copy.Italic = Italic;
            copy.Underline = Underline;
            return copy;
        }
    }

    public class Image
    {
        protected virtual void Destruct()
        {
        }

        public void Delete() => Destruct();

        public float Width;
        public float Height;
    }

    public class State
    {
        public TextRenderAttributes Attributes = new();
        public int PositionY;
        public int PositionX;
        public global::Liberty.Platform.Interop.Rect Clip;
    }

    public abstract int GetCellHeight();

    public abstract void GetTextVisualSize(string? text, VisualSize size, int length);

    public abstract void GetFontMetrics(ref int ascent, ref int descent);

    public abstract void GetTextFit(string? text, int width, ref int fit, int length);

    public abstract void ExecuteText(string? text, bool render, int length);

    public abstract void ExecuteImage(TextRenderContext.Image image, bool render);

    public abstract void SetClipRectangle(in global::Liberty.Platform.Interop.Rect rectangle);

    public abstract void GetClipRectangle(ref global::Liberty.Platform.Interop.Rect rectangle);

    public abstract TextRenderContext.Image? CreateImage(string? fileName);

    public abstract void DestroyImage(TextRenderContext.Image? image);

    public void SetPosition(int x, int y)
    {
        SetPositionY(y);
        SetPositionX(x);
    }

    public Stack<TextRenderContext.State> States = [];

    public Stack<TextRenderAttributes> DefaultAttributesStack = [];
    public TextRenderAttributes CurrentAttributes = new();

    public TextRenderAttributes DefaultAttributes = new();
    public int PositionY;
    public int PositionX;
    public int OriginY;
    public int OriginX;

    public TextRenderContext()
    {
        DefaultAttributes.CopyFrom(TextRenderAttributes.s_initial);
        CurrentAttributes.CopyFrom(DefaultAttributes);
        PositionX = 0;
        PositionY = 0;
        OriginX = 0;
        OriginY = 0;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    private void GetState(TextRenderContext.State state)
    {
        state.Attributes.CopyFrom(CurrentAttributes);
        state.PositionX = PositionX;
        state.PositionY = PositionY;
        GetClipRectangle(ref state.Clip);
    }

    private void SetState(TextRenderContext.State state)
    {
        CurrentAttributes.CopyFrom(state.Attributes);
        SetPosition(state.PositionX, state.PositionY);
        SetClipRectangle(state.Clip);
    }

    public TextRenderAttributes GetCurrentAttributes()
    {
        return CurrentAttributes;
    }

    public TextRenderAttributes GetDefaultAttributes()
    {
        return DefaultAttributesStack.Count == 0 ? DefaultAttributes : DefaultAttributesStack.Peek();
    }

    public void SetCurrentAttributes(TextRenderAttributes attributes)
    {
        CurrentAttributes.CopyFrom(attributes);
    }

    public void PushDefaultAttributes()
    {
        DefaultAttributesStack.Push(CurrentAttributes.Clone());
    }

    public void PopDefaultAttributes()
    {
        DefaultAttributesStack.TryPop(out _);
    }

    public void ClearDefaultAttributes()
    {
        DefaultAttributesStack.Clear();
    }

    public int GetPositionY()
    {
        return PositionY;
    }

    public void SetPositionY(int y)
    {
        PositionY = y;
    }

    public int GetPositionX()
    {
        return PositionX;
    }

    public void SetPositionX(int x)
    {
        PositionX = x;
    }

    public void SetOriginY(int y)
    {
        OriginY = y;
    }

    public void SetOriginX(int x)
    {
        OriginX = x;
    }

    public void ResetToDefault()
    {
        if (DefaultAttributesStack.Count != 0)
        {
            global::System.Diagnostics.Debug.Write($"size {DefaultAttributesStack.Count}\n");
        }
        ClearDefaultAttributes();
        CurrentAttributes.CopyFrom(GetDefaultAttributes());
    }

    public void PushState()
    {
        TextRenderContext.State state = new();
        GetState(state);
        States.Push(state);
    }

    public void PopState()
    {
        SetState(States.Pop());
    }
}

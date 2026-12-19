using Liberty.Platform.Interop;
using Rectangle = System.Drawing.Rectangle;

namespace Liberty.Platform;

public static class Ime
{
    public static void Enable(bool enable)
    {
        if (GameWindow.Main is GameWindow window)
        {
            Imm32.ImmAssociateContextEx(window.Handle, 0, enable ? Imm32.AssociateDefault : 0);
        }
    }

    public static void SetCaret(int x, int y, int height)
    {
        if (GameWindow.Main is not GameWindow window || window.RenderWidth <= 0 || window.RenderHeight <= 0)
        {
            return;
        }
        nint context = Imm32.ImmGetContext(window.Handle);
        if (context == 0)
        {
            return;
        }
        Rectangle area = window.RenderRectangle;
        double scaleX = (double)area.Width / window.RenderWidth;
        double scaleY = (double)area.Height / window.RenderHeight;
        Point caret = new() { X = area.X + (int)(x * scaleX), Y = area.Y + (int)(y * scaleY) };
        int bottom = area.Y + (int)((y + height) * scaleY);

        Imm32.CompositionForm composition = new() { Style = Imm32.StylePoint, CurrentPosition = caret };
        Imm32.ImmSetCompositionWindow(context, composition);
        Imm32.CandidateForm candidates = new()
        {
            Index = 0,
            Style = Imm32.StyleExclude,
            CurrentPosition = new Point { X = caret.X, Y = bottom },
            Area = new Rect { Left = caret.X, Top = caret.Y, Right = caret.X + 1, Bottom = bottom },
        };
        Imm32.ImmSetCandidateWindow(context, candidates);
        Imm32.ImmReleaseContext(window.Handle, context);
    }
}

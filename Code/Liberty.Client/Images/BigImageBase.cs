using Liberty.Platform.Interop;

namespace Liberty.Client.Images;

public abstract class BigImageBase
{
    public abstract void RenderRects(Rect? source, Rect destination);

    public abstract void SetAlpha(float alpha);

    public abstract void SetColor(ref Vector color);
}

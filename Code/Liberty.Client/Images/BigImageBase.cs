namespace Liberty.Client.Images;

public abstract class BigImageBase
{
    public abstract void RenderRects(global::Liberty.Platform.Interop.Rect? source, global::Liberty.Platform.Interop.Rect? destination);

    public abstract void SetAlpha(float alpha);

    public abstract void SetColor(ref Vector color);
}

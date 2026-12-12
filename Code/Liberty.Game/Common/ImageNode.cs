namespace Liberty.Game.Common;

public class ImageNode : RdlNode
{
    public override void GetElementPosition(int element, TextRenderContext context, ref int position)
    {
        position = 0;
    }

    public override bool SplitAtSize(TextRenderContext context, int size, uint flags, ref RdlNode? first, ref RdlNode? second)
    {
        second = null;
        first = null;
        return false;
    }

    public override void Update(float delta)
    {
    }

    private TextRenderContext.Image? _image;

    public ImageNode()
    {
        _image = null;
    }

    public ImageNode(TextRenderContext.Image? newImage)
    {
        _image = newImage;
    }

    protected override void Destruct()
    {
        _image = null;
    }

    public override void Execute(TextRenderContext context, bool render)
    {
        context.ExecuteImage(_image, render);
    }

    public override void GetVisualSize(TextRenderContext context, VisualSize size)
    {
        if (_image != null)
        {
            size.Width = FloatToInt(RichTextLayout.s_imageScale * _image.Width);
            size.Height = FloatToInt(RichTextLayout.s_imageScale * _image.Height);
            size.Ascent = size.Height;
            size.Descent = 0;
        }
        else
        {
            size.Width = 0;
            size.Height = 0;
            size.Ascent = 0;
            size.Descent = 0;
        }
    }

    public override void GetElementSize(ref int size)
    {
        size = _image != null ? 1 : 0;
    }

    public override RdlNode? Clone()
    {
        return new ImageNode(_image);
    }
}

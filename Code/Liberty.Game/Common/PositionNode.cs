using System.Diagnostics.CodeAnalysis;

namespace Liberty.Game.Common;

public class PositionNode : RdlNode
{
    public override void GetElementPosition(int element, TextRenderContext context, ref int position)
    {
        position = 0;
    }

    public override void GetElementSize(ref int size)
    {
        size = 0;
    }

    public override bool SplitAtSize(TextRenderContext context, int size, bool splitAnywhere, [NotNullWhen(true)] ref RdlNode? first, [NotNullWhen(true)] ref RdlNode? second)
    {
        second = null;
        first = null;
        return false;
    }

    public override void Update(float delta)
    {
    }

    public float GetPositionX()
    {
        return _x;
    }

    public float GetPositionY()
    {
        return _y;
    }

    public void SetPositionX(float x)
    {
        _x = x;
    }

    public void SetPositionY(float y)
    {
        _y = y;
    }

    public override PositionNode? ToPositionNode()
    {
        return this;
    }

    private bool _relativeX;
    private bool _relativeY;
    private float _y;
    private float _x;

    public PositionNode()
    {
        _relativeX = false;
        _relativeY = false;
        _y = 0.0f;
        _x = 0.0f;
    }

    public void SetPosition(float x, float y)
    {
        _x = x;
        _y = y;
    }

    public bool IsRelativeX()
    {
        return _relativeX;
    }

    public bool IsRelativeY()
    {
        return _relativeY;
    }

    public void SetRelativeX(bool relative)
    {
        _relativeX = relative;
    }

    public void SetRelativeY(bool relative)
    {
        _relativeY = relative;
    }

    public override void Execute(TextRenderContext context, bool render)
    {
        float x = _x;
        if (_relativeX)
        {
            x += context.GetPositionX();
        }
        float y = _y;
        if (_relativeY)
        {
            y += context.GetPositionY();
        }
        context.SetPosition(FloatToInt(x), FloatToInt(y));
    }

    public override void GetVisualSize(TextRenderContext context, VisualSize size)
    {
        size.Width = _relativeX ? FloatToInt(_x) : 0;
        size.Height = _relativeY ? FloatToInt(_y) : 0;
        size.Ascent = 0;
        size.Descent = 0;
    }

    public override RdlNode? Clone()
    {
        PositionNode node = new();
        node.SetRelativeX(_relativeX);
        node.SetRelativeY(_relativeY);
        node.SetPosition(_x, _y);
        return node;
    }
}

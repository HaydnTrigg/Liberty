namespace Liberty.Client.Common;

public class Shape : LibraryTexture
{
    public const int MaxPuffShapes = 8;

    public void SetTexture(uint id)
    {
        Set(id);
        if (Texture != 0)
        {
            SetRect(0.0f, 0.0f, 0.0f, 0.0f, -1.0f, -1.0f, -1.0f, -1.0f);
        }
    }

    public float U0;
    public float V0;
    public float U1;
    public float V1;

    public int Width;
    public int Height;

    public void SetRect(float x, float y, float width, float height, float upperLeftX, float upperLeftY, float lowerRightX, float lowerRightY)
    {
        global::Liberty.Graphics.Textures.TextureFrame image;
        uint textureWidth = 0;
        uint textureHeight = 0;
        RenderHost.Textures.GetFrame(Texture, 0, out image);
        RenderHost.Pipeline.GetTextureSize(image.Texture, out textureWidth, out textureHeight);

        if (x <= 1.0f && y <= 1.0f)
        {
            x *= textureWidth;
            y *= textureHeight;
        }

        if (width != 0.0f && height != 0.0f)
        {
            if (width <= 1.0f && height <= 1.0f)
            {
                width *= textureWidth;
                height *= textureHeight;
            }
        }
        else
        {
            width = (float)textureWidth;
            height = (float)textureHeight;
        }

        float right = x + width;
        float bottom = y + height;
        U0 = (x + 0.01f) / textureWidth;
        V0 = (y + 0.01f) / textureHeight;
        U1 = (right - 0.01f) / textureWidth;
        V1 = (bottom - 0.01f) / textureHeight;
        Width = FloatToInt(width);
        Height = FloatToInt(height);

        if (upperLeftX < 0.0f)
        {
            upperLeftX = x;
        }
        if (upperLeftY < 0.0f)
        {
            upperLeftY = y;
        }
        if (lowerRightX < 0.0f)
        {
            lowerRightX = right;
        }
        if (lowerRightY < 0.0f)
        {
            lowerRightY = bottom;
        }
    }
}

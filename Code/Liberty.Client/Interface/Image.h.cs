
namespace Liberty.Client;

public abstract partial class IImage
{
    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public abstract bool load(string? file);

    public abstract void draw();
}

public partial class Image : IImage
{
    public Image()
    {
    }

    public global::Liberty.Client.Ximage.IBigImage? image;
}

public partial class MoviePicture
{
    public global::Liberty.Client.Ximage.IBigImage2? image;
    public int width = 0;
    public int height = 0;

    protected virtual void Destruct()
    {
        image = null;
    }

    public void Delete() => Destruct();
}

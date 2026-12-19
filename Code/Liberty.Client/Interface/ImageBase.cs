namespace Liberty.Client.Interface;

public abstract class ImageBase
{
    public virtual void Delete()
    {
    }

    public abstract bool Load(string file);

    public abstract void Draw();
}

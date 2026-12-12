namespace Liberty.Client.Interface;

public abstract class ImageBase
{
    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public abstract bool Load(string? file);

    public abstract void Draw();
}

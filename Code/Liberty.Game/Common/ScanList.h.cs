
namespace Liberty.Game.Common;

public partial class ScanList
{
    public partial interface Filter
    {
        bool add_obj(IObjRW? obj);
    }

    public Watcher<IObjRW>[] list = Arrays.New(256, () => new Watcher<IObjRW>());
    public int count;
    public int room;

    protected virtual void Destruct()
    {
        for (int i = list.Length - 1; i >= 0; i--)
        {
            list[i].Delete();
        }
    }

    public void Delete() => Destruct();
}

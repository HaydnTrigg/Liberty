namespace Liberty.Game.Content;

public interface IReferenceCounted
{
    int ReferenceCount { get; set; }

    void Delete()
    {
    }

    void AddReference()
    {
        ++ReferenceCount;
    }

    void Release()
    {
        if (--ReferenceCount == 0)
        {
            Delete();
        }
    }
}

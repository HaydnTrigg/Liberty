namespace Liberty.Game.Common;

public class CensusScope : global::System.IDisposable
{
    public CensusScope(CensusWriter census, string name)
    {
        _census = census;
        census.Push(name);
    }

    protected virtual void Destruct()
    {
        _census.Pop();
    }

    public void Delete() => Destruct();

    public void Dispose() => Delete();

    private CensusWriter _census;
}

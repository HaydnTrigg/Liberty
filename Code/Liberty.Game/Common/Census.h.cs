
namespace Liberty.Game.Common;

public partial class CensusWriter
{
    private readonly System.IO.StreamWriter file;
    private bool failed;
    private string path = "";
    private readonly System.Collections.Generic.Stack<int> lengths = new();
}

public partial class CensusScope : global::System.IDisposable
{
    public CensusScope(CensusWriter census, string name)
    {
        this.census = census;
        census.push(name);
    }

    protected virtual void Destruct()
    {
        census.pop();
    }

    public void Delete() => Destruct();

    public void Dispose() => Delete();

    private CensusWriter census;
}


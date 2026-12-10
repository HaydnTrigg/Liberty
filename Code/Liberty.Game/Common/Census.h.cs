
namespace Liberty.Game.Common;

public partial class CensusWriter
{
    private CFile? file;
    private string path { get; set => field = Text.Fit(value, 1023); } = "";
    private int[] lengths = new int[32];
    private int depth;
}

public partial class CensusScope : global::System.IDisposable
{
    public CensusScope(CensusWriter census, string? format, params object?[] args)
    {
        this.census = census;
        census.push_v(format, args);
    }

    protected virtual void Destruct()
    {
        census.pop();
    }

    public void Delete() => Destruct();

    public void Dispose() => Delete();

    private CensusWriter census;
}


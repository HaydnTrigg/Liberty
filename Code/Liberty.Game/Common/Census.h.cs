
namespace Liberty.Game.Common;

public partial class CensusWriter
{
    public uint line_count()
    {
        return lines;
    }

    public uint section_line_count()
    {
        return sectionLines;
    }

    private CFile? file;
    private string path { get; set => field = Text.Fit(value, 1023); } = "";
    private int[] lengths = new int[32];
    private int depth;
    private uint lines;
    private uint sectionLines;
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


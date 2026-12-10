global using static Liberty.Game.Content.Census_h;

namespace Liberty.Game.Content;

public delegate void ContentCensusProc(CensusWriter? census);

public static partial class Census_h
{
    public const string CONTENT_CENSUS_EXPORT = "ContentCensus";
}

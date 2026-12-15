namespace Liberty.Game.Content;

[global::System.Flags]
public enum VignetteZoneTypes : uint
{
    None = 0,
    Open = 1,
    Field = 2,
    Exclusion = 4,
    All = Open | Field | Exclusion,
}

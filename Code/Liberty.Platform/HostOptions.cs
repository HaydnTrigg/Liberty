namespace Liberty.Platform;

public enum HostKind
{
    Client,

    Server,

    Tool,
}

public sealed record HostOptions(string Program, HostKind Kind);

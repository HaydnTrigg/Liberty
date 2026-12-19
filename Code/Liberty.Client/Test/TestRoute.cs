using System;
using Liberty.Video;

namespace Liberty.Client.Test;

public class TestRoute
{
    public string? Name;
    public required Action Start;

    public bool SkipsMenu;
    public Action? Update;
    public Action? Prepare;
    public Action<MoviePlayer>? Movie;
}

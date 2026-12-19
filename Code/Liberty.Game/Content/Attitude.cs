using System;

namespace Liberty.Game.Content;

[Flags]
public enum Attitude
{
    None = 0,
    Friendly = 1,
    Neutral = 2,
    Hostile = 4,
}

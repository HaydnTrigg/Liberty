using System.Collections.Immutable;
using Liberty.Game.Common;

namespace Liberty.Game.Content;

public static class StoryStates
{
    private static readonly ImmutableArray<Archetype.NameValue<StoryState>> s_names =
    [
        new() { Name = "base_0_rank", Value = StoryState.Base0Rank },
        new() { Name = "mission_01a_loaded", Value = StoryState.Mission01aLoaded },
        new() { Name = "mission_01a_accepted", Value = StoryState.Mission01aAccepted },
        new() { Name = "mission_01b_loaded", Value = StoryState.Mission01bLoaded },
        new() { Name = "mission_01b_accepted", Value = StoryState.Mission01bAccepted },
        new() { Name = "freetime_01_02", Value = StoryState.Freetime0102 },
        new() { Name = "mission_02_loaded", Value = StoryState.Mission02Loaded },
        new() { Name = "mission_02_accepted", Value = StoryState.Mission02Accepted },
        new() { Name = "freetime_02_03", Value = StoryState.Freetime0203 },
        new() { Name = "mission_03_loaded", Value = StoryState.Mission03Loaded },
        new() { Name = "mission_03_accepted", Value = StoryState.Mission03Accepted },
        new() { Name = "freetime_03_04", Value = StoryState.Freetime0304 },
        new() { Name = "mission_04_loaded", Value = StoryState.Mission04Loaded },
        new() { Name = "mission_04_accepted", Value = StoryState.Mission04Accepted },
        new() { Name = "freetime_04_05", Value = StoryState.Freetime0405 },
        new() { Name = "mission_05_loaded", Value = StoryState.Mission05Loaded },
        new() { Name = "mission_05_accepted", Value = StoryState.Mission05Accepted },
        new() { Name = "freetime_05_06", Value = StoryState.Freetime0506 },
        new() { Name = "mission_06_loaded", Value = StoryState.Mission06Loaded },
        new() { Name = "mission_06_accepted", Value = StoryState.Mission06Accepted },
        new() { Name = "freetime_06_07", Value = StoryState.Freetime0607 },
        new() { Name = "mission_07_loaded", Value = StoryState.Mission07Loaded },
        new() { Name = "mission_07_accepted", Value = StoryState.Mission07Accepted },
        new() { Name = "freetime_07_08", Value = StoryState.Freetime0708 },
        new() { Name = "mission_08_loaded", Value = StoryState.Mission08Loaded },
        new() { Name = "mission_08_accepted", Value = StoryState.Mission08Accepted },
        new() { Name = "freetime_08_09", Value = StoryState.Freetime0809 },
        new() { Name = "mission_09_loaded", Value = StoryState.Mission09Loaded },
        new() { Name = "mission_09_accepted", Value = StoryState.Mission09Accepted },
        new() { Name = "freetime_09_10", Value = StoryState.Freetime0910 },
        new() { Name = "mission_10_loaded", Value = StoryState.Mission10Loaded },
        new() { Name = "mission_10_accepted", Value = StoryState.Mission10Accepted },
        new() { Name = "freetime_10_11", Value = StoryState.Freetime1011 },
        new() { Name = "mission_11_loaded", Value = StoryState.Mission11Loaded },
        new() { Name = "mission_11_accepted", Value = StoryState.Mission11Accepted },
        new() { Name = "freetime_11_12", Value = StoryState.Freetime1112 },
        new() { Name = "mission_12_loaded", Value = StoryState.Mission12Loaded },
        new() { Name = "mission_12_accepted", Value = StoryState.Mission12Accepted },
        new() { Name = "freetime_12_13", Value = StoryState.Freetime1213 },
        new() { Name = "mission_13_loaded", Value = StoryState.Mission13Loaded },
        new() { Name = "mission_13_accepted", Value = StoryState.Mission13Accepted },
        new() { Name = "mission_end", Value = StoryState.End },
    ];

    public static bool Find(string name, ref StoryState state)
    {
        return Archetype.FindName(s_names.AsSpan(), name, ref state);
    }
}

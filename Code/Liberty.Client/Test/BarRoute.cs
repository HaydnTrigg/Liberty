using System;
using System.Collections.Generic;
using Liberty.Client.Bases;
using static Liberty.Client.Test.RouteSteps;

namespace Liberty.Client.Test;

public static class BarRoute
{
    public static readonly TestRoute Route = Route("bar", Run);
    internal const ulong SettleTime = 2000;
    internal const ulong RoomTime = 15000;
    internal const ulong ApartTime = 500;
    internal const int Change = 24;
    internal const int MinMoved = 50;
    internal const int MaxMovedShare = 20;

    private static IEnumerable<Func<bool>> Run()
    {
        if (!TestDriver.LoadSave())
        {
            yield break;
        }
        TestDriver.Report("save loaded");
        yield return TestDriver.IdleInBase;
        RoomId bar = TestDriver.FindRoom("bar");
        if (bar == RoomId.None)
        {
            yield return Fail("the save's base has no bar");
        }
        TestDriver.Report($"in the base; going to the bar 0x{bar:x8}");
        LocationController.Instance.GoToLocationLater(bar, 0.0f, true);
        yield return Until(() => InBar(bar), RoomTime, () =>
            $"the bar was not entered with its characters (room 0x{LocationController.Instance.CurrentRoom:x8}, {LocationController.Instance.GetCharacters(bar)?.Count() ?? -1} characters)");
        TestDriver.Report($"in the bar with {LocationController.Instance.GetCharacters(bar)?.Count()} characters");
        yield return Wait(SettleTime);
        int width = 0;
        int height = 0;
        if (!TestDriver.CapturePixels(out uint[] first, ref width, ref height) || !TestDriver.Capture("bar"))
        {
            yield return Fail("the bar could not be captured");
        }
        TestDriver.Report($"bar captured ({width} x {height})");
        yield return Wait(ApartTime);
        int secondWidth = 0;
        int secondHeight = 0;
        if (!TestDriver.CapturePixels(out uint[] second, ref secondWidth, ref secondHeight) || secondWidth != width || secondHeight != height)
        {
            yield return Fail("the bar's second capture failed");
        }
        int moved = Moved(first, second);
        TestDriver.Report($"{moved} pixels moved");
        if (moved < MinMoved)
        {
            yield return Fail("nothing in the bar moved (no animated characters drawn)");
        }
        if (moved > width * height / MaxMovedShare)
        {
            yield return Fail("too much of the bar moved (characters drawn with broken skins?)");
        }
        TestDriver.Finish(true, null);
    }

    private static bool InBar(RoomId bar)
    {
        MirrorDatabase<CharacterProperties>? characters = LocationController.Instance.GetCharacters(bar);
        return LocationController.Instance.CurrentRoom == bar && LocationController.Instance.IsRoomLoaded(bar) && TestDriver.IdleInBase() &&
            characters != null && characters.Count() > 0;
    }

    private static int Moved(uint[] first, uint[] second)
    {
        int moved = 0;
        for (int pixel = 0; pixel < first.Length; pixel++)
        {
            for (int shift = 0; shift < 24; shift += 8)
            {
                if (Math.Abs((int)((first[pixel] >> shift) & 0xFF) - (int)((second[pixel] >> shift) & 0xFF)) > Change)
                {
                    moved++;
                    break;
                }
            }
        }
        return moved;
    }
}

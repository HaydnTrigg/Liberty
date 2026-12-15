using System;
namespace Liberty.Game.Content;

public class MissionCreateInfo
{
    public MissionCreateInfo()
    {
        Creator = null;
        Parameters = null;
    }

    public void ReturnToCreator()
    {
        if (Creator != null)
        {
            Creator.DestroyParameters();
            ((IReferenceCounted)Creator).Release();
            Creator = null;
        }
    }

    public MissionCreator? Creator;

    public MissionCreator RequiredCreator =>
        Creator ?? throw new InvalidOperationException("The mission has no creator.");

    public Controllers.CreateParameters? Parameters;

    public string ControllerName { get; set => field = NameLimits.Cut(value ?? "", NameLimits.MissionType); } = "";

    public void CopyFrom(MissionCreateInfo other)
    {
        Creator = other.Creator;
        Parameters = other.Parameters;
        ControllerName = other.ControllerName;
    }
}

using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

public interface ICompoundControl : IThornComponent
{
    bool StartMotion(ThornMotionEvent motion);

    void StopMotion(ThornMotionEvent motion);

    void SetFloorHeight(float height);

    void Update(uint deltaTime);

    bool ConnectHardpoints(ThornConnectHardpointsEvent connect);

    void DisconnectHardpoints(ThornConnectHardpointsEvent connect);

    void GetPartTransform(ThornTargetType targetType, string? targetPart, ref Transform transform);

    void GetFloorHeight(ref float height);
}

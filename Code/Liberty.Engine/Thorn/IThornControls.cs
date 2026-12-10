using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

public interface IGeoTransformControl
{
    void SetPosition(Vector position);

    void SetOrientation(Matrix3 orientation);

    void GetPosition(ref Vector position);

    void GetOrientation(ref Matrix3 orientation);
}

public interface IScriptControl
{
    bool StartScript(uint startTime);

    void UpdateScript(int deltaTime);

    void StopScript();
}

public interface ICompoundControl
{
    bool StartMotion(ThornMotionEvent motion);

    void StopMotion(ThornMotionEvent motion);

    void SetFloorHeight(float height);

    void Update(uint deltaTime);

    bool ConnectHardpoints(ThornConnectHardpointsEvent connect);

    void DisconnectHardpoints(ThornConnectHardpointsEvent connect);

    void GetPartTransform(uint targetType, string? targetPart, ref Transform transform);

    void GetFloorHeight(ref float height);
}

public interface IIKControl
{
    bool StartIK(ThornIKEvent ik, Vector position, Matrix3 orientation);

    void StopIK(ThornIKEvent ik);

    void UpdateIK(ThornIKEvent ik, Vector position, Matrix3 orientation);
}

public interface IUserEventControl
{
    bool StartUserEvent(ThornUserEvent user);

    void StopUserEvent(ThornUserEvent user);
}

public interface ISubtitleControl
{
    void StartSubtitle(uint stringId);

    void StopSubtitle(uint stringId);
}

public interface ICameraControl
{
    void SetHFov(float fov);

    void SetVToHAspectRatio(float aspectRatio);

    void SetNearPlaneDistance(float distance);

    void SetFarPlaneDistance(float distance);

    void GetHFov(ref float fov);

    void GetVToHAspectRatio(ref float aspectRatio);

    void GetNearPlaneDistance(ref float distance);

    void GetFarPlaneDistance(ref float distance);
}

public interface ILightControl
{
    void SetColor(LightRgb color);

    void SetDirection(Vector direction);

    void SetRange(float distance);

    void SetCutoff(float angle);

    void SetOn(int on);

    void SetInfinite(int infinite);

    void GetColor(ref LightRgb color);

    void GetDirection(ref Vector direction);

    void GetRange(ref float distance);

    void GetCutoff(ref float angle);

    void GetOn(ref int on);

    void GetInfinite(ref int infinite);
}

public interface ID3DLightControl
{
    void SetOn(int on);

    void SetLight(D3DLight light);

    void SetDirection(Vector direction);

    void GetOn(ref int on);

    void GetLight(ref D3DLight light);

    void GetDirection(ref Vector direction);
}

public interface ISoundControl
{
    bool StartSound(ThornSoundEvent sound, uint time);

    void StopSound(ThornSoundEvent sound);

    void SetProperties(ThornAudioProperties props, uint propertyMask);

    void GetProperties(ref ThornAudioProperties props, uint propertyMask);
}

public interface IReverbControl
{
    void SetReverb(uint environment, float volume, float decay, float damping);

    void GetReverb(ref uint environment, ref float volume, ref float decay, ref float damping);
}

public interface IFogControl
{
    void SetFogOn(bool on);

    void SetFogColor(LightRgb color);

    void SetFogRange(float start, float end, float density);

    void SetFogMode(bool table, uint mode);

    void GetFogProperties(ref ThornFogProperties props);
}

public interface IPSysControl
{
    bool StartPSys();

    void StopPSys();

    void UpdatePSys(uint deltaTime);

    void SetSParam(float sparam);

    void GetSParam(ref float sparam);
}

public interface IMotionPath
{
    bool GetPosition(float t, ref Vector position);

    bool GetOrientation(float t, ref Quaternion orientation);

    bool GetTangent(float t, ref Vector tangent);
}

public interface IUserEventStrings
{
    void SetUserEventString(ThornEvent userEvent, string? text);
}

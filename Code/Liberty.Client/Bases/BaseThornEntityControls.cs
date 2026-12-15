using Liberty.Platform;

namespace Liberty.Client.Bases;

public class BaseThornEntityControls : global::Liberty.Engine.Thorn.ICompoundControl, global::Liberty.Engine.Thorn.ISoundControl, global::Liberty.Engine.Thorn.IIKControl, global::Liberty.Engine.Thorn.IGeoTransformControl, global::Liberty.Engine.Thorn.ICameraControl, global::Liberty.Engine.Thorn.ID3DLightControl, global::Liberty.Engine.Thorn.IParticleSystemControl, global::Liberty.Engine.Thorn.IFogControl, global::Liberty.Engine.Thorn.IReverbControl
{
    public virtual bool StartMotion(global::Liberty.Engine.Thorn.ThornMotionEvent motion)
    {
        return false;
    }

    public virtual void StopMotion(global::Liberty.Engine.Thorn.ThornMotionEvent motion)
    {
    }

    public virtual void SetFloorHeight(float height)
    {
    }

    public virtual void Update(uint deltaTime)
    {
    }

    public virtual bool ConnectHardpoints(global::Liberty.Engine.Thorn.ThornConnectHardpointsEvent connect)
    {
        return false;
    }

    public virtual void DisconnectHardpoints(global::Liberty.Engine.Thorn.ThornConnectHardpointsEvent connect)
    {
    }

    public virtual void GetPartTransform(global::Liberty.Engine.Thorn.ThornTargetType targetType, string? targetPart, ref Transform transform)
    {
    }

    public virtual void GetFloorHeight(ref float height)
    {
        height = 0;
    }

    public virtual bool StartSound(global::Liberty.Engine.Thorn.ThornSoundEvent sound, uint time)
    {
        return false;
    }

    public virtual void StopSound()
    {
    }

    public virtual void SetAttenuation(float attenuation)
    {
    }

    public virtual void SetProperties(global::Liberty.Engine.Thorn.ThornAudioProperties properties, global::Liberty.Engine.Thorn.PropertySet<global::Liberty.Engine.Thorn.AudioPropertyIndex> propertyMask)
    {
    }

    public virtual void GetProperties(ref global::Liberty.Engine.Thorn.ThornAudioProperties properties, global::Liberty.Engine.Thorn.PropertySet<global::Liberty.Engine.Thorn.AudioPropertyIndex> propertyMask)
    {
    }

    public virtual bool StartIK(global::Liberty.Engine.Thorn.ThornIKEvent ikEvent, Vector position, Matrix3 orientation)
    {
        return false;
    }

    public virtual void StopIK(global::Liberty.Engine.Thorn.ThornIKEvent ikEvent)
    {
    }

    public virtual void UpdateIK(global::Liberty.Engine.Thorn.ThornIKEvent ikEvent, Vector position, Matrix3 orientation)
    {
    }

    public virtual void SetPosition(Vector position)
    {
    }

    public virtual void SetOrientation(Matrix3 orientation)
    {
    }

    public virtual void GetPosition(ref Vector position)
    {
    }

    public virtual void GetOrientation(ref Matrix3 orientation)
    {
    }

    public virtual void SetHorizontalFov(float fov)
    {
    }

    public virtual void SetVToHAspectRatio()
    {
    }

    public virtual void SetNearPlaneDistance(float distance)
    {
    }

    public virtual void SetFarPlaneDistance(float distance)
    {
    }

    public virtual void GetHorizontalFov(ref float fov)
    {
    }

    public virtual void GetVToHAspectRatio(ref float aspectRatio)
    {
    }

    public virtual void GetNearPlaneDistance(ref float distance)
    {
    }

    public virtual void GetFarPlaneDistance(ref float distance)
    {
    }

    public virtual void SetOn(bool isOn)
    {
    }

    public virtual void SetLight(global::Liberty.Engine.Thorn.D3DLight light)
    {
    }

    public virtual void SetDirection(Vector direction)
    {
    }

    public virtual void GetOn(ref bool isOn)
    {
    }

    public virtual void GetLight(ref global::Liberty.Engine.Thorn.D3DLight light)
    {
    }

    public virtual void GetDirection(ref Vector direction)
    {
    }

    public virtual bool StartParticleSystem()
    {
        return false;
    }

    public virtual void StopParticleSystem()
    {
    }

    public virtual void UpdateParticleSystem(uint deltaTime)
    {
    }

    public virtual void SetParticleSystemParameter(float parameter)
    {
    }

    public virtual void GetParticleSystemParameter(ref float parameter)
    {
    }

    public virtual void SetFogOn(bool isOn)
    {
    }

    public virtual void GetFogOn(ref bool isOn)
    {
    }

    public virtual void SetFogColor(global::Liberty.Engine.Thorn.LightRgb color)
    {
    }

    public virtual void GetFogColor(ref global::Liberty.Engine.Thorn.LightRgb color)
    {
    }

    public virtual void SetFogRange(float start, float end, float density)
    {
    }

    public virtual void GetFogRange(ref float start, ref float end, ref float density)
    {
    }

    public virtual void SetFogMode(bool table, global::Liberty.Files.FogMode mode)
    {
    }

    public virtual void GetFogMode(ref bool table, ref global::Liberty.Files.FogMode mode)
    {
    }

    public virtual void GetFogProperties(ref global::Liberty.Engine.Thorn.ThornFogProperties properties)
    {
    }

    public virtual void SetReverb(EaxEnvironment environment, float volume, float decay, float damping)
    {
    }

    public virtual void GetReverb(ref EaxEnvironment environment, ref float volume, ref float decay, ref float damping)
    {
    }
}

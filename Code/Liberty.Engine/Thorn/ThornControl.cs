using Liberty.Engine.Mathematics;
using Liberty.Platform;

namespace Liberty.Engine.Thorn;

public abstract class ThornControl
{
    public virtual void SetPosition(Vector position)
    {
    }

    public virtual void SetOrientation(Matrix3 orientation)
    {
    }

    public virtual Vector GetPosition(Vector position) => position;

    public virtual Matrix3 GetOrientation(Matrix3 orientation) => orientation;

    public virtual bool StartMotion(ThornMotionEvent motion) => false;

    public virtual void StopMotion(ThornMotionEvent motion)
    {
    }

    public virtual void SetFloorHeight(float height)
    {
    }

    public virtual void Update(uint deltaTime)
    {
    }

    public virtual bool ConnectHardpoints(ThornConnectHardpointsEvent connect) => false;

    public virtual void DisconnectHardpoints(ThornConnectHardpointsEvent connect)
    {
    }

    public virtual Transform GetPartTransform(ThornTargetType targetType, string? targetPart, Transform transform) => transform;

    public virtual float GetFloorHeight() => 0;

    public virtual bool StartIK(ThornIKEvent ikEvent, Vector position, Matrix3 orientation) => false;

    public virtual void StopIK(ThornIKEvent ikEvent)
    {
    }

    public virtual void UpdateIK(ThornIKEvent ikEvent, Vector position, Matrix3 orientation)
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

    public virtual float GetHorizontalFov(float fov) => fov;

    public virtual float GetVToHAspectRatio(float aspectRatio) => aspectRatio;

    public virtual float GetNearPlaneDistance(float distance) => distance;

    public virtual float GetFarPlaneDistance(float distance) => distance;

    public virtual void SetOn(bool isOn)
    {
    }

    public virtual void SetLight(D3DLight light)
    {
    }

    public virtual void SetDirection(Vector direction)
    {
    }

    public virtual bool GetOn(bool isOn) => isOn;

    public virtual D3DLight GetLight(D3DLight light) => light;

    public virtual Vector GetDirection(Vector direction) => direction;

    public virtual bool StartSound(ThornSoundEvent sound, uint time) => false;

    public virtual void StopSound()
    {
    }

    public virtual void SetProperties(ThornAudioProperties properties, PropertySet<AudioPropertyIndex> propertyMask)
    {
    }

    public virtual ThornAudioProperties GetProperties(ThornAudioProperties properties, PropertySet<AudioPropertyIndex> propertyMask) => properties;

    public virtual void SetReverb(EaxEnvironment environment, float volume, float decay, float damping)
    {
    }

    public virtual ThornReverbProperties GetReverb(ThornReverbProperties reverb) => reverb;

    public virtual void SetFogOn(bool isOn)
    {
    }

    public virtual void SetFogColor(LightRgb color)
    {
    }

    public virtual void SetFogRange(float start, float end, float density)
    {
    }

    public virtual void SetFogMode(bool table, FogMode mode)
    {
    }

    public virtual ThornFogProperties GetFogProperties(ThornFogProperties properties) => properties;

    public virtual bool StartParticleSystem() => false;

    public virtual void StopParticleSystem()
    {
    }

    public virtual void UpdateParticleSystem(uint deltaTime)
    {
    }

    public virtual void SetParticleSystemParameter(float parameter)
    {
    }

    public virtual float GetParticleSystemParameter(float parameter) => parameter;

    public virtual bool StartScript(uint startTime) => false;

    public virtual void UpdateScript(int deltaTime)
    {
    }

    public virtual void StopScript()
    {
    }
}

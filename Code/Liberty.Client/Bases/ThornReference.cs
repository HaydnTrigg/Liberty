using Liberty.Engine.Scene;
using Liberty.Engine.Thorn;

namespace Liberty.Client.Bases;

public sealed class ThornReference(Csys csys, ThornScript script, ThornEntity entity, ThornComponent? target) : ThornComponent(csys, script, entity)
{
    private ThornComponent? _target = target;

    private ThornComponent? Target
    {
        get
        {
            if (_target == null && Type == ThornEntityType.Camera)
            {
                Log.Error($"Using invalid camera reference {Label}");
            }
            return _target;
        }
    }

    public override void Stop() => _target = null;

    public override EngineInstance? GetInstance() => Target?.GetInstance();

    public override void SetPosition(Vector position) => Target?.SetPosition(position);

    public override void SetOrientation(Matrix3 orientation) => Target?.SetOrientation(orientation);

    public override Vector GetPosition(Vector position) => Target?.GetPosition(position) ?? position;

    public override Matrix3 GetOrientation(Matrix3 orientation) => Target?.GetOrientation(orientation) ?? orientation;

    public override void SetHorizontalFov(float fov) => Target?.SetHorizontalFov(fov);

    public override void SetNearPlaneDistance(float distance) => Target?.SetNearPlaneDistance(distance);

    public override void SetFarPlaneDistance(float distance) => Target?.SetFarPlaneDistance(distance);

    public override float GetHorizontalFov(float fov) => Target?.GetHorizontalFov(fov) ?? fov;

    public override float GetNearPlaneDistance(float distance) => Target?.GetNearPlaneDistance(distance) ?? distance;

    public override float GetFarPlaneDistance(float distance) => Target?.GetFarPlaneDistance(distance) ?? distance;

    public override void SetOn(bool isOn) => Target?.SetOn(isOn);

    public override void SetDirection(Vector direction) => Target?.SetDirection(direction);

    public override void SetLight(D3DLight light) => Target?.SetLight(light);

    public override bool GetOn(bool isOn) => Target?.GetOn(isOn) ?? isOn;

    public override Vector GetDirection(Vector direction) => Target?.GetDirection(direction) ?? direction;

    public override D3DLight GetLight(D3DLight light) => Target?.GetLight(light) ?? light;

    public override bool StartSound(ThornSoundEvent sound, uint time) => Type == ThornEntityType.Sound;

    public override void SetAttenuation(float attenuation) => Target?.SetAttenuation(attenuation);

    public override void SetProperties(ThornAudioProperties properties, PropertySet<AudioPropertyIndex> propertyMask) => Target?.SetProperties(properties, propertyMask);

    public override ThornAudioProperties GetProperties(ThornAudioProperties properties, PropertySet<AudioPropertyIndex> propertyMask) => Target?.GetProperties(properties, propertyMask) ?? properties;
}

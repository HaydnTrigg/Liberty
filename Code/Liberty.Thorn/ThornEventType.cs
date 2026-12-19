namespace Liberty.Thorn;

public enum ThornEventType
{
    Undefined = 0,

    UserEvent,

    SetCamera,

    StartSound,

    StartLightPropertyAnimation,

    StartCameraPropertyAnimation,

    StartPathAnimation,

    StartSpatialPropertyAnimation,

    AttachEntity,

    ConnectHardpoints,

    StartMotion,

    StartIK,

    StartSubScene,

    StartParticleSystem,

    StartParticleSystemPropertyAnimation,

    StartAudioPropertyAnimation,

    StartFogPropertyAnimation,

    StartReverbPropertyAnimation,

    StartFloorHeightAnimation,

    Subtitle,

    Last,
}

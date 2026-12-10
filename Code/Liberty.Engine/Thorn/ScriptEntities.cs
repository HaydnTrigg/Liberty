using System.Collections.Generic;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

internal sealed class CompoundEntity : ScriptEntity
{
    private readonly ThornCompoundEntity data = new();

    public CompoundEntity(ThornEntity entity) : base(entity)
    {
        data.FloorHeight = 0;
        SetData(entity);
        FloorHeight = data.FloorHeight;
        SetPosition(InitialPosition);
        SetOrientation(InitialOrientation);
    }

    public override ThornEntity Data => data;

    public ThornCompoundEntity CompoundData => data;

    public ICompoundControl? CompoundControl { get; private set; }

    public IIKControl? IKControl { get; private set; }

    public ISubtitleControl? SubtitleControl { get; private set; }

    public float FloorHeight;

    public override void SetData(ThornEntity entity)
    {
        SetCommonData(entity);
        if ((HasProperties(entity, ThornEntityType.Deformable) || HasProperties(entity, ThornEntityType.Compound)) &&
            entity is ThornCompoundEntity compound)
        {
            data.FloorHeight = compound.FloorHeight;
        }
    }

    public override bool Bind(object component)
    {
        CompoundControl = Query<ICompoundControl>(component);
        IKControl = Query<IIKControl>(component);
        GeoControl = Query<IGeoTransformControl>(component);
        UserEventControl = Query<IUserEventControl>(component);
        SubtitleControl = Query<ISubtitleControl>(component);
        return FinishBind(CompoundControl != null || IKControl != null || GeoControl != null || UserEventControl != null ||
            SubtitleControl != null);
    }

    public override void Release()
    {
        GeoControl = null;
        IKControl = null;
        CompoundControl = null;
        UserEventControl = null;
        SubtitleControl = null;
        Bound = false;
    }
}

internal sealed class CameraEntity : ScriptEntity
{
    private readonly ThornCameraEntity data = new();

    public CameraEntity(ThornEntity entity) : base(entity)
    {
        data.Props.HFov = 60.0f;
        data.Props.NearPlane = 0.1f;
        data.Props.FarPlane = 100000.0f;
        data.Props.HvAspect = 4.0f / 3.0f;

        SetData(entity);
        SetProperties(data.Props);

        SetPosition(InitialPosition);
        SetOrientation(InitialOrientation);
    }

    public override ThornEntity Data => data;

    public ICameraControl? CameraControl { get; private set; }

    public ISubtitleControl? SubtitleControl { get; private set; }

    public List<CameraEntity> Links { get; } = [];

    public ThornCameraProperties Props;

    public override void SetData(ThornEntity entity)
    {
        SetCommonData(entity);
        RemoveLinks();
        if (HasProperties(entity, ThornEntityType.Camera) && entity is ThornCameraEntity camera)
        {
            data.Props = camera.Props;
        }
    }

    public override void SetPosition(in Vector position)
    {
        base.SetPosition(position);
        if (data.EntityType != ThornEntityType.Monitor)
        {
            foreach (CameraEntity link in Links)
            {
                link.SetPosition(position);
            }
        }
    }

    public override void SetOrientation(in Matrix3 orientation)
    {
        base.SetOrientation(orientation);
        if (data.EntityType != ThornEntityType.Monitor)
        {
            foreach (CameraEntity link in Links)
            {
                link.SetOrientation(orientation);
            }
        }
    }

    public void SetProperties(in ThornCameraProperties props)
    {
        Props = props;
        if (CameraControl != null)
        {
            CameraControl.SetHFov(Props.HFov);
            CameraControl.SetVToHAspectRatio(Props.HvAspect);
            CameraControl.SetNearPlaneDistance(Props.NearPlane);
            CameraControl.SetFarPlaneDistance(Props.FarPlane);
        }
        if (data.EntityType != ThornEntityType.Monitor)
        {
            foreach (CameraEntity link in Links)
            {
                link.SetProperties(Props);
            }
        }
    }

    public bool AddLink(CameraEntity entity)
    {
        if (Links.Contains(entity))
        {
            return false;
        }
        Links.Add(entity);
        return true;
    }

    public void RemoveLinks()
    {
        CameraEntity[] links = [.. Links];
        Links.Clear();
        foreach (CameraEntity link in links)
        {
            link.Links.Remove(this);
        }
    }

    public override bool Bind(object component)
    {
        GeoControl = Query<IGeoTransformControl>(component);
        CameraControl = Query<ICameraControl>(component);
        UserEventControl = Query<IUserEventControl>(component);
        SubtitleControl = Query<ISubtitleControl>(component);
        return FinishBind(GeoControl != null || CameraControl != null || UserEventControl != null || SubtitleControl != null);
    }

    public override void Release()
    {
        RemoveLinks();
        CameraControl = null;
        GeoControl = null;
        UserEventControl = null;
        SubtitleControl = null;
        Bound = false;
    }
}

internal sealed class LightEntity : ScriptEntity
{
    private readonly ThornLightEntity data = new();

    public LightEntity(ThornEntity entity) : base(entity)
    {
        ThornUtil.InitLight(ref data.Props);

        SetData(entity);
        SetProperties(data.Props);

        SetPosition(InitialPosition);
        SetOrientation(InitialOrientation);
    }

    public override ThornEntity Data => data;

    public ILightControl? LightControl { get; private set; }

    public ID3DLightControl? D3DLightControl { get; private set; }

    public ThornLightProperties Props;

    public override void SetData(ThornEntity entity)
    {
        SetCommonData(entity);
        if (HasProperties(entity, ThornEntityType.Light) && entity is ThornLightEntity light)
        {
            data.Props = light.Props;
        }
    }

    public ThornLightProperties GetProperties()
    {
        if (D3DLightControl != null)
        {
            D3DLightControl.GetLight(ref Props.D3DLight);
            D3DLightControl.GetOn(ref Props.On);
            D3DLightControl.GetDirection(ref Props.Direction);
        }
        else if (LightControl != null)
        {
            LightControl.GetColor(ref Props.Color);
            LightControl.GetDirection(ref Props.Direction);
            LightControl.GetRange(ref Props.Range);
            LightControl.GetCutoff(ref Props.Cutoff);
            LightControl.GetInfinite(ref Props.Infinite);
            LightControl.GetOn(ref Props.On);

            ThornUtil.ComputeD3DLight(Props, ref Props.D3DLight);
        }
        return Props;
    }

    public void SetProperties(in ThornLightProperties props)
    {
        Props = props;

        if (D3DLightControl != null)
        {
            D3DLightControl.SetOn(Props.On);
            D3DLightControl.SetDirection(Props.Direction);
            D3DLightControl.SetLight(Props.D3DLight);
        }

        if (LightControl != null)
        {
            LightRgb color;
            color.R = CRuntime.Truncate(Props.D3DLight.Diffuse.R * 255.0);
            color.G = CRuntime.Truncate(Props.D3DLight.Diffuse.G * 255.0);
            color.B = CRuntime.Truncate(Props.D3DLight.Diffuse.B * 255.0);

            LightControl.SetColor(color);
            LightControl.SetDirection(Props.Direction);
            LightControl.SetRange(Props.D3DLight.Range);

            if (Props.D3DLight.Type == D3DLightType.Point)
            {
                LightControl.SetCutoff(-1.0f);
            }
            else
            {
                LightControl.SetCutoff(Props.D3DLight.Phi * MathConstants.DegreesToRadians);
            }

            LightControl.SetInfinite(Props.D3DLight.Type == D3DLightType.Directional ? 1 : 0);
            LightControl.SetOn(Props.On);
        }
    }

    public override bool Bind(object component)
    {
        GeoControl = Query<IGeoTransformControl>(component);
        LightControl = Query<ILightControl>(component);
        D3DLightControl = Query<ID3DLightControl>(component);
        UserEventControl = Query<IUserEventControl>(component);
        return FinishBind(GeoControl != null || LightControl != null || D3DLightControl != null || UserEventControl != null);
    }

    public override void Release()
    {
        LightControl = null;
        D3DLightControl = null;
        GeoControl = null;
        UserEventControl = null;
        Bound = false;
    }
}

internal sealed class MarkerEntity : ScriptEntity
{
    private readonly ThornEntity data = new();

    public MarkerEntity(ThornEntity entity) : base(entity)
    {
        SetData(entity);
        SetPosition(InitialPosition);
        SetOrientation(InitialOrientation);
    }

    public override ThornEntity Data => data;

    public override void SetData(ThornEntity entity) => SetCommonData(entity);

    public override bool Bind(object component)
    {
        GeoControl = Query<IGeoTransformControl>(component);
        UserEventControl = Query<IUserEventControl>(component);
        return FinishBind(GeoControl != null || UserEventControl != null);
    }

    public override void Release()
    {
        GeoControl = null;
        UserEventControl = null;
        Bound = false;
    }
}

internal sealed class SoundEntity : ScriptEntity
{
    private readonly ThornSoundEntity data = new();

    public SoundEntity(ThornEntity entity) : base(entity)
    {
        data.Props.Attenuation = 0.0f;
        data.Props.Pan = 0.0f;
        data.Props.DMin = 1.0f;
        data.Props.DMax = 1.0e9f;
        data.Props.AIn = 360;
        data.Props.AOut = 360;
        data.Props.AtOut = 0.0f;
        data.Props.RMix = 0.0f;

        SetData(entity);
        SetProperties(data.Props);

        SetPosition(InitialPosition);
        SetOrientation(InitialOrientation);
    }

    public override ThornEntity Data => data;

    public ISoundControl? SoundControl { get; private set; }

    public ISubtitleControl? SubtitleControl { get; private set; }

    public ThornAudioProperties Props;

    public void SetProperties(in ThornAudioProperties props)
    {
        Props = props;
        SoundControl?.SetProperties(Props, 0xFFFFFFFF);
    }

    public ThornAudioProperties GetProperties()
    {
        SoundControl?.GetProperties(ref Props, 0xFFFFFFFF);
        return Props;
    }

    public override void SetData(ThornEntity entity)
    {
        SetCommonData(entity);
        if (HasProperties(entity, ThornEntityType.Sound) && entity is ThornSoundEntity sound)
        {
            data.Props = sound.Props;
        }
    }

    public override bool Bind(object component)
    {
        SoundControl = Query<ISoundControl>(component);
        GeoControl = Query<IGeoTransformControl>(component);
        UserEventControl = Query<IUserEventControl>(component);
        SubtitleControl = Query<ISubtitleControl>(component);
        return FinishBind(SoundControl != null || GeoControl != null || UserEventControl != null || SubtitleControl != null);
    }

    public override void Release()
    {
        GeoControl = null;
        SoundControl = null;
        UserEventControl = null;
        SubtitleControl = null;
        Bound = false;
    }
}

internal sealed class MotionPathEntity : ScriptEntity
{
    private readonly ThornMotionPathEntity data = new();

    public MotionPathEntity(ThornEntity entity) : base(entity)
    {
        SetData(entity);
        SetProperties(data.Props);

        SetPosition(InitialPosition);
        SetOrientation(InitialOrientation);
    }

    public override ThornEntity Data => data;

    public IMotionPath? MotionPath { get; private set; }

    public MotionPathProps Props;

    public void SetProperties(in MotionPathProps props)
    {
        Props = props;
        if (Props.Path != null)
        {
            MotionPath = Props.Path;
        }
    }

    public override void SetData(ThornEntity entity)
    {
        SetCommonData(entity);
        if (HasProperties(entity, ThornEntityType.MotionPath) && entity is ThornMotionPathEntity path)
        {
            data.Props = path.Props;
        }
    }

    public override bool Bind(object component)
    {
        GeoControl = Query<IGeoTransformControl>(component);
        MotionPath = Query<IMotionPath>(component);
        UserEventControl = Query<IUserEventControl>(component);
        return FinishBind(GeoControl != null || MotionPath != null || UserEventControl != null);
    }

    public override void Release()
    {
        MotionPath = null;
        GeoControl = null;
        UserEventControl = null;
        Bound = false;
    }
}

internal sealed class SceneEntity : ScriptEntity
{
    private readonly ThornSceneEntity data = new();

    public SceneEntity(ThornEntity entity) : base(entity)
    {
        data.Props.Up = Axis.Undefined;
        data.Props.Front = Axis.Undefined;

        SetData(entity);
        SetProperties(data.Props, true);

        SetPosition(InitialPosition);
        SetOrientation(InitialOrientation);
    }

    public override ThornEntity Data => data;

    public ThornSceneEntity SceneData => data;

    public ILightControl? LightControl { get; private set; }

    public IScriptControl? ScriptControl { get; private set; }

    public IFogControl? FogControl { get; private set; }

    public IReverbControl? ReverbControl { get; private set; }

    public ISubtitleControl? SubtitleControl { get; private set; }

    public SceneEntityProperties Props;

    public override void SetData(ThornEntity entity)
    {
        SetCommonData(entity);
        if (HasProperties(entity, ThornEntityType.Scene) && entity is ThornSceneEntity scene)
        {
            data.Props = scene.Props;
            SetProperties(data.Props, true);
        }
    }

    public LightRgb GetAmbient()
    {
        LightControl?.GetColor(ref Props.Ambient);
        return Props.Ambient;
    }

    public void SetFog(uint fogMask)
    {
        if (FogControl == null)
        {
            return;
        }
        if ((fogMask & (1u << (int)FogPropertyIndex.On)) != 0)
        {
            FogControl.SetFogOn(Props.Fog.FogOn);
        }
        if ((fogMask & ((1u << (int)FogPropertyIndex.Table) | (1u << (int)FogPropertyIndex.Mode))) != 0)
        {
            FogControl.SetFogMode(Props.Fog.FogTable, Props.Fog.FogMode);
        }
        if ((fogMask & ((1u << (int)FogPropertyIndex.Start) | (1u << (int)FogPropertyIndex.End) |
            (1u << (int)FogPropertyIndex.Density))) != 0)
        {
            FogControl.SetFogRange(Props.Fog.FogStart, Props.Fog.FogEnd, Props.Fog.FogDensity);
        }
        if ((fogMask & (1u << (int)FogPropertyIndex.Color)) != 0)
        {
            FogControl.SetFogColor(Props.Fog.FogColor);
        }
    }

    public void SetProperties(in SceneEntityProperties props, bool ambient)
    {
        Props = props;
        if (Scene != null)
        {
            Scene.Up = Props.Up;
            Scene.Front = Props.Front;
        }
        if (LightControl != null && ambient)
        {
            LightControl.SetColor(Props.Ambient);
        }
    }

    public override bool Bind(object component)
    {
        GeoControl = Query<IGeoTransformControl>(component);
        LightControl = Query<ILightControl>(component);
        UserEventControl = Query<IUserEventControl>(component);
        ScriptControl = Query<IScriptControl>(component);
        FogControl = Query<IFogControl>(component);
        ReverbControl = Query<IReverbControl>(component);
        SubtitleControl = Query<ISubtitleControl>(component);
        bool result = FinishBind(GeoControl != null || LightControl != null || UserEventControl != null || ScriptControl != null ||
            FogControl != null || ReverbControl != null || SubtitleControl != null);

        if (data.Props.Front == Axis.Undefined)
        {
            data.Props.Front = Axis.NegativeZ;
            Props.Front = Axis.NegativeZ;
        }
        if (data.Props.Up == Axis.Undefined)
        {
            data.Props.Up = Axis.Y;
            Props.Up = Axis.Y;
        }
        return result;
    }

    public override void Release()
    {
        GeoControl = null;
        LightControl = null;
        UserEventControl = null;
        ScriptControl = null;
        FogControl = null;
        SubtitleControl = null;
        Bound = false;
    }
}

internal sealed class PSysEntity : ScriptEntity
{
    private readonly ThornPSysEntity data = new();

    public PSysEntity(ThornEntity entity) : base(entity)
    {
        data.SParam = 0.0f;
        SParam = 0.0f;

        SetData(entity);

        SetPosition(InitialPosition);
        SetOrientation(InitialOrientation);
    }

    public override ThornEntity Data => data;

    public IPSysControl? PSysControl { get; private set; }

    public float SParam;

    public void SetSParam(float value)
    {
        SParam = value;
        PSysControl?.SetSParam(SParam);
    }

    public override void SetData(ThornEntity entity)
    {
        SetCommonData(entity);
        if (HasProperties(entity, ThornEntityType.PSys) && entity is ThornPSysEntity psys)
        {
            data.SParam = psys.SParam;
        }
    }

    public override bool Bind(object component)
    {
        GeoControl = Query<IGeoTransformControl>(component);
        PSysControl = Query<IPSysControl>(component);
        UserEventControl = Query<IUserEventControl>(component);
        return FinishBind(GeoControl != null || PSysControl != null || UserEventControl != null);
    }

    public override void Release()
    {
        GeoControl = null;
        PSysControl = null;
        UserEventControl = null;
        Bound = false;
    }
}

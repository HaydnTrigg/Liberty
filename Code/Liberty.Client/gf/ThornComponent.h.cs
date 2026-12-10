
namespace Liberty.Client;

public partial class Base_Thorn_Entity_Controls : global::Liberty.Engine.Thorn.ICompoundControl, global::Liberty.Engine.Thorn.ISoundControl, global::Liberty.Engine.Thorn.IIKControl, global::Liberty.Engine.Thorn.IGeoTransformControl, global::Liberty.Engine.Thorn.ICameraControl, global::Liberty.Engine.Thorn.ID3DLightControl, global::Liberty.Engine.Thorn.IPSysControl, global::Liberty.Engine.Thorn.IFogControl, global::Liberty.Engine.Thorn.IReverbControl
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

    public virtual void GetPartTransform(uint targetType, string? targetPart, ref Transform transform)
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

    public virtual void StopSound(global::Liberty.Engine.Thorn.ThornSoundEvent sound)
    {
    }

    public virtual void set_attenuation(float attenuation)
    {
    }

    public virtual void SetProperties(global::Liberty.Engine.Thorn.ThornAudioProperties props, uint propertyMask)
    {
    }

    public virtual void GetProperties(ref global::Liberty.Engine.Thorn.ThornAudioProperties props, uint propertyMask)
    {
    }

    public virtual bool StartIK(global::Liberty.Engine.Thorn.ThornIKEvent ik, Vector position, Matrix3 orientation)
    {
        return false;
    }

    public virtual void StopIK(global::Liberty.Engine.Thorn.ThornIKEvent ik)
    {
    }

    public virtual void UpdateIK(global::Liberty.Engine.Thorn.ThornIKEvent ik, Vector position, Matrix3 orientation)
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

    public virtual void SetHFov(float fov)
    {
    }

    public virtual void SetVToHAspectRatio(float aspectRatio)
    {
    }

    public virtual void SetNearPlaneDistance(float distance)
    {
    }

    public virtual void SetFarPlaneDistance(float distance)
    {
    }

    public virtual void GetHFov(ref float fov)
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

    public virtual void SetOn(int on)
    {
    }

    public virtual void SetLight(global::Liberty.Engine.Thorn.D3DLight light)
    {
    }

    public virtual void SetDirection(Vector direction)
    {
    }

    public virtual void GetOn(ref int on)
    {
    }

    public virtual void GetLight(ref global::Liberty.Engine.Thorn.D3DLight light)
    {
    }

    public virtual void GetDirection(ref Vector direction)
    {
    }

    public virtual bool StartPSys()
    {
        return false;
    }

    public virtual void StopPSys()
    {
    }

    public virtual void UpdatePSys(uint deltaTime)
    {
    }

    public virtual void SetSParam(float sparam)
    {
    }

    public virtual void GetSParam(ref float sparam)
    {
    }

    public virtual void SetFogOn(bool on)
    {
    }

    public virtual void get_fog_on(ref bool on)
    {
    }

    public virtual void SetFogColor(global::Liberty.Engine.Thorn.LightRgb color)
    {
    }

    public virtual void get_fog_color(ref global::Liberty.Engine.Thorn.LightRgb color)
    {
    }

    public virtual void SetFogRange(float start, float end, float density)
    {
    }

    public virtual void get_fog_range(ref float start, ref float end, ref float density)
    {
    }

    public virtual void SetFogMode(bool table, uint mode)
    {
    }

    public virtual void get_fog_mode(ref bool table, ref uint mode)
    {
    }

    public virtual void GetFogProperties(ref global::Liberty.Engine.Thorn.ThornFogProperties props)
    {
    }

    public virtual void SetReverb(uint environment, float volume, float decay, float damping)
    {
    }

    public virtual void GetReverb(ref uint environment, ref float volume, ref float decay, ref float damping)
    {
    }

    public int entity_index = -1;
}

public abstract partial class Thorn_Component : Base_Thorn_Entity_Controls
{
    public virtual void stop()
    {
    }

    public virtual void link(global::System.Span<Thorn_Component?> components, int count)
    {
    }

    public virtual bool get_speaker(string? name, ref uint voice, ref CharacterObject? character)
    {
        return false;
    }

    public abstract int get_instance();

    public virtual void draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
    }

    public virtual void set_scene(Thorn_Scene? scene)
    {
    }

    public virtual void set_lighting(bool lit_ambient, bool lit_dynamic, bool fog, bool running_lights)
    {
    }

    public virtual void update_sound()
    {
    }

    public virtual bool is_background()
    {
        return false;
    }

    public Csys csys = new();
    public ThornScript? script;
    public global::Liberty.Engine.Thorn.ThornEntityType type;
    public string? label;
    public bool reference;
}

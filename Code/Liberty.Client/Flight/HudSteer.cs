using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Game.Common.Ai;

namespace Liberty.Client.Flight;

public class HudSteer : IHudItem
{
    public HudSteer(IniFileReader ini)
    {
        Radius = 40.0f;
        Range = 200.0f;
        Arrow.Load("interface\\hud\\HUD_steeringarrow.3db", null, true);
        while (ini.ReadValue())
        {
            if (ini.IsValue("radius"))
                Radius = ini.GetValueFloat(0);
            else if (ini.IsValue("range"))
                Range = ini.GetValueFloat(0);
        }
    }

    public float GetLength()
    {
        float y = Hud.MouseY();
        int x = Mouse.Position.X;
        Vector center = new Vector((float)(DisplayManager.ScreenWidth / 2), (float)(DisplayManager.ScreenHeight / 2), 0.0f);
        float scaledRange = Range * DisplayManager.ScreenWidth / 800.0f;
        Vector direction = (new Vector((float)x, (float)FloatToInt(y), 0.0f) - center) / -scaledRange;
        float inner = Radius / Range;
        float length = direction.Magnitude();
        if (length > 1.0f)
            length = 1.0f;
        if (length <= inner)
            length = 0.0f;
        return length;
    }

    public virtual void Render(float delta)
    {
        bool show = true;
        Ship? ship = Ship.Cast(Space.GetPlayer());
        if (ship != null)
        {
            BehaviorManager? behavior = ship.GetBehaviorInterface();
            if (behavior != null)
                show = behavior.Port.Steerable;
            if (ship.IsUsingTradelane() || Letterbox.IsOn())
                show = false;
        }
        if (!Hud.IsMouseSteering() && Hud.IsShown())
            return;
        if (HudStatus.Instance != null && (HudStatus.Instance.TurretView || HudStatus.Instance.RearView))
            return;
        if (FrameTiming.IsGameSuspended())
            return;
        if (!show)
            return;

        float length = GetLength();
        int x = Mouse.Position.X;
        float angle = -SpaceMath.HeadingAngle((float)(x - DisplayManager.ScreenWidth / 2),
            (float)(DisplayManager.ScreenHeight / 2 - FloatToInt(Hud.MouseY())));

        WindowManager.BeginDraw();
        Arrow.SetColor(InterfaceColors.LightBlueAlpha);
        Matrix3 rotation = default;
        rotation.SetOrientation(0.0f, -angle * (180.0f / global::System.MathF.PI), 0.0f);
        for (float along = 0.15f; along < length; along += 0.15f)
        {
            Vector position = rotation * new Vector(0.0f, along * 0.265f, 0.0f);
            position.Z = -1.0f;
            Transform transform = new Transform(rotation, position);
            transform.Orientation.Scale(along * 0.5f + 0.1f);
            Arrow.SetTransform(transform);
            Arrow.UpdateInstance();
            ((ObjectHandle)Arrow).DrawInstance(WindowManager.Camera, 0);
        }
        WindowManager.EndDraw();
    }

    public float Radius;

    public float Range;
    public Object3D Arrow = new();

    public HudItemState ItemState { get; } = new();

    protected virtual void Destruct()
    {
        Arrow.Delete();
        ItemState.Delete();
    }

    public void Delete() => Destruct();
}

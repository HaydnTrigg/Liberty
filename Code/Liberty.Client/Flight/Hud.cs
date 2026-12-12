using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Game.Common.Ai;

namespace Liberty.Client.Flight;

public static class Hud
{
    public static void SetFile(string? name)
    {
        s_file = name ?? "";
    }

    public static void Load()
    {
        IniFileReader ini = new IniFileReader();
        if (ini.Open(s_file))
        {
            while (ini.ReadHeader())
            {
                if (ini.IsHeader("HUD"))
                {
                    while (ini.ReadValue())
                    {
                        if (ini.IsValue("shapes"))
                            s_shapes.Load(ini.GetValueString(), global::Liberty.Files.FileSystems.DataFolder.Files);
                        else if (ini.IsValue("static_txm"))
                            HudReceiver.StaticTexture.Load(ini.GetValueString());
                        else if (ini.IsValue("static_blend"))
                            HudReceiver.StaticBlend = FloatToInt(ini.GetValueFloat(0));
                    }
                    continue;
                }

                IHudItem? item = null;
                if (s_itemFactories.TryGetValue(ini.GetHeader() ?? "", out global::System.Func<IniFileReader, IHudItem>? factory))
                    item = factory(ini);

                if (item == null)
                {
                    GameLog.Warning($"HUD - unknown INI entry '{ini.GetHeader()}'");
                }
                else if (item.Keep())
                {
                    if (s_lastItem != null)
                        s_lastItem.Next = item;
                    else
                        s_firstItem = item;
                    s_lastItem = item;
                }
                else
                    item.Delete();
            }
        }
        else
        {
            GameLog.Warning($"hud file not found '{s_file}'");
        }

        s_hidden = false;
        s_steerTime = 0.0f;
        s_steering = false;
        s_leftButtonPressed = false;
        s_steerStartX = 0.0f;
        s_steerStartY = 0.0f;
    }

    public static void Unload()
    {
        HudReceiver.StaticTexture.Release();
        for (IHudItem? current = s_firstItem; current != null; current = current.Next)
            current.Unload();

        IHudItem? item = s_firstItem;
        while (item != null)
        {
            IHudItem? next = item.Next;
            item.Delete();
            item = next;
        }
        s_firstItem = null;
        s_lastItem = null;
        s_shapes.Unload();
    }

    public static void SetTarget(SpaceObject? @object)
    {
        for (IHudItem? item = s_firstItem; item != null; item = item.Next)
            item.SetTarget(@object);
    }

    public static void SetPane()
    {
        for (IHudItem? item = s_firstItem; item != null; item = item.Next)
            item.SetPane();
    }

    public static void Render(float delta)
    {
        RenderHost.Batcher.SetBinPriority(1, -1);
        for (IHudItem? item = s_firstItem; item != null; item = item.Next)
            item.Render(delta);
        RenderHost.Batcher.SetBinPriority(1, 1);
    }

    public static void KeyCommand()
    {
        for (IHudItem? item = s_firstItem; item != null; item = item.Next)
        {
            if (item.KeyCommand())
                return;
        }
    }

    public static void TargetObject(uint id, ushort subObject)
    {
        ShipKeyCommand command = new ShipKeyCommand();
        command.Event = UserCommand.SetTarget;
        command.Target = id;
        command.SubTarget = subObject;
        Space.HandleKeyCommand(command);
    }

    public static bool KeyEvent()
    {
        for (IHudItem? item = s_firstItem; item != null; item = item.Next)
        {
            if (item.KeyEvent())
                return true;
        }
        return false;
    }

    public static int GetObjectCount()
    {
        return HudWaypoint.Current != null && HudWaypoint.Current.GetObject() != null ? 1 : 0;
    }

    public static ClientGameObject? GetObject(int index)
    {
        if (index == 0 && HudWaypoint.Current != null)
            return HudWaypoint.Current.GetObject();
        return null;
    }

    public static global::Liberty.Engine.Cameras.ViewPane GetScreenRect(in Vector topLeft, in Vector bottomRight)
    {
        global::Liberty.Engine.Cameras.ViewPane rect = new global::Liberty.Engine.Cameras.ViewPane();
        Vector screen = default;
        if (WindowManager.Camera.PointToScreen(ref screen.X, ref screen.Y, ref screen.Z, topLeft))
        {
            rect.Left = FloatToInt(screen.X);
            rect.Top = FloatToInt(screen.Y);
        }
        if (WindowManager.Camera.PointToScreen(ref screen.X, ref screen.Y, ref screen.Z, bottomRight))
        {
            rect.Right = FloatToInt(screen.X);
            rect.Bottom = FloatToInt(screen.Y);
        }
        return rect;
    }

    public static bool IsShown()
    {
        if (NeuroNet.IsWindowOpen())
            return true;
        return !s_hidden;
    }

    public static bool IsHidden()
    {
        return !IsShown();
    }

    public static void ToggleHidden()
    {
        s_hidden = !s_hidden;
        InterfaceSound.PlayOrRestart(InterfaceSound.ToggleMouseFlight);
    }

    public static void SetButtonsShown(bool shown)
    {
        s_buttonsShown = shown;
    }

    public static bool IsMouseSteering()
    {
        return s_steerTime >= SteerDelay;
    }

    public static void UpdateMouseSteering()
    {
        Ship? ship = Ship.Cast(Space.GetPlayer());
        BehaviorManager? behavior = ship != null ? ship.GetBehaviorInterface() : null;
        bool held = false;
        if (behavior != null)
            held = !behavior.Port.Steerable;
        if (Letterbox.IsOn() || (ship != null && ship.IsUsingTradelane()))
            held = true;

        if (((Mouse.Buttons & 1) == 1 || s_hidden) && !held)
        {
            if (!s_leftButtonPressed && !s_hidden)
                return;
            if (!s_steering && WindowManager.GetMouseOver() != null)
            {
                s_steerTime = 0.0f;
                return;
            }
            if (s_steerTime == 0.0f)
            {
                s_steerStartX = (float)Mouse.Position.X;
                s_steerStartY = MouseY();
            }
            s_steerTime += (float)FrameTiming.GetDelta();
            if (s_steerTime >= SteerDelay)
            {
                float halfWidth = DisplayManager.ScreenWidth * 0.5f;
                float x = (Mouse.Position.X - halfWidth) / halfWidth;
                float halfHeight = DisplayManager.ScreenHeight * 0.5f;
                float y = (MouseY() - halfHeight) / halfHeight;
                PlayerControls.SetDirection(x, y, 0.0f);
                s_steering = true;
            }
            else
            {
                float movedX = Mouse.Position.X - s_steerStartX;
                float movedY = MouseY() - s_steerStartY;
                float distance = 800.0f / DisplayManager.ScreenWidth * SteerDistance;
                if (movedX * movedX + movedY * movedY > distance * distance)
                    s_steerTime = SteerDelay;
            }
            return;
        }

        s_steerTime = 0.0f;
        if (s_steering)
        {
            s_steering = false;
            s_leftButtonPressed = false;
            PlayerControls.SetDirection(0.0f, 0.0f, 0.0f);
            Ship? player = Ship.Cast(Space.GetPlayer());
            if (player != null)
            {
                BehaviorManager? manager = player.GetBehaviorInterface();
                if (manager != null && manager.CurrentBehavior == BehaviorTypes.DrasticEvade && HudManeuvers.Instance != null)
                    HudManeuvers.Instance.EndMouseSteering();
            }
        }
    }

    public static void WindowMessage(uint message)
    {
        if (message == WindowMessages.LeftButtonDown)
            s_leftButtonPressed = true;
    }

    public static void SetInterfaceState(InterfaceState state)
    {
        s_interfaceState = state;
    }

    public static bool HasInterfaceState(InterfaceState bits)
    {
        return (s_interfaceState & bits) != 0;
    }

    public static void SetInterfaceStateBits(InterfaceState bits, bool set)
    {
        if (set)
            s_interfaceState |= bits;
        else
            s_interfaceState &= ~bits;
        if (ClientMain.Server != null)
            ClientMain.Server.SetInterfaceState(Player.ClientId, (int)s_interfaceState);
    }

    public static void WriteCensus(CensusWriter census)
    {
        bool load = s_firstItem == null;
        if (load)
            Load();

        census.Section("client.hud");
        census.Text("hud.file", ClientCensus.DataPath(s_file));
        census.Integer("hud.static_blend", HudReceiver.StaticBlend);
        ClientCensus.WriteShapeMap(census, "hud.shape", s_shapes);
        int index = 0;
        for (IHudItem? item = s_firstItem; item != null; item = item.Next)
        {
            using CensusScope scope = new CensusScope(census, $"hud.item[{index++}]");
            census.Integer("tool_tip_id", item.ToolTipIds);
            if (item is HudButton button)
            {
                census.Text("action", button.Action);
                census.Integer("event", button.ActionEvent);
                census.Vector("object_pos", button.Base.Translation);
            }
            else if (item is HudSteer steer)
            {
                census.Real("radius", steer.Radius);
                census.Real("range", steer.Range);
            }
        }
        {
            using CensusScope scope = new CensusScope(census, "hud.item");
            census.Integer("count", index);
        }

        if (load)
            Unload();
    }

    internal static readonly global::System.Collections.Generic.Dictionary<string, global::System.Func<IniFileReader, IHudItem>> s_itemFactories = new(global::System.StringComparer.OrdinalIgnoreCase)
    {
        { "Steer", ini => new HudSteer(ini) },
        { "Button", ini => new HudButton(ini) },
        { "Receiver", ini => new HudReceiver(ini) },
        { "ContactList", ini => new HudContactList() },
        { "Core", ini => new HudCore() },
        { "CruiseProgress", ini => new HudCruiseProgress() },
        { "DamageIndicator", ini => new HudDamageIndicator() },
        { "Maneuvers", ini => new HudManeuvers(ini) },
        { "Status", ini => new HudStatus() },
        { "Target", ini => new HudTarget() },
        { "Targetable_Objects", ini => new HudTargetableObjects() },
        { "Waypoint", ini => new HudWaypoint() },
    };
    internal static IHudItem? s_firstItem;
    internal static IHudItem? s_lastItem;
    internal static string s_file = "";
    internal static ShapeMap s_shapes = new();
    internal const float SteerDelay = 0.25f;
    internal const float SteerDistance = 50.0f;
    internal static InterfaceState s_interfaceState = InterfaceState.TargetOpen | InterfaceState.StatusOpen;
    internal static bool s_hidden = false;
    internal static float s_steerTime = 0.0f;
    internal static bool s_steering = false;
    internal static bool s_leftButtonPressed = false;
    internal static float s_steerStartX = 0.0f;
    internal static float s_steerStartY = 0.0f;
    internal static bool s_buttonsShown = false;

    internal static float MouseY()
    {
        if ((!IsShown() || s_steerTime >= SteerDelay) && ClientConfig.IsOptionOn(ConfigOption.InverseMouse))
            return (float)(DisplayManager.ScreenHeight - Mouse.Position.Y);
        return (float)Mouse.Position.Y;
    }
}


namespace Liberty.Client;
using static Liberty.Client.Win3D_cpp;

public partial class Win3D
{
    public virtual void draw()
    {
        draw_Own();
    }

    public void draw_Own()
    {
        DrawList list = new();
        for (Win3D? window = child; window != null; window = window.next)
        {
            if (window.visible)
            {
                list.add(window);
            }
        }
        for (int i = 0; i < list.count; i++)
        {
            list.windows[i]!.draw();
        }
    }
}

public static partial class Globals
{
    public static bool Win3D_GetBlink()
    {
        return blinkState;
    }

    public static float Win3D_GetBlinkTime()
    {
        return blinkTime / BLINK_PERIOD;
    }

    public static void Win3D_ResetBlink()
    {
        blinkState = false;
        blinkTime = BLINK_PERIOD * 0.5f;
    }

    public static void Win3D_Init(int width, int height)
    {
        global::Liberty.Engine.Cameras.ViewPane pane = default;
        pane.X0 = 0;
        pane.X1 = width - 1;
        pane.Y0 = 0;
        pane.Y1 = height - 1;
        interfaceCamera.set_viewport(pane);
        interfaceCamera.set_clip(interfaceZNear, interfaceZFar);
        interfaceCamera.set_fovx(INTERFACE_FOVX);

        if (winEvents == null)
        {
            winEvents = new WinEvents();
        }

        Mouse_LoadCursors();
        WireControls_Startup();

        var desc = new global::Liberty.Files.FileSystems.OpenDescription("interface\\interface.generic.vms");
        global::Liberty.Files.FileSystems.FileSystem? fs = null;
        try
        {
            if (global::Liberty.Files.FileSystems.DataFolder.Files!.CreateInstance(desc, out fs) >= global::Liberty.Files.FileSystems.GenResult.Ok)
            {
                interfaceMaterials = MaterialLib_LoadFrom(fs, desc.FileName, true, -1);
            }
        }
        finally
        {
            fs?.Release();
        }
    }

    public static void Win3D_Shutdown()
    {
        focusWindow = null;
        captureWindow = null;
        RemoveClosed();

        WindowNode? node = openHead;
        while (node != null)
        {
            WindowNode? next = node.next;
            if (node.window != null)
            {
                Win3D_Close(node.window);
            }
            node = next;
        }
        RemoveClosed();
        while (openHead != null)
        {
            WindowNode? next = openHead.next;
            openHead = next;
        }
        openTail = null;

        modelCache.release();
        MaterialLib_Release(ref interfaceMaterials);
        Mouse_Shutdown();
        WireControls_Shutdown();

        winEvents?.Delete();
        winEvents = null;
    }

    public static void Win3D_SetFocus(Win3D? window)
    {
        focusWindow = window;
    }

    public static void Win3D_SetCapture(Win3D? window)
    {
        Win3D_ReleaseCapture(window);
        window!.nextCapture = captureWindow;
        captureWindow = window;
    }

    public static void Win3D_ReleaseCapture(Win3D? window)
    {
        Win3D? last = null;
        for (Win3D? node = captureWindow; node != null; node = node.nextCapture)
        {
            if (node == window)
            {
                if (last != null)
                {
                    last.nextCapture = window.nextCapture;
                }
                else
                {
                    captureWindow = window.nextCapture;
                }
                window.nextCapture = null;
                return;
            }
            last = node;
        }
    }

    public static Win3D? Win3D_GetCapture()
    {
        return captureWindow;
    }

    public static Win3D? Win3D_FindByType(string? type)
    {
        for (WindowNode? node = openHead; node != null; node = node.next)
        {
            Win3D? window = node.window;
            if (window != null && window.type != null && string.Equals(window.type, type, global::System.StringComparison.OrdinalIgnoreCase))
            {
                return window;
            }
        }
        return null;
    }

    public static Win3D? Win3D_Find(string? name)
    {
        for (WindowNode? node = openHead; node != null; node = node.next)
        {
            if (node.window != null && string.Equals(node.window.name, name, global::System.StringComparison.OrdinalIgnoreCase))
            {
                return node.window;
            }
        }
        return null;
    }

    public static global::Liberty.Engine.Cameras.IRenderCamera? Win3D_GetCamera()
    {
        return interfaceCamera;
    }

    public static Vector Win3D_GetMousePosition()
    {
        return mousePosition;
    }

    public static Win3D? Win3D_GetMouseOver()
    {
        return mouseOverWindow;
    }

    public static Win3D? Win3D_CreateWindow(string? name, string? type, Win3D? parent, object? param)
    {
        if (type == null || !windowFactories.TryGetValue(type, out global::System.Func<Win3D>? factory))
        {
            return null;
        }

        Win3D window = factory();
        window.type = type;
        if (!window.setup(parent, param))
        {
            window.Delete();
            return null;
        }
        window.name = name!;
        return window;
    }

    public static void Win3D_Open(Win3D? window)
    {
        AppendNode(window);
    }

    public static void Win3D_Close(Win3D? window)
    {
        if (window!.closed)
        {
            return;
        }
        window.closed = true;

        if (focusWindow == window)
        {
            focusWindow = null;
        }
        if (captureWindow == window)
        {
            captureWindow = null;
        }
        if (mouseOverWindow == window)
        {
            mouseOverWindow = null;
        }

        WindowNode? node = FindNode(window);
        if (node == null)
        {
            return;
        }

        Win3D_SetParent(window, null);
        node.window = null;
        node.nextClosed = closedHead;
        closedHead = node;
    }

    public static void Win3D_Resize(int width, int height)
    {
        global::Liberty.Engine.Cameras.ViewPane pane = default;
        pane.X0 = 0;
        pane.Y0 = 0;
        pane.X1 = width - 1;
        pane.Y1 = height - 1;
        interfaceCamera.set_pane(pane);
    }

    public static void Win3D_SetParent(Win3D? window, Win3D? parent)
    {
        if (window != null && window.parent != parent)
        {
            if (window.parent != null)
            {
                window.parent.unlink(window);
            }
            window.parent = parent;
            if (parent != null)
            {
                parent.link(window);
            }
        }
    }

    public static void Win3D_Broadcast(int command, WinControl? sender, int value)
    {
        for (WindowNode? node = openHead; node != null; node = node.next)
        {
            if (node.window != null && node.window.handle_command(command, sender, value))
            {
                return;
            }
        }
    }

    public static void Win3D_Update(double dt)
    {
        blinkTime += (float)dt;
        while (blinkTime > BLINK_PERIOD)
        {
            blinkTime -= BLINK_PERIOD;
            blinkState = !blinkState;
        }

        ToolTip_Update(dt);
        Rollover_Update(dt);

        Win3D? window = null;
        if (Mouse_IsEnabled())
        {
            window = FindMouseWindow();
        }
        if (mouseOverWindow != window)
        {
            if (mouseOverWindow != null)
            {
                mouseOverWindow.on_mouse_leave(mousePosition);
            }
            mouseOverWindow = window;
            if (window != null)
            {
                window.on_mouse_enter(mousePosition);
                window.on_mouse_over(mousePosition);
            }
        }

        if (win3DModalCount != 0)
        {
            for (WindowNode? node = openHead; node != null; node = node.next)
            {
                if (node.window == null)
                {
                    continue;
                }
                WinControl? control = node.window.as_control();
                if (control != null && control.hasCapture)
                {
                    if (node.window.active)
                    {
                        node.window.update();
                    }
                    else
                    {
                        node.window.update_disabled();
                    }
                    RemoveClosed();
                    return;
                }
            }
        }

        for (WindowNode? node = openHead; node != null; node = node.next)
        {
            Win3D? top = node.window;
            if (top != null && top.parent == null)
            {
                if (top.active)
                {
                    top.update();
                }
                else
                {
                    top.update_disabled();
                }
            }
        }
        RemoveClosed();
    }

    public static void Win3D_Draw()
    {
        Win3D_BeginDraw();
        WireControls_Begin();
        ButtonControl_Load();

        DrawList list = new();
        for (WindowNode? node = openHead; node != null; node = node.next)
        {
            Win3D? window = node.window;
            if (window != null && window.parent == null && window.visible)
            {
                list.add(window);
            }
        }
        for (uint layer = 0; layer < WINDOW_LAYERS; layer++)
        {
            for (int i = 0; i < list.count; i++)
            {
                if (list.windows[i]!.layer == layer)
                {
                    list.windows[i]!.draw();
                }
            }
        }

        ButtonControl_Flush();
        WireControls_Flush();
        Font_Flush();
        Mouse_Update();
        Win3D_EndDraw();
    }

    public static void Win3D_BeginDraw()
    {
        glDisable(GL_LIGHTING);
        glDisable(GL_TEXTURE_2D);
        glDisable(GL_CULL_FACE);
        glDisable(GL_DEPTH_TEST);
        glDisable(GL_FOG);
        glViewportCamera(interfaceCamera);
        glCamera(interfaceCamera);
        RenderHost.Batcher.SetBinPriority(1, -1);
        EngineLight.disable_all();
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Ambient, 0xFFFFFFFF);
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.DitherEnable, 0u);
    }

    public static void Win3D_EndDraw()
    {
        RenderHost.Batcher.SetBinPriority(1, 1);
    }

    public static bool Win3D_HasCapture()
    {
        for (WindowNode? node = openHead; node != null; node = node.next)
        {
            if (node.window == null)
            {
                continue;
            }
            WinControl? control = node.window.as_control();
            if (control != null && control.hasCapture)
            {
                return true;
            }
        }
        return false;
    }

    public static void Win3D_DrawChildren(Win3D? window)
    {
        window!.draw_Own();
    }
}

internal static partial class Win3D_cpp
{
    internal const float BLINK_PERIOD = 0.3f;
    internal const float INTERFACE_FOVX = 27.216f;
    internal const uint WINDOW_LAYERS = 8;

    public partial class WindowNode
    {
        internal WindowNode? prev;
        internal WindowNode? next;
        public Win3D? window;
        internal WindowNode? nextClosed;
    }

    internal static readonly global::System.Collections.Generic.Dictionary<string, global::System.Func<Win3D>> windowFactories = new(global::System.StringComparer.Ordinal)
    {
        { "ButtonControl", () => new ButtonControl() },
        { "ToggleButtonControl", () => new ToggleButtonControl() },
        { "RichTextButtonControl", () => new RichTextButtonControl() },
        { "CargoBarControl", () => new CargoBarControl() },
        { "RichTextWin", () => new RichTextWin() },
        { "RichTextEditWin", () => new RichTextEditWin() },
        { "ScrollControl", () => new ScrollControl() },
        { ServerFilter_cpp.DIALOG_TYPE, () => new ServerFilter_cpp.ServerFilterDialog() },
        { "ShipViewControl", () => new ShipViewControl() },
        { "StaticControl", () => new StaticControl() },
        { "TextControl", () => new TextControl() },
        { "EditControl", () => new EditControl() },
        { "UIFastTable", () => new UIFastTable() },
        { "UIScrollTable", () => new UIScrollTable() },
        { "UIScroll", () => new UIScroll() },
        { "UICycle", () => new UICycle() },
        { "UIStaticText", () => new UIStaticText() },
        { "UITextMsgButton", () => new UITextMsgButton() },
        { "UITextEdit", () => new UITextEdit() },
        { "UIListBox", () => new UIListBox() },
        { "UIWinObject", () => new UIWinObject() },
        { "UIWinDeform", () => new UIWinDeform() },
        { "UIRichTextWin", () => new UIRichTextWin() },
        { "UIShipViewControl", () => new UIShipViewControl() },
        { "WinControl", () => new WinControl() },
        { "WireStaticControl", () => new WireStaticControl() },
        { "WireButtonControl", () => new WireButtonControl() },
        { "RichTextWireButtonControl", () => new RichTextWireButtonControl() },
        { "NavBar", () => new NavBar_cpp.NavBar() },
        { "NN_ArrivalText", () => new NN_ArrivalText() },
        { "NN_MainButton", () => new NN_MainButton() },
        { "ChatTextInputDisplay", () => new NN_Chat_cpp.ChatTextInputDisplay() },
        { "NN_GroupControl", () => new NN_Chat_cpp.NN_GroupControl() },
        { "MsgWin", () => new NN_Chat_cpp.MsgWin() },
        { "ChatControl", () => new NN_Chat_cpp.ChatControl() },
        { "NN_CommodityByBase", () => new NN_CommodityByBase() },
        { "NN_Exit", () => new NN_Exit() },
        { "NN_NetworkOperation", () => new NN_GeneralDialogs_cpp.NN_NetworkOperation() },
        { "BlockingDialog", () => new NN_GeneralDialogs_cpp.BlockingDialog() },
        { "NN_Error", () => new NN_GeneralDialogs_cpp.NN_Error() },
        { "NN_Prompt", () => new NN_GeneralDialogs_cpp.NN_Prompt() },
        { "NN_Help", () => new NN_Help() },
        { "NN_Inventory", () => new NN_Inventory() },
        { "NN_Dealer", () => new NN_Dealer() },
        { "NN_LoadSave", () => new NN_LoadSave() },
        { "NN_Confirm", () => new NN_Confirm() },
        { "NeuroNetMissionMessage", () => new NN_MissionMessage_cpp.NeuroNetMissionMessage() },
        { "NN_MissionVendor", () => new NN_MissionVendor() },
        { "NeuroNetNavMap", () => new NeuroNetNavMap() },
        { "NN_News", () => new NN_NewsVendor_cpp.NN_News() },
        { "NN_OfferDialog", () => new NN_OfferDialog() },
        { "NN_Pause", () => new NN_Pause() },
        { "NN_PlayerInfo", () => new NN_PlayerInfo() },
        { "NN_Preferences", () => new NN_Preferences() },
        { "NN_Repair", () => new NN_Repair_cpp.NN_Repair() },
        { "Rollover", () => new Rollover() },
        { "NN_Scanner", () => new NN_Scanner() },
        { "NN_ShipTrader", () => new NN_ShipTrader_cpp.NN_ShipTrader() },
        { "NeuroNetStoryStar", () => new NeuroNetStoryStar() },
        { "MissionObjectiveWindow", () => new MissionObjectiveWindow() },
        { "MissionLogMoveToNNWindow", () => new MissionLogMoveToNNWindow() },
        { "MissionLogMoveFromNNWindow", () => new MissionLogMoveFromNNWindow() },
        { "ToolTip", () => new ToolTip() },
        { "NN_Trade", () => new NN_Trade() },
    };

    internal static WindowNode? openHead;
    internal static WindowNode? openTail;
    internal static WindowNode? closedHead;
    internal static Win3D? mouseOverWindow;
    internal static Win3D? focusWindow;
    internal static Win3D? captureWindow;
    internal static bool blinkState = false;
    internal static float blinkTime = 0.0f;
    internal static Vector mousePosition = new(0.0f, 0.0f, -1.0f);
    internal static MaterialLibEntry? interfaceMaterials;

    internal static WindowNode? FindNode(Win3D? window)
    {
        for (WindowNode? node = openHead; node != null; node = node.next)
        {
            if (node.window == window)
            {
                return node;
            }
        }
        return null;
    }

    internal static void AppendNode(Win3D? window)
    {
        WindowNode node = new() { prev = openTail, next = null, window = window, nextClosed = null };
        if (openTail != null)
        {
            openTail.next = node;
        }
        else
        {
            openHead = node;
        }
        openTail = node;
    }

    internal static void RemoveClosed()
    {
        WindowNode? node = closedHead;
        closedHead = null;
        while (node != null)
        {
            WindowNode? nextClosed = node.nextClosed;
            if (node.prev != null)
            {
                node.prev.next = node.next;
            }
            else
            {
                openHead = node.next;
            }
            if (node.next != null)
            {
                node.next.prev = node.prev;
            }
            else
            {
                openTail = node.prev;
            }
            node = nextClosed;
        }
    }

    internal static void UpdateMousePosition()
    {
        Vector point = interfaceCamera.screen_to_view((float)MousePosition.X, (float)MousePosition.Y);
        Vector direction = interfaceCamera.transform.Orientation * point;
        direction.Normalize();
        mousePosition = direction;
    }

    internal static bool IsShown(Win3D? window)
    {
        for (Win3D? w = window; w != null; w = w.parent)
        {
            if (!w.visible)
            {
                return false;
            }
        }
        return true;
    }

    internal static int GetOrder(Win3D? window)
    {
        int order = window!.get_pick_order();
        if (order == 0)
        {
            for (Win3D? w = window; w != null; w = w.parent)
            {
                order++;
            }
        }
        return order;
    }

    internal static Win3D? FindWindowA(in Vector mouse)
    {
        Win3D? found = null;
        int foundOrder = -1;
        for (WindowNode? node = openHead; node != null; node = node.next)
        {
            Win3D? window = node.window;
            if (window == null || !window.active || !window.visible || !window.pickable)
            {
                continue;
            }
            if (!IsShown(window))
            {
                continue;
            }

            int order = GetOrder(window);
            if (order > foundOrder ||
                (order == foundOrder && found != null && window.transform.Translation.Z > found.transform.Translation.Z))
            {
                if (window.hit_test(mouse))
                {
                    found = window;
                    foundOrder = order;
                }
            }
        }
        return found;
    }

    internal static Win3D? FindWindowA(Win3D? owner, in Vector mouse)
    {
        Win3D? found = null;
        int foundOrder = -1;
        for (WindowNode? node = openHead; node != null; node = node.next)
        {
            Win3D? window = node.window;
            if (window == null || !window.active || !window.visible || !window.pickable)
            {
                continue;
            }
            if (!window.is_descendant_of(owner) && window != owner)
            {
                continue;
            }

            int order = GetOrder(window);
            if (order > foundOrder)
            {
                if (!IsShown(window))
                {
                    continue;
                }
                if (window.hit_test(mouse))
                {
                    found = window;
                    foundOrder = order;
                }
            }
            else if (order == foundOrder && found != null && window.transform.Translation.Z > found.transform.Translation.Z)
            {
                if (window.hit_test(mouse))
                {
                    found = window;
                    foundOrder = order;
                }
            }
        }
        return found;
    }

    internal static Win3D? FindMouseWindow()
    {
        if (captureWindow == null)
        {
            return FindWindowA(mousePosition);
        }

        Win3D? window = FindWindowA(captureWindow, mousePosition);
        if (window == null)
        {
            window = captureWindow;
        }
        return window;
    }

    internal static void SetMouseOver(Win3D? window)
    {
        if (mouseOverWindow != window)
        {
            if (mouseOverWindow != null)
            {
                mouseOverWindow.on_mouse_leave(mousePosition);
            }
            mouseOverWindow = window;
            if (window != null)
            {
                window.on_mouse_enter(mousePosition);
            }
        }
        if (window != null)
        {
            window.on_mouse_over(mousePosition);
        }
    }

    internal static bool KeyEvent(KeyMapState? state)
    {
        WinKey key = new();
        key.down = state!.down;
        key.up = !state.down;

        if (focusWindow != null)
        {
            return focusWindow.on_key(state.key, key);
        }

        for (WindowNode? node = openHead; node != null; node = node.next)
        {
            if (node.window != null && node.window.on_key(state.key, key))
            {
                return true;
            }
        }
        return false;
    }

    public partial class DrawList
    {
        public const int MAX_WINDOWS = 1024;

        public void add(Win3D? window)
        {
            uint order = window!.zOrder;
            if (order == 0)
            {
                window.draw();
                return;
            }
            if (count >= MAX_WINDOWS)
            {
                return;
            }

            if (count != 0 && order <= windows[count - 1]!.zOrder)
            {
                int i = 0;
                for (; i < count; i++)
                {
                    Win3D? other = windows[i];
                    if (order < other!.zOrder)
                    {
                        break;
                    }
                    if (order == other.zOrder && window.transform.Translation.Z < other.transform.Translation.Z)
                    {
                        break;
                    }
                }
                if (count > i)
                {
                    global::System.Array.Copy(windows, i, windows, i + 1, count - i);
                }
                windows[i] = window;
            }
            else
            {
                windows[count] = window;
            }
            count++;
        }

        public int count = 0;
        public Win3D?[] windows = new Win3D?[1024];
    }

    public partial class WinEvents : Event.Handler
    {
        private static readonly int[] ctor_events =
        {
            USER_MOVE, USER_WHEEL, USER_BUTTON0, USER_BUTTON1, USER_BUTTON2, USER_BUTTON3, USER_BUTTON4,
            USER_BUTTON5, USER_BUTTON6, USER_BUTTON7, USER_KEY, USER_CHAR
        };

        public WinEvents()
        {
            foreach (int @event in ctor_events)
            {
                ((Event.Handler)this).add(@event);
            }
        }

        protected virtual void Destruct()
        {
            ((Event.Handler)this).remove_all();
            Event.Handler.Destruct(this);
        }

        public void Delete() => Destruct();

        public virtual bool handle(int @event)
        {
            switch (@event)
            {
                case USER_BUTTON0:
                case USER_BUTTON1:
                case USER_BUTTON2:
                case USER_BUTTON3:
                case USER_BUTTON4:
                case USER_BUTTON5:
                case USER_BUTTON6:
                case USER_BUTTON7:
                    return button(@event);

                case USER_MOVE:
                    return move();

                case USER_WHEEL:
                    return wheel();

                case USER_KEY:
                    return KeyEvent(KeyMap_GetState());

                case USER_CHAR:
                    return character();
            }
            return false;
        }

        public bool button(int @event)
        {
            WinEvent e = new();
            e.key = KEY_BUTTON0 - (@event - USER_BUTTON0);
            if (KeyMap_GetState()!.down)
            {
                e.type = KeyMap_GetState()!.dblclick ? WINEVENT_DOUBLE_CLICKED : WINEVENT_PRESSED;
            }
            else
            {
                e.type = WINEVENT_RELEASED;
            }

            bool handled = false;
            Win3D? window = captureWindow;
            while (window != null && !handled)
            {
                Win3D? next = window.nextCapture;
                Win3D? target = FindWindowA(window, mousePosition);
                if (target != null)
                {
                    handled = target.on_mouse_button(e);
                }
                if (!handled && target != window)
                {
                    handled = window.on_mouse_button(e);
                }
                window = next;
            }
            if (!handled)
            {
                Win3D? target = FindWindowA(mousePosition);
                if (target != null)
                {
                    handled = target.on_mouse_button(e);
                }
            }
            return handled;
        }

        public bool move()
        {
            UpdateMousePosition();
            Win3D? window = FindMouseWindow();
            SetMouseOver(window);
            return window != null;
        }

        public bool wheel()
        {
            if (captureWindow != null)
            {
                return captureWindow.on_mouse_wheel();
            }

            Win3D? window = FindWindowA(mousePosition);
            if (window != null)
            {
                return window.on_mouse_wheel();
            }
            return false;
        }

        public bool character()
        {
            if (focusWindow != null)
            {
                return focusWindow.on_char();
            }

            for (WindowNode? node = openHead; node != null; node = node.next)
            {
                if (node.window != null && node.window.on_char())
                {
                    return true;
                }
            }
            return false;
        }
    }

    internal static WinEvents? winEvents;
}

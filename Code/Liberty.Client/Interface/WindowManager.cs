using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Interface;

public static class WindowManager
{
    public static void Draw()
    {
        BeginDraw();
        WireControls.Begin();
        ButtonIcons.Load();

        DrawList list = new();
        for (WindowNode? node = s_openHead; node != null; node = node._next)
        {
            Window3D? window = node.Window;
            if (window != null && window.Parent == null && window.Visible)
            {
                list.Add(window);
            }
        }
        for (uint layer = 0; layer < WindowLayers; layer++)
        {
            for (int windowIndex = 0; windowIndex < list.Count; windowIndex++)
            {
                if (list.Windows[windowIndex]!.Layer == layer)
                {
                    list.Windows[windowIndex]!.Draw();
                }
            }
        }

        ButtonIcons.Flush();
        WireControls.Flush();
        Font.Flush();
        Mouse.Update();
        EndDraw();
    }

    public static void BeginDraw()
    {
        OpenGl.Disable(OpenGl.Lighting);
        OpenGl.Disable(OpenGl.Texture2D);
        OpenGl.Disable(OpenGl.CullFace);
        OpenGl.Disable(OpenGl.DepthTest);
        OpenGl.Disable(OpenGl.Fog);
        OpenGl.SetViewportToCamera(Camera);
        OpenGl.SetCamera(Camera);
        RenderHost.Batcher.SetBinPriority(1, -1);
        EngineLight.DisableAll();
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Ambient, 0xFFFFFFFF);
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.DitherEnable, 0u);
    }

    public static void EndDraw()
    {
        RenderHost.Batcher.SetBinPriority(1, 1);
    }

    public static bool HasCapture()
    {
        for (WindowNode? node = s_openHead; node != null; node = node._next)
        {
            if (node.Window == null)
            {
                continue;
            }
            WindowControl? control = node.Window.AsControl();
            if (control != null && control.HasCapture)
            {
                return true;
            }
        }
        return false;
    }

    public static void DrawChildren(Window3D? window)
    {
        window!.DrawOwn();
    }

    public static bool GetBlink()
    {
        return s_blinkState;
    }

    public static float GetBlinkTime()
    {
        return s_blinkTime / BlinkPeriod;
    }

    public static void ResetBlink()
    {
        s_blinkState = false;
        s_blinkTime = BlinkPeriod * 0.5f;
    }

    public static void Initialize(int width, int height)
    {
        global::Liberty.Engine.Cameras.ViewPane pane = default;
        pane.Left = 0;
        pane.Right = width - 1;
        pane.Top = 0;
        pane.Bottom = height - 1;
        Camera.SetViewport(pane);
        Camera.SetClip(CameraDistances.InterfaceZNear, CameraDistances.InterfaceZFar);
        Camera.SetFovX(InterfaceFovX);

        if (s_windowEvents == null)
        {
            s_windowEvents = new WindowEvents();
        }

        Mouse.LoadCursors();
        WireControls.Startup();

        var description = new global::Liberty.Files.FileSystems.OpenDescription("interface\\interface.generic.vms");
        global::Liberty.Files.FileSystems.FileSystem? fileSystem = null;
        try
        {
            if (global::Liberty.Files.FileSystems.DataFolder.Files!.CreateInstance(description, out fileSystem) >= global::Liberty.Files.FileSystems.GeneralResult.Ok)
            {
                s_interfaceMaterials = ModelLibraryRegister.LoadFrom(fileSystem, description.FileName, true, -1);
            }
        }
        finally
        {
            fileSystem?.Release();
        }
    }

    public static void Shutdown()
    {
        s_focusWindow = null;
        s_captureWindow = null;
        RemoveClosed();

        WindowNode? node = s_openHead;
        while (node != null)
        {
            WindowNode? next = node._next;
            if (node.Window != null)
            {
                Close(node.Window);
            }
            node = next;
        }
        RemoveClosed();
        while (s_openHead != null)
        {
            WindowNode? next = s_openHead._next;
            s_openHead = next;
        }
        s_openTail = null;

        ModelCache.Instance.Release();
        ModelLibraryRegister.Release(ref s_interfaceMaterials);
        Mouse.Shutdown();
        WireControls.Shutdown();

        s_windowEvents?.Delete();
        s_windowEvents = null;
    }

    public static void SetFocus(Window3D? window)
    {
        s_focusWindow = window;
    }

    public static void SetCapture(Window3D? window)
    {
        ReleaseCapture(window);
        window!.NextCapture = s_captureWindow;
        s_captureWindow = window;
    }

    public static void ReleaseCapture(Window3D? window)
    {
        Window3D? last = null;
        for (Window3D? node = s_captureWindow; node != null; node = node.NextCapture)
        {
            if (node == window)
            {
                if (last != null)
                {
                    last.NextCapture = window.NextCapture;
                }
                else
                {
                    s_captureWindow = window.NextCapture;
                }
                window.NextCapture = null;
                return;
            }
            last = node;
        }
    }

    public static Window3D? GetCapture()
    {
        return s_captureWindow;
    }

    public static Window3D? FindByType(string? type)
    {
        for (WindowNode? node = s_openHead; node != null; node = node._next)
        {
            Window3D? window = node.Window;
            if (window != null && window.Type != null && string.Equals(window.Type, type, global::System.StringComparison.OrdinalIgnoreCase))
            {
                return window;
            }
        }
        return null;
    }

    public static Window3D? Find(string? name)
    {
        for (WindowNode? node = s_openHead; node != null; node = node._next)
        {
            if (node.Window != null && string.Equals(node.Window.Name, name, global::System.StringComparison.OrdinalIgnoreCase))
            {
                return node.Window;
            }
        }
        return null;
    }

    public static global::Liberty.Engine.Cameras.IRenderCamera? GetCamera()
    {
        return Camera;
    }

    public static Vector GetMousePosition()
    {
        return s_mousePosition;
    }

    public static Window3D? GetMouseOver()
    {
        return s_mouseOverWindow;
    }

    public static Window3D? CreateWindow(string? name, string? type, Window3D? parent, object? setupData)
    {
        if (type == null || !s_windowFactories.TryGetValue(type, out global::System.Func<Window3D>? factory))
        {
            return null;
        }

        Window3D window = factory();
        window.Type = type;
        if (!window.Setup(parent, setupData))
        {
            window.Delete();
            return null;
        }
        window.Name = name!;
        return window;
    }

    public static void Open(Window3D? window)
    {
        AppendNode(window);
    }

    public static void Close(Window3D? window)
    {
        if (window!.IsClosed)
        {
            return;
        }
        window.IsClosed = true;

        if (s_focusWindow == window)
        {
            s_focusWindow = null;
        }
        if (s_captureWindow == window)
        {
            s_captureWindow = null;
        }
        if (s_mouseOverWindow == window)
        {
            s_mouseOverWindow = null;
        }

        WindowNode? node = FindNode(window);
        if (node == null)
        {
            return;
        }

        SetParent(window, null);
        node.Window = null;
        node._nextClosed = s_closedHead;
        s_closedHead = node;
    }

    public static void Resize(int width, int height)
    {
        global::Liberty.Engine.Cameras.ViewPane pane = default;
        pane.Left = 0;
        pane.Top = 0;
        pane.Right = width - 1;
        pane.Bottom = height - 1;
        Camera.SetPane(pane);
    }

    public static void SetParent(Window3D? window, Window3D? parent)
    {
        if (window != null && window.Parent != parent)
        {
            if (window.Parent != null)
            {
                window.Parent.Unlink(window);
            }
            window.Parent = parent;
            if (parent != null)
            {
                parent.Link(window);
            }
        }
    }

    public static void Broadcast(int command, WindowControl? sender, int value)
    {
        for (WindowNode? node = s_openHead; node != null; node = node._next)
        {
            if (node.Window != null && node.Window.HandleCommand(command, sender, value))
            {
                return;
            }
        }
    }

    public static void Update(double deltaTime)
    {
        s_blinkTime += (float)deltaTime;
        while (s_blinkTime > BlinkPeriod)
        {
            s_blinkTime -= BlinkPeriod;
            s_blinkState = !s_blinkState;
        }

        ToolTip.Update(deltaTime);
        Rollover.Update(deltaTime);

        Window3D? window = null;
        if (Mouse.IsEnabled())
        {
            window = FindMouseWindow();
        }
        if (s_mouseOverWindow != window)
        {
            if (s_mouseOverWindow != null)
            {
                s_mouseOverWindow.OnMouseLeave(s_mousePosition);
            }
            s_mouseOverWindow = window;
            if (window != null)
            {
                window.OnMouseEnter(s_mousePosition);
                window.OnMouseOver(s_mousePosition);
            }
        }

        if (ModalCount != 0)
        {
            for (WindowNode? node = s_openHead; node != null; node = node._next)
            {
                if (node.Window == null)
                {
                    continue;
                }
                WindowControl? control = node.Window.AsControl();
                if (control != null && control.HasCapture)
                {
                    if (node.Window.Active)
                    {
                        node.Window.Update();
                    }
                    else
                    {
                        node.Window.UpdateDisabled();
                    }
                    RemoveClosed();
                    return;
                }
            }
        }

        for (WindowNode? node = s_openHead; node != null; node = node._next)
        {
            Window3D? top = node.Window;
            if (top != null && top.Parent == null)
            {
                if (top.Active)
                {
                    top.Update();
                }
                else
                {
                    top.UpdateDisabled();
                }
            }
        }
        RemoveClosed();
    }

    public static int ModalCount = 0;

    public static void Destroy(Window3D? window)
    {
        if (window != null)
        {
            Window3D? child = window.Child;
            while (child != null)
            {
                Window3D? next = child.Next;
                Destroy(child);
                child = next;
            }
            window.OnClose();
            window.Delete();
        }
    }

    public static bool NeuroNetDialogOpen = false;

    public static EngineCamera Camera = new();

    internal static Window3D? FindWindow(in Vector mouse)
    {
        Window3D? found = null;
        int foundOrder = -1;
        for (WindowNode? node = s_openHead; node != null; node = node._next)
        {
            Window3D? window = node.Window;
            if (window == null || !window.Active || !window.Visible || !window.Pickable)
            {
                continue;
            }
            if (!IsShown(window))
            {
                continue;
            }

            int order = GetOrder(window);
            if (order > foundOrder ||
                (order == foundOrder && found != null && window.Transform.Translation.Z > found.Transform.Translation.Z))
            {
                if (window.HitTest(mouse))
                {
                    found = window;
                    foundOrder = order;
                }
            }
        }
        return found;
    }

    internal static Window3D? FindWindow(Window3D? owner, in Vector mouse)
    {
        Window3D? found = null;
        int foundOrder = -1;
        for (WindowNode? node = s_openHead; node != null; node = node._next)
        {
            Window3D? window = node.Window;
            if (window == null || !window.Active || !window.Visible || !window.Pickable)
            {
                continue;
            }
            if (!window.IsDescendantOf(owner) && window != owner)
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
                if (window.HitTest(mouse))
                {
                    found = window;
                    foundOrder = order;
                }
            }
            else if (order == foundOrder && found != null && window.Transform.Translation.Z > found.Transform.Translation.Z)
            {
                if (window.HitTest(mouse))
                {
                    found = window;
                    foundOrder = order;
                }
            }
        }
        return found;
    }

    internal const float BlinkPeriod = 0.3f;

    internal const float InterfaceFovX = 27.216f;

    internal const uint WindowLayers = 8;

    public class WindowNode
    {
        internal WindowNode? _previous;

        internal WindowNode? _next;

        public Window3D? Window;

        internal WindowNode? _nextClosed;
    }

    internal static readonly global::System.Collections.Generic.Dictionary<string, global::System.Func<Window3D>> s_windowFactories = new(global::System.StringComparer.Ordinal)
    {
        { "ButtonControl", () => new ButtonControl() },
        { "ToggleButtonControl", () => new ToggleButtonControl() },
        { "RichTextButtonControl", () => new RichTextButtonControl() },
        { "CargoBarControl", () => new CargoBarControl() },
        { "RichTextWin", () => new RichTextWindow() },
        { "RichTextEditWin", () => new RichTextEditWindow() },
        { "ScrollControl", () => new ScrollControl() },
        { ServerFilter.DialogType, () => new ServerFilter.ServerFilterDialog() },
        { "ShipViewControl", () => new ShipViewControl() },
        { "StaticControl", () => new StaticControl() },
        { "TextControl", () => new TextControl() },
        { "EditControl", () => new EditControl() },
        { "UIFastTable", () => new UIFastTable() },
        { "UIScrollTable", () => new UIScrollTable() },
        { "UIScroll", () => new UIScroll() },
        { "UICycle", () => new UICycle() },
        { "UIStaticText", () => new UIStaticText() },
        { "UITextMsgButton", () => new UITextMessageButton() },
        { "UITextEdit", () => new UITextEdit() },
        { "UIListBox", () => new UIListBox() },
        { "UIWinObject", () => new UIWindowObject() },
        { "UIWinDeform", () => new UIWindowDeform() },
        { "UIRichTextWin", () => new UIRichTextWindow() },
        { "UIShipViewControl", () => new UIShipViewControl() },
        { "WinControl", () => new WindowControl() },
        { "WireStaticControl", () => new WireStaticControl() },
        { "WireButtonControl", () => new WireButtonControl() },
        { "RichTextWireButtonControl", () => new RichTextWireButtonControl() },
        { "NavBar", () => new NavBar() },
        { "NN_ArrivalText", () => new NeuroNetArrivalText() },
        { "NN_MainButton", () => new NeuroNetMainButton() },
        { "ChatTextInputDisplay", () => new ChatTextInputDisplay() },
        { "NN_GroupControl", () => new NeuroNetGroupControl() },
        { "MsgWin", () => new MessageWindow() },
        { "ChatControl", () => new ChatControl() },
        { "NN_CommodityByBase", () => new NeuroNetCommodityByBase() },
        { "NN_Exit", () => new NeuroNetExit() },
        { "NN_NetworkOperation", () => new NeuroNetNetworkOperation() },
        { "BlockingDialog", () => new BlockingDialog() },
        { "NN_Error", () => new NeuroNetError() },
        { "NN_Prompt", () => new NeuroNetPrompt() },
        { "NN_Help", () => new NeuroNetHelp() },
        { "NN_Inventory", () => new NeuroNetInventory() },
        { "NN_Dealer", () => new NeuroNetDealer() },
        { "NN_LoadSave", () => new NeuroNetLoadSave() },
        { "NN_Confirm", () => new NeuroNetConfirm() },
        { "NeuroNetMissionMessage", () => new NeuroNetMissionMessage() },
        { "NN_MissionVendor", () => new NeuroNetMissionVendor() },
        { "NeuroNetNavMap", () => new NeuroNetNavMap() },
        { "NN_News", () => new NeuroNetNews() },
        { "NN_OfferDialog", () => new NeuroNetOfferDialog() },
        { "NN_Pause", () => new NeuroNetPause() },
        { "NN_PlayerInfo", () => new NeuroNetPlayerInfo() },
        { "NN_Preferences", () => new NeuroNetPreferences() },
        { "NN_Repair", () => new NeuroNetRepair() },
        { "Rollover", () => new Rollover() },
        { "NN_Scanner", () => new NeuroNetScanner() },
        { "NN_ShipTrader", () => new NeuroNetShipTrader() },
        { "NeuroNetStoryStar", () => new NeuroNetStoryStar() },
        { "MissionObjectiveWindow", () => new MissionObjectiveWindow() },
        { "MissionLogMoveToNNWindow", () => new MissionLogMoveToNeuroNetWindow() },
        { "MissionLogMoveFromNNWindow", () => new MissionLogMoveFromNeuroNetWindow() },
        { "ToolTip", () => new ToolTip() },
        { "NN_Trade", () => new NeuroNetTrade() },
    };

    internal static WindowNode? s_openHead;

    internal static WindowNode? s_openTail;

    internal static WindowNode? s_closedHead;

    internal static Window3D? s_mouseOverWindow;

    internal static Window3D? s_focusWindow;

    internal static Window3D? s_captureWindow;

    internal static bool s_blinkState = false;

    internal static float s_blinkTime = 0.0f;

    internal static Vector s_mousePosition = new(0.0f, 0.0f, -1.0f);

    internal static ModelLibraries? s_interfaceMaterials;

    internal static WindowNode? FindNode(Window3D? window)
    {
        for (WindowNode? node = s_openHead; node != null; node = node._next)
        {
            if (node.Window == window)
            {
                return node;
            }
        }
        return null;
    }

    internal static void AppendNode(Window3D? window)
    {
        WindowNode node = new() { _previous = s_openTail, _next = null, Window = window, _nextClosed = null };
        if (s_openTail != null)
        {
            s_openTail._next = node;
        }
        else
        {
            s_openHead = node;
        }
        s_openTail = node;
    }

    internal static void RemoveClosed()
    {
        WindowNode? node = s_closedHead;
        s_closedHead = null;
        while (node != null)
        {
            WindowNode? nextClosed = node._nextClosed;
            if (node._previous != null)
            {
                node._previous._next = node._next;
            }
            else
            {
                s_openHead = node._next;
            }
            if (node._next != null)
            {
                node._next._previous = node._previous;
            }
            else
            {
                s_openTail = node._previous;
            }
            node = nextClosed;
        }
    }

    internal static void UpdateMousePosition()
    {
        Vector point = Camera.ScreenToView((float)Mouse.Position.X, (float)Mouse.Position.Y);
        Vector direction = Camera.Transform.Orientation * point;
        direction.Normalize();
        s_mousePosition = direction;
    }

    internal static bool IsShown(Window3D? window)
    {
        for (Window3D? current = window; current != null; current = current.Parent)
        {
            if (!current.Visible)
            {
                return false;
            }
        }
        return true;
    }

    internal static int GetOrder(Window3D? window)
    {
        int order = window!.GetPickOrder();
        if (order == 0)
        {
            for (Window3D? current = window; current != null; current = current.Parent)
            {
                order++;
            }
        }
        return order;
    }

    internal static Window3D? FindMouseWindow()
    {
        if (s_captureWindow == null)
        {
            return FindWindow(s_mousePosition);
        }

        Window3D? window = FindWindow(s_captureWindow, s_mousePosition);
        if (window == null)
        {
            window = s_captureWindow;
        }
        return window;
    }

    internal static void SetMouseOver(Window3D? window)
    {
        if (s_mouseOverWindow != window)
        {
            if (s_mouseOverWindow != null)
            {
                s_mouseOverWindow.OnMouseLeave(s_mousePosition);
            }
            s_mouseOverWindow = window;
            if (window != null)
            {
                window.OnMouseEnter(s_mousePosition);
            }
        }
        if (window != null)
        {
            window.OnMouseOver(s_mousePosition);
        }
    }

    internal static bool KeyEvent(KeyMapState? state)
    {
        WindowKey key = new();
        key.Down = state!.Down;
        key.Released = !state.Down;

        if (s_focusWindow != null)
        {
            return s_focusWindow.OnKey(state.Key, key);
        }

        for (WindowNode? node = s_openHead; node != null; node = node._next)
        {
            if (node.Window != null && node.Window.OnKey(state.Key, key))
            {
                return true;
            }
        }
        return false;
    }

    public class DrawList
    {
        public const int MaxWindows = 1024;

        public void Add(Window3D? window)
        {
            uint order = window!.ZOrder;
            if (order == 0)
            {
                window.Draw();
                return;
            }
            if (Count >= MaxWindows)
            {
                return;
            }

            if (Count != 0 && order <= Windows[Count - 1]!.ZOrder)
            {
                int insertIndex = 0;
                for (; insertIndex < Count; insertIndex++)
                {
                    Window3D? other = Windows[insertIndex];
                    if (order < other!.ZOrder)
                    {
                        break;
                    }
                    if (order == other.ZOrder && window.Transform.Translation.Z < other.Transform.Translation.Z)
                    {
                        break;
                    }
                }
                if (Count > insertIndex)
                {
                    global::System.Array.Copy(Windows, insertIndex, Windows, insertIndex + 1, Count - insertIndex);
                }
                Windows[insertIndex] = window;
            }
            else
            {
                Windows[Count] = window;
            }
            Count++;
        }

        public int Count = 0;

        public Window3D?[] Windows = new Window3D?[1024];
    }

    public class WindowEvents : Event.IHandler
    {
        private static readonly int[] s_handledEvents =
        {
            UserCommand.Move, UserCommand.Wheel, UserCommand.Button0, UserCommand.Button1, UserCommand.Button2, UserCommand.Button3, UserCommand.Button4,
            UserCommand.Button5, UserCommand.Button6, UserCommand.Button7, UserCommand.Key, UserCommand.Character
        };

        public WindowEvents()
        {
            foreach (int @event in s_handledEvents)
            {
                ((Event.IHandler)this).Add(@event);
            }
        }

        protected virtual void Destruct()
        {
            ((Event.IHandler)this).RemoveAll();
            Event.IHandler.Destruct(this);
        }

        public void Delete() => Destruct();

        public virtual bool Handle(int @event)
        {
            switch (@event)
            {
                case UserCommand.Button0:
                case UserCommand.Button1:
                case UserCommand.Button2:
                case UserCommand.Button3:
                case UserCommand.Button4:
                case UserCommand.Button5:
                case UserCommand.Button6:
                case UserCommand.Button7:
                    return Button(@event);

                case UserCommand.Move:
                    return Move();

                case UserCommand.Wheel:
                    return Wheel();

                case UserCommand.Key:
                    return KeyEvent(KeyMap.GetState());

                case UserCommand.Character:
                    return Character();
            }
            return false;
        }

        public bool Button(int @event)
        {
            WindowEvent buttonEvent = new();
            buttonEvent.Key = KeyMap.KeyButton0 - (@event - UserCommand.Button0);
            if (KeyMap.GetState()!.Down)
            {
                buttonEvent.Type = KeyMap.GetState()!.DoubleClick ? WindowEvent.DoubleClicked : WindowEvent.Pressed;
            }
            else
            {
                buttonEvent.Type = WindowEvent.Released;
            }

            bool handled = false;
            Window3D? window = s_captureWindow;
            while (window != null && !handled)
            {
                Window3D? next = window.NextCapture;
                Window3D? target = FindWindow(window, s_mousePosition);
                if (target != null)
                {
                    handled = target.OnMouseButton(buttonEvent);
                }
                if (!handled && target != window)
                {
                    handled = window.OnMouseButton(buttonEvent);
                }
                window = next;
            }
            if (!handled)
            {
                Window3D? target = FindWindow(s_mousePosition);
                if (target != null)
                {
                    handled = target.OnMouseButton(buttonEvent);
                }
            }
            return handled;
        }

        public bool Move()
        {
            UpdateMousePosition();
            Window3D? window = FindMouseWindow();
            SetMouseOver(window);
            return window != null;
        }

        public bool Wheel()
        {
            if (s_captureWindow != null)
            {
                return s_captureWindow.OnMouseWheel();
            }

            Window3D? window = FindWindow(s_mousePosition);
            if (window != null)
            {
                return window.OnMouseWheel();
            }
            return false;
        }

        public bool Character()
        {
            if (s_focusWindow != null)
            {
                return s_focusWindow.OnCharacter();
            }

            for (WindowNode? node = s_openHead; node != null; node = node._next)
            {
                if (node.Window != null && node.Window.OnCharacter())
                {
                    return true;
                }
            }
            return false;
        }
    }

    internal static WindowEvents? s_windowEvents;
}

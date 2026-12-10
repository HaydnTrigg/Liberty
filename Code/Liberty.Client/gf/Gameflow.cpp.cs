
namespace Liberty.Client;
using static Liberty.Client.Gameflow_cpp;

public static partial class Globals
{
    public static IEnvironment? Gameflow_Get()
    {
        return gf;
    }
}

internal static partial class Gameflow_cpp
{
    public partial class GF : IEnvironment
    {
        public override bool mouse_wheel(uint window, uint wParam, uint lParam)
        {
            return true;
        }

        public override void unknown18(uint unknown)
        {
        }

        public override int get_type()
        {
            return 1;
        }

        public override void unknown28()
        {
        }

        public bool enter_pending = false;
        public bool entered = false;
        public bool skip_arrival = false;
    }

    internal static GF gf = new();

    public partial class GF
    {
        public override bool key_message(uint window, uint message, uint wParam, uint lParam)
        {
            if (Chat_IsInputOpen())
            {
                return true;
            }

            switch (message)
            {
                case WM_KEYDOWN:
                case WM_SYSKEYDOWN:
                    SupportHandler_KeyDown(window, wParam, lParam);
                    break;
                case WM_KEYUP:
                case WM_SYSKEYUP:
                    SupportHandler_KeyUp(window, wParam, lParam);
                    break;
            }
            return true;
        }

        public override bool unknown04(uint window, uint message, uint wParam)
        {
            return SupportHandler_Unknown04(window, message, wParam);
        }

        public override bool mouse_move(uint window, uint wParam, uint lParam)
        {
            MousePoint point = new();
            point.set(lParam);
            SupportHandler_MouseMove(point);
            return true;
        }

        public override bool mouse_button(uint window, uint message, uint wParam, uint lParam)
        {
            MousePoint point = new();
            point.set(lParam);
            return SupportHandler_MouseButton(message, point);
        }

        public override void mouse_leave()
        {
            SupportHandler_MouseLeave();
        }

        public override void init()
        {
            Support_Startup(mainWindow);
            enter_pending = false;
            entered = false;
        }

        public override void shutdown()
        {
            Support_Shutdown();
        }

        public override bool enter(bool skip)
        {
            enter_pending = true;
            entered = false;
            skip_arrival = skip;
            return true;
        }

        public override void leave()
        {
            Support_LeaveBase();
            NeuroNet_Destroy();
            enter_pending = false;
        }

        public override int update(float dt)
        {
            if (enter_pending)
            {
                enter_pending = false;
                RefreshLoadingProgress();
                NeuroNet_Create(true);
                RefreshLoadingProgress();

                uint @base = Player_GetBase();
                uint location = Player_GetLocation();
                if (!SinglePlayer() && location != 0)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR),
                        "%s(%d) : *** ERROR: Invalid non-empty location %d in multiplayer\n", "Lancer/gf/Gameflow.cpp", 157, location);
                    location = 0;
                }

                if (!IsNullID(@base))
                {
                    Support_EnterBase(@base, location, skip_arrival);
                }
                RefreshLoadingProgress();
                entered = true;

                if (!SinglePlayer() && !Main_IsReturningToIntro())
                {
                    Chat_ShowMessageWindow(true);
                }
                RefreshLoadingProgress();
            }

            if (!Main_IsReturningToIntro() && entered)
            {
                return Support_Frame();
            }

            Intro_ClearScreen(new RGBA(0, 0, 0, 255));
            if (RenderMgr_BeginScene())
            {
                if (!Main_IsReturningToIntro())
                {
                    Win3D_Draw();
                }
                RenderMgr_EndScene();
                RenderMgr_SwapBuffers();
            }

            LoadingScreen_Start();
            return 0;
        }

        public override void refresh_view(uint width, uint height)
        {
            Support_RefreshView((int)width, (int)height);
        }
    }
}

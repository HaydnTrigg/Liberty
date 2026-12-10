
namespace Liberty.Client;
using static Liberty.Client.MissionBriefing_cpp;

public static partial class Globals
{
    public static IEnvironment? MissionBriefing_Get()
    {
        return briefing;
    }

    public static bool MissionBriefing_IsOpeningMap()
    {
        return briefing.opening_map;
    }

    public static void MissionBriefing_SetDone()
    {
        briefing.done = true;
    }

    public static void MissionBriefing_SetBase(uint b)
    {
        briefing.@base = b;
    }
}

internal static partial class MissionBriefing_cpp
{
    public partial class MissionBriefing : IEnvironment
    {
        public override bool key_message(uint window, uint message, uint wParam, uint lParam)
        {
            return true;
        }

        public override bool unknown04(uint window, uint message, uint wParam)
        {
            return true;
        }

        public override bool mouse_move(uint window, uint wParam, uint lParam)
        {
            return true;
        }

        public override bool mouse_button(uint window, uint message, uint wParam, uint lParam)
        {
            return true;
        }

        public override bool mouse_wheel(uint window, uint wParam, uint lParam)
        {
            return true;
        }

        public override void mouse_leave()
        {
        }

        public override void unknown18(uint unknown)
        {
        }

        public override int get_type()
        {
            return 3;
        }

        public override void unknown28()
        {
        }

        public override void refresh_view(uint width, uint height)
        {
        }

        public bool map_pending = false;
        public StaticControl? parent_window;
        public bool opening_map = false;
        public bool done = false;
        public uint @base = 0;
        public bool inactive = false;
    }

    internal static MissionBriefing briefing = new();

    public partial class MissionBriefing
    {
        public override void init()
        {
            map_pending = true;
            opening_map = false;
            done = false;
            @base = 0;
            inactive = true;
            parent_window = (StaticControl?)
                Win3D_CreateWindow("BriefingParentWindow", "StaticControl", null, 0);
            if (parent_window != null)
            {
                parent_window.init("Interface\\NeuroNet\\Inventory\\repairblackbox.3db", new Vector(0.0f, 0.0f, 0.0f), null,
                    new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, false, false, true, 0, 0, false,
                    new Vector(0.0f, 0.0f, 0.0f));
                parent_window.move_to(new Vector(-0.62f, 0.3f, -1.25f));
                parent_window.hide();
            }
        }

        public override void shutdown()
        {
            if (parent_window != null)
            {
                Win3D_Destroy(parent_window);
                parent_window = null;
            }
        }

        public override bool enter(bool skip_arrival)
        {
            inactive = false;
            return true;
        }

        public void close()
        {
            inactive = true;
            done = false;
            map_pending = true;
            parent_window!.hide();
            Player_SetBase(0);
            NeuroNet_Destroy();
            StoryStar_ClearObjectives();
        }

        public override void leave()
        {
            if (!map_pending && parent_window != null)
            {
                close();
                Win3D? map = parent_window.child;
                if (map != null)
                {
                    map.handle_command(WIN_COMMAND_HIDE, 0, 0);
                }
            }
        }

        public void draw(float dt)
        {
            Sound_Update(null, dt);
            if (RenderMgr_BeginScene())
            {
                Intro_ClearScreen(new RGBA(0, 0, 0, 255));
                Win3D_Draw();
                RenderMgr_EndScene();
                RenderMgr_SwapBuffers();
            }
        }

        public override int update(float dt)
        {
            if (dt == 0.0f || done)
            {
                draw(dt);
                if (done && InterfaceSound_IsPlaying())
                {
                    return 0;
                }
            }

            if (inactive)
            {
                return 0;
            }

            if (map_pending)
            {
                if (parent_window == null || Player_GetObjectiveCount() == 0 || missionObjectives.empty())
                {
                    StoryStar_ClearObjectives();
                    return 2;
                }
                uint strid = missionObjectives.begin().Value.second.text.strid;
                if (strid == 2 || strid == 1)
                {
                    StoryStar_ClearObjectives();
                    return 2;
                }

                map_pending = false;
                NeuroNet_Create(false);
                parent_window.show();
                Player_SetBase(@base);
                opening_map = true;
                Win3D? map = Win3D_CreateWindow("NeuroNetNavMap", "NeuroNetNavMap", parent_window, 0);
                if (map == null)
                {
                    opening_map = false;
                    close();
                    return 2;
                }
                map.handle_command(WIN_COMMAND_SHOW, 0, 0);
                map.show();
                opening_map = false;
                Mouse_SetCursor("arrow", false);
                Mouse_SetEnabled(true);
                Universe.ISystem? system = Universe.get_system(Player_GetSystem());
                if (system != null)
                {
                    uint music = system.get_music();
                    Sound_PlayMusic(new ID_String { id = music }, true, -1.0f);
                }
            }

            draw(dt);
            if (done)
            {
                close();
                return 2;
            }

            LoadingScreen_Start();
            Mouse_SetEnabled(true);
            return 0;
        }
    }
}

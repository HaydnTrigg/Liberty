
namespace Liberty.Client;
using static Liberty.Client.Support_cpp;

public partial class MousePoint
{
    public void set(long lparam)
    {
        x = (ushort)((ulong)lparam & 0xffff);
        y = (ushort)(((ulong)lparam >> 16) & 0xffff);
    }
}

public static partial class Globals
{
    public static void Support_Startup(nint window)
    {
        locationController.startup();
        CharacterInfo_LoadScriptPaths();
        CharacterInfo_LoadDefaultScripts();
    }

    public static void Support_Shutdown()
    {
        CharacterInfo_Shutdown();
        locationController.shutdown();
        SupportObject.clear_all();
        archetypeCache.release();
        Hotspot.report_leaks();
    }

    public static bool Support_EnterBase(uint @base, uint location, bool skip_arrival)
    {
        LoadingScreen_Show();
        locationController.reset();
        locationController.changing_location = true;
        scriptDuration = 0;
        Player_SetBase(@base);
        Player_SetLocation(location);
        MissionBriefing_SetBase(@base);
        LightsCamera_LoadBulbTextures();
        SoundArch_LoadClasses(BASE_SOUND_CLASSES);
        RefreshLoadingProgress();
        Sound_SetViewMode(BASE_VIEW_MODE);
        RefreshLoadingProgress();
        FadeToBlack_SetAlpha(1.0f);
        FadeToBlack_Fade(0.0f, (float)(1.0 / fadeTime));
        RefreshLoadingProgress();
        SupportHandler_Init();
        Mouse_SetCursor("arrow", false);
        RefreshLoadingProgress();
        scriptSequences.init();
        timeRemainder = 0.0f;
        RefreshLoadingProgress();
        scriptLaunch = false;
        shipLaunch = false;
        exitRequested = false;
        RoomShips.set_landing(!skip_arrival);
        locationController.base_entered = true;
        RefreshLoadingProgress();

        if (location == 0)
        {
            locationController.enter_base_at_start(@base);
        }
        else
        {
            locationController.enter_base(@base);
            locationController.play_room_sounds(location);
            locationController.go_to_location(location);
        }
        RefreshLoadingProgress();

        RoomObject? room = locationController.get_current_room();
        if ((room == null || !room.character_selected) && !skip_arrival)
        {
            if (room != null && !room.has_landing_script())
            {
                scriptDuration = 0;
            }
            ArrivalText_Show(scriptDuration * 0.001f);
        }
        RefreshLoadingProgress();

        minFrameRateCap = RtcSlider.get_fps_cap();
        return true;
    }

    public static void Support_EndInSpaceflight()
    {
        FadeToBlack_SetAlpha(1.0f);
        scriptLaunch = true;
    }

    public static void Support_LeaveBase()
    {
        minFrameRateCap = RtcSlider.get_default_fps_cap();
        locationController.leave_current_base();
        scriptSequences.shutdown();
        ObjectDeformable_ReleaseSharedModel();
        CharacterInfo_ResetScripts();
        Sound_Shutdown();
        SoundArch_ReleaseClasses(BASE_SOUND_CLASSES);
        LightsCamera_ReleaseBulbTextures();
        archetypeCache.release();
        Player_SetBase(0);
        Player_SetLocation(0);
    }

    public static void Support_FreezeTime()
    {
        stopFrame = (uint)(Timing_GetFrameCount() + 2);
    }

    public static void Support_LaunchShip()
    {
        shipLaunch = true;
    }

    public static int Support_Frame()
    {
        double dt = Timing_GetDelta();
        if ((uint)Timing_GetFrameCount() <= stopFrame)
        {
            dt = 0.0;
        }

        if (!Timing_IsGameSuspended())
        {
            Support_Update(dt);
            MaterialLib_Update((float)dt);
        }
        else
        {
            SupportHandler_MouseLeave();
        }

        if (RenderMgr_BeginScene())
        {
            glViewportCamera(null, "Lancer/supt/Support.cpp", 227);
            glClearColor(0.0f, 0.0f, 0.0f, 1.0f);
            glClear(GL_COLOR_BUFFER_BIT | GL_DEPTH_BUFFER_BIT);
            locationController.draw_current_room();
            glClear(GL_DEPTH_BUFFER_BIT);
            glDepthFunc(global::Liberty.Graphics.D3D8Values.CompareLessEqual);
            Win3D_Draw();
            if (!Timing_IsSuspended())
            {
                FadeToBlack_Draw(LocationController_GetCamera());
            }
            RenderMgr_EndScene();
            RenderMgr_SwapBuffers();
        }
        LoadingScreen_Start();
        Sound_SetViewMode(BASE_VIEW_MODE);
        Sound_Update(LocationController_GetCamera(), (float)dt);

        int result = 0;
        if (scriptLaunch)
        {
            result = SUPPORT_SPACEFLIGHT;
        }
        else if (exitRequested)
        {
            result = SUPPORT_EXIT;
        }
        if (shipLaunch)
        {
            shipLaunch = false;
            result = SUPPORT_LAUNCH;
        }
        return result;
    }

    public static void Support_RefreshView(int width, int height)
    {
        BaseCamera? camera = LocationController_GetCamera();
        if (camera != null)
        {
            Letterbox_Refresh();
            Letterbox_Update(camera, 0.0f);
        }
    }
}

internal static partial class Support_cpp
{
    internal const int BASE_SOUND_CLASSES = 2;
    internal const int BASE_VIEW_MODE = 3;
    internal static bool scriptLaunch = false;
    internal static bool shipLaunch = false;
    internal static bool exitRequested = false;
    internal static float timeRemainder = 0.0f;
    internal static uint stopFrame = 0;

    internal static void Support_Update(double dt)
    {
        float time = (float)(timeRemainder + dt);
        double ms = global::System.Math.Floor(time * 1000.0);
        timeRemainder = (float)(time - ms * 0.001);
        scriptSequences.update(DoubleToInt(ms));

        float seconds = (float)dt;
        locationController.update(seconds);

        StdList<SupportObject?> objects = SupportObject.all()!;
        for (var it = objects.begin(); it != objects.end(); ++it)
        {
            SupportObject? @object = it.Value;
            if (!@object!.skip_update)
            {
                @object.update(dt);
            }
        }

        Letterbox_Update(LocationController_GetCamera(), seconds);
        FadeToBlack_Update(seconds);
        SupportHandler_Update(seconds);

        if (Letterbox_GetTarget() == 0.0 && Letterbox_GetAmount() == 0.0 && FadeToBlack_GetTarget() == 0.0 &&
            FadeToBlack_GetAlpha() == 0.0)
        {
            RoomObject? room = LocationController_GetRoom();
            if (room != null && !room.is_camera_moving() && !Mouse_IsEnabled())
            {
                Mouse_SetEnabled(true);
            }
        }
    }
}

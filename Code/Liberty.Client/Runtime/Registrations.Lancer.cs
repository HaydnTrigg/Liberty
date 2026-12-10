
namespace Liberty.Client;

public static partial class Registrations
{
    public static void RunLancer()
    {
        Lancer_Interface_ButtonControl_43();
        Lancer_Interface_ButtonControl_44();
        Lancer_Interface_ButtonControl_45();
        Lancer_Interface_CargoBarControl_26();
        Lancer_Interface_RichDisplay_52();
        Lancer_Interface_RichDisplay_53();
        Lancer_Interface_ScrollControl_31();
        Lancer_Interface_ServerFilter_181();
        Lancer_Interface_ShipViewControl_110();
        Lancer_Interface_StaticControl_32();
        Lancer_Interface_TextControl_85();
        Lancer_Interface_TextControl_86();
        Lancer_Interface_UIFastTable_900();
        Lancer_Interface_UIFastTable_901();
        Lancer_Interface_UIScroll_29();
        Lancer_Interface_UIScroll_30();
        Lancer_Interface_UITable_145();
        Lancer_Interface_UIWin_35();
        Lancer_Interface_UIWin_36();
        Lancer_Interface_UIWin_37();
        Lancer_Interface_UIWin_38();
        Lancer_Interface_UIWin_39();
        Lancer_Interface_UIWin_40();
        Lancer_Interface_UIWin_41();
        Lancer_Interface_UIWin_42();
        Lancer_Interface_WinControl_36();
        Lancer_Interface_WireControls_44();
        Lancer_Interface_WireControls_45();
        Lancer_Interface_WireControls_46();
        Lancer_PerfOptions_493();
        Lancer_PerfOptions_494();
        Lancer_PerfOptions_495();
        Lancer_PerfOptions_496();
        Lancer_PerfOptions_497();
        Lancer_PerfOptions_498();
        Lancer_PerfOptions_499();
        Lancer_PerfOptions_500();
        Lancer_PerfOptions_501();
        Lancer_PerfOptions_502();
        Lancer_PerfOptions_503();
        Lancer_PerfOptions_504();
        Lancer_PerfOptions_505();
        Lancer_PerfOptions_506();
        Lancer_PerfOptions_507();
        Lancer_PerfOptions_508();
        Lancer_PerfOptions_509();
        Lancer_PerfOptions_510();
        Lancer_PerfOptions_511();
        Lancer_PerfOptions_512();
        Lancer_PerfOptions_513();
        Lancer_PerfOptions_514();
        Lancer_PerfOptions_515();
        Lancer_PerfOptions_516();
        Lancer_PerfOptions_517();
        Lancer_PerfOptions_518();
        Lancer_cmn_FadeToBlack_37();
        Lancer_cmn_QuadCache_170();
        Lancer_cmn_RenderMgr_128();
        Lancer_cmn_RenderMgr_144();
        Lancer_cmn_RenderMgr_160();
        Lancer_cmn_mouse_74();
        Lancer_gf_NavBar_433();
        Lancer_main_215();
        Lancer_nn_NN_ArrivalText_32();
        Lancer_nn_NN_Buttons_49();
        Lancer_nn_NN_Chat_954();
        Lancer_nn_NN_Chat_956();
        Lancer_nn_NN_Chat_957();
        Lancer_nn_NN_Chat_958();
        Lancer_nn_NN_Chat_959();
        Lancer_nn_NN_CommodityByBase_142();
        Lancer_nn_NN_Exit_104();
        Lancer_nn_NN_GeneralDialogs_565();
        Lancer_nn_NN_GeneralDialogs_566();
        Lancer_nn_NN_GeneralDialogs_567();
        Lancer_nn_NN_GeneralDialogs_568();
        Lancer_nn_NN_Help_72();
        Lancer_nn_NN_Inventory_218();
        Lancer_nn_NN_Inventory_219();
        Lancer_nn_NN_LoadSave_253();
        Lancer_nn_NN_LoadSave_895();
        Lancer_nn_NN_MissionMessage_99();
        Lancer_nn_NN_MissionVendor_97();
        Lancer_nn_NN_NavMap_670();
        Lancer_nn_NN_NewsVendor_215();
        Lancer_nn_NN_OfferDialog_33();
        Lancer_nn_NN_Pause_38();
        Lancer_nn_NN_PlayerInfo_193();
        Lancer_nn_NN_Preferences_74();
        Lancer_nn_NN_Repair_210();
        Lancer_nn_NN_Rollover_56();
        Lancer_nn_NN_Scanner_65();
        Lancer_nn_NN_ShipTrader_194();
        Lancer_nn_NN_StoryStar_596();
        Lancer_nn_NN_StoryStar_597();
        Lancer_nn_NN_StoryStar_598();
        Lancer_nn_NN_StoryStar_599();
        Lancer_nn_NN_ToolTip_50();
        Lancer_nn_NN_Trade_74();
        Lancer_space_CliAsteroid_476();
        Lancer_space_Effect_189();
        Lancer_space_HUD_99();
        Lancer_space_HUD_305();
        Lancer_space_HUD_306();
        Lancer_space_HUD_Comm_531();
        Lancer_space_HUD_ContactList_502();
        Lancer_space_HUD_Core_79();
        Lancer_space_HUD_CruiseProgress_52();
        Lancer_space_HUD_DamageIndicator_32();
        Lancer_space_HUD_Maneuvers_57();
        Lancer_space_HUD_Status_73();
        Lancer_space_HUD_Target_83();
        Lancer_space_HUD_Targetable_Objects_568();
        Lancer_space_HUD_Waypoint_42();
        Lancer_space_Nebula_1638();
        Lancer_space_SpaceDust_205();
        Lancer_space_StarEffects_1382();
        Lancer_space_StarSys_192();
        Lancer_supt_SupportHandler_84();
    }

    private static void Lancer_Interface_ButtonControl_43()
    {
        ButtonControl_cpp.buttonFactory = new WINFACTORY<ButtonControl>("ButtonControl");
    }

    private static void Lancer_Interface_ButtonControl_44()
    {
        ButtonControl_cpp.toggleButtonFactory = new WINFACTORY<ToggleButtonControl>("ToggleButtonControl");
    }

    private static void Lancer_Interface_ButtonControl_45()
    {
        ButtonControl_cpp.richTextButtonFactory = new WINFACTORY<RichTextButtonControl>("RichTextButtonControl");
    }

    private static void Lancer_Interface_CargoBarControl_26()
    {
        CargoBarControl_cpp.factory = new WINFACTORY<CargoBarControl>("CargoBarControl");
    }

    private static void Lancer_Interface_RichDisplay_52()
    {
        RichDisplay_cpp.richTextWinFactory = new WINFACTORY<RichTextWin>("RichTextWin");
    }

    private static void Lancer_Interface_RichDisplay_53()
    {
        RichDisplay_cpp.richTextEditWinFactory = new WINFACTORY<RichTextEditWin>("RichTextEditWin");
    }

    private static void Lancer_Interface_ScrollControl_31()
    {
        ScrollControl_cpp.factory = new WINFACTORY<ScrollControl>("ScrollControl");
    }

    private static void Lancer_Interface_ServerFilter_181()
    {
        ServerFilter_cpp.factory = new WINFACTORY<ServerFilter_cpp.ServerFilterDialog>(ServerFilter_cpp.DIALOG_TYPE);
    }

    private static void Lancer_Interface_ShipViewControl_110()
    {
        ShipViewControl_cpp.factory = new WINFACTORY<ShipViewControl>("ShipViewControl");
    }

    private static void Lancer_Interface_StaticControl_32()
    {
        StaticControl_cpp.factory = new WINFACTORY<StaticControl>("StaticControl");
    }

    private static void Lancer_Interface_TextControl_85()
    {
        TextControl_cpp.textFactory = new WINFACTORY<TextControl>("TextControl");
    }

    private static void Lancer_Interface_TextControl_86()
    {
        TextControl_cpp.editFactory = new WINFACTORY<TextControl_cpp.EditControl>("EditControl");
    }

    private static void Lancer_Interface_UIFastTable_900()
    {
        UIFastTable_cpp.factory = new WINFACTORY<UIFastTable>("UIFastTable");
    }

    private static void Lancer_Interface_UIFastTable_901()
    {
        UIFastTable_cpp.scrollFactory = new WINFACTORY<UIScrollTable>("UIScrollTable");
    }

    private static void Lancer_Interface_UIScroll_29()
    {
        UIScroll_cpp.scrollFactory = new WINFACTORY<UIScroll>("UIScroll");
    }

    private static void Lancer_Interface_UIScroll_30()
    {
        UIScroll_cpp.cycleFactory = new WINFACTORY<UICycle>("UICycle");
    }

    private static void Lancer_Interface_UITable_145()
    {
        UITable_cpp.factory = new WINFACTORY<UITable_cpp.UITable>("UITable");
    }

    private static void Lancer_Interface_UIWin_35()
    {
        UIWin_cpp.staticTextFactory = new WINFACTORY<UIStaticText>("UIStaticText");
    }

    private static void Lancer_Interface_UIWin_36()
    {
        UIWin_cpp.textMsgButtonFactory = new WINFACTORY<UITextMsgButton>("UITextMsgButton");
    }

    private static void Lancer_Interface_UIWin_37()
    {
        UIWin_cpp.textEditFactory = new WINFACTORY<UITextEdit>("UITextEdit");
    }

    private static void Lancer_Interface_UIWin_38()
    {
        UIWin_cpp.listBoxFactory = new WINFACTORY<UIListBox>("UIListBox");
    }

    private static void Lancer_Interface_UIWin_39()
    {
        UIWin_cpp.winObjectFactory = new WINFACTORY<UIWinObject>("UIWinObject");
    }

    private static void Lancer_Interface_UIWin_40()
    {
        UIWin_cpp.winDeformFactory = new WINFACTORY<UIWinDeform>("UIWinDeform");
    }

    private static void Lancer_Interface_UIWin_41()
    {
        UIWin_cpp.richTextWinFactory = new WINFACTORY<UIRichTextWin>("UIRichTextWin");
    }

    private static void Lancer_Interface_UIWin_42()
    {
        UIWin_cpp.shipViewControlFactory = new WINFACTORY<UIShipViewControl>("UIShipViewControl");
    }

    private static void Lancer_Interface_WinControl_36()
    {
        WinControl_cpp.factory = new WINFACTORY<WinControl>("WinControl");
    }

    private static void Lancer_Interface_WireControls_44()
    {
        WireControls_cpp.wireStaticControlFactory = new WINFACTORY<WireStaticControl>("WireStaticControl");
    }

    private static void Lancer_Interface_WireControls_45()
    {
        WireControls_cpp.wireButtonControlFactory = new WINFACTORY<WireButtonControl>("WireButtonControl");
    }

    private static void Lancer_Interface_WireControls_46()
    {
        WireControls_cpp.richTextWireButtonControlFactory =
            new WINFACTORY<RichTextWireButtonControl>("RichTextWireButtonControl");
    }

    private static void Lancer_PerfOptions_493()
    {
        PerfOptions_cpp.atmosphereMaterialOption = new PerfOptions.Registrar(new PerfOptions_cpp.MaterialCallback("AtmosphereMaterialConfig", global::Liberty.Rendering.Materials.MaterialLibrary.AtmosphereOption), 1481);
    }

    private static void Lancer_PerfOptions_494()
    {
        PerfOptions_cpp.hudAnimMaterialOption = new PerfOptions.Registrar(new PerfOptions_cpp.MaterialCallback("HUDAnimConfig", global::Liberty.Rendering.Materials.MaterialLibrary.HudAnimationOption), 1630);
    }

    private static void Lancer_PerfOptions_495()
    {
        PerfOptions_cpp.levelOfDetailOption = new PerfOptions.Registrar(new PerfOptions_cpp.LODPerf(), 1493);
    }

    private static void Lancer_PerfOptions_496()
    {
        PerfOptions_cpp.environmentMapOption = new PerfOptions.Registrar(new PerfOptions_cpp.EnvironmentMapCallback(), 1623);
    }

    private static void Lancer_PerfOptions_497()
    {
        PerfOptions_cpp.textureDetailOption = new PerfOptions.Registrar(new PerfOptions_cpp.TextureDetailCallback(), 1624);
    }

    private static void Lancer_PerfOptions_498()
    {
        PerfOptions_cpp.soundMaxDistScaleOption = new PerfOptions.Registrar(new PerfOptions.EnumOption_SOUND_MAX_DIST_SCALE("sound_max_dist_scale"), 1914);
    }

    private static void Lancer_PerfOptions_499()
    {
        PerfOptions_cpp.soundLODLevelOption = new PerfOptions.Registrar(new PerfOptions_cpp.SoundLODLevel(), 1915);
    }

    private static void Lancer_PerfOptions_500()
    {
        PerfOptions_cpp.use3DSoundsOption = new PerfOptions.Registrar(new PerfOptions.EnumOption_USE_3D_SOUNDS("USE_3D_SOUNDS"), 1918);
    }

    private static void Lancer_PerfOptions_501()
    {
        PerfOptions_cpp.audioMusicOption = new PerfOptions.Registrar(new PerfOptions.CallbackClass("audio_music", Sound_SetMusicVolume), 1337);
    }

    private static void Lancer_PerfOptions_502()
    {
        PerfOptions_cpp.audioAmbientOption = new PerfOptions.Registrar(new PerfOptions.CallbackClass("audio_ambient", Sound_SetAmbientVolume), 1412);
    }

    private static void Lancer_PerfOptions_503()
    {
        PerfOptions_cpp.audioSfxOption = new PerfOptions.Registrar(new PerfOptions.CallbackClass("audio_sfx", Sound_SetSfxVolume), 1336);
    }

    private static void Lancer_PerfOptions_504()
    {
        PerfOptions_cpp.audioInterfaceOption = new PerfOptions.Registrar(new PerfOptions.CallbackClass("audio_interface", Sound_SetInterfaceVolume), 1411);
    }

    private static void Lancer_PerfOptions_505()
    {
        PerfOptions_cpp.audioVoiceOption = new PerfOptions.Registrar(new PerfOptions.CallbackClass("audio_voice", Sound_SetVoiceVolume), 1409);
    }

    private static void Lancer_PerfOptions_506()
    {
        PerfOptions_cpp.rtcPerformanceOption = new PerfOptions.Registrar(new PerfOptions.CallbackClass("rtc_performance", RtcSlider.set_slider), 1622);
    }

    private static void Lancer_PerfOptions_507()
    {
        PerfOptions_cpp.generalGraphicsOption = new PerfOptions.Registrar(new PerfOptions.CallbackClass("general_graphics", PerfOptions_cpp.SetGeneralGraphics));
    }

    private static void Lancer_PerfOptions_508()
    {
        PerfOptions_cpp.advancedGraphicsOption = new PerfOptions.Registrar(new PerfOptions.CallbackClass("advanced_graphics", PerfOptions_cpp.SetAdvancedGraphics));
    }

    private static void Lancer_PerfOptions_509()
    {
        PerfOptions_cpp.defaultGraphicsOption = new PerfOptions.Registrar(new PerfOptions.CallbackClass("default_graphics", PerfOptions_cpp.SetDefaultGraphics));
    }

    private static void Lancer_PerfOptions_510()
    {
        PerfOptions_cpp.skipTransitionScriptsOption = new PerfOptions.Registrar(new PerfOptions.CallbackClass("skip_transition_scripts", ScriptSequence_SetTransitions), 1495);
    }

    private static void Lancer_PerfOptions_511()
    {
        PerfOptions_cpp.enableTooltipsOption = new PerfOptions.Registrar(new PerfOptions.CallbackClass("enable_tooltips", PerfOptions_cpp.SetEnableTooltips), 1400);
    }

    private static void Lancer_PerfOptions_512()
    {
        PerfOptions_cpp.enableRolloverOption = new PerfOptions.Registrar(new PerfOptions.CallbackClass("enable_rollover", PerfOptions_cpp.SetEnableRollover), 1401);
    }

    private static void Lancer_PerfOptions_513()
    {
        PerfOptions_cpp.cockpitOption = new PerfOptions.Registrar(new PerfOptions.CallbackClass("cockpit", PerfOptions_cpp.SetCockpit), 1498);
    }

    private static void Lancer_PerfOptions_514()
    {
        PerfOptions_cpp.useDynamicCommHeadOption = new PerfOptions.Registrar(new PerfOptions.EnumOption_USE_DYNAMIC_COMM_HEAD("USE_DYNAMIC_COMM_HEAD"), 1585);
    }

    private static void Lancer_PerfOptions_515()
    {
        PerfOptions_cpp.difficultyScaleOption = new PerfOptions.Registrar(new PerfOptions.EnumOption_DIFFICULTY_SCALE("DIFFICULTY_SCALE"), 1407);
    }

    private static void Lancer_PerfOptions_516()
    {
        PerfOptions_cpp.autohideManeuverBarOption = new PerfOptions.Registrar(new PerfOptions.CallbackClass("autohide_maneuver_bar", PerfOptions_cpp.SetAutohideManeuverBar), 1555);
    }

    private static void Lancer_PerfOptions_517()
    {
        PerfOptions_cpp.maxSubmittedSoundsOption = new PerfOptions.Registrar(new PerfOptions.CallbackClass("max_submitted_sounds", PerfOptions_cpp.SetMaxSubmittedSounds), 1671);
    }

    private static void Lancer_PerfOptions_518()
    {
        PerfOptions_cpp.runInBackgroundOption = new PerfOptions.Registrar(PerfOptions_cpp.MakeRunInBackgroundOption(), PerfOptions.IDS_RUN_IN_BACKGROUND);
    }

    private static void Lancer_cmn_FadeToBlack_37()
    {
        FadeToBlack_cpp.fadeColor = FadeToBlack_cpp.fadeBlack;
    }

    private static void Lancer_cmn_QuadCache_170()
    {
        QuadCache_cpp.currentGroup = QuadCache.noGroup;
    }

    private static void Lancer_cmn_RenderMgr_128()
    {
        RenderMgr_cpp.gammaOption = new PerfOptions.Registrar(new RenderMgr_cpp.GammaCallback());
    }

    private static void Lancer_cmn_RenderMgr_144()
    {
        RenderMgr_cpp.ditherControlOption = new PerfOptions.Registrar(new RenderMgr_cpp.DitherControlCallback());
    }

    private static void Lancer_cmn_RenderMgr_160()
    {
        RenderMgr_cpp.mipFilterControlOption = new PerfOptions.Registrar(new RenderMgr_cpp.MipFilterControlCallback());
    }

    private static void Lancer_cmn_mouse_74()
    {
        mouse_cpp.mouseSpeedOption = new PerfOptions.Registrar(new mouse_cpp.MouseSpeedOption());
    }

    private static void Lancer_gf_NavBar_433()
    {
        NavBar_cpp.factory = new WINFACTORY<NavBar_cpp.NavBar>("NavBar");
    }

    private static void Lancer_main_215()
    {
        main_cpp.handler = new();
    }

    private static void Lancer_nn_NN_ArrivalText_32()
    {
        NN_ArrivalText_cpp.factory = new WINFACTORY<NN_ArrivalText>("NN_ArrivalText");
    }

    private static void Lancer_nn_NN_Buttons_49()
    {
        NN_Buttons_cpp.factory = new WINFACTORY<NN_MainButton>("NN_MainButton");
    }

    private static void Lancer_nn_NN_Chat_954()
    {
        NN_Chat_cpp.chatHandler = new NN_Chat_cpp.ChatHandler();
    }

    private static void Lancer_nn_NN_Chat_956()
    {
        NN_Chat_cpp.textInputFactory = new WINFACTORY<NN_Chat_cpp.ChatTextInputDisplay>("ChatTextInputDisplay");
    }

    private static void Lancer_nn_NN_Chat_957()
    {
        NN_Chat_cpp.groupControlFactory = new WINFACTORY<NN_Chat_cpp.NN_GroupControl>("NN_GroupControl");
    }

    private static void Lancer_nn_NN_Chat_958()
    {
        NN_Chat_cpp.msgWinFactory = new WINFACTORY<NN_Chat_cpp.MsgWin>("MsgWin");
    }

    private static void Lancer_nn_NN_Chat_959()
    {
        NN_Chat_cpp.chatControlFactory = new WINFACTORY<NN_Chat_cpp.ChatControl>("ChatControl");
    }

    private static void Lancer_nn_NN_CommodityByBase_142()
    {
        NN_CommodityByBase_cpp.factory = new WINFACTORY<NN_CommodityByBase>("NN_CommodityByBase");
    }

    private static void Lancer_nn_NN_Exit_104()
    {
        NN_Exit_cpp.factory = new WINFACTORY<NN_Exit>("NN_Exit");
    }

    private static void Lancer_nn_NN_GeneralDialogs_565()
    {
        NN_GeneralDialogs_cpp.networkOperationFactory = new WINFACTORY<NN_GeneralDialogs_cpp.NN_NetworkOperation>("NN_NetworkOperation");
    }

    private static void Lancer_nn_NN_GeneralDialogs_566()
    {
        NN_GeneralDialogs_cpp.blockingDialogFactory = new WINFACTORY<NN_GeneralDialogs_cpp.BlockingDialog>("BlockingDialog");
    }

    private static void Lancer_nn_NN_GeneralDialogs_567()
    {
        NN_GeneralDialogs_cpp.errorFactory = new WINFACTORY<NN_GeneralDialogs_cpp.NN_Error>("NN_Error");
    }

    private static void Lancer_nn_NN_GeneralDialogs_568()
    {
        NN_GeneralDialogs_cpp.promptFactory = new WINFACTORY<NN_GeneralDialogs_cpp.NN_Prompt>("NN_Prompt");
    }

    private static void Lancer_nn_NN_Help_72()
    {
        NN_Help_cpp.factory = new WINFACTORY<NN_Help>("NN_Help");
    }

    private static void Lancer_nn_NN_Inventory_218()
    {
        NN_Inventory_cpp.inventoryFactory = new WINFACTORY<NN_Inventory>("NN_Inventory");
    }

    private static void Lancer_nn_NN_Inventory_219()
    {
        NN_Inventory_cpp.dealerFactory = new WINFACTORY<NN_Dealer>("NN_Dealer");
    }

    private static void Lancer_nn_NN_LoadSave_253()
    {
        NN_LoadSave_cpp.loadSaveFactory = new WINFACTORY<NN_LoadSave>("NN_LoadSave");
    }

    private static void Lancer_nn_NN_LoadSave_895()
    {
        NN_LoadSave_cpp.confirmFactory = new WINFACTORY<NN_Confirm>("NN_Confirm");
    }

    private static void Lancer_nn_NN_MissionMessage_99()
    {
        NN_MissionMessage_cpp.factory = new WINFACTORY<NN_MissionMessage_cpp.NeuroNetMissionMessage>("NeuroNetMissionMessage");
    }

    private static void Lancer_nn_NN_MissionVendor_97()
    {
        NN_MissionVendor_cpp.factory = new WINFACTORY<NN_MissionVendor>("NN_MissionVendor");
    }

    private static void Lancer_nn_NN_NavMap_670()
    {
        NN_NavMap_cpp.factory = new WINFACTORY<NeuroNetNavMap>("NeuroNetNavMap");
    }

    private static void Lancer_nn_NN_NewsVendor_215()
    {
        NN_NewsVendor_cpp.factory = new WINFACTORY<NN_NewsVendor_cpp.NN_News>("NN_News");
    }

    private static void Lancer_nn_NN_OfferDialog_33()
    {
        NN_OfferDialog_cpp.factory = new WINFACTORY<NN_OfferDialog>("NN_OfferDialog");
    }

    private static void Lancer_nn_NN_Pause_38()
    {
        NN_Pause_cpp.factory = new WINFACTORY<NN_Pause>("NN_Pause");
    }

    private static void Lancer_nn_NN_PlayerInfo_193()
    {
        NN_PlayerInfo_cpp.factory = new WINFACTORY<NN_PlayerInfo>("NN_PlayerInfo");
    }

    private static void Lancer_nn_NN_Preferences_74()
    {
        NN_Preferences_cpp.factory = new WINFACTORY<NN_Preferences>("NN_Preferences");
    }

    private static void Lancer_nn_NN_Repair_210()
    {
        NN_Repair_cpp.factory = new WINFACTORY<NN_Repair_cpp.NN_Repair>("NN_Repair");
    }

    private static void Lancer_nn_NN_Rollover_56()
    {
        NN_Rollover_cpp.factory = new WINFACTORY<Rollover>("Rollover");
    }

    private static void Lancer_nn_NN_Scanner_65()
    {
        NN_Scanner_cpp.factory = new WINFACTORY<NN_Scanner>("NN_Scanner");
    }

    private static void Lancer_nn_NN_ShipTrader_194()
    {
        NN_ShipTrader_cpp.factory = new WINFACTORY<NN_ShipTrader_cpp.NN_ShipTrader>("NN_ShipTrader");
    }

    private static void Lancer_nn_NN_StoryStar_596()
    {
        NN_StoryStar_cpp.storyStarFactory = new WINFACTORY<NeuroNetStoryStar>("NeuroNetStoryStar");
    }

    private static void Lancer_nn_NN_StoryStar_597()
    {
        NN_StoryStar_cpp.objectiveFactory = new WINFACTORY<MissionObjectiveWindow>("MissionObjectiveWindow");
    }

    private static void Lancer_nn_NN_StoryStar_598()
    {
        NN_StoryStar_cpp.moveToFactory = new WINFACTORY<MissionLogMoveToNNWindow>("MissionLogMoveToNNWindow");
    }

    private static void Lancer_nn_NN_StoryStar_599()
    {
        NN_StoryStar_cpp.moveFromFactory = new WINFACTORY<MissionLogMoveFromNNWindow>("MissionLogMoveFromNNWindow");
    }

    private static void Lancer_nn_NN_ToolTip_50()
    {
        NN_ToolTip_cpp.factory = new WINFACTORY<ToolTip>("ToolTip");
    }

    private static void Lancer_nn_NN_Trade_74()
    {
        NN_Trade_cpp.factory = new WINFACTORY<NN_Trade>("NN_Trade");
    }

    private static void Lancer_space_CliAsteroid_476()
    {
        CliAsteroid_cpp.asteroidsOption = new PerfOptions.Registrar(new PerfOptions.CallbackClass("Asteroids", CliAsteroid_cpp.CliAsteroid_SetDetail), 1404);
    }

    private static void Lancer_space_Effect_189()
    {
        Effect_cpp.genericEffectOption = new PerfOptions.Registrar(new Effect_cpp.GenericEffectPerf(), 1483);
    }

    private static void Lancer_space_HUD_99()
    {
        HUD_cpp.turnSensitivityOption = new PerfOptions.Registrar(new PerfOptions.CallbackClass("TurnSensitivity", HUD_cpp.SetTurnSensitivity), 1556);
    }

    private static void Lancer_space_HUD_305()
    {
        HUD_cpp.steerFactory = new HUDFACTORY<HUD_Steer>("Steer", ini => new HUD_Steer(ini));
    }

    private static void Lancer_space_HUD_306()
    {
        HUD_cpp.buttonFactory = new HUDFACTORY<HUD_Button>("Button", ini => new HUD_Button(ini));
    }

    private static void Lancer_space_HUD_Comm_531()
    {
        HUD_Comm_cpp.factory = new HUDFACTORY<HUD_Comm_cpp.HUD_Receiver>("Receiver", ini => new HUD_Comm_cpp.HUD_Receiver(ini));
    }

    private static void Lancer_space_HUD_ContactList_502()
    {
        HUD_ContactList_cpp.factory = new HUDFACTORY<HUD_ContactList>("ContactList", ini => new HUD_ContactList(ini));
    }

    private static void Lancer_space_HUD_Core_79()
    {
        HUD_Core_cpp.factory = new HUDFACTORY<HUD_Core>("Core", ini => new HUD_Core(ini));
    }

    private static void Lancer_space_HUD_CruiseProgress_52()
    {
        HUD_CruiseProgress_cpp.factory = new HUDFACTORY<HUD_CruiseProgress>("CruiseProgress", ini => new HUD_CruiseProgress(ini));
    }

    private static void Lancer_space_HUD_DamageIndicator_32()
    {
        HUD_DamageIndicator_cpp.factory = new HUDFACTORY<HUD_DamageIndicator>("DamageIndicator", ini => new HUD_DamageIndicator(ini));
    }

    private static void Lancer_space_HUD_Maneuvers_57()
    {
        HUD_Maneuvers_cpp.factory = new HUDFACTORY<HUD_Maneuvers>("Maneuvers", ini => new HUD_Maneuvers(ini));
    }

    private static void Lancer_space_HUD_Status_73()
    {
        HUD_Status_cpp.factory = new HUDFACTORY<HUD_Status>("Status", ini => new HUD_Status(ini));
    }

    private static void Lancer_space_HUD_Target_83()
    {
        HUD_Target_cpp.factory = new HUDFACTORY<HUD_Target>("Target", ini => new HUD_Target(ini));
    }

    private static void Lancer_space_HUD_Targetable_Objects_568()
    {
        HUD_Targetable_Objects_cpp.factory = new HUDFACTORY<HUD_Targetable_Objects>("Targetable_Objects", ini => new HUD_Targetable_Objects(ini));
    }

    private static void Lancer_space_HUD_Waypoint_42()
    {
        HUD_Waypoint_cpp.factory = new HUDFACTORY<HUD_Waypoint>("Waypoint", ini => new HUD_Waypoint(ini));
    }

    private static void Lancer_space_Nebula_1638()
    {
        Nebula_cpp.nebulaOption = new PerfOptions.Registrar(new PerfOptions.CallbackClass("Nebula", Nebula_SetDetail), 1405);
    }

    private static void Lancer_space_SpaceDust_205()
    {
        SpaceDust_cpp.spaceDustOption = new PerfOptions.Registrar(new SpaceDust_cpp.SpaceDustPerf());
    }

    private static void Lancer_space_StarEffects_1382()
    {
        StarEffects_cpp.sunEffectOption = new PerfOptions.Registrar(new PerfOptions.CallbackClass("SunEffect", StarEffects_cpp.StarEffects_SetDetail), 1482);
    }

    private static void Lancer_space_StarSys_192()
    {
        StarSys_cpp.starSphereOption = new PerfOptions.Registrar(new PerfOptions.CallbackClass("star_sphere", StarSys_cpp.SetStarSphereDetail), StarSys_cpp.IDS_STAR_SPHERE);
    }

    private static void Lancer_supt_SupportHandler_84()
    {
        SupportHandler_cpp.handler = new SupportHandler_cpp.LocalHandler();
    }
}

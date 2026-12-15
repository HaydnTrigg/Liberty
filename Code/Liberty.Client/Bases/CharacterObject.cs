using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Liberty.Client.Screens;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Interface;

namespace Liberty.Client.Bases;

public class CharacterObject : SupportObject
{
    public global::Liberty.Rendering.Characters.DeformableObject? GetDeformable()
    {
        return Model.Deformable;
    }

    public DeformableModel Model = new();
    public CharacterProperties Properties = new();

    public CharacterPlacementInfo? Place;

    public int PlaceIndex;

    public int[] DrawnLods = new int[DeformableModel.PartCount];

    public int[] Accessories = new int[MaxAccessories];
    public HardpointSummary[] AccessoryHardpoints = Arrays.New<HardpointSummary>(MaxAccessories);
    public int AccessoryCount;
    public CharacterHotspot Hotspot;

    public bool Hover;

    public string? Name;

    public CharacterVendor Vendor;

    public HardpointSummary Hardpoints = new();

    public CharacterPart[] Parts = Arrays.New<CharacterPart>(MaxFoundParts);

    public ScriptSequence? Sequence;
    public string? ScriptName;
    public bool Started;

    public ScriptedState ScriptedState;

    public int Motions;

    public int Aims;
    public bool Dirty;
    public Vector LastPosition;
    public Matrix3 LastOrientation;
    public bool HasLast;

    public bool UsesSharedModel;

    public const string MyFactionMaleLine = "$BGCS_My_Faction_ML";

    public const string MyFactionFemaleLine = "$BGCS_My_Faction_FM";

    public const string FactionRebuffMaleLine = "$BGCS_Faction_Rebuff_ML";

    public const string FactionRebuffFemaleLine = "$BGCS_Faction_Rebuff_FM";

    public const string BaseNameLine = "$BGCS_Base_Name";

    public const string BaseRunByLine = "$BGCS_Base_Run_By";

    public static bool HasCostume(in Costume costume)
    {
        return costume.Head != 0 || costume.Body != 0 || costume.LeftHand != 0 || costume.RightHand != 0 || costume.AccessoryCount > 0;
    }

    public static CharacterObject Create(CharacterProperties properties, CharacterPlacementInfo? place, int index, RoomObject? room, bool unplaced, Csys csys)
    {
        CharacterObjectDescription description = new();
        description.Properties.CopyFrom(properties);
        description.Place = place;
        description.Index = index;
        description.Unplaced = unplaced;
        description.Csys.Initialize(csys.Position, csys.Orientation);
        return new CharacterObject(room, description);
    }

    public static Csys RelativeCsys(Csys viewpoint, Csys frame)
    {
        return Csys.Multiply(frame, viewpoint.GetInverse());
    }

    public static void StartBehavior(CharacterObject character, RoomObject room, CharacterPlacementInfo? place, uint behaviorId, ScriptSequenceCallback? callback)
    {
        RoomId roomId = room.Room;
        string? name = null;
        if (place != null)
        {
            name = place.Name;
        }

        MirrorDatabase<ScriptBehavior>? behaviors = LocationController.Instance.GetScriptBehaviors(roomId);
        ScriptBehavior? behavior = behaviors != null ? behaviors.Find(behaviorId) : null;
        if (behavior == null)
        {
            return;
        }
        ScriptSequence sequence = ScriptSequenceController.Instance.Create(room, false);

        Csys csys = new();
        csys.SetIdentity();
        for (int scriptIndex = 0; scriptIndex < behavior.ScriptLineCount; scriptIndex++)
        {
            if (behavior.ScriptLines[scriptIndex].Length != 0)
            {
                sequence.AddScript(behavior.ScriptLines[scriptIndex], behavior.ScriptLineTypes[scriptIndex], csys, null);
            }
        }
        sequence.SetOffer(behavior.OfferKind, behavior.User, behavior.ResponseType, behavior.OfferText, behavior.OfferInformation);

        ScriptBinding binding;
        if (behavior.BindCharacter)
        {
            binding = ScriptBinding.FirstCharacter;
            sequence.Bindings.Add(character, null);
        }
        else
        {
            binding = ScriptBinding.ByName;
            for (int actorIndex = 0; actorIndex < behavior.CharacterCount; actorIndex++)
            {
                sequence.Bindings.Add(room.FindCharacter(behavior.Characters[actorIndex]), behavior.Fixtures[actorIndex]);
            }
        }

        sequence.SetBindingMethod(binding);
        sequence.UseLetterbox(true);
        sequence.SetPlaceEntities(behavior.PlaceEntities);
        sequence.SetName(name);
        sequence.SetCameraPriority(0);
        sequence.SetFadeAmbience(true);
        sequence.SetFadeMusic(true);
        sequence.SetCallback(callback);
        sequence.Location = behavior.RelocateLocation;
        sequence.Skippable = behavior.Skippable;
        sequence.Rtc = behavior.Rtc;

        CharacterVendor vendor = character.Vendor;
        sequence.SetTransition(vendor == CharacterVendor.Trader || vendor == CharacterVendor.ShipDealer || vendor == CharacterVendor.EquipmentDealer);
        sequence.Start();
    }

    public const int MaxFoundParts = 5;

    public const int MaxAccessories = 8;

    internal static string s_lineBuffer = "";

    internal static bool SameBits(float first, float second) =>
        global::System.BitConverter.SingleToUInt32Bits(first) == global::System.BitConverter.SingleToUInt32Bits(second);

    internal static bool SameBits(in Vector first, in Vector second) => SameBits(first.X, second.X) && SameBits(first.Y, second.Y) && SameBits(first.Z, second.Z);

    internal static bool SameBits(in Matrix3 first, in Matrix3 second) =>
        SameBits(first.M00, second.M00) && SameBits(first.M01, second.M01) && SameBits(first.M02, second.M02) &&
        SameBits(first.M10, second.M10) && SameBits(first.M11, second.M11) && SameBits(first.M12, second.M12) &&
        SameBits(first.M20, second.M20) && SameBits(first.M21, second.M21) && SameBits(first.M22, second.M22);

    internal static void OnBehaviorEnded(CharacterObject character, bool aborted)
    {
        character.OpenVendorWindow();
    }

    internal static string[] s_behaviorCursors = new string[] { "talk_blowoff", "talk_bribe", "talk_rumor", "talk_mission", "talk_info", "talk_story" };

    public CharacterObject(RoomObject? room, CharacterObjectDescription description) : base(room)
    {
        Vendor = CharacterVendor.None;
        Place = null;
        for (int partIndex = 0; partIndex < DrawnLods.Length; partIndex++)
        {
            DrawnLods[partIndex] = -1;
        }
        for (int accessoryIndex = 0; accessoryIndex < MaxAccessories; accessoryIndex++)
        {
            Accessories[accessoryIndex] = -1;
            AccessoryHardpoints[accessoryIndex].Clear();
        }
        AccessoryCount = 0;
        Hover = false;
        Name = null;
        Hardpoints.Clear();
        Sequence = null;
        ScriptName = null;
        Started = false;
        ScriptedState = ScriptedState.Own;
        Motions = 0;
        Aims = 0;
        Dirty = false;
        HasLast = false;
        Init(description);
    }

    protected override void Destruct()
    {
        if (ScriptedState == ScriptedState.Taken)
        {
            GameLog.Error("Character is being destroyed while still scripted, GAME IS ABOUT TO CRASH!!!");
        }
        if (Sequence != null)
        {
            Sequence = null;
            Started = false;
            HeapStrings.Free(ref ScriptName);
        }
        for (int accessoryIndex = 0; accessoryIndex < AccessoryCount; accessoryIndex++)
        {
            if (Accessories[accessoryIndex] != -1)
            {
                EngineHost.Engine.DestroyInstance(Accessories[accessoryIndex]);
                Accessories[accessoryIndex] = -1;
            }
            AccessoryHardpoints[accessoryIndex].Destroy();
        }
        AccessoryCount = 0;
        HeapStrings.FreeWide(ref Name);
        Hardpoints.Destroy();
        if (!UsesSharedModel)
        {
            Model.Release();
        }
        Hotspot.Delete();

        for (int partIndex = Parts.Length - 1; partIndex >= 0; partIndex--)
        {
            Parts[partIndex].Delete();
        }
        Hardpoints.Delete();
        for (int accessoryIndex = AccessoryHardpoints.Length - 1; accessoryIndex >= 0; accessoryIndex--)
        {
            AccessoryHardpoints[accessoryIndex].Delete();
        }
        base.Destruct();
    }

    public void StopScript()
    {
        if (Sequence != null)
        {
            ScriptSequenceController.Instance.Destroy(Sequence);
            Sequence = null;
            Started = false;
            HeapStrings.Free(ref ScriptName);
        }
    }

    public void SetScript(string? script, bool placeEntities)
    {
        if (script != null && ScriptName != null && string.Equals(script, ScriptName, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        StopScript();
        HeapStrings.Copy(ref ScriptName, script);
        Sequence = CreateSequence(script, placeEntities);
        if (ScriptedState == ScriptedState.Own && Sequence != null)
        {
            Sequence.Start();
            Started = true;
        }
    }

    [MemberNotNull(nameof(Hotspot))]
    public void Init(CharacterObjectDescription description)
    {
        LoadingProgress.Refresh();
        Properties.CopyFrom(description.Properties);
        Place = description.Place;
        PlaceIndex = description.Index;
        UsesSharedModel = Properties.Occupancy == Occupancy.Player;

        Vendor = CharacterVendor.None;
        if (Place != null)
        {
            SetpointProperties setpoint = new SetpointProperties();
            setpoint.ExtractFromName(Place.RequiredName);
            string role = setpoint.Role;
            if (string.Equals(role, "bartender", StringComparison.OrdinalIgnoreCase))
            {
                Vendor = CharacterVendor.Bartender;
            }
            else if (string.Equals(role, "trader", StringComparison.OrdinalIgnoreCase))
            {
                Vendor = CharacterVendor.Trader;
            }
            else if (string.Equals(role, "shipdealer", StringComparison.OrdinalIgnoreCase))
            {
                Vendor = CharacterVendor.ShipDealer;
            }
            else if (string.Equals(role, "equipment", StringComparison.OrdinalIgnoreCase))
            {
                Vendor = CharacterVendor.EquipmentDealer;
            }
        }

        CostumeDescriptions costumes = CostumeDescriptions.Required;
        Bodypart?[] parts = new Bodypart?[DeformableModel.PartCount];
        parts[(int)CostumePart.Body] = costumes.FindBodypart(CostumePart.Body, Properties.Costume.Body);
        parts[(int)CostumePart.Head] = costumes.FindBodypart(CostumePart.Head, Properties.Costume.Head);
        parts[(int)CostumePart.LeftHand] = costumes.FindBodypart(CostumePart.LeftHand, Properties.Costume.LeftHand);
        parts[(int)CostumePart.RightHand] = costumes.FindBodypart(CostumePart.RightHand, Properties.Costume.RightHand);
        AccessoryDescription?[] accessoryList = new AccessoryDescription?[MaxAccessories];
        for (int accessoryIndex = 0; accessoryIndex < Properties.Costume.AccessoryCount; accessoryIndex++)
        {
            accessoryList[accessoryIndex] = costumes.FindAccessory(Properties.Costume.Accessories[accessoryIndex]);
        }

        if (!UsesSharedModel)
        {
            Model.Load(parts);
        }
        else
        {
            DeformableModel shared = DeformableModel.Shared();
            if (shared.Deformable == null)
            {
                shared.Load(parts);
            }
            Model.CopyFrom(shared);
        }

        int root = -1;
        root = GetDeformable()?.Root ?? global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
        if (root != -1)
        {
            GetDeformable()?.SetPosition(description.Csys.Position);
            SetFloorHeight(description.Csys.Position.Y);
            GetDeformable()?.SetOrientation(description.Csys.Orientation);
        }
        Hardpoints.AnalyzeInstance(root);
        LoadingProgress.Refresh();

        for (int accessoryIndex = 0; accessoryIndex < Properties.Costume.AccessoryCount; accessoryIndex++)
        {
            AccessoryDescription? item = accessoryList[accessoryIndex];
            if (item == null || item.Mesh.Length == 0)
            {
                continue;
            }

            List<ArchetypeClient.MaterialLibraryFile> materialLibraries = [];
            foreach (string material in item.GetMaterials())
            {
                materialLibraries.Add(new ArchetypeClient.MaterialLibraryFile(new UniqueCacheString(material), -1));
            }
            Accessories[accessoryIndex] = ModelLoader.LoadInstance(item.GetMesh(), null, materialLibraries, Materials);
            AccessoryHardpoints[accessoryIndex].AnalyzeInstance(Accessories[accessoryIndex]);
            if (Accessories[accessoryIndex] != -1)
            {
                string? characterHardpoint = item.GetCharacterHardpoint();
                string? accessoryHardpoint = item.GetAccessoryHardpoint();
                int parent = Hardpoints.FindName(characterHardpoint);
                int child = AccessoryHardpoints[accessoryIndex].FindName(accessoryHardpoint);
                if (parent != -1 && child != -1)
                {
                    EngineHost.Hardpoint.Connect(Hardpoints.GetInstance(parent), global::Liberty.Engine.Scene.PartName.FromName(characterHardpoint),
                        AccessoryHardpoints[accessoryIndex].GetInstance(child), global::Liberty.Engine.Scene.PartName.FromName(accessoryHardpoint));
                }
            }
        }
        AccessoryCount = Properties.Costume.AccessoryCount;
        LoadingProgress.Refresh();

        Hotspot = new CharacterHotspot { Target = this };
        Hotspot.SetOwner(this);
        UpdateHotspot();

        Name = null;
        if (Properties.IndividualName != StringId.None)
        {
            ResourceStrings.LoadCopy(ref Name, Properties.IndividualName);
        }
        else if (Properties.Name.Length != 0)
        {
            HeapStrings.CopyWide(ref Name, Properties.Name);
        }

        SkipUpdate = true;
        SetScript(Properties.Script, description.Unplaced);
        if (Sequence != null)
        {
            Sequence.Advance(1.0f);
        }
        float start = GameRandom.NextSingle();
        if (Sequence != null && start > 0.0f)
        {
            Sequence.Advance(start);
        }
        SetRenderType(ThornRenderType.Model);
        SetLightGroup(0);
        SetSortGroup(0);
    }

    public override int GetInstance()
    {
        int root = -1;
        root = GetDeformable()?.Root ?? global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
        return root;
    }

    public override void SetFloorHeight(float height)
    {
        GetDeformable()?.SetFloorHeight(height);
        FloorHeight = height;
        Dirty = true;
    }

    public override void Update(double deltaTime)
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Objects) || !ClientConfig.IsOptionOn(ConfigOption.Characters))
        {
            return;
        }

        if (ScriptedState == ScriptedState.Released)
        {
            ScriptedState = ScriptedState.Own;
            ResumeScript();
            SkipUpdate = true;
        }

        Vector position = EngineHost.Engine.GetPosition(GetInstance());
        Matrix3 orientation = EngineHost.Engine.GetOrientation(GetInstance());
        if (!HasLast || !SameBits(position, LastPosition) || !SameBits(orientation, LastOrientation))
        {
            Dirty = true;
        }
        LastPosition = position;
        LastOrientation = orientation;
        HasLast = true;

        if (Motions != 0 || Aims != 0 || Dirty)
        {
            EngineHost.Animation.UpdateInstance(GetInstance(), (float)deltaTime);
            EngineHost.Engine.UpdateInstance(GetInstance(), (float)deltaTime);
        }

        if (WindowManager.GetMouseOver() != null)
        {
            Mouse.SetCursor("arrow", false);
            Hover = false;
        }

        if (Hover && Name != null)
        {
            using ToolTipInfo tip = new();
            tip.Id = WindowControl.ToolTipObjectId(this);
            tip.Text.CopyFrom(Name);
            ScreenRectangle rect = Hotspot.GetRect();
            Vector tipPosition = MouseRay.ScreenToWorld(WindowManager.Camera, (float)rect.X, (float)(rect.Y - 30));
            tipPosition.Normalize();
            tip.Position = tipPosition;
            tip.Offset = new Vector(0.0f, 0.0f, 0.0f);
            tip.HasPosition = true;
            ToolTip.RequestTip(tip);
        }
    }

    public void UpdateLods(global::Liberty.Engine.Cameras.IRenderCamera camera)
    {
        float distance = 1.0f;
        int root = GetInstance();
        if (root != -1)
        {
            distance = (EngineHost.Engine.GetPosition(root) - camera.Position).Magnitude();
        }
        float fov = camera.FovX;

        int count = 0;
        for (int partIndex = 0; partIndex < DeformableModel.PartCount; partIndex++)
        {
            if (Model.Lods[partIndex] <= 0)
            {
                continue;
            }

            float adjustedDistance = Require(Model.Tables[partIndex]).AdjustDistance(distance, fov);
            int lod = -1;
            for (int lodIndex = 0; lodIndex < Model.Lods[partIndex]; lodIndex++)
            {
                if (Model.Distances[partIndex][lodIndex] >= adjustedDistance)
                {
                    lod = lodIndex;
                    break;
                }
            }

            if (lod != -1 && RtcSlider.IsEnabled("low_character_lod") && Require(Model.Tables[partIndex]).GetSwitchDistance(100.0f) < adjustedDistance)
            {
                if (lod + 1 < Model.Lods[partIndex])
                {
                    lod++;
                }
                else if (partIndex == 0)
                {
                    lod = Model.Lods[0] - 1;
                }
                else
                {
                    lod = -1;
                }
            }
            DrawnLods[count++] = lod;
        }
        for (; count < DeformableModel.PartCount; count++)
        {
            DrawnLods[count] = -1;
        }
    }

    public override void Draw(global::Liberty.Engine.Cameras.IRenderCamera camera)
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Objects) || !ClientConfig.IsOptionOn(ConfigOption.Characters) || ClientConfig.IsOptionOn(ConfigOption.LikePetal))
        {
            return;
        }

        global::Liberty.Engine.Cameras.IRenderCamera roomCamera = RequiredOwnerRoom.RequiredCamera;
        Hotspot.UpdateRect(roomCamera);
        float radius = 0;
        Vector center = default;
        GetDeformable()?.GetBoundingSphere(out radius, out center);
        if (!EngineCamera.IsSphereVisible(roomCamera, center, radius))
        {
            return;
        }

        int root = GetInstance();
        if (root != -1)
        {
            UpdateLods(camera);
            float deltaTime = (float)FrameTiming.GetDelta();
            GetDeformable()?.Deform(DrawnLods, deltaTime);
            RequiredOwnerRoom.DrawShadow(root, GetFloorHeight(), true);
            RequiredOwnerRoom.LightObject(this);
            GetDeformable()?.Render(camera, null);
        }
    }

    public void ResumeScript()
    {
        if (Sequence != null)
        {
            if (Started)
            {
                Sequence.Restart();
            }
            else
            {
                Sequence.Start();
                Started = true;
            }
        }
        else
        {
            SetScript(Properties.Script, false);
        }
    }

    public ScriptSequence? CreateSequence(string? script, bool placeEntities)
    {
        if (script == null || script.Length == 0)
        {
            return null;
        }

        ScriptSequence created = ScriptSequenceController.Instance.Create(RequiredOwnerRoom, false);

        global::Liberty.Engine.Thorn.ThornPlayer? engine = ThornScripts.Load(script);
        Csys scriptCsys = ThornScripts.GetActorCsys(engine, null);
        Csys frame = new Csys();
        frame.SetIdentity();
        string? placeName = null;
        if (Place != null)
        {
            placeName = Place.Name;
            frame.CopyFrom(RelativeCsys(scriptCsys, Place.Csys));
        }
        created.AddScript(script, SequenceScriptType.Next, frame, engine);
        created.Bindings.Add(this, null);
        created.SetBindingMethod(ScriptBinding.FirstCharacter);
        created.SetKeepScript(true);
        created.SetLooping(true);
        created.UseLetterbox(false);
        created.SetPlaceEntities(placeEntities);
        created.SetRestoreCamera(false);
        created.SetFreezeTime(false);
        created.SetCameraPriority(0);
        created.SetCallback(null);
        if (placeName != null)
        {
            created.SetName(placeName);
        }
        return created;
    }

    public void BeginScripted(bool keepScript)
    {
        if (!keepScript)
        {
            StopScript();
            ScriptedState = ScriptedState.Taken;
        }
        SkipUpdate = true;
    }

    public void EndScripted(bool keepScript)
    {
        SkipUpdate = false;
        if (keepScript)
        {
            Sequence = null;
            Started = false;
            HeapStrings.Free(ref ScriptName);
        }
        else
        {
            ScriptedState = ScriptedState.Released;
        }
    }

    public void PlayScript(string? script, bool placeEntities)
    {
        SetScript(script, placeEntities);
    }

    public int FindPart(string? name)
    {
        int slot = -1;
        for (int cacheIndex = 0; cacheIndex < MaxFoundParts; cacheIndex++)
        {
            if (Parts[cacheIndex].Used && Parts[cacheIndex].Name != null && string.Equals(Parts[cacheIndex].Name, name, StringComparison.OrdinalIgnoreCase) && Parts[cacheIndex].Instance != -1)
            {
                return Parts[cacheIndex].Instance;
            }
            if (slot < 0 && !Parts[cacheIndex].Used)
            {
                slot = cacheIndex;
            }
        }
        if (slot < 0)
        {
            slot = 0;
        }

        int instance = CompoundInstances.FindFirstName(GetInstance(), name);
        if (instance != -1)
        {
            CharacterPart part = Parts[slot];
            part.Instance = instance;
            part.Name = name;
            part.Used = true;
        }
        return instance;
    }

    public void AddMotion(int motion)
    {
        if (motion != -1)
        {
            Motions++;
        }
    }

    public void RemoveMotion(int motion)
    {
        if (motion != -1)
        {
            Motions--;
        }
    }

    public void AddAim(global::Liberty.Rendering.Characters.ScriptLink? aim)
    {
        if (aim != null)
        {
            Aims++;
        }
    }

    public void RemoveAim(global::Liberty.Rendering.Characters.ScriptLink? aim)
    {
        if (aim != null)
        {
            Aims--;
        }
    }

    public string GetLine(string? line)
    {
        Gender gender = CostumeDescriptions.Required.GetCostumeGender(Properties.Costume);
        if (gender == Gender.Male)
        {
            s_lineBuffer = "gcs_ml_";
        }
        else if (gender == Gender.Female)
        {
            s_lineBuffer = "gcs_fm_";
        }
        else
        {
            s_lineBuffer = "";
            GameLog.Error("Invalid gender for character, cannot find GCS voice profile message name");
        }

        if (string.Equals(line, BaseNameLine, StringComparison.OrdinalIgnoreCase))
        {
            s_lineBuffer += "W02aF_";
            s_lineBuffer += RequiredOwnerRoom.UniverseBase.GetNickname();
            int length = s_lineBuffer.Length;
            int suffix = "_base".Length;
            if (length > suffix && string.Equals(s_lineBuffer.Substring(length - suffix), "_base", StringComparison.OrdinalIgnoreCase))
            {
                s_lineBuffer = s_lineBuffer.Substring(0, length - suffix);
            }
            return s_lineBuffer;
        }

        if (string.Equals(line, BaseRunByLine, StringComparison.OrdinalIgnoreCase))
        {
            string runBy = RequiredOwnerRoom.UniverseBase.GetBaseRunBy();
            s_lineBuffer += runBy;
            if (runBy.Length == 0)
            {
                GameLog.Error(
                    $"No BGCS_base_run_by specified for base {RequiredOwnerRoom.UniverseBase.GetNickname()}, cannot resolve voice profile message {line}");
            }
            return s_lineBuffer;
        }

        string? prefix = null;
        if (string.Equals(line, MyFactionMaleLine, StringComparison.OrdinalIgnoreCase) || string.Equals(line, MyFactionFemaleLine, StringComparison.OrdinalIgnoreCase))
        {
            prefix = "D06aG_";
        }
        else if (string.Equals(line, FactionRebuffMaleLine, StringComparison.OrdinalIgnoreCase) || string.Equals(line, FactionRebuffFemaleLine, StringComparison.OrdinalIgnoreCase))
        {
            prefix = "A03aG_";
        }
        if (prefix != null)
        {
            s_lineBuffer += prefix;
            string nickname = "";
            Reputation.GetNickname(ref nickname, Properties.Affiliation);
            s_lineBuffer += nickname;
            return s_lineBuffer;
        }

        GameLog.Error($"Unknown GCS generic voice profile message {line}");
        return s_lineBuffer;
    }

    public void UpdateHotspot()
    {
        Hotspot.Enabled = Properties.Behavior != -1 || Vendor != CharacterVendor.None;
    }

    public override void OnHotspotEnter()
    {
        if (WindowManager.HasCapture())
        {
            return;
        }

        Hover = true;
        string cursor = "talk_blowoff";
        if (Vendor == CharacterVendor.Trader)
        {
            cursor = "talk_commodity_dealer";
        }
        else if (Vendor == CharacterVendor.ShipDealer)
        {
            cursor = "talk_ship_dealer";
        }
        else if (Vendor == CharacterVendor.EquipmentDealer)
        {
            cursor = "talk_equip_dealer";
        }

        if (Properties.Behavior != -1)
        {
            ScriptBehavior? behavior = LocationController.Instance.RequireRoomState(RequiredOwnerRoom.Room).Behaviors.Find((uint)Properties.Behavior);
            if (behavior != null)
            {
                if (!behavior.Skippable)
                {
                    cursor = "talk_story";
                }
                else if ((uint)behavior.OfferKind < s_behaviorCursors.Length)
                {
                    cursor = s_behaviorCursors[(int)behavior.OfferKind];
                }
            }
        }
        Mouse.SetCursor(cursor, false);
    }

    public override void OnHotspotLeave()
    {
        if (!WindowManager.HasCapture())
        {
            Mouse.SetCursor("arrow", false);
            Hover = false;
            ToolTip.HideWindow();
        }
    }

    public void OpenVendorWindow()
    {
        switch (Vendor)
        {
            case CharacterVendor.Trader:
                NavBar.SelectEntryOfBehavior(HotspotBehavior.StartDealer);
                break;
            case CharacterVendor.ShipDealer:
                NavBar.SelectEntryOfBehavior(HotspotBehavior.StartShipDealer);
                break;
            case CharacterVendor.EquipmentDealer:
                NavBar.SelectEntryOfBehavior(HotspotBehavior.StartEquipDealer);
                break;
        }
    }

    public override void OnHotspotClick()
    {
        if (WindowManager.HasCapture())
        {
            return;
        }

        OnHotspotLeave();

        ReputationGroupId faction = Properties.Affiliation;
        if (faction != ReputationGroupId.None)
        {
            VisitState state = default;
            Player.GetVisitedState(faction.Value, ref state);
            if (!state.HasFlag(VisitState.Seen))
            {
                state |= VisitState.Seen | VisitState.Faction;
                Player.SetVisitedState(faction.Value, state, true);
            }
        }

        if (NavBar.OpenDealerFor(this, Vendor) || ScriptedState != ScriptedState.Own)
        {
            return;
        }

        if (Properties.Behavior != -1)
        {
            StartBehavior(this, RequiredOwnerRoom, Place, (uint)Properties.Behavior, aborted => OnBehaviorEnded(this, aborted));
            ClientMain.Server.SelectGameflowObject(Properties.GetKey(), Player.ClientId);
        }
        else
        {
            OpenVendorWindow();
        }
    }
}

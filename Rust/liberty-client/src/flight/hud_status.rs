use crate::ClientMain;
use crate::common::FrameTiming;
use crate::common::Letterbox;
use crate::common::ResourceStrings;
use crate::common::TextAlignment;
use crate::common::WString;
use crate::flight::ActivateMode;
use crate::flight::ClientShip;
use crate::flight::HardpointGroup;
use crate::flight::Hud;
use crate::flight::HudItemState;
use crate::flight::HudObjectText;
use crate::flight::HudTargetBase;
use crate::flight::HudTargetBaseBase;
use crate::flight::HudTargetableObjects;
use crate::flight::IHudItem;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::ObjectTextLines;
use crate::flight::PlayerControls;
use crate::flight::RepairItems;
use crate::flight::SeekingWeaponKind;
use crate::flight::ShipKeyCommand;
use crate::flight::Space;
use crate::flight::WeaponEntry;
use crate::flight::WeaponGroups;
use crate::flight::hud_target_base_delete;
use crate::flight::hud_target_base_draw;
use crate::flight::hud_target_base_handle_message;
use crate::flight::hud_target_base_update;
use crate::flight::is_sender;
use crate::interface::ButtonMoverState;
use crate::interface::ButtonScalerState;
use crate::interface::ButtonSpec;
use crate::interface::ControlNotification;
use crate::interface::EventIHandler;
use crate::interface::HardpointTypes;
use crate::interface::IButtonMover;
use crate::interface::IButtonScaler;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::InterfaceSound;
use crate::interface::InterfaceSoundId;
use crate::interface::KeyBinding;
use crate::interface::KeyMap;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::MouseRay;
use crate::interface::ScrollRange;
use crate::interface::StaticSpec;
use crate::interface::TextControl;
use crate::interface::TextSpec;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowEventType;
use crate::interface::WindowSize;
use crate::screens::NeuroNet;
use crate::screens::Player;
use crate::screens::ToolTip;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_files::text::AsciiLowerCaseComparer;
use liberty_game::ResourceFormat;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeId;
use liberty_game::common::ArchetypeMunitionSeekerType;
use liberty_game::common::Equip;
use liberty_game::common::EquipType;
use liberty_game::common::EquippedObject;
use liberty_game::common::EquippedObjectBase;
use liberty_game::common::ExternalEquip;
use liberty_game::common::FormattedStringIds;
use liberty_game::common::GoodList;
use liberty_game::common::GunEquip;
use liberty_game::common::HardpointType;
use liberty_game::common::LauncherEquipBase;
use liberty_game::common::Loot;
use liberty_game::common::ObjectType;
use liberty_game::common::ReadOnlySpaceObject;
use liberty_game::common::Ship;
use liberty_game::common::SimpleObject;
use liberty_game::common::SimpleObjectBase;
use liberty_game::common::SpaceObject;
use liberty_game::common::StringId;
use liberty_game::common::SubObjectIds;
use liberty_game::common::ai::BehaviorType;
use liberty_game::common::ai::DockingPortKind;
use liberty_game::server::InterfaceState;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::OnceCell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {

    static HUD_STATUS_INSTANCE: RefCell<Option<Rc<HudStatus>>> = RefCell::new(Default::default());
    static HUD_STATUS_AUTO_LEVEL: Cell<bool> = const { Cell::new(true) };
    static HUD_STATUS_AUTO_AVOIDANCE: Cell<bool> = Cell::new(Default::default());
    static HUD_STATUS_LAST_HUD_SHOWN: Cell<bool> = Cell::new(Default::default());
    static HUD_STATUS_LAST_HUD_MOUSE_STEERING: Cell<bool> = Cell::new(Default::default());
}

pub struct HudStatus {
    pub this: Weak<Self>,
    pub base: HudTargetBaseBase,
    pub groups_pending: Cell<bool>,
    pub fire_all_group: Cell<i32>,
    pub name_texts: RefCell<Vec<Rc<dyn TextControl>>>,
    pub number_texts: RefCell<Vec<Rc<dyn TextControl>>>,
    pub ammo_texts: RefCell<Vec<Rc<dyn TextControl>>>,
    pub close_button: OnceCell<Rc<dyn WindowControl>>,
    pub seconds_since_refresh: Cell<f32>,
    pub weapons: RefCell<Vec<Rc<WeaponEntry>>>,
    pub minimized_frame: OnceCell<Rc<dyn WindowControl>>,
    pub weapon_list_shown: Cell<bool>,
    pub rows_show_weapon_list: Cell<bool>,
    pub repair_button: OnceCell<Rc<dyn WindowControl>>,
    pub repair_count_text: OnceCell<Rc<dyn WindowControl>>,
    pub battery_button: OnceCell<Rc<dyn WindowControl>>,
    pub battery_count_text: OnceCell<Rc<dyn WindowControl>>,
    pub turret_view: Cell<bool>,
    pub rear_view: Cell<bool>,
    pub mode_text: OnceCell<Rc<dyn WindowControl>>,
    pub cancel_text: OnceCell<Rc<dyn WindowControl>>,
    pub weapon_scroll: OnceCell<Rc<dyn WindowControl>>,
    pub first_weapon: Cell<u32>,
    pub interface_state_pending: Cell<bool>,
    pub mode_text_shown: Cell<bool>,
    pub trade_lane_name: Rc<WString>,
    pub loot_button: OnceCell<Rc<dyn WindowControl>>,
    pub hardpoint_groups: RefCell<Vec<Rc<HardpointGroup>>>,
    pub button_scaler_state: Rc<ButtonScalerState>,
}

impl HudStatus {
    const KEY_EVENTS: [UserCommand; 59] = [
        UserCommand::Status,
        UserCommand::LaunchMissiles,
        UserCommand::LaunchTorpedos,
        UserCommand::LaunchCruiseDisruptors,
        UserCommand::LaunchMines,
        UserCommand::LaunchCountermeasures,
        UserCommand::Afterburn,
        UserCommand::AfterburnOn,
        UserCommand::AfterburnOff,
        UserCommand::ToggleAutoLevel,
        UserCommand::ToggleAutoAvoidance,
        UserCommand::SwitchToPlayerShip,
        UserCommand::SwitchToWeaponList,
        UserCommand::FireWeapon1,
        UserCommand::FireWeapon2,
        UserCommand::FireWeapon3,
        UserCommand::FireWeapon4,
        UserCommand::FireWeapon5,
        UserCommand::FireWeapon6,
        UserCommand::FireWeapon7,
        UserCommand::FireWeapon8,
        UserCommand::FireWeapon9,
        UserCommand::FireWeapon10,
        UserCommand::ToggleWeapon1,
        UserCommand::ToggleWeapon2,
        UserCommand::ToggleWeapon3,
        UserCommand::ToggleWeapon4,
        UserCommand::ToggleWeapon5,
        UserCommand::ToggleWeapon6,
        UserCommand::ToggleWeapon7,
        UserCommand::ToggleWeapon8,
        UserCommand::ToggleWeapon9,
        UserCommand::ToggleWeapon10,
        UserCommand::FireWeaponGroup1,
        UserCommand::FireWeaponGroup2,
        UserCommand::FireWeaponGroup3,
        UserCommand::FireWeaponGroup4,
        UserCommand::FireWeaponGroup5,
        UserCommand::FireWeaponGroup6,
        UserCommand::AssignWeaponGroup1,
        UserCommand::AssignWeaponGroup2,
        UserCommand::AssignWeaponGroup3,
        UserCommand::AssignWeaponGroup4,
        UserCommand::AssignWeaponGroup5,
        UserCommand::AssignWeaponGroup6,
        UserCommand::WeaponGroup1,
        UserCommand::WeaponGroup2,
        UserCommand::WeaponGroup3,
        UserCommand::WeaponGroup4,
        UserCommand::WeaponGroup5,
        UserCommand::WeaponGroup6,
        UserCommand::RepairHealth,
        UserCommand::RepairShield,
        UserCommand::Cancel,
        UserCommand::RemappableLeft,
        UserCommand::RemappableRight,
        UserCommand::RemappableUp,
        UserCommand::RemappableDown,
        UserCommand::CollectLoot,
    ];
    const REPAIR_BUTTON_PLACES: [Vector; 3] = [
        Vector {
            x: 0.341,
            y: -0.371,
            z: 0.0,
        },
        Vector {
            x: 0.341,
            y: -0.4,
            z: 0.0,
        },
        Vector {
            x: 0.3,
            y: -0.171,
            z: 0.0,
        },
    ];
    const REPAIR_COUNT_PLACES: [Vector; 3] = [
        Vector {
            x: 0.347,
            y: -0.359,
            z: 0.0,
        },
        Vector {
            x: 0.347,
            y: -0.4,
            z: 0.0,
        },
        Vector {
            x: 0.306,
            y: -0.16,
            z: 0.0,
        },
    ];
    const BATTERY_BUTTON_PLACES: [Vector; 3] = [
        Vector {
            x: 0.397,
            y: -0.371,
            z: 0.0,
        },
        Vector {
            x: 0.397,
            y: -0.4,
            z: 0.0,
        },
        Vector {
            x: 0.357,
            y: -0.171,
            z: 0.0,
        },
    ];
    const BATTERY_COUNT_PLACES: [Vector; 3] = [
        Vector {
            x: 0.404,
            y: -0.359,
            z: 0.0,
        },
        Vector {
            x: 0.404,
            y: -0.4,
            z: 0.0,
        },
        Vector {
            x: 0.365,
            y: -0.16,
            z: 0.0,
        },
    ];
    pub fn instance() -> Option<Rc<HudStatus>> {
        Self::with_instance(|cell| cell.borrow().clone())
    }
    fn repair_controls(&self) -> [(&Rc<dyn WindowControl>, [Vector; 3]); 4] {
        [
            (
                self.repair_button.get().unwrap(),
                Self::REPAIR_BUTTON_PLACES,
            ),
            (
                self.repair_count_text.get().unwrap(),
                Self::REPAIR_COUNT_PLACES,
            ),
            (
                self.battery_button.get().unwrap(),
                Self::BATTERY_BUTTON_PLACES,
            ),
            (
                self.battery_count_text.get().unwrap(),
                Self::BATTERY_COUNT_PLACES,
            ),
        ]
    }
    fn row_texts(&self, row: i32) -> [Rc<dyn TextControl>; 3] {
        let row = row as usize;
        [
            self.number_texts.borrow()[row].clone(),
            self.name_texts.borrow()[row].clone(),
            self.ammo_texts.borrow()[row].clone(),
        ]
    }
    fn show_rows(&self, shown: bool) {
        for row in 0..Self::WEAPON_ROW_COUNT {
            for text in self.row_texts(row) {
                text.set_shown(shown);
            }
        }
        self.weapon_scroll.get().unwrap().set_shown(shown);
    }
    fn clamp_first_weapon(&self) {
        let count = self.weapons.borrow().len() as i32;
        let max_first_weapon = if count > Self::WEAPON_ROW_COUNT {
            count - Self::WEAPON_ROW_COUNT
        } else {
            0
        };
        if self.first_weapon.get() as i32 > max_first_weapon {
            self.first_weapon.set(max_first_weapon as u32);
        }
    }
    fn player_ship() -> Option<Rc<Ship>> {
        Ship::cast_game_object_2(
            Space::get_player()
                .and_then(|player| player.common_object())
                .as_ref(),
        )
    }
    fn moving_or_scaling(&self) -> bool {
        IButtonMover::is_active(self) || IButtonScaler::is_active(self)
    }
    pub fn with_instance<R>(f: impl FnOnce(&RefCell<Option<Rc<HudStatus>>>) -> R) -> R {
        HUD_STATUS_INSTANCE.with(f)
    }
    pub const IDS_PLAYER_STATUS: StringId = StringId(1023);
    pub const IDS_START_NANOBOTS: StringId = StringId(1086);
    pub const IDS_NANOBOTS_AVAILABLE: StringId = StringId(1202);
    pub const IDS_USE_SHIELD_BATTERY: StringId = StringId(1205);
    pub const IDS_SHIELD_BATTERIES_AVAILABLE: StringId = StringId(1203);
    pub const IDS_COLLECT_LOOT: StringId = StringId(930);
    pub const IDS_DOCKING: StringId = StringId(1595);
    pub const IDS_TURRET_VIEW: StringId = StringId(1557);
    pub const IDS_TURRET_VIEW_MOUSE_FLIGHT: StringId = StringId(1587);
    pub const IDS_REAR_VIEW: StringId = StringId(1579);
    pub const IDS_MOUSE_FLIGHT: StringId = StringId(1580);
    pub const IDS_PRESS_TO_RETURN_TO_FREE_FLIGHT: StringId = StringId(1581);
    pub const WEAPON_ROW_COUNT: i32 = 10;
    pub const MAX_FIRED_WEAPONS: i32 = 32;
    pub const MAX_SHOWN_REPAIR_COUNT: i32 = 999;
    pub const REFRESH_INTERVAL: f32 = 1.0;
    pub const LOOT_RANGE_SQUARED: f32 = 1000000.0;
    pub fn auto_level() -> bool {
        HUD_STATUS_AUTO_LEVEL.with(Cell::get)
    }
    pub fn set_auto_level(value: bool) {
        HUD_STATUS_AUTO_LEVEL.with(|cell| cell.set(value));
    }
    pub fn auto_avoidance() -> bool {
        HUD_STATUS_AUTO_AVOIDANCE.with(Cell::get)
    }
    pub fn set_auto_avoidance(value: bool) {
        HUD_STATUS_AUTO_AVOIDANCE.with(|cell| cell.set(value));
    }
    pub fn last_hud_shown() -> bool {
        HUD_STATUS_LAST_HUD_SHOWN.with(Cell::get)
    }
    pub fn set_last_hud_shown(value: bool) {
        HUD_STATUS_LAST_HUD_SHOWN.with(|cell| cell.set(value));
    }
    pub fn last_hud_mouse_steering() -> bool {
        HUD_STATUS_LAST_HUD_MOUSE_STEERING.with(Cell::get)
    }
    pub fn set_last_hud_mouse_steering(value: bool) {
        HUD_STATUS_LAST_HUD_MOUSE_STEERING.with(|cell| cell.set(value));
    }
    fn unset() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: HudTargetBaseBase::new(),
            groups_pending: Cell::new(false),
            fire_all_group: Cell::new(0),
            name_texts: RefCell::new(Vec::new()),
            number_texts: RefCell::new(Vec::new()),
            ammo_texts: RefCell::new(Vec::new()),
            close_button: OnceCell::new(),
            seconds_since_refresh: Cell::new(0.0),
            weapons: RefCell::new(Vec::new()),
            minimized_frame: OnceCell::new(),
            weapon_list_shown: Cell::new(false),
            rows_show_weapon_list: Cell::new(false),
            repair_button: OnceCell::new(),
            repair_count_text: OnceCell::new(),
            battery_button: OnceCell::new(),
            battery_count_text: OnceCell::new(),
            turret_view: Cell::new(false),
            rear_view: Cell::new(false),
            mode_text: OnceCell::new(),
            cancel_text: OnceCell::new(),
            weapon_scroll: OnceCell::new(),
            first_weapon: Cell::new(0),
            interface_state_pending: Cell::new(false),
            mode_text_shown: Cell::new(false),
            trade_lane_name: WString::new(),
            loot_button: OnceCell::new(),
            hardpoint_groups: RefCell::new(Vec::new()),
            button_scaler_state: ButtonScalerState::new(),
        })
    }
    #[cfg(feature = "testing")]
    pub fn set_unset_instance() {
        Self::with_instance(|cell| *cell.borrow_mut() = Some(Self::unset()));
    }
    pub fn new() -> Rc<Self> {
        let status = Self::unset();
        Self::with_instance(|cell| *cell.borrow_mut() = Some(status.clone()));
        let base = &status.base;
        base.open_position.set(Vector::new(0.295, -0.367, 0.0));
        status.weapon_list_shown.set(true);
        status.rows_show_weapon_list.set(true);
        status.setup(None, None);
        base.base.base.set_name(Some("HUD_Status".to_string()));
        base.view_center.set(Vector::new(0.418, -0.29, -1.0));
        *base.base.base.r#type.borrow_mut() = Some("HUD_Status".to_string());
        base.view_half_width.set(0.11);
        base.view_half_height.set(0.11);
        status.groups_pending.set(true);
        status.fire_all_group.set(0);
        status.seconds_since_refresh.set(Self::REFRESH_INTERVAL);
        status.turret_view.set(false);
        status.rear_view.set(false);
        status.first_weapon.set(0);

        for event in Self::KEY_EVENTS {
            EventIHandler::add(&*status, event);
        }

        status.mode_text_shown.set(false);
        status.interface_state_pending.set(true);
        status
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn toggle_weapon(&self, id: u16) {
        let Some(equipment) = self
            .get_equipment(id)
            .filter(|equipment| LauncherEquipBase::cast_equip_2(Some(equipment)).is_some())
        else {
            return;
        };

        InterfaceSound::play_or_restart(InterfaceSoundId::WeaponSelect);
        let command = ShipKeyCommand::new();
        command.event.set(UserCommand::ActivateItem);
        command.mode.set(ActivateMode::Toggle);
        command.equipment.set(id);
        Space::handle_key_command(&command);

        let ship = Ship::cast_game_object_2(
            self.watched_object()
                .and_then(|object| object.common_object())
                .as_ref(),
        )
        .expect("A required object is missing.");
        let simple = ship
            .get_target()
            .and_then(|target| SimpleObjectBase::cast(target.get_common_object().as_ref()));
        if equipment.is_active()
            && let Some(gun) = GunEquip::cast_equip_3(Some(&equipment))
        {
            gun.set_target(simple.as_ref(), ship.sub_target.get());
        }
        let groups = WeaponGroups::instance();
        groups.store(groups.current.get());
    }
    pub fn fire_kind(&self, kind: EquipType) {
        let Some(object) = Space::get_player() else {
            return;
        };
        let Some(equipped_object) =
            EquippedObjectBase::cast_game_object(object.common_object().as_ref())
        else {
            return;
        };

        let mut ids = Vec::new();
        for equipment in equipped_object
            .equipped_object_base()
            .equip_manager
            .equipment(kind, false)
        {
            if ids.len() >= Self::MAX_FIRED_WEAPONS as usize {
                break;
            }
            ids.push(equipment.get_id());
        }
        if !ids.is_empty() {
            object.fire_weapons(&ids, ids.len() as u32, None, Player::client_id());
        }
    }
    pub fn fire_weapon(&self, index: u32) {
        let Some(weapon) = self.weapons.borrow().get(index as usize).cloned() else {
            return;
        };
        let Some(object) = Space::get_player() else {
            return;
        };
        let aim = HudTargetableObjects::required().aim.get();
        object.fire_weapons(&[weapon.sub_object], 1, Some(aim), Player::client_id());
    }
    pub fn toggle_listed_weapon(&self, index: u32) {
        let Some(weapon) = self.weapons.borrow().get(index as usize).cloned() else {
            return;
        };
        self.toggle_weapon(weapon.sub_object);
        self.seconds_since_refresh.set(Self::REFRESH_INTERVAL);
    }
    pub fn choose_group(&self, group: i32) {
        let groups = WeaponGroups::instance();
        groups.store(groups.current.get());
        groups.current.set(group);
        groups.activate(group);
        self.fire_all_group.set(group);
        self.seconds_since_refresh.set(Self::REFRESH_INTERVAL);
    }
    pub fn store_group(&self, group: i32) {
        WeaponGroups::instance().store(group);
    }
    pub fn show_mode_texts(&self) {
        let mut tradelane = false;
        let mut formation = false;
        if let Some(ship) = Self::player_ship() {
            if ship.is_using_tradelane() {
                tradelane = true;
            }
            if ship
                .get_behavior_interface()
                .is_some_and(|behavior| behavior.current_behavior.get() == BehaviorType::Formation)
            {
                formation = true;
            }
        }

        let turret_view = self.turret_view.get();

        let (hide_cancel_text, hide_mode_text) =
            if !turret_view && (Hud::is_shown() || formation) && !tradelane {
                (
                    true,
                    !self.rear_view.get() && (!Hud::is_mouse_steering() || formation),
                )
            } else {
                (false, false)
            };
        let mode_text = self.mode_text.get().unwrap();
        let cancel_text = self.cancel_text.get().unwrap();
        mode_text.set_shown(!hide_mode_text);
        cancel_text.set_shown(!hide_cancel_text);
        if hide_mode_text {
            return;
        }

        if turret_view {
            mode_text.replace_text_ids(if Hud::is_shown() {
                Self::IDS_TURRET_VIEW
            } else {
                Self::IDS_TURRET_VIEW_MOUSE_FLIGHT
            });
        } else if self.rear_view.get() {
            mode_text.replace_text_ids(Self::IDS_REAR_VIEW);
        } else if tradelane {
            mode_text.hide();
        } else {
            mode_text.replace_text_ids(Self::IDS_MOUSE_FLIGHT);
        }
        if tradelane {
            return;
        }

        let format = ResourceStrings::load(
            Self::IDS_PRESS_TO_RETURN_TO_FREE_FLIGHT,
            NeuroNet::BUFFER_SIZE,
        );
        let mut key = "???".to_string();
        let command = if turret_view {
            UserCommand::AutoTurret
        } else if !Hud::is_shown() {
            UserCommand::TurnShip
        } else {
            UserCommand::Cancel
        };
        let binding = KeyBinding::new();
        if KeyMap::find_binding(command, &binding) {
            KeyMap::get_key_name(&binding, &mut key, 256);
        }
        let text = ResourceFormat::format_wide(&format, &[key.into()]);
        cancel_text.replace_text(Some(&text));
    }
    pub fn fire_group(&self, group: i32) {
        let Some(player) = Space::get_player() else {
            return;
        };
        let aim = HudTargetableObjects::required().aim.get();
        if group == self.fire_all_group.get() {
            player.fire_weapons(&[], 0, Some(aim), Player::client_id());
        } else {
            let mut ids = [0u16; 16];
            let count = WeaponGroups::instance().get_weapons(group, &mut ids, 16);
            if count > 0 {
                player.fire_weapons(&ids, count as u32, Some(aim), Player::client_id());
            }
        }
    }
    pub fn fire_seeking(&self, kind: SeekingWeaponKind) {
        let Some(player) = Space::get_player() else {
            return;
        };
        let Some(ship) = Ship::cast_game_object_2(player.common_object().as_ref()) else {
            return;
        };

        let mut weapons = Vec::new();
        for gun in ship
            .equipped_object_base()
            .equip_manager
            .equipment(EquipType::Gun, false)
        {
            let gun = gun
                .downcast::<GunEquip>()
                .expect("Specified cast is not valid.");
            if weapons.len() >= Self::MAX_FIRED_WEAPONS as usize {
                break;
            }
            if gun.munition_archetype().seeker.get() == ArchetypeMunitionSeekerType::None {
                continue;
            }

            let mut torpedo = false;
            let mut disruptor = false;
            if gun.munition_archetype().cruise_disruptor.get() {
                disruptor = true;
            } else {
                let hardpoint = gun.get_parent_hardpoint_name().value();
                let archetype = ship.ship_archetype();
                for hardpoint_type in archetype.hardpoint_types.borrow().iter() {
                    if matches!(
                        hardpoint_type.r#type.get(),
                        HardpointType::Torpedo
                            | HardpointType::TorpedoSpecial1
                            | HardpointType::TorpedoSpecial2
                    ) && hardpoint_type
                        .hardpoints
                        .borrow()
                        .iter()
                        .any(|name| eq_ignore_case(&name.value(), &hardpoint))
                    {
                        torpedo = true;
                    }
                }
            }

            let fire = match kind {
                SeekingWeaponKind::Missile => !torpedo && !disruptor,
                SeekingWeaponKind::Torpedo => torpedo,
                SeekingWeaponKind::CruiseDisruptor => disruptor,
            };
            if fire {
                weapons.push(gun.get_id());
            }
        }

        if !weapons.is_empty() {
            let aim = HudTargetableObjects::required().aim.get();
            player.fire_weapons(
                &weapons,
                weapons.len() as u32,
                Some(aim),
                Player::client_id(),
            );
        }
    }
    pub fn find_weapon_group(&self, hardpoint: Option<&str>) -> i32 {
        let Some(hardpoint) = hardpoint else {
            return 0;
        };
        if let Some(known) = self
            .hardpoint_groups
            .borrow()
            .iter()
            .find(|known| known.hardpoint == hardpoint)
        {
            return known.group;
        }

        let archetype_id = Player::ship_archetype();
        if archetype_id == ArchetypeId::none() {
            return 0;
        }
        let Some(ship) = Archetype::get_ship(archetype_id) else {
            return 0;
        };

        let mut types = Vec::new();
        for hardpoint_type in ship.hardpoint_types.borrow().iter() {
            for name in hardpoint_type.hardpoints.borrow().iter() {
                if eq_ignore_case(hardpoint, &name.value()) {
                    types.push(hardpoint_type.r#type.get());
                }
            }
        }
        if types.is_empty() {
            return 0;
        }

        let mut group = 0;
        let mut highest_type = HardpointType::None;
        for type_index in 0..HardpointTypes::get_count() {
            let r#type = HardpointTypes::get(type_index);
            for known in &types {
                if r#type == *known && r#type as i32 > highest_type as i32 {
                    highest_type = r#type;
                    group = type_index;
                }
            }
        }
        self.hardpoint_groups
            .borrow_mut()
            .push(HardpointGroup::new(hardpoint.to_string(), group));
        group
    }
    pub fn list_weapons(&self) {
        self.weapons.borrow_mut().clear();
        let mut unordered = Vec::new();
        if let Some(ship) = EquippedObjectBase::cast_game_object(
            Space::get_player()
                .and_then(|player| player.common_object())
                .as_ref(),
        ) {
            for equipment in ship
                .equipped_object_base()
                .equip_manager
                .equipment(EquipType::Launchers, false)
            {
                let launcher = LauncherEquipBase::cast_equip_2(Some(&equipment))
                    .expect("Specified cast is not valid.");
                let archetype = launcher.get_archetype();
                let hardpoint = if launcher.is_destroyed() {
                    None
                } else {
                    Some(launcher.get_parent_hardpoint_name().value())
                };
                let group = self.find_weapon_group(hardpoint.as_deref());
                unordered.push(WeaponEntry::new(
                    launcher.get_id(),
                    launcher.get_ammo_count(),
                    archetype.archetype_root_base().ids_name.get(),
                    launcher.is_active(),
                    hardpoint.as_deref(),
                    group,
                ));
            }
        }

        let count = unordered.len();
        loop {
            let mut sorted = true;
            for order_index in 0..count.saturating_sub(1) {
                let first = &unordered[order_index];
                let second = &unordered[order_index + 1];
                if first.group < second.group
                    || (first.group == second.group
                        && AsciiLowerCaseComparer::compare(&first.hardpoint, &second.hardpoint) < 0)
                {
                    unordered.swap(order_index, order_index + 1);
                    sorted = false;
                }
            }
            if sorted {
                break;
            }
        }

        unordered.reverse();
        *self.weapons.borrow_mut() = unordered;
    }
    pub fn show_weapon_list(&self) {
        self.list_weapons();
        self.clamp_first_weapon();
        let weapons = self.weapons.borrow().clone();

        let mut row = 0;
        for (weapon_index, entry) in weapons
            .iter()
            .enumerate()
            .skip(self.first_weapon.get() as usize)
        {
            let text = ResourceStrings::load(entry.ids_name, NeuroNet::BUFFER_SIZE);
            let [number_text, name_text, ammo_text] = self.row_texts(row);
            name_text.show();
            number_text.show();
            name_text.replace_text(Some(&text));

            number_text.set_text_ascii(&(weapon_index + 1).to_string());
            if entry.ammo >= 0 {
                ammo_text.show();
                ammo_text.set_text_ascii(&entry.ammo.to_string());
            } else {
                ammo_text.hide();
            }
            row += 1;
            if row >= Self::WEAPON_ROW_COUNT {
                break;
            }
        }
        self.weapon_scroll
            .get()
            .unwrap()
            .set_scroll_range(0, weapons.len() as i32 - 1);
        for row in row..Self::WEAPON_ROW_COUNT {
            for text in self.row_texts(row) {
                text.hide();
            }
        }
    }
    pub fn color_weapon_rows(&self) {
        self.list_weapons();
        self.clamp_first_weapon();
        let weapons = self.weapons.borrow().clone();

        let mut direction = Vector::default();
        MouseRay::pixel_direction(&mut direction);
        for (row, weapon) in
            (0..Self::WEAPON_ROW_COUNT).zip(weapons.iter().skip(self.first_weapon.get() as usize))
        {
            let mut color = if weapon.active {
                InterfaceColors::green()
            } else {
                InterfaceColors::light_blue()
            };
            let texts = self.row_texts(row);
            if texts.iter().any(|text| text.hit_test(direction)) && !NeuroNet::is_unavailable() {
                color = InterfaceColors::blink_color(color);
            }
            for text in texts {
                text.set_custom_color(color, true);
            }
        }
    }
    pub fn show_repair_counts(&self) {
        let shown_count = |id: ArchetypeId| {
            Player::find_cargo(id)
                .map_or(0, |item| item.count.get().min(Self::MAX_SHOWN_REPAIR_COUNT))
                .to_string()
        };
        self.repair_count_text
            .get()
            .unwrap()
            .replace_text(Some(&shown_count(RepairItems::nanobots_id())));
        self.battery_count_text
            .get()
            .unwrap()
            .replace_text(Some(&shown_count(RepairItems::batteries_id())));
    }
    pub fn has_loot_in_range(&self) -> bool {
        let Some(player) = Space::get_player().filter(|_| !PlayerControls::is_cruise_engaged())
        else {
            return false;
        };
        let Some(ship) = Ship::cast_game_object_2(player.common_object().as_ref()) else {
            return false;
        };
        if !ship
            .get_behavior_interface()
            .is_some_and(|behavior| behavior.port.get().steerable)
            || ship.is_using_tradelane()
        {
            return false;
        }

        let mut next = ObjectDatabase::first(ObjectKind::Loot);
        while let Some(loot) = next {
            let offset = loot.get_position() - player.get_position();
            if offset.magnitude_squared() < Self::LOOT_RANGE_SQUARED
                && ship.get_space_for_cargo_type(
                    &loot
                        .required_common_object()
                        .downcast::<Loot>()
                        .expect("Specified cast is not valid.")
                        .required_contents(),
                ) > 0
            {
                return true;
            }
            next = loot.client_game_object_base().next.borrow().clone();
        }
        false
    }
    pub fn tractor_loot(&self) {
        let Some(player) = Space::get_player() else {
            return;
        };

        let mut loot = Vec::new();
        let mut next = ObjectDatabase::first(ObjectKind::Loot);
        while let Some(object) = next {
            let offset = object.get_position() - player.get_position();
            if offset.magnitude_squared() < Self::LOOT_RANGE_SQUARED {
                let mut value = 0.0;
                if let Some(item) = Loot::cast_game_object(
                    ReadOnlySpaceObject::get_common_object(&*object).as_ref(),
                ) {
                    let archetype = item.required_contents();
                    let id = archetype.get_id();
                    if archetype.archetype_equipment_base().volume.get() == 0.0 {
                        value = 1.0e30;
                    } else if id == RepairItems::nanobots_id() || id == RepairItems::batteries_id()
                    {
                        value = 1.0e20;
                    } else if let Some(good) = GoodList::find_by_id(GoodList::get_good_id(id)) {
                        value = good.price.get();
                    }
                }
                loot.push((value, object.space_object_rc()));
            }
            next = object.client_game_object_base().next.borrow().clone();
        }

        loop {
            let mut sorted = true;
            for loot_index in 0..loot.len().saturating_sub(1) {
                if loot[loot_index].0 < loot[loot_index + 1].0 {
                    loot.swap(loot_index, loot_index + 1);
                    sorted = false;
                }
            }
            if sorted {
                break;
            }
        }

        if let Some(ship) = ClientShip::cast(&player) {
            let loot: Vec<Rc<dyn SpaceObject>> =
                loot.into_iter().map(|(_, object)| object).collect();
            ship.tractor_all(&loot);
        }
    }
    pub fn required() -> Rc<HudStatus> {
        Self::instance().expect("There is no status window.")
    }
}

impl LinkTree<dyn Window3D> for HudStatus {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for HudStatus {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        Self::with_instance(|cell| cell.take());
        self.trade_lane_name.delete();
        hud_target_base_delete(self);
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::flight::hud_target_base_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        crate::interface::window_control_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        crate::interface::window_control_turn_to(self, orientation)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        _setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        let none = Vector::new(0.0, 0.0, 0.0);
        let button_size = Vector::new(0.014, 0.014, 0.0);
        let base = &self.base.base;
        self.set_frame_window(self.create_static(
            Some("StatusBackground"),
            StaticSpec {
                model: Some("Interface\\hud\\HUD_shipinfo.cmp"),
                position: Vector::new(0.3387, -0.243, -0.91),
                hardpoint: None,
                size: none,
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        ));
        let _ = self.minimized_frame.set(self.create_static(
            Some("StatusMinimizedFrame"),
            StaticSpec {
                model: Some("Interface\\hud\\HUD_shipinfo_min.cmp"),
                position: Vector::new(0.4101, -0.37, -1.0),
                hardpoint: None,
                size: none,
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            },
        ));
        base.size.set(WindowSize::new_x_y_z(0.105, 0.02, 0.0));
        base.mouse_area_offset.set(Vector::new(0.4, -0.371, 0.0));
        self.set_open_button(self.create_button_control(
            Some("HudStatusOpen"),
            ButtonSpec {
                model: Some("interface\\hud\\hud_ShipInfo_button.3db"),
                toggled_model: None,
                sound: Some("ui_window_open"),
                event_name: None,
                offset: self.base.open_position.get(),
                hardpoint: None,
                size: Vector::new(0.02, 0.02, 0.0),
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: Self::IDS_PLAYER_STATUS,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        ));
        self.open_button().set_rotate(true);

        let small_text = |name: String,
                          x: f32,
                          y: f32,
                          width: f32,
                          height: f32,
                          ids: StringId,
                          alignment: TextAlignment| {
            let text = self.create_text(
                Some(&name),
                TextSpec {
                    font: Some("HudSmall"),
                    position: Vector::new(x, y, 0.0),
                    hardpoint: None,
                    width,
                    height,
                    ids,
                    justification: alignment,
                    tool_tip: StringId::None,
                },
                true,
            );
            text.set_clickable(true);
            text
        };
        for row in 0..Self::WEAPON_ROW_COUNT {
            let y = -0.199 - row as f32 * 0.018;
            let digit = StringId((FormattedStringIds::IDS_DIGITS.0 + 1).wrapping_add(row as _));
            self.number_texts.borrow_mut().push(small_text(
                format!("WeaponNumberText{row}"),
                0.27,
                y,
                0.02,
                0.018 - 0.001,
                digit,
                TextAlignment::Center,
            ));
            self.name_texts.borrow_mut().push(small_text(
                format!("WeaponText{row}"),
                0.288,
                y,
                0.165,
                0.018 - 0.001,
                StringId::None,
                TextAlignment::Near,
            ));
            self.ammo_texts.borrow_mut().push(small_text(
                format!("AmmoText{row}"),
                0.458,
                y,
                0.04,
                0.017,
                FormattedStringIds::IDS_DIGITS,
                TextAlignment::Near,
            ));
            for text in self.row_texts(row) {
                text.hide();
            }
        }

        let _ = self.close_button.set(self.create_button_control(
            Some("StatusCloseButton"),
            ButtonSpec {
                model: Some("interface\\NeuroNet\\Inventory\\x.3db"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: Vector::new(0.383, -0.307, -0.5),
                hardpoint: None,
                size: button_size,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: ResourceStrings::IDS_CLOSE,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        ));
        let _ = self.repair_button.set(self.create_button_control(
            Some("HudRepairButton"),
            ButtonSpec {
                model: Some("interface\\hud\\HUD_repairactivate.3db"),
                toggled_model: None,
                sound: Some("ui_item_select"),
                event_name: None,
                offset: Self::REPAIR_BUTTON_PLACES[0],
                hardpoint: None,
                size: button_size,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: Self::IDS_START_NANOBOTS,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::RepairHealth,
        ));
        let count_text = |name: &str, place: Vector, tool_tip: StringId| {
            let text = self.create_text(
                Some(name),
                TextSpec {
                    font: Some("HudSmall"),
                    position: place,
                    hardpoint: None,
                    width: 0.034,
                    height: 0.03,
                    ids: StringId::None,
                    justification: TextAlignment::Center,
                    tool_tip,
                },
                true,
            );
            text.replace_text(Some("123"));
            text
        };
        let _ = self.repair_count_text.set(count_text(
            "RepairCountText",
            Self::REPAIR_COUNT_PLACES[0],
            Self::IDS_NANOBOTS_AVAILABLE,
        ));
        let _ = self.battery_button.set(self.create_button_control(
            Some("UseBatteryButton"),
            ButtonSpec {
                model: Some("interface\\hud\\HUD_shieldgaugeicon.3db"),
                toggled_model: None,
                sound: Some("ui_item_select"),
                event_name: None,
                offset: Self::BATTERY_BUTTON_PLACES[0],
                hardpoint: None,
                size: button_size,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: Self::IDS_USE_SHIELD_BATTERY,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::RepairShield,
        ));
        let _ = self.battery_count_text.set(count_text(
            "BatteryCountText",
            Self::BATTERY_COUNT_PLACES[0],
            Self::IDS_SHIELD_BATTERIES_AVAILABLE,
        ));
        let _ = self.weapon_scroll.set(self.create_scroll(
            Some("WeaponListScroll"),
            Vector::new(0.49, -0.234, -1.0),
            0.016,
            0.118,
            ScrollRange {
                first: 0,
                last: 5,
                page: Self::WEAPON_ROW_COUNT,
            },
            false,
        ));
        self.set_buttons(true);

        let _ = self.mode_text.set(self.create_text(
            Some("SpecialModeText"),
            TextSpec {
                font: Some("PageHeader"),
                position: Vector::new(-0.513, -0.29, 0.0),
                hardpoint: None,
                width: 1.022,
                height: 0.03,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        ));
        let _ = self.cancel_text.set(self.create_text(
            Some("SpecialModeTextCancel"),
            TextSpec {
                font: Some("Normal"),
                position: Vector::new(-0.513, -0.321, 0.0),
                hardpoint: None,
                width: 1.028,
                height: 0.03,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        ));
        self.mode_text.get().unwrap().hide();
        self.cancel_text.get().unwrap().hide();
        self.list_weapons();

        let loot_button = self.create_button_control(
            Some("LootButton"),
            ButtonSpec {
                model: Some("interface\\HUD\\HUD_loot_bw.3db"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: Vector::new(0.21, -0.37, 0.0),
                hardpoint: None,
                size: button_size,
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: Self::IDS_COLLECT_LOOT,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::CollectLoot,
        );
        loot_button.hide();
        let _ = self.loot_button.set(loot_button);
        self.set_offset(Vector::new(0.0, 0.0, -1.0));
        self.move_to(base.base.transform.get().translation);
        self.setup_own(parent)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        if self.interface_state_pending.get() && self.base.shown_object.get().is_some() {
            self.interface_state_pending.set(false);
            if Hud::interface_state().contains(InterfaceState::StatusOpen)
                != self.base.is_open.get()
            {
                self.toggle();
            }
        }
        if Hud::is_shown() != Self::last_hud_shown() {
            self.show_mode_texts();
            Self::set_last_hud_shown(Hud::is_shown());
        }
        if Hud::is_mouse_steering() != Self::last_hud_mouse_steering() {
            self.show_mode_texts();
            Self::set_last_hud_mouse_steering(Hud::is_mouse_steering());
        }

        if let Some(ship) = Self::player_ship()
            && let Some(behavior) = ship.get_behavior_interface()
        {
            let mode_text = self.mode_text.get().unwrap();
            let cancel_text = self.cancel_text.get().unwrap();
            let show_lane_name = || {
                let name = self.trade_lane_name.value.borrow().clone();
                cancel_text.replace_text(name.as_deref());
                cancel_text.show();
            };
            if !behavior.port.get().steerable
                && !ship.is_using_tradelane()
                && behavior.port.get().kind != DockingPortKind::None
            {
                mode_text.replace_text_ids(Self::IDS_DOCKING);
                mode_text.show();
                cancel_text.hide();
                self.mode_text_shown.set(true);
                if let Some(target) = ship.get_target() {
                    let simple = target
                        .required_common_object()
                        .as_simple_object()
                        .expect("Specified cast is not valid.");
                    if simple.simple_object_base().r#type.get() == ObjectType::TradelaneRing
                        && HudObjectText::get(
                            &simple,
                            &self.trade_lane_name,
                            ObjectTextLines::Details,
                            false,
                        )
                    {
                        show_lane_name();
                    }
                }
            } else if self.mode_text_shown.get() || ship.is_using_tradelane() {
                if ship.is_using_tradelane() {
                    show_lane_name();
                    self.mode_text_shown.set(true);
                } else {
                    self.mode_text_shown.set(false);
                    mode_text.hide();
                    cancel_text.hide();
                    self.show_mode_texts();
                }
            }
        }

        hud_target_base_update(self);
        self.update_scales();
        let show_open_button = || {
            self.open_button()
                .set_shown(!(self.base.is_open.get() && !IButtonMover::is_active(self)))
        };
        if self.moving_or_scaling() {
            show_open_button();
            return;
        }

        if self.weapon_list_shown.get() != self.rows_show_weapon_list.get() {
            self.rows_show_weapon_list.set(self.weapon_list_shown.get());
            self.seconds_since_refresh.set(Self::REFRESH_INTERVAL);
            self.show_rows(self.weapon_list_shown.get());
        }

        if self.groups_pending.get() && self.base.shown_object.get().is_some() {
            self.groups_pending.set(false);
            let groups = WeaponGroups::instance();
            if groups.find(0) == -1 {
                groups.store(0);
                groups.current.set(0);
            } else {
                groups.activate(0);
            }
        }

        if self.base.item_state.target.get().is_some() {
            self.seconds_since_refresh
                .set(self.seconds_since_refresh.get() + FrameTiming::get_delta() as f32);
            if self.seconds_since_refresh.get() > Self::REFRESH_INTERVAL {
                self.seconds_since_refresh
                    .set(self.seconds_since_refresh.get() - Self::REFRESH_INTERVAL);
                if !self.moving_or_scaling() {
                    self.show_repair_counts();
                    self.loot_button
                        .get()
                        .unwrap()
                        .set_shown(self.has_loot_in_range());
                    if self.base.is_open.get() {
                        self.show_weapon_list();
                    }
                }
            }
        }
        show_open_button();
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        if mouse_event.key.get() == KeyMap::KEY_BUTTON0 {
            ToolTip::hide_window();
            if self.base.picked_sub_object.get() != SubObjectIds::NONE
                && mouse_event.r#type.get() == WindowEventType::Pressed
            {
                self.toggle_weapon(self.base.picked_sub_object.get());
            }
        }
        true
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        crate::interface::window_control_handle_command(self, command, sender, value)
    }
    fn draw(&self) {
        if Space::is_loading() || Letterbox::is_on() {
            return;
        }

        let loot_button = self.loot_button.get().unwrap();
        if self.moving_or_scaling() && loot_button.window3_d_base().visible.get() {
            loot_button.draw();
        }
        if IButtonScaler::is_active(self) {
            self.frame_window().draw();
        } else {
            self.color_weapon_rows();
            hud_target_base_draw(self);
        }
    }
}

impl WindowControl for HudStatus {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        match message {
            ControlNotification::Clicked => {
                if is_sender(sender, self.close_button.get().unwrap()) {
                    self.toggle();
                    return true;
                }

                for row in 0..Self::WEAPON_ROW_COUNT {
                    if self
                        .row_texts(row)
                        .iter()
                        .any(|text| is_sender(sender, text))
                    {
                        let weapon = self
                            .weapons
                            .borrow()
                            .get(self.first_weapon.get().wrapping_add(row as u32) as usize)
                            .cloned();
                        if let Some(weapon) = weapon {
                            self.toggle_weapon(weapon.sub_object);
                            self.seconds_since_refresh.set(Self::REFRESH_INTERVAL);
                        }
                        break;
                    }
                }
            }
            ControlNotification::ScrollChanged
                if !NeuroNet::is_unavailable()
                    && is_sender(sender, self.weapon_scroll.get().unwrap()) =>
            {
                self.first_weapon.set(value as u32);
                self.seconds_since_refresh.set(Self::REFRESH_INTERVAL);
            }
            _ => {}
        }
        hud_target_base_handle_message(self, message, sender, value)
    }
}

impl HudTargetBase for HudStatus {
    fn hud_target_base_base(&self) -> &HudTargetBaseBase {
        &self.base
    }
    fn hud_target_base_rc(&self) -> Rc<dyn HudTargetBase> {
        self.rc()
    }
    fn toggle(&self) {
        if self.moving_or_scaling() {
            return;
        }
        if !self.base.is_open.get() {
            IButtonMover::begin(self, HudTargetBaseBase::WINDOW_MOVE_TIME);
            IButtonMover::add(
                self,
                &self.open_button(),
                self.base.open_position.get(),
                Vector::new(0.371, -0.27, 0.0),
            );
            IButtonMover::add(
                self,
                self.minimized_frame.get().unwrap(),
                Vector::new(0.4101, -0.37, -1.0),
                Vector::new(0.4101, -0.4, -1.0),
            );
            for (control, [closed, hidden, _]) in self.repair_controls() {
                IButtonMover::add(self, control, closed, hidden);
            }
            self.seconds_since_refresh.set(Self::REFRESH_INTERVAL);
        } else {
            self.set_buttons(true);
            IButtonScaler::begin(self, HudTargetBaseBase::WINDOW_MOVE_TIME);
            IButtonScaler::add(self, Some(&self.frame_window()), 1.0, 0.1);
            self.show_rows(false);
        }
    }
    fn set_buttons(&self, collapsed: bool) {
        if self.weapon_list_shown.get() {
            self.show_rows(!collapsed);
        }
        self.frame_window().set_shown(!collapsed);
        self.close_button.get().unwrap().set_shown(!collapsed);
    }
}

impl IDataViewOwner for HudStatus {}

impl IButtonMover for HudStatus {
    fn button_mover_state(&self) -> Rc<ButtonMoverState> {
        crate::flight::hud_target_base_button_mover_state(self)
    }
    fn move_done(&self) {
        self.seconds_since_refresh.set(Self::REFRESH_INTERVAL);
        if !self.base.is_open.get() {
            self.set_buttons(true);
            self.open_button().hide();
            self.minimized_frame.get().unwrap().hide();
            IButtonScaler::begin(self, HudTargetBaseBase::WINDOW_MOVE_TIME);
            IButtonScaler::add(self, Some(&self.frame_window()), 0.1, 1.0);
            self.update_scales();
        } else {
            self.base.is_open.set(false);
            Hud::update_interface_state(Hud::interface_state() & !InterfaceState::StatusOpen);
            self.base
                .base
                .size
                .set(Vector::new(0.105, 0.02, 0.0).into());
            self.base
                .base
                .mouse_area_offset
                .set(Vector::new(0.4, -0.371, 0.0));
        }
    }
}

impl EventIHandler for HudStatus {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        if !ClientMain::has_server() {
            return false;
        }
        if NeuroNet::is_unavailable() {
            if event == UserCommand::Afterburn && !KeyMap::state().key_map_state_base().down.get() {
                PlayerControls::set_afterburner(false);
            }
            return false;
        }
        let Some(player) = Space::get_player().filter(|player| ClientShip::cast(player).is_some())
        else {
            return false;
        };
        let Some(ship) = Ship::cast_game_object_2(player.common_object().as_ref()) else {
            return false;
        };

        let look = |turret: UserCommand, flight: UserCommand| {
            if !self.rear_view.get() {
                KeyMap::send_event(
                    if self.turret_view.get() {
                        turret
                    } else {
                        flight
                    },
                    true,
                );
            }
        };
        let offset = |first: UserCommand, last: UserCommand| {
            (first.0..=last.0)
                .contains(&event.0)
                .then(|| event.0 - first.0)
        };
        match event {
            UserCommand::CollectLoot => self.tractor_loot(),
            UserCommand::RemappableLeft => {
                look(UserCommand::LookRotateCameraLeft, UserCommand::YRotate)
            }
            UserCommand::RemappableRight => {
                look(UserCommand::LookRotateCameraRight, UserCommand::YUnrotate)
            }
            UserCommand::RemappableUp => {
                look(UserCommand::LookRotateCameraUp, UserCommand::XRotate)
            }
            UserCommand::RemappableDown => {
                look(UserCommand::LookRotateCameraDown, UserCommand::XUnrotate)
            }
            UserCommand::MinimizeHud | UserCommand::Status => self.toggle(),
            UserCommand::LaunchMissiles => self.fire_seeking(SeekingWeaponKind::Missile),
            UserCommand::LaunchTorpedos => self.fire_seeking(SeekingWeaponKind::Torpedo),
            UserCommand::LaunchCruiseDisruptors => {
                self.fire_seeking(SeekingWeaponKind::CruiseDisruptor)
            }
            UserCommand::LaunchMines => self.fire_kind(EquipType::MineDropper),
            UserCommand::LaunchCountermeasures => self.fire_kind(EquipType::CountermeasureDropper),
            UserCommand::Afterburn => {
                KeyMap::send_event(
                    if KeyMap::state().key_map_state_base().down.get() {
                        UserCommand::AfterburnOn
                    } else {
                        UserCommand::AfterburnOff
                    },
                    false,
                );
            }
            UserCommand::AfterburnOn => PlayerControls::set_afterburner(true),
            UserCommand::AfterburnOff => PlayerControls::set_afterburner(false),
            UserCommand::ToggleAutoLevel => {
                Self::set_auto_level(!Self::auto_level());
                PlayerControls::set_auto_level(Self::auto_level());
            }
            UserCommand::ToggleAutoAvoidance => {
                Self::set_auto_avoidance(!Self::auto_avoidance());
                PlayerControls::set_auto_avoidance(Self::auto_avoidance());
            }
            UserCommand::SwitchToPlayerShip => {
                if !self.base.is_open.get() {
                    self.toggle();
                }
                self.weapon_list_shown.set(false);
                Hud::update_interface_state(Hud::interface_state() & !InterfaceState::WeaponList);
            }
            UserCommand::SwitchToWeaponList => {
                if !self.base.is_open.get() {
                    self.toggle();
                }
                self.weapon_list_shown.set(true);
                Hud::update_interface_state(Hud::interface_state() | InterfaceState::WeaponList);
            }
            UserCommand::RepairHealth => {
                let nanobots = Player::find_cargo(RepairItems::nanobots_id());
                if let Some(nanobots) = nanobots.filter(|_| ship.get_relative_health() != 1.0) {
                    player.use_item(
                        nanobots.get_id(),
                        nanobots.get_count() as u32,
                        Player::client_id(),
                    );
                    InterfaceSound::play_or_restart(InterfaceSoundId::UseNanobotsSuccess);
                } else {
                    InterfaceSound::play_or_restart(InterfaceSoundId::UseNanobotsFailure);
                }
            }
            UserCommand::RepairShield => {
                let batteries = Player::find_cargo(RepairItems::batteries_id());
                let has_damaged_shield = || {
                    ship.equipped_object_base()
                        .equip_manager
                        .equipment(EquipType::Shield, false)
                        .any(|candidate| {
                            candidate.get_relative_health() < 1.0
                                && candidate.get_max_hit_points() > 0.0
                        })
                };
                if let Some(batteries) = batteries.filter(|_| has_damaged_shield()) {
                    player.use_item(
                        batteries.get_id(),
                        batteries.get_count() as u32,
                        Player::client_id(),
                    );
                    InterfaceSound::play_or_restart(InterfaceSoundId::UseShieldBatterySuccess);
                } else {
                    InterfaceSound::play_or_restart(InterfaceSoundId::UseShieldBatteryFailure);
                }
            }
            _ => {
                if let Some(index) = offset(UserCommand::FireWeapon1, UserCommand::FireWeapon10) {
                    self.fire_weapon(index as u32);
                } else if let Some(index) =
                    offset(UserCommand::ToggleWeapon1, UserCommand::ToggleWeapon10)
                {
                    self.toggle_listed_weapon(index as u32);
                } else if let Some(group) =
                    offset(UserCommand::WeaponGroup1, UserCommand::WeaponGroup6)
                {
                    self.choose_group(group);
                } else if let Some(group) =
                    offset(UserCommand::FireWeaponGroup1, UserCommand::FireWeaponGroup6)
                {
                    self.fire_group(group);
                } else if let Some(group) = offset(
                    UserCommand::AssignWeaponGroup1,
                    UserCommand::AssignWeaponGroup6,
                ) {
                    self.store_group(group);
                } else {
                    return false;
                }
            }
        }
        true
    }
}

impl IButtonScaler for HudStatus {
    fn button_scaler_state(&self) -> Rc<ButtonScalerState> {
        self.button_scaler_state.clone()
    }
    fn scale_done(&self) {
        let minimized_frame = self.minimized_frame.get().unwrap();
        let base = &self.base.base;
        if !self.base.is_open.get() {
            self.base.is_open.set(true);
            Hud::update_interface_state(Hud::interface_state() | InterfaceState::StatusOpen);
            self.set_buttons(false);
            for (control, [_, _, open]) in self.repair_controls() {
                HudTargetBaseBase::set_control_offset(control, open);
            }
            if self.weapon_list_shown.get() {
                self.show_rows(true);
            }
            minimized_frame.hide();
            base.size.set(Vector::new(0.131, 0.117, 0.0).into());
            base.mouse_area_offset.set(Vector::new(0.376, -0.267, 0.0));
        } else {
            minimized_frame.show();
            IButtonMover::begin(self, HudTargetBaseBase::WINDOW_MOVE_TIME);
            IButtonMover::add(
                self,
                &self.open_button(),
                Vector::new(0.371, -0.27, 0.0),
                self.base.open_position.get(),
            );
            for (control, [closed, hidden, _]) in self.repair_controls() {
                HudTargetBaseBase::set_control_offset(control, hidden);
                IButtonMover::add(self, control, hidden, closed);
            }
            IButtonMover::add(
                self,
                minimized_frame,
                Vector::new(0.4101, -0.4, -1.0),
                Vector::new(0.4101, -0.37, -1.0),
            );
            self.seconds_since_refresh.set(Self::REFRESH_INTERVAL);
        }
    }
}

impl IHudItem for HudStatus {
    fn hud_item_rc(&self) -> Rc<dyn IHudItem> {
        self.rc()
    }
    fn item_state(&self) -> Rc<HudItemState> {
        crate::flight::hud_target_base_item_state(self)
    }
    fn delete(&self) {
        Window3D::delete(self);
    }
    fn set_target(&self, object: Option<&Rc<dyn SpaceObject>>) {
        self.base.item_state.target.copy_from(object);
        self.set_object(object);
        WeaponGroups::instance().set_ship(self.base.shown_object.get().as_ref());
    }
}

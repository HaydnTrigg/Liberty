use crate::f;
use crate::scenario::Scenario;
use crate::scenario::list_text;
use crate::state::number;
use crate::v;
use liberty_client::ClientConfig;
use liberty_client::ClientMain;
use liberty_client::ConfigOption;
use liberty_client::GameClient;
use liberty_client::LoginManager;
use liberty_client::bases::LocationController;
use liberty_client::flight::ClientObjectCast;
use liberty_client::flight::ClientShip;
use liberty_client::flight::CurrentSystem;
use liberty_client::flight::ObjectDatabase;
use liberty_client::flight::ObjectKind;
use liberty_client::flight::Space;
use liberty_client::interface::ControlNotification;
use liberty_client::interface::EventIHandler;
use liberty_client::interface::IWindowSetup;
use liberty_client::interface::KeyMap;
use liberty_client::interface::ListBox;
use liberty_client::interface::ListBoxBase;
use liberty_client::interface::RichTextEditWindow;
use liberty_client::interface::ToggleButtonControl;
use liberty_client::interface::UITextEdit;
use liberty_client::interface::UserCommand;
use liberty_client::interface::Window3D;
use liberty_client::interface::WindowCast;
use liberty_client::interface::WindowCommand;
use liberty_client::interface::WindowControl;
use liberty_client::interface::WindowKey;
use liberty_client::interface::WindowManager;
use liberty_client::screens::CommoditySetup;
use liberty_client::screens::DealerKind;
use liberty_client::screens::LoadSaveMode;
use liberty_client::screens::NeuroNetCommodityByBase;
use liberty_client::screens::NeuroNetConfirm;
use liberty_client::screens::NeuroNetDealer;
use liberty_client::screens::NeuroNetInventory;
use liberty_client::screens::NeuroNetInventoryBase;
use liberty_client::screens::NeuroNetLoadSave;
use liberty_client::screens::NeuroNetPlayerInfo;
use liberty_client::screens::NeuroNetRepair;
use liberty_client::screens::NeuroNetScanner;
use liberty_client::screens::NeuroNetShipTrader;
use liberty_client::screens::NeuroNetTrade;
use liberty_client::screens::Player;
use liberty_client::screens::TradeEquipmentList;
use liberty_client::screens::TradeListHardpoints;
use liberty_client::screens::TradeMode;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Vector;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeEquippedObject;
use liberty_game::common::ArchetypeId;
use liberty_game::common::BaseId;
use liberty_game::common::CacheString;
use liberty_game::common::CharacterId;
use liberty_game::common::ClientId;
use liberty_game::common::EquipmentItem;
use liberty_game::common::EquipmentItemList;
use liberty_game::common::GoodId;
use liberty_game::common::GoodList;
use liberty_game::common::ObjectId;
use liberty_game::common::PhysicsSystem;
use liberty_game::common::RenderDisplayListBase;
use liberty_game::common::Reputation;
use liberty_game::common::ReputationVibe;
use liberty_game::common::SpaceObject;
use liberty_game::common::StringId;
use liberty_game::common::SystemId;
use liberty_game::common::Universe;
use liberty_game::common::VisitState;
use liberty_game::network::PacketType;
use liberty_game::server::CharacterListPacket;
use liberty_game::server::CharacterSetCharacterInfo;
use liberty_game::server::IClient;
use liberty_game::server::PlayerStats;
use liberty_game::server::ReputationRelation;
use liberty_game::server::ShipCreateInfo;
use liberty_game::server::ShipTypeKills;
use liberty_game::server::TradeResult;
use liberty_platform::VirtualKey;
use std::cell::Cell;
use std::cell::RefCell;
use std::panic::AssertUnwindSafe;
use std::panic::catch_unwind;
use std::rc::Rc;

const FIRST_ITEM_ID: u16 = 34;

thread_local! {
    static CHARACTERS: RefCell<Vec<Rc<CharacterSetCharacterInfo>>> = const { RefCell::new(Vec::new()) };
    static FAILED_SAVES: Cell<u32> = const { Cell::new(0) };
    static STATS: RefCell<Rc<PlayerStats>> = RefCell::new(PlayerStats::new());
    static LIST: RefCell<Option<Rc<TradeEquipmentList>>> = const { RefCell::new(None) };
}

pub fn run(scenario: &Scenario, command: &str, a: &[&str]) -> bool {
    match command {
        "dealer" => {
            let kind = match a[0] {
                "commodities" => DealerKind::Commodities,
                "ships" => DealerKind::Ships,
                "equipment" => DealerKind::Equipment,
                _ => DealerKind::None,
            };
            NeuroNetInventoryBase::open_dealer(
                kind,
                a.get(1)
                    .map_or(GoodId::none(), |name| GoodId::from_nickname(Some(name))),
            );
        }
        "ship-dealer" => NeuroNetInventoryBase::open_ship_dealer(number(a[0])),
        "inventory" => inventory(
            scenario,
            &<dyn NeuroNetInventory>::cast_window(&scenario.window(a[0]))
                .expect("not an inventory"),
        ),
        "models" => models(scenario, &scenario.window(a[0]), 1),
        "listboxes" => list_boxes(scenario, &scenario.window(a[0])),
        "tip" => notify(scenario, a, ControlNotification::HandlesToolTip),
        "hover" => notify(
            scenario,
            a,
            if a[2] == "enter" {
                ControlNotification::MouseEnter
            } else {
                ControlNotification::MouseLeave
            },
        ),
        "toggled" => {
            let toggle = ToggleButtonControl::cast_window(
                &scenario
                    .control(&scenario.window(a[0]), a[1])
                    .window3_d_rc(),
            )
            .expect("not a toggle button");
            toggle.state.set(!toggle.state.get());
            notify(scenario, a, ControlNotification::ToggleChanged);
        }
        "edit" => {
            let text = a.get(1).map(|text| text.replace('_', " "));
            scenario
                .window(a[0])
                .as_control()
                .expect("not a control")
                .on_edit_changed(text.as_deref());
        }
        "event-handler" => {
            let handled =
                event_handler(&scenario.window(a[0])).handle(KeyMap::find_event(Some(a[1])));
            scenario.line(&format!("handled {handled}"));
        }
        "digit" => {
            let state = WindowKey {
                released: true,
                down: false,
            };
            scenario.line(&format!(
                "handled {}",
                scenario
                    .window(a[0])
                    .on_key(VirtualKey(number(a[1])), state)
            ));
        }
        "vendor-close" => scenario
            .window(a[0])
            .as_control()
            .expect("not a control")
            .close_vendor_window(),
        "show" => scenario.window(a[0]).show(),
        "login" => LoginManager::create(),
        "click-if" => {
            if let Some(window) =
                WindowManager::find(Some(a[0])).and_then(|window| window.as_control())
                && let Some(button) = window.find_child(Some(a[1]))
            {
                scenario.line(&format!(
                    "handled {}",
                    window.handle_message(ControlNotification::Clicked, Some(&button), 0)
                ));
            }
        }
        "stock-set" => {
            let locations = LocationController::instance();
            let good = locations
                .require_market(locations.current_base.get())
                .find_good(GoodId::from_nickname(Some(a[0])))
                .expect("no such good");
            good.count.set(number(a[1]));
        }
        "double-click-item" => {
            scenario.line(&format!(
                "handled {}",
                scenario.window(a[0]).handle_command(
                    WindowCommand::ItemDoubleClicked,
                    None,
                    number(a[1])
                )
            ));
        }
        "repair-needed" => scenario.line(&format!("needed {}", NeuroNetRepair::is_needed())),
        "hud" => {
            ClientConfig::current().debug_option_values.borrow_mut()[ConfigOption::Hud as usize] =
                (a[0] == "on") as i32
        }
        "no-ship" => {
            Player::set_ship_archetype_archetype_id(ArchetypeId::none());
            Player::set_equipment_equipment_item_list(&EquipmentItemList::new());
        }
        "edit-text" => {
            let edit = UITextEdit::cast_window(
                &scenario
                    .control(&scenario.window(a[0]), a[1])
                    .window3_d_rc(),
            )
            .expect("not a text edit");
            RichTextEditWindow::set_text(&*edit, &a[2..].join(" "));
        }
        "stackable-cancel" => {
            scenario.line(&format!(
                "handled {}",
                event_handler(&scenario.window(a[0])).handle(UserCommand::StackableCancel)
            ));
        }
        "show-at" => {
            scenario
                .window(a[0])
                .as_control()
                .expect("not a control")
                .show_at(Vector::new(number(a[1]), number(a[2]), number(a[3])));
        }
        "leave-base" => LocationController::instance()
            .current_base
            .set(BaseId::none()),
        "room" => {
            let locations = LocationController::instance();
            locations
                .current_room
                .set(locations.required_current_base_data().start_location.get());
        }
        "hull" => Player::set_hull_status(number(a[0])),
        "ship-groups" => {
            let mut groups = Vec::new();
            Archetype::get_ship(Player::ship_archetype())
                .expect("no ship")
                .get_undamaged_collision_group_list(&mut groups);
            Player::set_collision_groups_list(&groups);
            show_groups(scenario);
        }
        "group" => {
            Player::set_collision_group_health(
                Player::collision_groups()[number::<usize>(a[0])].id,
                number(a[1]),
            );
            show_groups(scenario);
        }
        "item-status" | "item-temporary" => {
            let equipment = EquipmentItemList::duplicate(&Player::equipment());
            let item = equipment
                .find_equipment_item_id(number(a[0]))
                .expect("no such item");
            if command == "item-status" {
                item.status.set(number(a[1]));
            } else {
                item.temporary.set(true);
            }
            Player::set_equipment_equipment_item_list(&equipment);
        }
        "loadout" => {
            Player::set_ship_archetype_archetype_id(ship_of_package(a[0]));
            Player::set_equipment_equipment_item_list(&package(a[0], &a[1..]));
        }
        "stock" => {
            let locations = LocationController::instance();
            let market = locations.require_market(locations.current_base.get());
            for name in a {
                let id = GoodId::from_nickname(Some(name));
                let count = market
                    .find_good(id)
                    .map_or("none".to_string(), |good| good.count.get().to_string());
                scenario.line(&format!("stock {name} {count} {}", f(market.get_price(id))));
            }
        }
        "vibe" => {
            Player::set_reputation(number(a[0]));
            ReputationVibe::free(Player::reputation());
            ReputationVibe::ensure_exists(Player::reputation());
            ReputationVibe::set_client_id(Player::reputation(), Player::client_id());
            for pair in a[1..].as_chunks::<2>().0 {
                ReputationVibe::set_group_feelings_towards(
                    Player::reputation(),
                    Reputation::get_id(pair[0]),
                    number(pair[1]),
                );
            }
            scenario.line(&format!(
                "feeling {}",
                f(NeuroNetInventoryBase::get_base_feeling())
            ));
        }
        "affiliation" => {
            ReputationVibe::set_affiliation(Player::reputation(), Reputation::get_id(a[0]), true);
        }
        "visit-groups" => {
            for name in &a[1..] {
                Player::set_visited_state(
                    Reputation::get_id(name).value,
                    VisitState(number(a[0])),
                    false,
                );
            }
        }
        "visit-bases" => {
            let (skip, step): (i32, i32) = (number(a[1]), number(a[2]));
            let mut count = 0;
            let mut next = Universe::get_first_base();
            while let Some(base) = next {
                if count >= skip && (count - skip) % step == 0 {
                    Player::set_visited_state(
                        base.get_space_object().value,
                        VisitState(number(a[0])),
                        false,
                    );
                }
                count += 1;
                next = Universe::get_next_base();
            }
        }
        "commodity" => {
            let setup: Rc<dyn IWindowSetup> =
                CommoditySetup::new(ArchetypeId::from_nickname(Some(a[0])));
            let window = WindowManager::create_window(
                Some("NN_CommodityByBase".to_string()),
                Some("NN_CommodityByBase".to_string()),
                None,
                Some(&setup),
            );
            scenario.line(&format!("opened {}", window.is_some()));
        }
        "bases" => {
            for entry in NeuroNetCommodityByBase::bases().bases.borrow().iter() {
                scenario.line(&format!(
                    "base {:08x} {} {} [{}] [{}]",
                    entry.space_object_id.value,
                    entry.price,
                    entry.stocked as i32,
                    NeuroNetCommodityByBase::base_name(entry.space_object_id),
                    NeuroNetCommodityByBase::system_name(entry.space_object_id)
                ));
            }
        }
        "stat-kill" => {
            let kill = ShipTypeKills {
                ship_archetype: ArchetypeId::from_nickname(Some(a[0])),
                count: number(a[1]),
            };
            stats().kills.borrow_mut().push(kill);
        }
        "stat-feeling" => stats().feelings.borrow_mut().push(ReputationRelation {
            group: Reputation::get_id(a[0]),
            feeling: number(a[1]),
        }),
        "stat-vibe" => {
            let groups: Vec<_> =
                Reputation::with_groups(|groups| groups.borrow().keys().copied().collect());
            for group in groups {
                let mut feeling = 0.0;
                ReputationVibe::get_group_feelings_towards(
                    Player::reputation(),
                    group,
                    &mut feeling,
                );
                stats()
                    .feelings
                    .borrow_mut()
                    .push(ReputationRelation { group, feeling });
            }
        }
        "stats" => {
            let stats = STATS.with(|stats| stats.replace(PlayerStats::new()));
            stats.missions_completed.set(number(a[0]));
            stats.time_played.set(number(a[1]));
            stats.systems_visited.set(number(a[2]));
            stats.bases_visited.set(number(a[3]));
            stats.holes_visited.set(number(a[4]));
            stats.rank.set(number(a[5]));
            stats.worth.set(number(a[6]));
            stats.money_to_next_rank.set(number(a[7]));
            NeuroNetPlayerInfo::receive_statistics(&stats);
        }
        "ask" => NeuroNetLoadSave::confirm(
            None,
            a[1..].join(" "),
            Some(a[0]).filter(|&style| style != "-"),
        ),
        "ask-delete" => NeuroNetLoadSave::confirm_delete(None, &a[0].replace('_', " "), None),
        "character" => add_character(a),
        "forget-character" => CHARACTERS.with(|characters| {
            characters.borrow_mut().remove(number(a[0]));
        }),
        "failed-saves" => FAILED_SAVES.set(number(a[0])),
        "load-save" => NeuroNetLoadSave::open(match a[0] {
            "load" => LoadSaveMode::Load,
            "save" => LoadSaveMode::Save,
            "story" => LoadSaveMode::StoryLoad,
            _ => LoadSaveMode::None,
        }),
        "description" => {
            let character =
                CHARACTERS.with(|characters| characters.borrow()[number::<usize>(a[0])].clone());
            scenario.line(&format!(
                "description [{}]",
                NeuroNetLoadSave::get_description(&character)
            ));
        }
        "chosen-character" => {
            let name = ClientMain::with_character_id(|id| id.borrow().file_name());
            scenario.line(&format!(
                "character [{name}] quit {}",
                ClientMain::return_to_intro()
            ));
        }
        "physics" => {
            Player::set_system(Universe::get_system_id(Some(a[0])));
            CurrentSystem::set_system(Universe::get_system(Player::system()));
            PhysicsSystem::with_collision_filter(|cell| {
                *cell.borrow_mut() = Some(Rc::new(CurrentSystem::collision_filter))
            });
            PhysicsSystem::startup(Player::system());
        }
        "space-ship" => space_ship(scenario, a),
        "scan" => NeuroNetScanner::open(&package(a[0], &a[1..]), ship_of_package(a[0])),
        "trade" => {
            let result = catch_unwind(AssertUnwindSafe(|| {
                GameClient::instance().player_initiate_trade(Player::client_id(), object_id(a[0]))
            }));
            match result {
                Ok(()) => scenario.line("trade opened"),
                Err(error) => scenario.line(&format!("trade throws {}", panic_text(&*error))),
            }
        }
        "trade-item" => GameClient::instance().player_add_trade_equipment(
            Player::client_id(),
            object_id(a[0]),
            &item(&a[1..]),
        ),
        "trade-remove" => GameClient::instance().player_remove_trade_equipment(
            Player::client_id(),
            object_id(a[0]),
            &item(&a[1..]),
        ),
        "trade-money" => GameClient::instance().player_set_trade_money(
            Player::client_id(),
            object_id(a[0]),
            number(a[1]),
        ),
        "trade-accept" => GameClient::instance().player_accept_trade(
            Player::client_id(),
            object_id(a[0]),
            a[1] == "yes",
        ),
        "trade-end" => {
            GameClient::instance().player_terminate_trade(Player::client_id(), TradeResult::Stopped)
        }
        "trade-state" => {
            let trade = trade_window();
            let picked = trade
                .picked_item
                .borrow()
                .as_ref()
                .map_or("-".to_string(), |item| item.id.get().to_string());
            scenario.line(&format!(
                "trade {} {} {} {} {} {} {} {} {} {} {} {} {picked}",
                trade.quantity.get(),
                trade.middle_mode.get() as i32,
                d(trade.player_cargo.get()),
                d(trade.other_cargo.get()),
                d(trade.other_hold_size.get()),
                trade.other_nanobots.get(),
                trade.other_nanobot_limit.get(),
                trade.other_batteries.get(),
                trade.other_battery_limit.get(),
                trade.nanobots_offered.get(),
                trade.batteries_offered.get(),
                trade.digit_typed.get() as i32
            ));
            for name in ["mine", "offer", "other"] {
                show_list(scenario, name, &trade_list(name));
            }
        }
        "trade-names" => scenario.line(&format!("names {}", NeuroNetTrade::control_count())),
        "trade-click" | "trade-hover" => {
            let line = trade_list(a[0]).lines[number::<usize>(a[1])].clone();
            let part = match a[2] {
                "icon" => line.icon_frame.clone(),
                "info" => line.info_frame.clone(),
                _ => line.infocard_button.clone().expect("no infocard button"),
            };
            let mut message = ControlNotification::Clicked;
            if command == "trade-hover" {
                part.button_control_base().inside.set(a[3] == "enter");
                message = if a[3] == "enter" {
                    ControlNotification::MouseEnter
                } else {
                    ControlNotification::MouseLeave
                };
            }
            let part: Rc<dyn WindowControl> = part;
            scenario.line(&format!(
                "handled {}",
                trade_window().handle_message(message, Some(&part), 0)
            ));
        }
        "trade-press"
            if a[0] == "accept" && trade_window().middle_mode.get() != TradeMode::Quantity =>
        {
            scenario.line("nothing picked")
        }
        "trade-press" => {
            let controls = trade_window().control_set();
            let pressed: Rc<dyn WindowControl> = match a[0] {
                "accept" => controls.quantity_accept.clone(),
                "reject" => controls.quantity_reject.clone(),
                "trade" => controls.accept_trade_button.clone(),
                "close" => controls.close_button.clone(),
                "minecard" => controls.player_infocard_close.clone(),
                _ => controls.other_infocard_close.clone(),
            };
            scenario.line(&format!(
                "handled {}",
                trade_window().handle_message(ControlNotification::Clicked, Some(&pressed), 0)
            ));
        }
        "trade-slide" => trade_window()
            .control_set()
            .quantity_slider
            .set_scroll_position(number(a[0])),
        "trade-list-scroll" => trade_list(a[0])
            .scroll_bar
            .set_scroll_position(number(a[1])),
        "art" => {
            for shop in ["icon", "shop"] {
                let item = EquipmentItem::new();
                item.archetype_id
                    .set(ArchetypeId::from_nickname(Some(a[0])));
                let (mut model, mut material) = (CacheString::new(), CacheString::new());
                let (mut name, mut info) = (StringId::None, StringId::None);
                NeuroNetTrade::get_item_art(
                    &item,
                    &mut model,
                    &mut material,
                    &mut name,
                    &mut info,
                    shop == "shop",
                );
                scenario.line(&format!(
                    "art {shop} [{}] [{}] {} {}",
                    model.value, material.value, name.0, info.0
                ));
            }
        }
        "list" => {
            let parent = WindowManager::create_window(
                Some("ListParent".to_string()),
                Some("StaticControl".to_string()),
                None,
                None,
            );
            let parent = parent
                .and_then(|parent| parent.as_control())
                .expect("the parent is made");
            parent.set_model(
                "interface\\multiplayer\\trade\\TRADE_background.cmp".to_string(),
                None,
            );
            let list = TradeEquipmentList::new(
                &parent,
                TradeListHardpoints {
                    list: Some("hp_player_inventory_list"),
                    back: Some("hp_player_scroll_bar"),
                    previous: Some("hp_player_scroll_up"),
                    next: Some("hp_player_scroll_down"),
                    thumb_first: Some("hp_player_scroll_thumb_top"),
                    thumb_last: Some("hp_player_scroll_thumb_bottom"),
                },
                a[0] == "buttons",
                a[1] == "highlight",
            );
            show_list(scenario, "list", &list);
            LIST.set(Some(list));
        }
        "list-fill" => {
            list().fill_from_player();
            show_list(scenario, "list", &list());
        }
        "list-money" => {
            scenario.line(&format!("money {}", list().add_money(number(a[0]))));
            show_list(scenario, "list", &list());
        }
        "list-add" => {
            list().add_item(&item(a));
            show_list(scenario, "list", &list());
        }
        "list-remove" => {
            let left = list().remove_item(number(a[0]), number(a[1]));
            scenario.line(&format!(
                "left {}",
                left.map_or("none".to_string(), |left| left.count.get().to_string())
            ));
            show_list(scenario, "list", &list());
        }
        "list-scroll" => {
            list().first_shown_item.set(number(a[0]));
            list().refresh();
            show_list(scenario, "list", &list());
        }
        "list-icons" => {
            list().icons_only.set(a[0] == "on");
            list().refresh();
            show_list(scenario, "list", &list());
        }
        "list-pick" => {
            let list = list();
            list.deselect();
            let picked = list.items.find_equipment_item_id(number(a[0]));
            if let Some(picked) = &picked {
                picked.selected.set(true);
            }
            *list.infocard_item.borrow_mut() = picked;
            list.refresh();
            show_list(scenario, "list", &list);
        }
        "list-shown" => {
            if a[0] == "on" {
                list().show();
            } else {
                list().hide();
            }
        }
        "list-end" => {
            list().delete();
            LIST.set(None);
            WindowManager::destroy(Some(&scenario.window("ListParent")));
        }
        "number" => {
            let mut buffer = String::new();
            NeuroNetInventoryBase::format_number(&mut buffer, number(a[0]), StringId(number(a[1])));
            scenario.line(&format!("number [{buffer}]"));
        }
        "scan-number" => {
            let mut value = -7;
            let found = NeuroNetInventoryBase::scan_integer(
                &a.join(" ").replace('_', " ").replace("\\t", "\t"),
                &mut value,
            );
            scenario.line(&format!("scan {found} {value}"));
        }
        "statistics" => statistics(scenario, ArchetypeId::from_nickname(Some(a[0]))),
        "all-statistics" => all_statistics(scenario),
        _ => return false,
    }
    true
}

pub fn answer(kind: PacketType) {
    if kind == PacketType::RequestCharacterInfo || kind == PacketType::DestroyCharacter {
        let packet = CharacterListPacket::new();
        packet.failed_saves.set(FAILED_SAVES.get());
        *packet.characters.borrow_mut() = CHARACTERS.with(|characters| characters.borrow().clone());
        LoginManager::instance().on_character_info(&packet);
    }
}

fn d(value: f64) -> String {
    format!("{:016x}", value.to_bits())
}

fn object_id(text: &str) -> ObjectId {
    ObjectId::new(number(text))
}

fn stats() -> Rc<PlayerStats> {
    STATS.with(|stats| stats.borrow().clone())
}

fn list() -> Rc<TradeEquipmentList> {
    LIST.with(|list| list.borrow().clone())
        .expect("there is no list")
}

fn trade_window() -> Rc<NeuroNetTrade> {
    NeuroNetTrade::with_open_window(|cell| cell.borrow().clone()).expect("there is no trade window")
}

fn trade_list(name: &str) -> Rc<TradeEquipmentList> {
    let controls = trade_window().control_set();
    match name {
        "mine" => controls.player_inventory_list.clone(),
        "offer" => controls.player_offer_list.clone(),
        _ => controls.other_offer_list.clone(),
    }
}

fn panic_text(error: &(dyn std::any::Any + Send)) -> String {
    error
        .downcast_ref::<String>()
        .cloned()
        .or_else(|| error.downcast_ref::<&str>().map(|text| text.to_string()))
        .unwrap_or_default()
}

fn notify(scenario: &Scenario, a: &[&str], message: ControlNotification) {
    let window = scenario.window(a[0]);
    let sender = scenario.control(&window, a[1]);
    let handled =
        window
            .as_control()
            .expect("not a control")
            .handle_message(message, Some(&sender), 0);
    scenario.line(&format!("handled {handled}"));
}

fn event_handler(window: &Rc<dyn Window3D>) -> Rc<dyn EventIHandler> {
    if let Some(window) = NeuroNetConfirm::cast_window(window) {
        return window;
    }
    if let Some(window) = NeuroNetLoadSave::cast_window(window) {
        return window;
    }
    if let Some(window) = NeuroNetCommodityByBase::cast_window(window) {
        return window;
    }
    if let Some(window) = NeuroNetScanner::cast_window(window) {
        return window;
    }
    if let Some(window) = NeuroNetShipTrader::cast_window(window) {
        return window;
    }
    if let Some(window) = NeuroNetTrade::cast_window(window) {
        return window;
    }
    NeuroNetRepair::cast_window(window).expect("not an event handler")
}

fn show_groups(scenario: &Scenario) {
    for group in Player::collision_groups() {
        scenario.line(&format!("group {} {}", group.id, f(group.health)));
    }
}

fn ship_of_package(nickname: &str) -> ArchetypeId {
    let package =
        GoodList::find_by_id(GoodId::from_nickname(Some(nickname))).expect("no such package");
    GoodList::require(package.hull_good_id.get())
        .ship_archetype_id
        .get()
}

fn item(a: &[&str]) -> Rc<EquipmentItem> {
    let item = EquipmentItem::new();
    item.id.set(number(a[0]));
    item.archetype_id
        .set(ArchetypeId::from_nickname(Some(a[1])));
    item.count.set(number(a[2]));
    item.status
        .set(a.get(3).map_or(1.0, |status| number(status)));
    item
}

fn package(nickname: &str, extra: &[&str]) -> Rc<EquipmentItemList> {
    let equipment = EquipmentItemList::new();
    equipment.copy_from(
        &GoodList::find_by_id(GoodId::from_nickname(Some(nickname)))
            .expect("no such package")
            .loadout,
    );
    let mut id = FIRST_ITEM_ID;
    for item in equipment.equip.borrow().iter() {
        item.id.set(id);
        id += 1;
    }
    for pair in extra.as_chunks::<2>().0 {
        let item = EquipmentItem::new();
        item.id.set(id);
        item.archetype_id
            .set(ArchetypeId::from_nickname(Some(pair[0])));
        item.count.set(number(pair[1]));
        equipment.equip.borrow_mut().push(item);
        id += 1;
    }
    equipment
}

fn space_ship(scenario: &Scenario, a: &[&str]) {
    let info = ShipCreateInfo::new();
    info.owner_player.set(ClientId::new(number(a[1])));
    info.base.id.set(object_id(a[0]));
    info.base.archetype_id.set(ship_of_package(a[2]));
    info.base.hit_points.set(1000);
    info.base.position.set(Vector::new(number(a[3]), 0.0, 0.0));
    info.base
        .orientation
        .set(Quaternion::new(1.0, 0.0, 0.0, 0.0));
    let equipment = package(a[2], &a[4..]).equip.borrow().clone();
    info.base.equipment.equip.borrow_mut().extend(equipment);
    GameClient::instance().send_create_ship(Player::client_id(), &info);
    let ship =
        ObjectDatabase::find_by_id(object_id(a[0]), ObjectKind::Ship).expect("the ship is made");
    if info.owner_player.get() == Player::client_id() {
        Player::set_ship_id(object_id(a[0]));
        let object: Rc<dyn SpaceObject> = ship.clone();
        Space::instance().player.set_t(Some(&object));
    }
    let common = ship.require_client::<ClientShip>().common_ship();
    scenario.line(&format!(
        "ship {} {} {}",
        f(common.get_cargo_hold_remaining()),
        common.get_repair_kit_capacity_remaining(),
        common.get_shield_battery_capacity_remaining()
    ));
}

fn show_list(scenario: &Scenario, name: &str, list: &Rc<TradeEquipmentList>) {
    let id = |item: &RefCell<Option<Rc<EquipmentItem>>>| {
        item.borrow()
            .as_ref()
            .map_or("-".to_string(), |item| item.id.get().to_string())
    };
    scenario.line(&format!(
        "{name} {} {} {} {} {} range {} {}",
        list.first_shown_item.get(),
        list.money.count.get(),
        d(list.cargo_space_occupied.get()),
        list.icons_only.get() as i32,
        id(&list.infocard_item),
        list.scroll_bar.min_range.get(),
        list.scroll_bar.max_range.get()
    ));
    show_items(scenario, &list.items);
    for line in &list.lines {
        let mut flags = String::new();
        for frame in [&line.icon_frame, &line.info_frame] {
            let base = frame.button_control_base();
            for flag in [
                base.selected.get(),
                base.press_highlight.get(),
                base.hover_blink.get(),
            ] {
                flags.push(if flag { '1' } else { '0' });
            }
        }
        scenario.line(&format!(
            "  line {} {} [{}] [{}] {} {} {flags}",
            id(&line.item),
            line.shown.get() as i32,
            line.item_name.get_text().unwrap_or_default(),
            line.item_count.get_text().unwrap_or_default(),
            line.icon_mesh.base.model_file.borrow(),
            f(line.cargo_bar.used.get())
        ));
    }
}

fn show_items(scenario: &Scenario, list: &Rc<EquipmentItemList>) {
    for item in list.equip.borrow().iter() {
        scenario.line(&format!(
            "  item {} {:08x} [{}] {} {} {} {}{}{}",
            item.id.get(),
            item.archetype_id.get().value,
            item.hardpoint.borrow().value,
            item.count.get(),
            f(item.status.get()),
            item.owner.get(),
            item.equipped.get() as i32,
            item.temporary.get() as i32,
            item.selected.get() as i32
        ));
    }
}

fn inventory(scenario: &Scenario, window: &Rc<dyn NeuroNetInventory>) {
    let base = window.neuro_net_inventory_base();
    let selected_item = base
        .selected_item
        .borrow()
        .as_ref()
        .map_or("-".to_string(), |item| item.id.get().to_string());
    scenario.line(&format!(
        "inventory {} {} {} {} {} {} {} {:08x} [{}] {} {:08x} {} {} {} {} {} [{}] {selected_item} {}{}{}{}{}{}",
        base.shown_category.get() as i32,
        base.selected_row.get(),
        base.hover_row.get(),
        base.first_shown_row.get(),
        base.listed_row_count.get(),
        base.chosen_price.get(),
        base.chosen_count.get(),
        base.chosen_archetype_id.get().value,
        base.free_hardpoint.borrow().value,
        base.pending_volume.get(),
        base.shown_archetype_id.get().value,
        base.shown_infocard_ids.get().0,
        base.jettison_count.get(),
        base.jettison_maximum.get(),
        f(base.jettison_timer.get()),
        base.item_id_to_choose.get(),
        base.scratch_text.borrow(),
        base.traded.get() as i32,
        base.bought_mountable.get() as i32,
        base.bought_cargo.get() as i32,
        base.bought_cargo_listed.get() as i32,
        base.show_ship.get() as i32,
        base.refresh_pending.get() as i32
    ));
    if let Some(dealer) = NeuroNetDealer::cast_window(&window.window3_d_rc()) {
        scenario.line(&format!(
            "dealer {} {} {} {} {} {}{}",
            dealer.mode.get() as i32,
            dealer.quantity.get(),
            f(dealer.reputation.get()),
            dealer.hull_price.get(),
            dealer.trade_in_value.get(),
            dealer.trade_in_pending.get() as i32,
            dealer.none_chosen.get() as i32
        ));
    }
    let (mut capacity, mut used) = (0.0, 0.0);
    base.items.get_cargo(&mut capacity, &mut used);
    scenario.line(&format!(
        "items {:08x} {} {} {}",
        base.items.ship_archetype_id.get().value,
        base.items.owner_mark,
        f(capacity),
        f(used)
    ));
    show_items(scenario, &base.items.equipment);
    if let Some(view) = base.items.ship_view() {
        let view = view.ship_view_control_base();
        scenario.line(&format!(
            "view {:08x} {} {} {} {} {}",
            view.ship_id.get().get_id(),
            f(view.radius.get()),
            v(view.center.get()),
            v(view.ypr.get()),
            v(view.rotation.get()),
            view.selected.borrow().is_some() as i32
        ));
        for hardpoint in view.hardpoints.borrow().iter() {
            scenario.line(&format!(
                "  hardpoint {} {} {} {} {}",
                hardpoint.ids.0,
                hardpoint.name,
                hardpoint.order,
                hardpoint.kind as i32,
                hardpoint.group
            ));
        }
    }
}

fn models(scenario: &Scenario, window: &Rc<dyn Window3D>, depth: usize) {
    for child in window.window3_d_base().children() {
        if let Some(control) = child.as_control() {
            let base = control.window_control_base();
            scenario.line(&format!(
                "{:width$}{} [{}] {} {}",
                "",
                child.window3_d_base().name().unwrap_or_default(),
                base.model_file.borrow(),
                base.tool_tip.get().0,
                base.object.instance().is_some() as i32,
                width = depth * 2
            ));
        }
        models(scenario, &child, depth + 1);
    }
}

fn list_boxes(scenario: &Scenario, window: &Rc<dyn Window3D>) {
    for child in window.window3_d_base().children() {
        let Some(list) = ListBoxBase::cast_window(&child) else {
            continue;
        };
        scenario.line(&format!(
            "listbox {} {} {} {} {} {} {} {} {}{}{}",
            list.selected.get(),
            list.mouse_over.get(),
            list.blink_line.get(),
            list.top.get(),
            f(list.width.get()),
            f(list.height.get()),
            list.lines.get(),
            list.count.get(),
            list.frame.get() as i32,
            list.grid.get() as i32,
            list.selectable.get() as i32
        ));
        for index in 0..list.count.get() {
            scenario.line(&format!("  [{}]", list.get_text(index).unwrap_or_default()));
        }
    }
}

fn add_character(a: &[&str]) {
    let character = CharacterSetCharacterInfo::new();
    *character.id.borrow_mut() = CharacterId::new_name(Some(a[0]));
    *character.description.borrow_mut() = a[1].replace('_', " ");
    character.ship_archetype.set(if a[2] == "-" {
        ArchetypeId::none()
    } else {
        ship_of_package(a[2])
    });
    character.money.set(number(a[3]));
    character.rank.set(number(a[4]));
    character.system.set(if a[5] == "-" {
        SystemId::none()
    } else {
        Universe::get_system_id(Some(a[5]))
    });
    character.file_time_high.set(number(a[6]));
    character.file_time_low.set(number(a[7]));
    for flag in &a[8..] {
        match *flag {
            "restart" => character.is_restart.set(true),
            "autosave" => character.is_auto_save.set(true),
            ids => character.description_ids.set(StringId(number(ids))),
        }
    }
    CHARACTERS.with(|characters| characters.borrow_mut().push(character));
}

fn statistics(scenario: &Scenario, id: ArchetypeId) {
    for (labels, values) in [(true, true), (true, false), (false, true)] {
        let list = RenderDisplayListBase::new_rc();
        NeuroNetInventoryBase::append_equipment_statistics(
            &(list.clone() as Rc<_>),
            id,
            labels,
            values,
        );
        scenario.line(&format!("statistics{}", list_text(&(list as Rc<_>))));
    }
}

fn all_statistics(scenario: &Scenario) {
    let goods = GoodList::get().goods.borrow().clone();
    for good in &goods {
        let id = good.archetype_id.get();
        if id == ArchetypeId::none() {
            continue;
        }
        let Some(archetype) = Archetype::get_equipment(id) else {
            continue;
        };
        let kind = NeuroNetInventoryBase::get_best_hardpoint_type(&archetype);
        scenario.line(&format!(
            "good {:08x} {} {} {} {} {:08x} {} {}",
            id.value,
            NeuroNetInventoryBase::get_category_archetype_id(id) as i32,
            kind as i32,
            NeuroNetInventoryBase::get_hardpoint_class(kind),
            NeuroNetInventoryBase::get_hardpoint_class_name(kind).0,
            NeuroNetInventoryBase::get_launcher_ammo(id).value,
            NeuroNetInventoryBase::fires_without_ammo(id) as i32,
            f(NeuroNetInventoryBase::get_archetype_volume(id))
        ));
        statistics(scenario, id);
    }
}

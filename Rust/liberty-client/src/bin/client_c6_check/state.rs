use crate::chat_state;
use crate::f;
use crate::map_state;
use crate::scenario::Scenario;
use crate::trade_state;
use liberty_client::Modal;
use liberty_client::bases::LocationController;
use liberty_client::screens::Player;
use liberty_game::common::ArchetypeId;
use liberty_game::common::BaseId;
use liberty_game::common::CacheString;
use liberty_game::common::ClientId;
use liberty_game::common::EquipmentItem;
use liberty_game::common::EquipmentItemList;
use liberty_game::common::GameMode;
use liberty_game::common::GoodId;
use liberty_game::common::GoodList;
use liberty_game::common::Universe;

type Module = fn(&Scenario, &str, &[&str]) -> bool;

const FIRST_ITEM_ID: u16 = 34;

pub fn number<T: std::str::FromStr>(text: &str) -> T {
    text.parse()
        .unwrap_or_else(|_| panic!("{text} is not a number"))
}

pub fn run(scenario: &Scenario, command: &str, arguments: &[&str]) -> bool {
    let modules: [(&str, Module); 3] = [
        ("chat", chat_state::run),
        ("map", map_state::run),
        ("trade", trade_state::run),
    ];
    let chosen = scenario.module.borrow().clone();
    let first = modules.iter().filter(|(name, _)| *name == chosen);
    let rest = modules.iter().filter(|(name, _)| *name != chosen);
    if first
        .chain(rest)
        .any(|(_, run)| run(scenario, command, arguments))
    {
        return true;
    }
    match command {
        "use" => *scenario.module.borrow_mut() = arguments[0].to_string(),
        "mode" => GameMode::set_multiplayer(arguments[0] == "multi"),
        "client" => Player::set_client_id(ClientId::new(number(arguments[0]))),
        "cash" => Player::set_cash(number(arguments[0])),
        "rank" => Player::set_rank_level(number(arguments[0])),
        "base" => enter_base(arguments[0]),
        "package" => take_package(arguments[0]),
        "add-item" => {
            let item = EquipmentItem::new();
            item.id.set(number(arguments[0]));
            item.archetype_id
                .set(ArchetypeId::from_nickname(Some(arguments[1])));
            item.count.set(number(arguments[2]));
            item.status.set(number(arguments[3]));
            if let Some(hardpoint) = arguments.get(4) {
                *item.hardpoint.borrow_mut() = CacheString::new_text(Some(hardpoint));
                item.equipped.set(*hardpoint != "BAY");
            }
            Player::add_item(&item);
        }
        "remove-item" => {
            Player::remove_item(number(arguments[0]), number(arguments[1]));
        }
        "equipment" => {
            for item in Player::equipment().equip.borrow().iter() {
                scenario.line(&format!(
                    "item {} {:08x} {} {} {} {}",
                    item.id.get(),
                    item.archetype_id.get().value,
                    item.hardpoint.borrow().value(),
                    item.count.get(),
                    f(item.status.get()),
                    item.equipped.get() as i32
                ));
            }
        }
        _ => return false,
    }
    true
}

fn enter_base(nickname: &str) {
    let base = BaseId::from_nickname(Some(nickname));
    let controller = LocationController::instance();
    controller.current_base.set(base);
    Player::set_system(Universe::get_base(base).expect("no such base").get_system());
    let task_controller = controller.clone();
    Modal::run(async move {
        task_controller.acquire_base(base).await;
    });
    while Modal::advance() {}
    Player::set_base(base);
}

fn take_package(nickname: &str) {
    let package =
        GoodList::find_by_id(GoodId::from_nickname(Some(nickname))).expect("no such package");
    let hull = GoodList::find_by_id(package.hull_good_id.get()).expect("no hull");
    Player::set_ship_archetype_archetype_id(hull.ship_archetype_id.get());
    let equipment = EquipmentItemList::new();
    equipment.copy_from(&package.loadout);
    for (index, item) in equipment.equip.borrow().iter().enumerate() {
        item.id.set(FIRST_ITEM_ID + index as u16);
    }
    Player::set_equipment_equipment_item_list(&equipment);
}

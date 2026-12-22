use crate::bases::LocationController;
use crate::bases::LocationMarket;
use crate::bases::LocationMarketGood;
use crate::common::FormattedStringExtensionsTrait;
use crate::common::ResourceStrings;
use crate::common::TextAlignment;
use crate::common::WString;
use crate::flight::ClientGameObject;
use crate::flight::HudObjectInfo;
use crate::flight::HudObjectText;
use crate::flight::HudWaypoint;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::ObjectNames;
use crate::flight::Space;
use crate::flight::Standing;
use crate::interface::ButtonControl;
use crate::interface::ButtonSpec;
use crate::interface::ControlNotification;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::RichText;
use crate::interface::RichTextWindow;
use crate::interface::TextControl;
use crate::interface::TextSpec;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowManager;
use crate::interface::window_control_handle_command;
use crate::interface::window3_d_setup;
use crate::screens::InfocardMap;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetArrivalText;
use crate::screens::NeuroNetInventoryBase;
use crate::screens::NeuroNetNavMap;
use crate::screens::Player;
use crate::screens::append_style;
use crate::screens::current;
use crate::screens::read_rich_text;
use crate::screens::same_object;
use crate::screens::size_to_model;
use crate::screens::styled_list;
use crate::screens::to_upper_invariant;
use crate::screens::write_neuro_net_text;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_files::text::AsciiLowerCaseComparer;
use liberty_game::FormatArgument;
use liberty_game::ResourceFormat;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeId;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::BaseDataList;
use liberty_game::common::BaseId;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_game::common::EquippedObject;
use liberty_game::common::GoodList;
use liberty_game::common::GoodType;
use liberty_game::common::HardpointType;
use liberty_game::common::ICommonObjectLink;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_game::common::Loot;
use liberty_game::common::NicknameId;
use liberty_game::common::ObjectType;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::Reputation;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::ReputationVibe;
use liberty_game::common::Ship;
use liberty_game::common::SimpleObjectBase;
use liberty_game::common::StringId;
use liberty_game::common::TextStyle;
use liberty_game::common::Universe;
use liberty_game::common::UniverseStarSystem;
use liberty_game::common::UniverseStarSystemSystemObject;
use liberty_game::common::VisitState;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static NEURO_NET_HELP_MISSION_CREATED_SOLARS: RefCell<Vec<Rc<NeuroNetHelpMissionCreatedSolar>>> = RefCell::new(Default::default());
    static NEURO_NET_HELP_MISSION_CREATED_SOLARS_READ: Cell<bool> = Cell::new(Default::default());
}

pub struct NeuroNetHelp {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    controls: RefCell<Option<Rc<NeuroNetHelpControlSet>>>,
}

impl NeuroNetHelp {
    pub const IDS_TRADE_DEAR: StringId = StringId(1639);
    pub const IDS_TRADE_CHEAP: StringId = StringId(1640);
    pub const IDS_TRADE_SHIPS: StringId = StringId(1641);
    pub const IDS_TRADE_EQUIPMENT: StringId = StringId(1642);
    pub const IDS_TRADE_NONE: StringId = StringId(1659);
    pub fn with_mission_created_solars<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<NeuroNetHelpMissionCreatedSolar>>>) -> R,
    ) -> R {
        NEURO_NET_HELP_MISSION_CREATED_SOLARS.with(f)
    }
    pub fn mission_created_solars_read() -> bool {
        NEURO_NET_HELP_MISSION_CREATED_SOLARS_READ.with(Cell::get)
    }
    pub fn set_mission_created_solars_read(value: bool) {
        NEURO_NET_HELP_MISSION_CREATED_SOLARS_READ.with(|cell| cell.set(value));
    }
    pub const IDS_CURRENT_INFORMATION: StringId = StringId(905);
    pub const IDS_NO_INFORMATION: StringId = StringId(55023);
    pub const IDS_PILOT: StringId = StringId(1108);
    pub const IDS_ATTITUDE: StringId = StringId(1109);
    pub const IDS_FACTION: StringId = StringId(1110);
    pub const IDS_HEALTH: StringId = StringId(1111);
    pub const IDS_SHIELD: StringId = StringId(1124);
    pub const IDS_PLAYER_WAYPOINT: StringId = StringId(1125);
    pub const IDS_HOSTILE: StringId = StringId(1126);
    pub const IDS_NEUTRAL: StringId = StringId(1127);
    pub const IDS_FRIENDLY: StringId = StringId(1128);
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            controls: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn controls(&self) -> Rc<NeuroNetHelpControlSet> {
        current(&self.controls).expect("The information window has no controls.")
    }
    fn begin_text() {
        write_neuro_net_text("");
    }
    fn add_text(text: &str) {
        write_neuro_net_text(&(NeuroNet::text() + text));
    }
    fn show_title(&self, name: StringId) {
        let mut text = String::new();
        Self::load_name(name, &mut text);
        write_neuro_net_text(&text);
        write_neuro_net_text(&to_upper_invariant(&NeuroNet::text()));
        self.controls().title.replace_text(Some(&NeuroNet::text()));
    }
    fn show_place(&self) {
        let system = Universe::get_system(Player::system());
        let system_name = system
            .as_ref()
            .map_or(StringId::None, |system| system.get_name());
        let list = styled_list(TextStyle::Text);
        if Player::is_docked() {
            let base_name = LocationController::instance().get_base_name();
            if let Some(system) = system
                && base_name != StringId::None
                && system_name != StringId::None
            {
                let format = ResourceStrings::load(NeuroNetArrivalText::IDS_ARRIVAL_PLACE, 64);
                let base_name_text = ResourceStrings::load(base_name, NeuroNet::BUFFER_SIZE / 2);
                let system_name_text =
                    ResourceStrings::load(system_name, NeuroNet::BUFFER_SIZE / 2);
                write_neuro_net_text(&ResourceFormat::format_wide(
                    &format,
                    &[
                        FormatArgument::Text(base_name_text),
                        FormatArgument::Text(system_name_text),
                    ],
                ));
                Self::append_neuro_net_text(&list);
                Self::append_docked_base(&list, &system);
            }
        } else if let Some(player) = Space::get_player() {
            write_neuro_net_text(&ResourceStrings::load(system_name, NeuroNet::BUFFER_SIZE));
            Self::add_text(&ResourceStrings::load(
                HudObjectText::IDS_SYSTEM_SEPARATOR,
                NeuroNet::BUFFER_SIZE,
            ));
            let mut square = String::new();
            NeuroNetNavMap::get_grid_square(player.get_position(), &mut square);
            Self::add_text(&square);
            Self::append_neuro_net_text(&list);
            if let Some(zone) = NeuroNetNavMap::find_zone(
                &Universe::require_system(Player::system()),
                player.get_position(),
                true,
                false,
            ) {
                Self::append_text(&list, Some("\n\n"));
                RichText::read_infocard(zone.get_name(), &list);
                Self::append_text(&list, Some(RichText::PARAGRAPH));
                RichText::read_infocard(zone.get_ids_info(), &list);
            }
        }
        let information = self.controls().information_text.clone();
        information.clear();
        information.append(&list);
        list.delete();
    }
    fn append_docked_base(list: &Rc<dyn RenderDisplayList>, system: &Rc<dyn UniverseStarSystem>) {
        let mut visit = VisitState::default();
        let base = Player::get_base();
        let base_infocard = Self::find_base_infocard(system, base, &mut visit);
        if base_infocard == StringId::None {
            return;
        }
        Self::append_text(list, Some("\n\n"));
        RichText::read_infocard(base_infocard, list);
        let mut entry = None;
        if InfocardMap::find(base_infocard, &mut entry)
            && let Some(entry) = entry
        {
            let include_goods =
                visit.contains(VisitState::Commodities) && entry.trades_goods.get() != 0;
            let include_equipment =
                visit.contains(VisitState::Equipment) && entry.trades_equipment.get() != 0;
            let include_ships = visit.contains(VisitState::Ships) && entry.trades_ships.get() != 0;
            Self::append_base_trade(list, base, include_goods, include_equipment, include_ships);
            if visit.contains(VisitState::Infocard) && entry.infocard.get() != StringId::None {
                Self::append_text(list, Some(RichText::PARAGRAPH));
                RichText::read_infocard(entry.infocard.get(), list);
            }
        }
    }
    fn mission_created_solars() -> Vec<Rc<NeuroNetHelpMissionCreatedSolar>> {
        Self::read_mission_created_solars();
        Self::with_mission_created_solars(current)
    }
    pub fn show_object(&self, object: Option<&Rc<dyn ClientGameObject>>) {
        let Some(object) = object else {
            return;
        };
        let common_object = object.linked_space_object_base().link.common_object();
        let Some(simple) = SimpleObjectBase::cast(common_object.as_ref()) else {
            return;
        };
        let controls = self.controls();
        let mut infocard = StringId::None;
        let r#type = simple.simple_object_base().r#type.get();
        let list = styled_list(TextStyle::Text);
        let visit = HudObjectInfo::get_visit_state(Some(&simple));
        if !visit.contains(VisitState::Seen) {
            self.show_title(HudObjectInfo::get_type_name(&simple));
            write_neuro_net_text(&ResourceStrings::load(
                Self::IDS_NO_INFORMATION,
                NeuroNet::BUFFER_SIZE,
            ));
            Self::append_neuro_net_text(&list);
        } else {
            self.show_title(ObjectNames::get_name_resource_id(Some(&simple)));
            Self::begin_text();
            let player = Space::get_player();
            let pilot = WString::new();
            ObjectNames::get_pilot_name(Some(&simple), &pilot);
            if !pilot.empty() {
                Self::append_string(Self::IDS_PILOT);
                Self::add_text(&pilot.required_text());
                Self::add_text("\n");
            }
            if player.is_some() && (r#type.is_ship() || r#type == ObjectType::Station) {
                let standing = NeuroNet::get_standing(player.as_ref(), Some(object));
                Self::append_string(Self::IDS_ATTITUDE);
                Self::append_string(match standing {
                    Standing::Hostile => Self::IDS_HOSTILE,
                    Standing::Neutral => Self::IDS_NEUTRAL,
                    Standing::Friendly => Self::IDS_FRIENDLY,
                });
                Self::add_text("\n");
            }
            if r#type.is_ship() {
                let max_hit_points = simple.get_max_hit_points();
                Self::append_string(Self::IDS_HEALTH);
                Self::append_percent(FloatConversion::float_to_int(
                    simple.get_hit_points() / max_hit_points * 100.0,
                ));
                let game_object = simple.game_object_rc();
                if let Some(equipped) = game_object.as_equipped_object() {
                    let (capacity, strength, _) = HudObjectInfo::get_shield_points(&equipped);
                    if capacity > 0.0 {
                        Self::append_string(Self::IDS_SHIELD);
                        Self::append_percent(FloatConversion::float_to_int(
                            strength / capacity * 100.0,
                        ));
                    }
                }
                if let Some(ship) = game_object.downcast::<Ship>() {
                    let group = ship.get_group_name();
                    if group != StringId::None {
                        Self::append_string(Self::IDS_FACTION);
                        let mut group_name = String::new();
                        Self::load_name(group, &mut group_name);
                        Self::add_text(&group_name);
                        Self::add_text("\n");
                        let mut affiliation = ReputationGroupId::default();
                        ReputationVibe::get_affiliation(ship.get_vibe(), &mut affiliation, false);
                        let faction_infocard = Reputation::get_info_card(affiliation);
                        if faction_infocard != StringId::None {
                            Self::add_text("\n");
                            infocard = faction_infocard;
                        }
                    }
                }
            }
            if r#type == ObjectType::Waypoint {
                let (mut is_player, mut index) = (false, 0);
                if HudWaypoint::required().get_waypoint(&mut is_player, &mut index) {
                    if is_player {
                        Self::append_string(Self::IDS_PLAYER_WAYPOINT);
                        Self::add_text(&format!("{}\n", index + 1));
                    } else if let Some(objective) = Player::get_objective(index) {
                        let mut formatted = String::new();
                        objective.text.format(&mut formatted, NeuroNet::BUFFER_SIZE);
                        Self::add_text(&formatted);
                        Self::add_text("\n");
                    }
                }
            }
            if r#type == ObjectType::Loot {
                controls.title.replace_text(Some(&NeuroNet::text()));
                if let Some(loot) = common_object
                    .as_ref()
                    .and_then(|object| object.downcast::<Loot>())
                    && let Some(contents) = loot.contents_archetype()
                {
                    infocard = match GoodList::find_by_archetype(contents.get_id()) {
                        Some(good) => good.ids_info.get(),
                        None => contents.archetype_root_base().ids_info.get(),
                    };
                }
            }
            if !NeuroNet::text().is_empty() {
                Self::append_neuro_net_text(&list);
            }
            if infocard != StringId::None {
                RichText::read_infocard(infocard, &list);
            }
            if let Some(equipped) = common_object
                .as_ref()
                .and_then(|object| object.as_equipped_object())
            {
                let mut faction_infocard = StringId::None;
                ReputationVibe::get_infocard(equipped.get_vibe(), &mut faction_infocard);
                if faction_infocard != StringId::None {
                    RichText::read_infocard(faction_infocard, &list);
                    Self::append_text(&list, Some("\n"));
                    let base = equipped.equipped_object_base().base_2.get();
                    let mut entry = None;
                    if InfocardMap::find(faction_infocard, &mut entry)
                        && base != BaseId::none()
                        && let Some(entry) = entry
                    {
                        Self::append_base_trade(
                            &list,
                            base,
                            visit.contains(VisitState::Commodities),
                            visit.contains(VisitState::Equipment),
                            visit.contains(VisitState::Ships),
                        );
                        Self::append_text(&list, Some("\n"));
                        if visit.contains(VisitState::Infocard)
                            && entry.infocard.get() != StringId::None
                        {
                            RichText::read_infocard(entry.infocard.get(), &list);
                            Self::append_text(&list, Some("\n"));
                        }
                    }
                }
            }
            pilot.delete();
        }
        controls.information_text.clear();
        controls.information_text.append(&list);
        controls.information_text.scroll_to_start();
        list.delete();
    }
    pub fn append_base_trade(
        list: &Rc<dyn RenderDisplayList>,
        base: BaseId,
        include_goods: bool,
        include_equipment: bool,
        include_ships: bool,
    ) {
        let base_data = BaseDataList::required().get_base_data(base);
        let Some(base_data) = base_data else {
            return;
        };
        if !include_goods && !include_equipment && !include_ships {
            return;
        }
        append_style(list, TextStyle::Text);
        let market = LocationMarket::new();
        market.init(base_data.price_variance.get(), Some(&base_data));
        if include_ships {
            Self::append_heading(list, Self::IDS_TRADE_SHIPS);
            let mut packages = Vec::new();
            market.find_goods(&mut packages, GoodType::Ship);
            let mut count = 0;
            for package in packages {
                let hull = GoodList::find_by_id(package.entry.good_id.get())
                    .and_then(|package_info| GoodList::find_by_id(package_info.hull_good_id.get()));
                let Some(ship) =
                    hull.and_then(|hull| Archetype::get_ship(hull.ship_archetype_id.get()))
                else {
                    continue;
                };
                RichText::read_infocard(ship.archetype_root_base().ids_name.get(), list);
                Self::append_text(list, Some("\n     "));
                count += 1;
            }
            if count == 0 {
                RichText::read_infocard(Self::IDS_TRADE_NONE, list);
            }
        }
        if include_goods {
            Self::append_heading(list, Self::IDS_TRADE_CHEAP);
            let mut sold = Vec::new();
            market.find_goods(&mut sold, GoodType::Commodity);
            Self::sort_goods(&mut sold);
            let mut count = 0;
            for good in sold {
                if good.count.get() <= 0 {
                    continue;
                }
                let archetype_id = GoodList::get_archetype_id(good.entry.good_id.get());
                let (Some(item), Some(good_info)) = (
                    Archetype::get_equipment(archetype_id),
                    GoodList::find_by_archetype(archetype_id),
                ) else {
                    continue;
                };
                let price = market.get_price(good_info.good_id.get());
                if price <= good_info.good_buy_price.get() {
                    Self::append_priced_item(
                        list,
                        item.archetype_root_base().ids_name.get(),
                        price,
                    );
                    count += 1;
                }
            }
            if count == 0 {
                RichText::read_infocard(Self::IDS_TRADE_NONE, list);
            }
            Self::append_heading(list, Self::IDS_TRADE_DEAR);
            count = 0;
            for good in current(&GoodList::get().goods) {
                let archetype_id = good.archetype_id.get();
                if archetype_id == ArchetypeId::none() {
                    continue;
                }
                let (Some(item), Some(archetype_good)) = (
                    Archetype::get_equipment(archetype_id),
                    GoodList::find_by_archetype(archetype_id),
                ) else {
                    continue;
                };
                let price = market.get_price(archetype_good.good_id.get());
                if price >= archetype_good.good_sell_price.get() {
                    Self::append_priced_item(
                        list,
                        item.archetype_root_base().ids_name.get(),
                        price,
                    );
                    count += 1;
                }
            }
            if count == 0 {
                RichText::read_infocard(Self::IDS_TRADE_NONE, list);
            }
        }
        if include_equipment {
            Self::append_heading(list, Self::IDS_TRADE_EQUIPMENT);
            let mut count = 0;
            let mut items = Vec::new();
            market.find_goods(&mut items, GoodType::Equipment);
            Self::sort_goods(&mut items);
            for good in items {
                if good.count.get() <= 0 {
                    continue;
                }
                if let Some(item) =
                    Archetype::get_equipment(GoodList::get_archetype_id(good.entry.good_id.get()))
                    && item.get_hardpoint_type() != HardpointType::Ammo
                {
                    RichText::read_infocard(item.archetype_root_base().ids_name.get(), list);
                    Self::append_text(list, Some("\n     "));
                    count += 1;
                }
            }
            if count == 0 {
                RichText::read_infocard(Self::IDS_TRADE_NONE, list);
            }
        }
    }
    pub fn find_mission_solar(
        base: BaseId,
        position: &mut Vector,
        infocard: &mut StringId,
    ) -> bool {
        match Self::mission_created_solars()
            .iter()
            .find(|solar| solar.base_2.get() == base)
        {
            Some(solar) => {
                *position = solar.position.get();
                *infocard = solar.infocard.get();
                true
            }
            None => false,
        }
    }
    pub fn write_census(census: &Rc<CensusWriter>) {
        let solars = Self::mission_created_solars();
        census.section(Some("client.mission_solar"));
        for (solar_index, solar) in solars.iter().enumerate() {
            let _scope = CensusScope::new(census.clone(), &format!("mission_solar[{solar_index}]"));
            census.hex(Some("base"), solar.base_2.get().value);
            census.vector(Some("pos"), solar.position.get());
            census.integer_value(Some("ids_info"), solar.infocard.get());
        }
        let _count_scope = CensusScope::new(census.clone(), "mission_solar");
        census.integer(Some("count"), solars.len() as i64);
    }
    pub fn read_mission_created_solars() {
        if Self::mission_created_solars_read() {
            return;
        }
        Self::set_mission_created_solars_read(true);
        let path = DataFolder::path("Universe\\MissionCreatedSolars.ini");
        let mut ini = IniReader::new();
        if !ini.open(&path) {
            return;
        }
        while ini.read_header() {
            if !ini.is_header("MissionCreatedSolar") {
                continue;
            }
            let (mut base, mut position, mut infocard) = (None, None, None);
            while ini.read_value() {
                if ini.is_value("base") {
                    base = Some(BaseId::from_nickname(Some(&ini.value())));
                } else if ini.is_value("ids_info") {
                    infocard = Some(StringId(
                        FloatConversion::float_to_int(ini.get_float(0)) as u32
                    ));
                } else if ini.is_value("pos") {
                    position = Some(ini.get_vector());
                }
                if let (Some(solar_base), Some(solar_position), Some(solar_infocard)) =
                    (base, position, infocard)
                {
                    let solar = NeuroNetHelpMissionCreatedSolar::new();
                    solar.base_2.set(solar_base);
                    solar.position.set(solar_position);
                    solar.infocard.set(solar_infocard);
                    Self::with_mission_created_solars(|solars| solars.borrow_mut().push(solar));
                    (base, position, infocard) = (None, None, None);
                }
            }
        }
    }
    pub fn append_text(list: &Rc<dyn RenderDisplayList>, text: Option<&str>) {
        write_neuro_net_text(text.unwrap_or_default());
        Self::append_neuro_net_text(list);
    }
    pub fn append_neuro_net_text(list: &Rc<dyn RenderDisplayList>) {
        read_rich_text(list, &NeuroNet::text());
    }
    pub fn append_string(string_id: StringId) {
        Self::add_text(&ResourceStrings::load(string_id, NeuroNet::BUFFER_SIZE));
    }
    pub fn append_percent(value: i32) {
        Self::add_text(&format!("{value}\n"));
    }
    pub fn load_name(string_id: StringId, text: &mut String) {
        *text = ResourceStrings::load(string_id, 128);
    }
    pub fn append_heading(list: &Rc<dyn RenderDisplayList>, heading_id: StringId) {
        append_style(list, TextStyle::Heading);
        Self::append_text(list, Some("\n"));
        RichText::read_infocard(heading_id, list);
        Self::append_text(list, Some("\n    "));
        append_style(list, TextStyle::Text);
    }
    pub fn append_priced_item(list: &Rc<dyn RenderDisplayList>, name_id: StringId, price: f32) {
        RichText::read_infocard(name_id, list);
        let mut text = String::new();
        NeuroNetInventoryBase::format_number(
            &mut text,
            FloatConversion::float_to_int(price),
            NeuroNetInventoryBase::IDS_CURRENCY_SYMBOL,
        );
        write_neuro_net_text(&format!(" {text}\n     "));
        Self::append_neuro_net_text(list);
    }
    pub fn sort_goods(goods: &mut Vec<Rc<LocationMarketGood>>) {
        let mut named: Vec<(String, Rc<LocationMarketGood>)> = goods
            .drain(..)
            .map(|good| {
                let equipment =
                    Archetype::get_equipment(GoodList::get_archetype_id(good.entry.good_id.get()));
                (
                    equipment.map_or(String::new(), |equipment| {
                        ResourceStrings::load(equipment.archetype_root_base().ids_name.get(), 64)
                    }),
                    good,
                )
            })
            .collect();
        named.sort_by(|(left, _), (right, _)| AsciiLowerCaseComparer::compare(left, right).cmp(&0));
        goods.extend(named.into_iter().map(|(_, good)| good));
    }
    pub fn find_base_infocard(
        system: &Rc<dyn UniverseStarSystem>,
        base: BaseId,
        visit: &mut VisitState,
    ) -> StringId {
        let system_object = UniverseStarSystemSystemObject::new();
        let count = system.get_object_count();
        for pass in 0..2 {
            for object_index in 0..count {
                if !system.get_object(object_index as i32, &system_object) {
                    continue;
                }
                if (if pass == 0 {
                    system_object.base_id.get()
                } else {
                    system_object.dock_with.get()
                }) != base
                {
                    continue;
                }
                *visit = system_object.visit.get();
                let infocard = system_object.ids_info.get();
                let mut state = VisitState::default();
                Player::get_visited_state(
                    NicknameId::create(Some(&system_object.nickname.borrow())),
                    &mut state,
                );
                *visit |= state;
                if infocard != StringId::None {
                    return infocard;
                }
                break;
            }
        }
        Self::mission_created_solars()
            .iter()
            .find(|solar| solar.base_2.get() == base)
            .map_or(StringId::None, |solar| solar.infocard.get())
    }
}

impl LinkTree<dyn Window3D> for NeuroNetHelp {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NeuroNetHelp {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        crate::interface::window_control_delete(self)
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::interface::window_control_hit_test(self, mouse)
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
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        let target = if Player::is_docked() {
            None
        } else {
            Ship::cast_i_common_object_link_2(
                Space::get_player()
                    .map(|player| player as Rc<dyn ICommonObjectLink>)
                    .as_ref(),
            )
            .and_then(|ship| ship.get_target())
        };
        let target_id = target.map(|target| target.get_id());
        self.set_model(
            "Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp".to_string(),
            None,
        );
        size_to_model(self);
        *self.controls.borrow_mut() = Some(NeuroNetHelpControlSet::new(&self.rc()));
        match target_id {
            Some(target_id) => {
                if let Some(target) = ObjectDatabase::find_by_id(target_id, ObjectKind::Any) {
                    self.show_object(Some(&target));
                }
            }
            None => self.show_place(),
        }
        self.set_offset(Vector::new(0.0, 0.0, 0.0));
        self.move_to(self.window3_d_base().transform.get().translation);
        window3_d_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        crate::interface::window_control_on_mouse_button(self, mouse_event)
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        if command == WindowCommand::Hide {
            WindowManager::set_parent(Some(&self.window3_d_rc()), None);
            WindowManager::destroy(Some(&self.window3_d_rc()));
            return true;
        }
        window_control_handle_command(self, command, sender, value)
    }
    fn draw(&self) {
        crate::interface::window_control_draw(self)
    }
}

impl WindowControl for NeuroNetHelp {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        _value: i32,
    ) -> bool {
        if message == ControlNotification::Clicked
            && same_object(sender, Some(&self.controls().close_button))
        {
            NeuroNet::close_window();
            return true;
        }
        false
    }
}

impl IDataViewOwner for NeuroNetHelp {}

#[derive(Default)]
pub struct NeuroNetHelpMissionCreatedSolar {
    pub this: Weak<Self>,
    pub base_2: Cell<BaseId>,
    pub position: Cell<Vector>,
    pub infocard: Cell<StringId>,
}

impl NeuroNetHelpMissionCreatedSolar {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base_2: Cell::new(Default::default()),
            position: Cell::new(Default::default()),
            infocard: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub struct NeuroNetHelpControlSet {
    pub this: Weak<Self>,
    pub close_button: Rc<dyn ButtonControl>,
    pub information_text: Rc<dyn RichTextWindow>,
    pub title: Rc<dyn TextControl>,
}

impl NeuroNetHelpControlSet {
    pub fn new(window: &Rc<NeuroNetHelp>) -> Rc<Self> {
        let close_button = window.create_button_control(
            Some("PlayerInfoCloseButton"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\x.3db"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: Vector::new(0.397, 0.238, 0.0),
                hardpoint: None,
                size: Vector::new(0.018, 0.018, 0.0),
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: ResourceStrings::IDS_CLOSE,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        let title = window.create_text(
            Some("PlayerInfoTitle"),
            TextSpec {
                font: Some("PageHeader"),
                position: Vector::new(-0.418, 0.256, 0.0),
                hardpoint: None,
                width: 0.836,
                height: 0.03,
                ids: NeuroNetHelp::IDS_CURRENT_INFORMATION,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        );
        let information_text = window.create_rich_text(
            Some("PlayerInfoText"),
            0.795,
            0.455,
            Vector::new(-0.409, 0.208, 0.0),
            true,
        );
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            close_button,
            information_text,
            title,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

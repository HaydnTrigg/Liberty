use crate::common::Archetype;
use crate::common::ArchetypeClassType;
use crate::common::ArchetypeEquippedObject;
use crate::common::ArchetypeId;
use crate::common::ArchetypeRoot;
use crate::common::ArchetypeShip;
use crate::common::CacheString;
use crate::common::Commerce;
use crate::common::EquipmentItem;
use crate::common::EquipmentItemList;
use crate::common::GameConstants;
use crate::common::GoodId;
use crate::common::GoodInfo;
use crate::common::GoodList;
use crate::common::GoodType;
use crate::common::HardpointFit;
use crate::common::HardpointType;
use crate::common::RepairItems;
use crate::common::StringId;
use crate::common::SubObjectIds;
use crate::server::RankSource;
use crate::server::RepairRequest;
use crate::server::SessionSettings;
use crate::server::bases::ServerBaseInfo;
use crate::server::players::NewItem;
use crate::server::players::PlayerData;
use liberty_platform::FloatConversion;
use liberty_platform::eq_ignore_case;
use std::collections::BTreeMap;
use std::rc::Rc;

pub struct Dealer;

impl Dealer {
    fn market(player: &PlayerData) -> Option<Rc<ServerBaseInfo>> {
        PlayerData::get_player_base(player.entered_base.get())
    }
    fn price(market: &ServerBaseInfo, good: GoodId) -> f32 {
        Commerce::listed_price(market.get_price(good))
    }
    fn unit_price(market: &ServerBaseInfo, good: GoodId) -> i64 {
        i64::from(FloatConversion::float_to_int(Self::price(market, good)))
    }
    fn stocked(market: &ServerBaseInfo, player: &PlayerData, good: GoodId) -> i32 {
        if market
            .get_market_good(good)
            .is_some_and(|entry| entry.minimum.get() != 0 && entry.stock.get() > 0)
        {
            i32::MAX
        } else {
            player.sold_goods.borrow().get(&good).copied().unwrap_or(0)
        }
    }
    fn take_stock(market: &ServerBaseInfo, player: &PlayerData, good: GoodId, count: i32) {
        if Self::stocked(market, player, good) != i32::MAX
            && let Some(sold) = player.sold_goods.borrow_mut().get_mut(&good)
        {
            *sold -= count;
        }
    }
    fn allowed(market: &ServerBaseInfo, player: &PlayerData, good: GoodId) -> bool {
        let Some(entry) = market.get_market_good(good) else {
            return true;
        };
        let level = player.get_rank();
        let level_too_low = SessionSettings::current().rank_source == RankSource::Story
            && (0..999).contains(&level)
            && (level as f32) < entry.required_level.get();
        !level_too_low
            && Commerce::base_feeling(player.reputation_id.get(), market.get_id())
                >= entry.required_reputation.get()
    }
    fn ship(player: &PlayerData) -> Option<Rc<ArchetypeShip>> {
        Archetype::get_ship(player.ship_archetype.get())
    }
    fn volume(archetype_id: ArchetypeId) -> f32 {
        Archetype::get_equipment(archetype_id).map_or(0.0, |archetype| {
            archetype.archetype_equipment_base().volume.get()
        })
    }
    fn free_space(player: &PlayerData, ship: &ArchetypeShip) -> f32 {
        ship.hold_size.get() - player.equipment_description_list.get_cargo_space_occupied()
    }
    fn room(free_space: f32, archetype_id: ArchetypeId) -> i32 {
        let volume = Self::volume(archetype_id);
        if volume == 0.0 {
            i32::MAX
        } else {
            FloatConversion::float_to_int(free_space / volume)
        }
    }
    fn held(player: &PlayerData, archetype_id: ArchetypeId) -> i32 {
        player
            .equipment_description_list
            .find_matching_cargo(archetype_id, 0, 1.0)
            .map_or(0, |item| item.get_count())
    }
    fn limit(ship: &ArchetypeShip, archetype_id: ArchetypeId) -> i32 {
        if archetype_id == RepairItems::nanobots_id() {
            ship.nanobot_limit.get()
        } else if archetype_id == RepairItems::batteries_id() {
            ship.shield_battery_limit.get()
        } else if Archetype::get_equipment(archetype_id)
            .is_some_and(|archetype| archetype.get_hardpoint_type() == HardpointType::Ammo)
        {
            GameConstants::max_player_ammo()
        } else {
            -1
        }
    }
    fn cargo_bay() -> CacheString {
        EquipmentItem::with_cargo_bay_hardpoint_name(|name| name.borrow().clone())
    }
    fn is_cargo_bay(hardpoint: &str) -> bool {
        eq_ignore_case(hardpoint, &Self::cargo_bay().value())
    }
    fn mounts_internally(archetype_id: ArchetypeId) -> bool {
        HardpointFit::of_equipment(archetype_id, &mut None, &mut None) < HardpointType::Gun
    }
    fn hardpoint_free(player: &PlayerData, hardpoint: &str, slot: u16) -> bool {
        player
            .equipment_description_list
            .equip
            .borrow()
            .iter()
            .all(|item| {
                item.get_id() == slot || !eq_ignore_case(&item.get_hardpoint().value(), hardpoint)
            })
    }
    fn class_mounted(player: &PlayerData, archetype_id: ArchetypeId) -> bool {
        let Some(archetype) = Archetype::get_equipment(archetype_id) else {
            return false;
        };
        player
            .equipment_description_list
            .equip
            .borrow()
            .iter()
            .any(|item| {
                item.is_equipped()
                    && Archetype::get_equipment(item.get_archetype_id())
                        .is_some_and(|other| other.get_class_type() == archetype.get_class_type())
            })
    }
    fn depreciates(archetype_id: ArchetypeId) -> bool {
        !matches!(
            HardpointFit::of_equipment(archetype_id, &mut None, &mut None),
            HardpointType::None | HardpointType::Cargo | HardpointType::CargoPod
        ) && !GoodList::is_combinable(archetype_id)
    }
    fn free_ammo(
        player: &PlayerData,
        ship: &ArchetypeShip,
        market: &ServerBaseInfo,
        info: &GoodInfo,
        taken_space: f32,
    ) -> i32 {
        let ammo = info.free_ammo_archetype.get();
        if ammo == ArchetypeId::none()
            || info.free_ammo_count.get() <= 0
            || Archetype::get_equipment(ammo).is_none()
        {
            return 0;
        }
        let ammo_count = info.free_ammo_count.get().min(Self::stocked(
            market,
            player,
            GoodList::get_good_id(ammo),
        ));
        Self::room(Self::free_space(player, ship) - taken_space, ammo)
            .min(ammo_count)
            .min(GameConstants::max_player_ammo() - Self::held(player, ammo))
            .max(0)
    }
    pub fn buy_good(
        player: &PlayerData,
        good: GoodId,
        count: i32,
        hardpoint: Option<&str>,
    ) -> bool {
        let (Some(market), Some(info), Some(ship)) = (
            Self::market(player),
            GoodList::find_by_id(good),
            Self::ship(player),
        ) else {
            return false;
        };
        let archetype_id = info.archetype_id.get();
        let limit = Self::limit(&ship, archetype_id);
        if count <= 0
            || !matches!(info.r#type.get(), GoodType::Commodity | GoodType::Equipment)
            || Archetype::get_equipment(archetype_id).is_none()
            || Self::stocked(&market, player, good) < count
            || !Self::allowed(&market, player, good)
            || (limit >= 0 && Self::held(player, archetype_id) + count > limit)
        {
            return false;
        }
        let at_hardpoint = hardpoint.filter(|hardpoint| !Self::is_cargo_bay(hardpoint));
        let fits = match at_hardpoint {
            Some(hardpoint) => {
                count == 1
                    && HardpointFit::fits_hardpoint(&ship, archetype_id, hardpoint)
                    && Self::hardpoint_free(player, hardpoint, SubObjectIds::NONE)
            }
            None => {
                (hardpoint.is_none()
                    || (count == 1
                        && Self::mounts_internally(archetype_id)
                        && !Self::class_mounted(player, archetype_id)))
                    && count <= Self::room(Self::free_space(player, &ship), archetype_id)
            }
        };
        if !fits {
            return false;
        }
        let taken_space = if at_hardpoint.is_some() {
            0.0
        } else {
            count as f32 * Self::volume(archetype_id)
        };
        let ammo_count = Self::free_ammo(player, &ship, &market, &info, taken_space);
        let ammo = info.free_ammo_archetype.get();
        let ammo_good = GoodList::get_good_id(ammo);
        let price = Self::unit_price(&market, good) * i64::from(count)
            + Self::unit_price(&market, ammo_good) * i64::from(ammo_count);
        if price > i64::from(player.get_money()) {
            return false;
        }
        player.adjust_cash(-(price as i32), false);
        let slot = player.add_item(
            NewItem {
                archetype_id,
                hardpoint: &at_hardpoint.map_or_else(Self::cargo_bay, CacheString::from),
                count,
                status: 1.0,
                equipped: hardpoint.is_some(),
                mission: false,
            },
            true,
        );
        if !GoodList::is_combinable(archetype_id) {
            player.bought_items.borrow_mut().insert(slot);
        }
        Self::take_stock(&market, player, good, count);
        if ammo_count > 0 {
            player.add_cargo(ammo, ammo_count, 1.0, false, true);
            Self::take_stock(&market, player, ammo_good, ammo_count);
        }
        true
    }
    pub fn sell_good(player: &PlayerData, slot: u16, count: i32) -> bool {
        let (Some(market), Some(item)) = (
            Self::market(player),
            player
                .equipment_description_list
                .find_equipment_item_id(slot),
        ) else {
            return false;
        };
        let archetype_id = item.get_archetype_id();
        let good = GoodList::get_good_id(archetype_id);
        if count <= 0
            || count > item.get_count()
            || item.temporary.get()
            || GoodList::find_by_id(good).is_none()
        {
            return false;
        }
        let price = Self::price(&market, good);
        let paid =
            if Self::depreciates(archetype_id) && !player.bought_items.borrow().contains(&slot) {
                Commerce::used_price(FloatConversion::float_to_int(price * item.get_status()))
                    .wrapping_mul(count)
            } else {
                FloatConversion::float_to_int(price * count as f32)
            };
        player.adjust_cash(paid, false);
        player.remove_item(slot, count, true);
        *player.sold_goods.borrow_mut().entry(good).or_default() += count;
        true
    }
    pub fn mount_item(player: &PlayerData, slot: u16, hardpoint: &str) -> bool {
        let (Some(item), Some(ship)) = (
            player
                .equipment_description_list
                .find_equipment_item_id(slot),
            Self::ship(player),
        ) else {
            return false;
        };
        let archetype_id = item.get_archetype_id();
        if Self::is_cargo_bay(hardpoint) {
            let Some(archetype) = Archetype::get_equipment(archetype_id) else {
                return false;
            };
            if !item.is_internal() || !Self::mounts_internally(archetype_id) {
                return false;
            }
            for other in player.equipment_description_list.equip.borrow().iter() {
                if Archetype::get_equipment(other.get_archetype_id())
                    .is_some_and(|other| other.get_class_type() == archetype.get_class_type())
                {
                    other.equipped.set(false);
                }
            }
        } else if item.get_count() != 1
            || !HardpointFit::fits_hardpoint(&ship, archetype_id, hardpoint)
            || !Self::hardpoint_free(player, hardpoint, slot)
        {
            return false;
        } else {
            item.set_hardpoint(&CacheString::from(hardpoint));
        }
        item.equipped.set(true);
        player.send_equipment();
        true
    }
    pub fn unmount_item(player: &PlayerData, slot: u16) -> bool {
        let (Some(item), Some(ship)) = (
            player
                .equipment_description_list
                .find_equipment_item_id(slot),
            Self::ship(player),
        ) else {
            return false;
        };
        if !item.is_internal() {
            let needed = FloatConversion::float_to_int(
                item.get_count().max(1) as f32 * Self::volume(item.get_archetype_id()),
            );
            if needed > 0 && needed > FloatConversion::float_to_int(Self::free_space(player, &ship))
            {
                return false;
            }
            item.make_internal();
        }
        item.equipped.set(false);
        player.send_equipment();
        true
    }
    pub fn repair(player: &PlayerData, request: &RepairRequest) -> bool {
        let (Some(market), Some(ship)) = (Self::market(player), Self::ship(player)) else {
            return false;
        };
        let repair_cost = market.data.ship_repair_cost.get();
        let hull = player.relative_health.get();
        let mut groups = player.get_collision_groups();
        let equipment = &player.equipment_description_list;
        let mut price = 0i64;
        if request.hull {
            if hull >= 1.0 {
                return false;
            }
            price += i64::from(Commerce::hull_repair_price(
                ship.archetype_root_base().hit_points.get(),
                hull,
                repair_cost,
            ));
        }
        for id in &request.groups {
            let Some(group) = groups
                .iter()
                .find(|group| group.id == *id && group.health < 1.0)
            else {
                return false;
            };
            price += i64::from(Commerce::group_repair_price(
                ship.get_group_by_id(*id)
                    .map_or(0, |group| group.hit_points.get()),
                group.health,
                repair_cost,
            ));
        }
        for id in &request.equipment {
            let Some(item) = equipment.find_equipment_item_id(*id).filter(|item| {
                item.get_status() < 1.0
                    && HardpointFit::of_equipment(item.get_archetype_id(), &mut None, &mut None)
                        != HardpointType::Cargo
                    && Archetype::get_equipment(item.get_archetype_id()).is_some_and(|archetype| {
                        archetype.archetype_root_base().ids_name.get() != StringId::None
                    })
            }) else {
                return false;
            };
            price += i64::from(Commerce::equipment_repair_price(
                Self::price(&market, GoodList::get_good_id(item.get_archetype_id())),
                item.get_status(),
                item.get_count(),
            ));
        }
        if price > i64::from(player.get_money()) {
            return false;
        }
        player.adjust_cash(-(price as i32), false);
        if request.hull {
            player.set_hull_status(1.0, true);
        }
        if !request.groups.is_empty() {
            for group in groups.iter_mut() {
                if request.groups.contains(&group.id) {
                    group.health = 1.0;
                }
            }
            player.set_collision_groups(&groups);
        }
        if !request.equipment.is_empty() {
            for id in &request.equipment {
                if let Some(item) = equipment.find_equipment_item_id(*id) {
                    item.status.set(1.0);
                }
            }
            player.send_equipment();
        }
        true
    }
    fn sale_value(market: &ServerBaseInfo, item: &EquipmentItem, count: i32) -> i64 {
        let good = GoodList::get_good_id(item.get_archetype_id());
        if GoodList::find_by_id(good).is_none() {
            return 0;
        }
        let price = Self::price(market, good);
        i64::from(if Self::depreciates(item.get_archetype_id()) {
            Commerce::used_value(price, count, item.get_status())
        } else {
            count.wrapping_mul(FloatConversion::float_to_int(price))
        })
    }
    fn ship_value(market: &ServerBaseInfo, player: &PlayerData) -> i64 {
        let Some(good) = GoodList::get().find_by_ship_archetype(player.ship_archetype.get()) else {
            return 0;
        };
        i64::from(Commerce::ship_value(
            FloatConversion::float_to_int(Self::price(market, good.good_id.get())),
            player.relative_health.get(),
            &player.collision_groups.borrow(),
        ))
    }
    pub fn buy_ship(player: &PlayerData, package: GoodId, loadout: &EquipmentItemList) -> bool {
        let (Some(market), Some(info)) = (Self::market(player), GoodList::find_by_id(package))
        else {
            return false;
        };
        let Some(hull) = GoodList::find_by_id(info.hull_good_id.get()) else {
            return false;
        };
        let Some(ship) = Archetype::get_ship(hull.ship_archetype_id.get()) else {
            return false;
        };
        if info.r#type.get() != GoodType::Ship
            || Self::stocked(&market, player, package) <= 0
            || !Self::allowed(&market, player, package)
        {
            return false;
        }
        let owned = &player.equipment_description_list;
        let mut kept: BTreeMap<u16, i32> = BTreeMap::new();
        let mut taken: BTreeMap<ArchetypeId, i32> = BTreeMap::new();
        let mut mounted: Vec<String> = Vec::new();
        let mut price =
            Self::unit_price(&market, hull.good_id.get()) - Self::ship_value(&market, player);
        let new_loadout = EquipmentItemList::new();
        for wanted in loadout.equip.borrow().iter() {
            let archetype_id = wanted.get_archetype_id();
            let count = wanted.get_count();
            let item = EquipmentItem::new();
            if wanted.get_id() == SubObjectIds::NONE {
                let offered = info
                    .loadout
                    .equip
                    .borrow()
                    .iter()
                    .filter(|addon| addon.get_archetype_id() == archetype_id)
                    .map(|addon| addon.get_count())
                    .sum::<i32>();
                let taken = taken.entry(archetype_id).or_default();
                *taken += count;
                if *taken > offered {
                    return false;
                }
                item.archetype_id.set(archetype_id);
                item.status.set(1.0);
                price += Self::unit_price(&market, GoodList::get_good_id(archetype_id))
                    * i64::from(count);
            } else {
                let Some(own) = owned.find_equipment_item_id(wanted.get_id()) else {
                    return false;
                };
                let kept = kept.entry(own.get_id()).or_default();
                *kept += count;
                if own.get_archetype_id() != archetype_id
                    || *kept > own.get_count()
                    || Archetype::get_equipment(archetype_id).is_some_and(|archetype| {
                        archetype.get_class_type() == ArchetypeClassType::Engine
                    })
                {
                    return false;
                }
                item.copy_from(&own);
                if *kept != count {
                    item.id.set(SubObjectIds::NONE);
                }
            }
            if count <= 0 {
                return false;
            }
            item.set_count(count);
            item.set_hardpoint(&wanted.get_hardpoint());
            if wanted.is_internal() {
                item.equipped
                    .set(wanted.is_equipped() && Self::mounts_internally(archetype_id));
            } else {
                let hardpoint = wanted.get_hardpoint().value().to_ascii_lowercase();
                let placed_by_package = wanted.get_id() == SubObjectIds::NONE
                    && info.loadout.equip.borrow().iter().any(|addon| {
                        addon.get_archetype_id() == archetype_id
                            && eq_ignore_case(&addon.get_hardpoint().value(), &hardpoint)
                    });
                if count != 1
                    || !(placed_by_package
                        || HardpointFit::fits_hardpoint(&ship, archetype_id, &hardpoint))
                    || mounted.contains(&hardpoint)
                {
                    return false;
                }
                mounted.push(hardpoint);
                item.equipped.set(true);
            }
            new_loadout.equip.borrow_mut().push(item);
        }
        for archetype_id in [RepairItems::nanobots_id(), RepairItems::batteries_id()] {
            let limit = Self::limit(&ship, archetype_id);
            let carried = new_loadout
                .equip
                .borrow()
                .iter()
                .filter(|item| item.get_archetype_id() == archetype_id)
                .map(|item| item.get_count())
                .sum::<i32>();
            if limit >= 0 && carried > limit {
                return false;
            }
        }
        if FloatConversion::float_to_int(new_loadout.get_cargo_space_occupied())
            > FloatConversion::float_to_int(ship.hold_size.get())
        {
            return false;
        }
        for own in owned.equip.borrow().iter() {
            let left = own.get_count() - kept.get(&own.get_id()).copied().unwrap_or(0);
            if left > 0 {
                price -= Self::sale_value(&market, own, left);
            }
        }
        if price > i64::from(player.get_money()) {
            return false;
        }
        player.adjust_cash(
            -(price.clamp(
                -i64::from(PlayerData::MAX_MONEY),
                i64::from(PlayerData::MAX_MONEY),
            ) as i32),
            false,
        );
        player.set_equipment(&new_loadout);
        player.set_ship_archetype(ship.get_id());
        player.set_hull_status(1.0, true);
        let groups = player.get_collision_groups();
        player.set_collision_groups(&groups);
        true
    }
}

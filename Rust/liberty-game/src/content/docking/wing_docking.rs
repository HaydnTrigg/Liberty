use crate::common::ObjectId;
use crate::common::SystemId;
use crate::common::TerminalType;
use crate::content::ContentModule;
use crate::content::DockReservation;
use crate::content::NpcDirectives;
use crate::content::NpcDirectivesBase;
use crate::content::NpcShip;
use crate::content::directives::NpcDirectiveType;
use crate::content::directives::NpcDockDirective;
use crate::content::docking::DockRequests;
use crate::content::players::ContentPlayer;
use crate::content::space::NpcGroups;
use crate::content::systems::SystemInfo;
use crate::server::DockHostResponse;
use crate::server::ShipAi;
use crate::server::ShipAiDirectivePriority;
use crate::server::ShipAiDockDirective;
use crate::server::ShipAiOperation;
use crate::server::space::EquipmentRequest;
use crate::server::space::SpaceObjects;
use crate::server::space::SpaceObjectsEquipmentInfo;
use crate::server::space::SpaceObjectsEquipmentInfoBase;
use crate::server::space::SpaceObjectsTerminalInfo;
use std::any::Any;
use std::rc::Rc;

pub struct WingDocking;

impl WingDocking {
    pub fn dock_followers(
        system: SystemId,
        ship: ObjectId,
        dock_player_ships: bool,
        release_player_ships: bool,
    ) {
        let info = SystemInfo::require(system);
        let Some(leader) = info.find_ship(ship) else {
            return;
        };
        if NpcDirectivesBase::is_follower(&leader) {
            return;
        }

        let wing = NpcGroups::collect_followers(leader.npc_directives_base().leader.get());
        if wing.len() <= 1 {
            return;
        }

        let mut npc_ships: Vec<Rc<NpcShip>> = Vec::new();
        let mut player_ships: Vec<Rc<dyn NpcDirectives>> = Vec::new();
        for member in wing.iter().skip(1) {
            if let Some(npc) = info.find_npc_ship(member.get_id()) {
                npc_ships.push(npc);
            } else if let Some(player) = ContentPlayer::find_by_ship(member.get_id())
                && player.get_ship().is_some()
            {
                player_ships.push(player.required_ship());
            }
        }

        for npc in &npc_ships {
            let npc_directives: Rc<dyn NpcDirectives> = npc.clone();
            NpcGroups::break_formation(&npc_directives);
            npc.copy_directives(&leader);

            let behavior = if leader.is_npc_ship() {
                (leader.clone() as Rc<dyn Any>)
                    .downcast::<NpcShip>()
                    .expect("Specified cast is not valid.")
                    .get_behavior()
            } else {
                None
            };
            if let Some(behavior) = behavior {
                npc.set_behavior_new_behavior_reset(
                    behavior.clone_behavior().as_ref(),
                    true,
                    false,
                );
                npc.behavior.required().release();
            }
        }

        if !release_player_ships && !dock_player_ships {
            return;
        }

        for player_ship in &player_ships {
            NpcGroups::break_formation(player_ship);
        }

        if !dock_player_ships {
            return;
        }

        for player_ship in &player_ships {
            let directives = leader.get_directives();
            let mut target = ObjectId::none();
            let mut index: u32 = 0;
            let first = directives.base.borrow().first().cloned();
            if let Some(first) = first {
                if first.get_directive_type() == NpcDirectiveType::Dock
                    && let Ok(dock_directive) =
                        (first as Rc<dyn Any>).downcast::<NpcDockDirective>()
                {
                    let dock = ShipAiDockDirective::duplicate(&dock_directive.operation);
                    let mut dock_target = dock.target.get();
                    let found = DockRequests::find_dock_reservation(
                        player_ship.get_id(),
                        &mut dock_target,
                        &mut index,
                    );
                    dock.target.set(dock_target);
                    if found {
                        dock.use_index.set(true);
                        dock.index.set(index as i32);
                    }
                    ShipAi::submit_directive(
                        player_ship.get_id(),
                        &(dock as Rc<dyn ShipAiOperation>),
                    );
                }
            } else if DockRequests::find_dock_reservation(
                player_ship.get_id(),
                &mut target,
                &mut index,
            ) {
                let dock = ShipAiDockDirective::new();
                dock.target.set(target);
                dock.base
                    .fire_weapons
                    .set(ShipAiDirectivePriority::MayFight);
                dock.use_index.set(true);
                dock.index.set(index as i32);
                ShipAi::submit_directive(player_ship.get_id(), &(dock as Rc<dyn ShipAiOperation>));
            }
        }
    }
    pub fn dock_followers_at_once(system: SystemId, ship: ObjectId, target: ObjectId, index: i32) {
        let Some(npc) = SystemInfo::require(system).find_ship(ship) else {
            return;
        };

        let wing = NpcGroups::collect_followers(npc.npc_directives_base().leader.get());
        if wing.is_empty() {
            return;
        }

        for member in wing.iter().skip(1) {
            let reservation = DockReservation::new();
            reservation.system.set(system);
            reservation.scripted.set(false);
            reservation.ship.set(member.get_id());
            reservation.dock_point_index.set(index);
            reservation.target.set(target);
            reservation.at_point.set(false);
            ContentModule::current().dock_requests.add_last(reservation);

            SpaceObjects::dock(
                member.get_id(),
                target,
                index,
                DockHostResponse::ProceedDock,
            );
        }
    }
    pub fn has_player_in_group(system: &Rc<SystemInfo>, ship: ObjectId) -> bool {
        if ContentPlayer::find_by_ship(ship).is_some() {
            return true;
        }

        let Some(npc) = system.find_ship(ship) else {
            return false;
        };

        let wing = NpcGroups::collect_followers(npc.npc_directives_base().leader.get());
        for member in &wing {
            if ContentPlayer::find_by_ship(member.get_id()).is_some() {
                return true;
            }
        }
        false
    }
    pub fn set_ship_lights(ship: ObjectId, lights_on: bool) {
        SpaceObjects::activate_equipment(ship, &WingDocking::ship_lights(lights_on));
    }
    pub fn set_wing_lights(ship: ObjectId, lights_on: bool, system: &Rc<SystemInfo>) {
        let info = WingDocking::ship_lights(lights_on);
        let Some(npc) = system.find_ship(ship) else {
            return;
        };

        let mut wing = NpcGroups::collect_followers(npc.npc_directives_base().leader.get());
        if wing.is_empty() {
            wing.push(npc);
        }
        for member in &wing {
            SpaceObjects::activate_equipment(member.get_id(), &info);
        }
    }
    fn ship_lights(lights_on: bool) -> Rc<dyn SpaceObjectsEquipmentInfo> {
        let info = SpaceObjectsEquipmentInfoBase::new_rc();
        info.r#type.set(EquipmentRequest::EquipmentLights);
        info.activate.set(lights_on);
        info
    }
    pub fn follow_leader_dock(ship: &Rc<dyn NpcDirectives>) {
        if !NpcDirectivesBase::is_follower(ship) {
            return;
        }

        let Some(group_leader) =
            NpcGroups::find_group_leader(ship.npc_directives_base().leader.get())
        else {
            return;
        };

        let leader_id = group_leader.get_id();
        let mut target = ObjectId::none();
        let mut index: u32 = 0;
        let mut terminal_type = TerminalType::None;
        if DockRequests::find_dock_reservation_terminal_type(
            leader_id,
            &mut target,
            &mut index,
            &mut terminal_type,
        ) && (terminal_type == TerminalType::Jump || terminal_type == TerminalType::Airlock)
        {
            ContentModule::current()
                .dock_requests
                .add_last(DockReservation::new_npc_target_index(
                    ship,
                    target,
                    index as i32,
                ));
            SpaceObjects::dock(
                ship.get_id(),
                target,
                index as i32,
                DockHostResponse::ProceedDock,
            );
        }
    }
    pub fn cancel_leader_dock(ship: &Rc<dyn NpcDirectives>, leader: i32) {
        let Some(group_leader) = NpcGroups::find_group_leader(leader) else {
            return;
        };

        let leader_id = group_leader.get_id();
        for reservation in ContentModule::current().dock_requests.values() {
            if reservation.ship.get() == leader_id {
                let terminal = SpaceObjectsTerminalInfo::new();
                SpaceObjects::get_terminal_info(
                    reservation.target.get(),
                    reservation.dock_point_index.get(),
                    &terminal,
                );
                if terminal.r#type.get() == TerminalType::Jump
                    || terminal.r#type.get() == TerminalType::Airlock
                {
                    DockRequests::cancel_dock(ship.get_id(), false);
                }
                return;
            }
        }
    }
}

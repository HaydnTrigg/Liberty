use crate::common::DamageCause;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::SystemId;
use crate::common::ai::CombatState;
use crate::content::ContentModule;
use crate::content::ControlledObject;
use crate::content::NpcDirectives;
use crate::content::ReputationScale;
use crate::content::comms::GcsCombatEvent;
use crate::content::comms::GcsCommEvent;
use crate::content::comms::GcsEvent;
use crate::content::comms::GcsEventKind;
use crate::content::comms::GcsHandler;
use crate::content::comms::GcsHandlerBase;
use crate::content::comms::GcsHandlers;
use crate::content::comms::GcsSettings;
use crate::content::comms::GcsSpeakers;
use crate::content::messages::AngerMessage;
use crate::content::messages::CombatDriftMessage;
use crate::content::messages::CombatStateMessage;
use crate::content::messages::FleeMessage;
use crate::content::messages::HelpMessage;
use crate::content::messages::InsightsMessage;
use crate::content::messages::NewLeaderMessage;
use crate::content::players::ContentPlayer;
use crate::content::systems::SystemInfo;
use crate::server::ControllerMessage;
use crate::server::DestroyType;
use crate::server::Reputations;
use crate::server::messages::DamageMessage;
use crate::server::messages::DeathFuseMessage;
use crate::server::messages::ObjectDestroyedMessage;
use crate::server::space::SpaceObjects;
use std::any::Any;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsCombatHandler {
    pub this: Weak<Self>,
    pub base: GcsHandlerBase,
}

impl GcsCombatHandler {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsHandlerBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl GcsHandler for GcsCombatHandler {
    fn gcs_handler_base(&self) -> &GcsHandlerBase {
        &self.base
    }
    fn gcs_handler_rc(&self) -> Rc<dyn GcsHandler> {
        self.rc()
    }
    fn handle(&self, message: &Rc<dyn ControllerMessage>) {
        let any = message.clone() as Rc<dyn Any>;
        let any = match any.downcast::<DamageMessage>() {
            Ok(damage) => {
                let cause = damage.cause.get();
                if damage
                    .damage
                    .get()
                    .partial_cmp(&0.0)
                    .is_none_or(Ordering::is_le)
                    || cause < DamageCause::Gun
                    || (cause > DamageCause::Missile && cause != DamageCause::Mine)
                {
                    return;
                }

                let system = SystemInfo::get(damage.system.get());
                let mut r#type = ObjectType::None;
                if !SpaceObjects::get_type(damage.object.get(), &mut r#type)
                    || !GcsSettings::can_send_line(
                        GcsEventKind::Damage,
                        system.as_ref(),
                        damage.inflictor.get(),
                        damage.object.get(),
                    )
                {
                    return;
                }

                let mut health = 0.0f32;
                SpaceObjects::get_relative_health(damage.object.get(), &mut health);
                if health < 1.0 {
                    GcsSettings::add_history(
                        GcsEventKind::Damage,
                        damage.inflictor.get(),
                        damage.object.get(),
                    );

                    let event = GcsCombatEvent::new(system.as_ref(), GcsEventKind::Damage);
                    event
                        .gcs_comm_event_base()
                        .sender
                        .set(damage.inflictor.get());
                    event
                        .gcs_comm_event_base()
                        .receiver
                        .set(damage.object.get());
                    event.health.set(health);
                    ContentModule::current()
                        .gcs_manager
                        .handle(&(event as Rc<dyn GcsEvent>));
                }
                return;
            }
            Err(any) => any,
        };
        let any = match any.downcast::<DeathFuseMessage>() {
            Ok(fuse) => {
                let system = SystemInfo::require(fuse.system.get());
                if system.find_ship(fuse.object.get()).is_some()
                    && GcsSettings::can_send_line(
                        GcsEventKind::Kill,
                        Some(&system),
                        ObjectId::none(),
                        fuse.object.get(),
                    )
                {
                    let event = GcsCombatEvent::new(Some(&system), GcsEventKind::Kill);
                    event.gcs_comm_event_base().receiver.set(fuse.object.get());
                    let time = ContentModule::current()
                        .gcs_manager
                        .handle(&(event as Rc<dyn GcsEvent>));
                    fuse.time.set(time);
                    GcsSettings::add_history(
                        GcsEventKind::Kill,
                        ObjectId::none(),
                        fuse.object.get(),
                    );
                }
                return;
            }
            Err(any) => any,
        };
        let any = match any.downcast::<ObjectDestroyedMessage>() {
            Ok(destroyed) => {
                if destroyed.r#type.get() != DestroyType::Fuse {
                    return;
                }

                let system = SystemInfo::require(destroyed.system.get());
                let killer = system.find_ship(destroyed.killer.get());
                let victim = system.find_ship(destroyed.object.get());
                let Some(killer) = killer else {
                    return;
                };

                if let Some(victim) = &victim
                    && ContentPlayer::find_by_ship(killer.get_id()).is_some()
                    && ContentPlayer::find_by_ship(victim.get_id()).is_none()
                {
                    let mut attitude = 0.0f32;
                    Reputations::get_group_feelings_towards(
                        killer.required_reputation().get_reputation(),
                        victim.required_reputation().get_affiliation(),
                        &mut attitude,
                    );
                    if attitude >= ReputationScale::NEUTRAL_MINIMUM {
                        return;
                    }
                }

                if GcsSettings::can_send_line(
                    GcsEventKind::Kill,
                    Some(&system),
                    destroyed.killer.get(),
                    destroyed.object.get(),
                ) {
                    let event = GcsCombatEvent::new(Some(&system), GcsEventKind::Kill);
                    event
                        .gcs_comm_event_base()
                        .sender
                        .set(destroyed.killer.get());
                    ContentModule::current()
                        .gcs_manager
                        .handle(&(event as Rc<dyn GcsEvent>));
                    GcsSettings::add_history(
                        GcsEventKind::Kill,
                        destroyed.killer.get(),
                        destroyed.object.get(),
                    );
                }
                return;
            }
            Err(any) => any,
        };
        let any = match any.downcast::<CombatDriftMessage>() {
            Ok(drift) => {
                let system = SystemInfo::get(drift.base.system.get());
                if GcsSettings::can_send_line(
                    GcsEventKind::CombatDrift,
                    system.as_ref(),
                    drift.base.ship.get(),
                    ObjectId::none(),
                ) {
                    GcsHandlers::handle_combat_event(
                        system.as_ref(),
                        GcsEventKind::CombatDrift,
                        drift.base.ship.get(),
                        ObjectId::none(),
                    );
                }
                return;
            }
            Err(any) => any,
        };
        let any = match any.downcast::<CombatStateMessage>() {
            Ok(state) => {
                let system = SystemInfo::get(state.system.get());
                match state.r#type.get() {
                    CombatState::Attacking => {
                        if GcsSettings::can_send_line(
                            GcsEventKind::Engage,
                            system.as_ref(),
                            state.sender.get(),
                            state.receiver.get(),
                        ) {
                            GcsHandlers::handle_combat_event(
                                system.as_ref(),
                                GcsEventKind::Engage,
                                state.sender.get(),
                                state.receiver.get(),
                            );
                        }
                    }
                    CombatState::TooHostile => {
                        if GcsSettings::can_send_line(
                            GcsEventKind::NoEngagement,
                            system.as_ref(),
                            state.sender.get(),
                            state.receiver.get(),
                        ) {
                            let mut r#type = ObjectType::None;
                            SpaceObjects::get_type(state.sender.get(), &mut r#type);
                            if r#type.is_ship() {
                                GcsSettings::add_history(
                                    GcsEventKind::NoEngagement,
                                    state.sender.get(),
                                    state.receiver.get(),
                                );

                                let event = GcsCombatEvent::new(
                                    system.as_ref(),
                                    GcsEventKind::NoEngagement,
                                );
                                event.combat_state.set(state.r#type.get());
                                event.gcs_comm_event_base().sender.set(state.sender.get());
                                event
                                    .gcs_comm_event_base()
                                    .receiver
                                    .set(state.receiver.get());
                                ContentModule::current()
                                    .gcs_manager
                                    .handle(&(event as Rc<dyn GcsEvent>));
                            }
                        }
                    }
                    CombatState::NoTarget => {
                        if GcsSettings::can_send_line(
                            GcsEventKind::AllClear,
                            system.as_ref(),
                            state.sender.get(),
                            state.receiver.get(),
                        ) {
                            GcsSettings::add_history(
                                GcsEventKind::AllClear,
                                state.sender.get(),
                                state.receiver.get(),
                            );

                            let event =
                                GcsCombatEvent::new(system.as_ref(), GcsEventKind::AllClear);
                            event.gcs_comm_event_base().sender.set(state.sender.get());
                            event
                                .gcs_comm_event_base()
                                .receiver
                                .set(state.receiver.get());
                            ContentModule::current()
                                .gcs_manager
                                .handle(&(event as Rc<dyn GcsEvent>));
                        }
                    }
                }
                return;
            }
            Err(any) => any,
        };
        let any = match any.downcast::<HelpMessage>() {
            Ok(pair) => {
                handle_pair(
                    GcsEventKind::Help,
                    pair.base.system.get(),
                    pair.base.ship.get(),
                    pair.base.object.get(),
                );
                return;
            }
            Err(any) => any,
        };
        let any = match any.downcast::<InsightsMessage>() {
            Ok(pair) => {
                handle_pair(
                    GcsEventKind::Insights,
                    pair.base.system.get(),
                    pair.base.ship.get(),
                    pair.base.object.get(),
                );
                return;
            }
            Err(any) => any,
        };
        let any = match any.downcast::<FleeMessage>() {
            Ok(flee) => {
                let system = SystemInfo::get(flee.system.get());
                if GcsSettings::can_send_line(
                    GcsEventKind::Flight,
                    system.as_ref(),
                    flee.ship.get(),
                    ObjectId::none(),
                ) {
                    GcsSettings::add_history(
                        GcsEventKind::Flight,
                        flee.ship.get(),
                        ObjectId::none(),
                    );

                    let event = GcsCombatEvent::new(system.as_ref(), GcsEventKind::Flight);
                    event.gcs_comm_event_base().sender.set(flee.ship.get());
                    event.flee_reason.set(flee.reason.get());
                    ContentModule::current()
                        .gcs_manager
                        .handle(&(event as Rc<dyn GcsEvent>));
                }
                return;
            }
            Err(any) => any,
        };
        let any = match any.downcast::<AngerMessage>() {
            Ok(fire) => {
                if !fire.hostile.get() {
                    let system = SystemInfo::get(fire.system.get());
                    if GcsSettings::can_send_line(
                        GcsEventKind::FriendlyFire,
                        system.as_ref(),
                        fire.player_ship.get(),
                        fire.object.get(),
                    ) {
                        GcsHandlers::handle_combat_event(
                            system.as_ref(),
                            GcsEventKind::FriendlyFire,
                            fire.player_ship.get(),
                            fire.object.get(),
                        );
                    }
                }
                return;
            }
            Err(any) => any,
        };
        if let Ok(new_leader) = any.downcast::<NewLeaderMessage>() {
            let ships = &new_leader.ships;
            let leader = ships[0].clone();
            if leader.is_space_pop()
                && GcsSpeakers::in_group(&leader.npc_directives_rc())
                && GcsSettings::can_send_line(
                    GcsEventKind::NewLeader,
                    leader.get_system().as_ref(),
                    leader.get_id(),
                    ships[1].get_id(),
                )
            {
                GcsHandlers::handle_combat_event(
                    leader.get_system().as_ref(),
                    GcsEventKind::NewLeader,
                    leader.get_id(),
                    ships[1].get_id(),
                );
            }
        }
    }
}

fn handle_pair(kind: GcsEventKind, system: SystemId, ship: ObjectId, object: ObjectId) {
    let system = SystemInfo::get(system);
    if GcsSettings::can_send_line(kind, system.as_ref(), ship, object) {
        GcsHandlers::handle_combat_event(system.as_ref(), kind, ship, object);
    }
}

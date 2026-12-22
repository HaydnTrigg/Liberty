use crate::common::ObjectId;
use crate::content::ContentModule;
use crate::content::ControlledObject;
use crate::content::NpcShip;
use crate::content::NpcShipEvent;
use crate::content::NpcShipEventKind;
use crate::server::CommResult;
use crate::server::ControllerMessage;
use crate::server::GameApi;
use crate::server::ShipAiIContentCallback;
use crate::server::ShipAiIContentCallbackLeadProgressType;
use crate::server::ShipAiIContentCallbackTetherStatusType;
use crate::server::messages::CommCompleteMessage;
use crate::server::messages::ObjectDestroyedMessage;
use crate::server::messages::TimerExpiredMessage;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct NpcShipEvents {
    pub this: Weak<Self>,
    pub base: RefCell<Vec<Rc<NpcShipEvent>>>,
    pub last_lead: Cell<ShipAiIContentCallbackLeadProgressType>,
    pub last_tether: Cell<ShipAiIContentCallbackTetherStatusType>,
}

impl NpcShipEvents {
    pub const REPORT_DELAY: f32 = 30.0;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: Default::default(),
            last_lead: Cell::new(Default::default()),
            last_tether: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn find_event(
        &self,
        mut predicate: impl FnMut(&Rc<NpcShipEvent>) -> bool,
    ) -> Option<Rc<NpcShipEvent>> {
        self.base
            .borrow()
            .iter()
            .find(|event| predicate(event))
            .cloned()
    }
    fn make_event(npc: Rc<NpcShip>) -> Rc<NpcShipEvent> {
        NpcShipEvent::new_npc(npc)
    }
    pub fn receive(&self, message: &Rc<dyn ControllerMessage>) {
        let any = message.clone() as Rc<dyn Any>;
        if let Ok(timer) = any.clone().downcast::<TimerExpiredMessage>() {
            let Some(event) = self.find_event(|waiting| waiting.timer.get() == timer.id.get())
            else {
                return;
            };
            let npc = event.npc.clone();
            match event.kind.get() {
                NpcShipEventKind::Quiet => npc.set_quiet(false),
                NpcShipEventKind::Lead => {
                    self.last_lead
                        .set(ShipAiIContentCallbackLeadProgressType::None);
                    npc.lead_object_event(
                        event.object.get(),
                        event.lead.get(),
                        event.distance.get(),
                        event.position.get(),
                    );
                }
                NpcShipEventKind::Tether => {
                    self.last_tether
                        .set(ShipAiIContentCallbackTetherStatusType::None);
                    npc.tether_object_event(
                        npc.controlled_object_base().id.get(),
                        event.object.get(),
                        event.tether.get(),
                        event.position.get(),
                    );
                }
            }
            if event.kind.get() >= NpcShipEventKind::Quiet
                && event.kind.get() <= NpcShipEventKind::Tether
            {
                event.timer.set(0);
            }
        } else if let Ok(destroyed) = any.clone().downcast::<ObjectDestroyedMessage>() {
            let index = self.base.borrow().iter().position(|waiting| {
                waiting.npc.controlled_object_base().id.get() == destroyed.object.get()
            });
            if let Some(index) = index {
                self.base.borrow_mut().remove(index);
            }
        } else if let Ok(done) = any.downcast::<CommCompleteMessage>() {
            let events = self.base.borrow().clone();
            for waiting in events {
                if waiting.npc.controlled_object_base().id.get() == done.sender.get()
                    && waiting.report_line.get() == done.line.get() as i32
                    && done.result.get() == CommResult::Said
                {
                    waiting.npc.report_target();
                    return;
                }
            }
        }
    }
    pub fn set_report_line(&self, npc: Rc<NpcShip>, value: i32) {
        let id = npc.controlled_object_base().id.get();
        if let Some(found) =
            self.find_event(|waiting| waiting.npc.controlled_object_base().id.get() == id)
        {
            found.report_line.set(value);
            return;
        }
        let event = Self::make_event(npc);
        event.timer.set(0);
        event.report_line.set(value);
        self.base.borrow_mut().push(event);
    }
    pub fn cancel(&self, npc: &Rc<NpcShip>) {
        let id = npc.controlled_object_base().id.get();
        if let Some(found) =
            self.find_event(|waiting| waiting.npc.controlled_object_base().id.get() == id)
        {
            found.timer.set(0);
        }
    }
    pub fn delay(&self, npc: &Rc<NpcShip>, delay: f32) {
        let id = ContentModule::next_timer_id();
        npc.set_quiet(true);
        npc.report_countdown.set(NpcShip::REPORT_COUNTDOWN_START);
        let event = self.event_of(npc.clone());
        event.timer.set(id);
        event.kind.set(NpcShipEventKind::Quiet);
        self.last_lead
            .set(ShipAiIContentCallbackLeadProgressType::None);
        self.last_tether
            .set(ShipAiIContentCallbackTetherStatusType::None);
        Self::start_timer(id, delay);
    }
    pub fn delay_lead(
        &self,
        npc: &Rc<NpcShip>,
        object_id: ObjectId,
        lead: ShipAiIContentCallbackLeadProgressType,
        distance: f32,
        position: Vector,
    ) {
        let id = ContentModule::next_timer_id();
        let event = self.event_of(npc.clone());
        event.kind.set(NpcShipEventKind::Lead);
        event.timer.set(id);
        event.object.set(object_id);
        event.lead.set(lead);
        event.distance.set(distance);
        event.position.set(position);
        Self::start_timer(id, Self::REPORT_DELAY);
        self.last_lead.set(lead);
    }
    pub fn delay_tether(
        &self,
        npc: &Rc<NpcShip>,
        object_id: ObjectId,
        tether: ShipAiIContentCallbackTetherStatusType,
        position: Vector,
    ) {
        let id = ContentModule::next_timer_id();
        let event = self.event_of(npc.clone());
        event.kind.set(NpcShipEventKind::Tether);
        event.timer.set(id);
        event.object.set(object_id);
        event.tether.set(tether);
        event.position.set(position);
        Self::start_timer(id, Self::REPORT_DELAY);
        self.last_tether.set(tether);
    }
    fn event_of(&self, npc: Rc<NpcShip>) -> Rc<NpcShipEvent> {
        let id = npc.controlled_object_base().id.get();
        if let Some(found) =
            self.find_event(|waiting| waiting.npc.controlled_object_base().id.get() == id)
        {
            return found;
        }
        let event = Self::make_event(npc);
        event.report_line.set(0);
        self.base.borrow_mut().push(event.clone());
        event
    }
    pub fn start_timer(id: u32, seconds: f32) {
        let message = TimerExpiredMessage::new();
        message.id.set(id);
        GameApi::set_timer(
            ContentModule::current().space_support_id.get(),
            &message,
            seconds,
        );
    }
}

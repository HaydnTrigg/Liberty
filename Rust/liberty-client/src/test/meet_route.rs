use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::screens::Chat;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_game::common::ClientId;
use liberty_game::common::ObjectId;
use liberty_game::server::ChatId;
use liberty_game::server::GroupMessageType;
use std::cell::Cell;
use std::cell::RefCell;

thread_local! {
    static MEET_ROUTE_OTHER_ROLE: RefCell<String> = const { RefCell::new(String::new()) };
    static MEET_ROUTE_OTHER_NAME: RefCell<String> = const { RefCell::new(String::new()) };
    static MEET_ROUTE_OTHER_PLAYER: Cell<ClientId> = Cell::new(ClientId::none());
    static MEET_ROUTE_OTHER_SHIP: Cell<ObjectId> = Cell::new(ObjectId::none());
    static MEET_ROUTE_CHAT_RECEIVED: Cell<bool> = const { Cell::new(false) };
    static MEET_ROUTE_JOIN_SENT: Cell<bool> = const { Cell::new(false) };
    static MEET_ROUTE_GROUPED: Cell<bool> = const { Cell::new(false) };
}

pub struct MeetRoute;

impl MeetRoute {
    pub const ROUTE: TestRoute = TestRoute::new("meet", || Box::pin(Self::run()));
    pub const MOVE_DISTANCE: f32 = 50.0;
    pub const LINGER_TIME: u64 = 5000;
    fn other_name() -> String {
        MEET_ROUTE_OTHER_NAME.with(|cell| cell.borrow().clone())
    }
    pub fn on_player_listed(name: Option<&str>, player: ClientId) {
        let other_name = Self::other_name();
        if !other_name.is_empty() && name == Some(&other_name) {
            MEET_ROUTE_OTHER_PLAYER.set(player);
            TestDriver::report(&format!("{other_name} is on the server (client {player})"));
        }
    }
    pub fn on_ship_created(owner_player: ClientId, ship: ObjectId) {
        let other = MEET_ROUTE_OTHER_PLAYER.get();
        if other != ClientId::none()
            && owner_player == other
            && MEET_ROUTE_OTHER_SHIP.get() == ObjectId::none()
        {
            MEET_ROUTE_OTHER_SHIP.set(ship);
            TestDriver::report(&format!("the other's ship {ship} created"));
        }
    }
    pub fn on_chat(from: ChatId, text: Option<&str>) {
        let other = MEET_ROUTE_OTHER_PLAYER.get();
        if other == ClientId::none() || from != ChatId::from(other) {
            return;
        }
        let other_role = MEET_ROUTE_OTHER_ROLE.with(|cell| cell.borrow().clone());
        let line = format!("{}: {}", Self::other_name(), Self::meet_line(&other_role));
        if text == Some(&line) {
            MEET_ROUTE_CHAT_RECEIVED.set(true);
            TestDriver::report(&format!("chat: {line}"));
        }
    }
    pub fn on_group_message(r#type: GroupMessageType, client: ClientId) {
        let other = MEET_ROUTE_OTHER_PLAYER.get();
        if other == ClientId::none() || client != other {
            return;
        }
        if r#type == GroupMessageType::Invited && !MEET_ROUTE_JOIN_SENT.replace(true) {
            TestDriver::report("invited");
            Chat::send_group_message(GroupMessageType::Join, other);
        } else if r#type == GroupMessageType::MemberAdded && !MEET_ROUTE_GROUPED.replace(true) {
            TestDriver::report("in a group with the other");
        }
    }
    fn meet_line(role: &str) -> String {
        format!("meet {role}")
    }
    async fn run() {
        let role = TestDriver::role();
        let other_role = match role.as_str() {
            "a" => "b",
            "b" => "a",
            _ => {
                TestDriver::finish(false, Some("LIBERTY_TEST_ROLE is not a or b"));
                return;
            }
        };
        MEET_ROUTE_OTHER_ROLE.with(|cell| *cell.borrow_mut() = other_role.to_string());
        MEET_ROUTE_OTHER_NAME
            .with(|cell| *cell.borrow_mut() = TestDriver::character_name(other_role));
        RouteSteps::join_server().await;

        let mut flown = false;
        let mut other_ship_start = None;
        let mut other_moved = false;
        let mut chat_sent = false;
        let mut met_time = None;
        RouteSteps::every(|| {
            if !flown && TestDriver::launch_and_fly() {
                flown = true;
                TestDriver::report("flown");
            }
            let other_ship = MEET_ROUTE_OTHER_SHIP.get();
            if other_ship != ObjectId::none()
                && !other_moved
                && let Some(ship) = ObjectDatabase::find_by_id(other_ship, ObjectKind::Ship)
            {
                let start = *other_ship_start.get_or_insert_with(|| ship.get_position());
                if (ship.get_position() - start).magnitude() > Self::MOVE_DISTANCE {
                    other_moved = true;
                    TestDriver::report("the other's ship moved");
                }
            }
            let other = MEET_ROUTE_OTHER_PLAYER.get();
            if other_ship != ObjectId::none() && !chat_sent {
                chat_sent = true;
                Chat::send_text(&Self::meet_line(&role), ChatId::from(other));
            }
            let now = TestDriver::milliseconds();
            if met_time.is_none() && flown && other_moved && MEET_ROUTE_CHAT_RECEIVED.get() {
                met_time = Some(now);
                TestDriver::report(&format!("met {}", Self::other_name()));
                if role == "a" {
                    Chat::send_group_message(GroupMessageType::Invite, other);
                }
            }
            if met_time.is_some_and(|met_time| now - met_time > Self::LINGER_TIME)
                && MEET_ROUTE_GROUPED.get()
            {
                TestDriver::finish(true, None);
            }
        })
        .await;
    }
}

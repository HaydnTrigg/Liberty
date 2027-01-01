use crate::LinkedList;
use crate::LinkedListNode;
use crate::common::ClientId;
use crate::common::NetworkQuality;
use crate::common::ObjectId;
use crate::common::SystemId;
use crate::common::Timing;
use crate::server::ControllerEntry;
use crate::server::ControllerTimer;
use crate::server::IChatClient;
use crate::server::IClient;
use crate::server::Reputations;
use crate::server::StarSystem;
use crate::server::StreamRanges;
use crate::server::bases::BaseDatabase;
use crate::server::bases::BasePosition;
use crate::server::bases::IdAllocator;
use crate::server::players::PlayerDatabase;
use crate::server::space::AsteroidFieldsSystemFields;
use crate::server::space::GameServer;
use crate::server::space::HomelessObject;
use crate::server::space::PhantomListener;
use crate::server::space::ServerFuseDatabase;
use crate::server::space::ServerObject;
use crate::server::space::ServerShip;
use indexmap::IndexMap;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static SERVER_MODULE_CURRENT: RefCell<Option<Rc<ServerModule>>> = RefCell::new(Default::default());
}

pub struct ServerModule {
    pub this: Weak<Self>,
    pub base_database: Rc<BaseDatabase>,
    pub character_ids: Rc<IdAllocator>,
    pub behavior_ids: Rc<IdAllocator>,
    pub ambient_ids: Rc<IdAllocator>,
    pub mission_ids: Rc<IdAllocator>,
    pub news_ids: Rc<IdAllocator>,
    pub last_base_position: Rc<BasePosition>,
    pub dll_path: RefCell<String>,
    pub controllers: LinkedList<Rc<ControllerEntry>>,
    pub pending_controllers: RefCell<Vec<Rc<ControllerEntry>>>,
    pub controller_index: RefCell<IndexMap<u32, Rc<ControllerEntry>>>,
    pub destroyed_controllers: RefCell<Vec<Rc<LinkedListNode<Rc<ControllerEntry>>>>>,
    pub sending_depth: Cell<i32>,
    pub timers: LinkedList<Rc<ControllerTimer>>,
    pub last_group_id: Cell<u32>,
    pub start_time: Cell<f64>,
    pub elapsed_time: Cell<f64>,
    pub unelapsed_time: Cell<f64>,
    pub elapsed_at: Cell<f64>,
    pub time_running: Cell<bool>,
    pub reputation_ids: RefCell<Vec<bool>>,
    pub last_reputation_id: Cell<u32>,
    pub client: RefCell<Option<Rc<dyn IClient>>>,
    pub chat_client: RefCell<Option<Rc<dyn IChatClient>>>,
    pub initial_world: RefCell<String>,
    pub max_network_quality: Cell<NetworkQuality>,
    pub stream_ranges: Cell<StreamRanges>,
    pub players: Rc<PlayerDatabase>,
    pub last_save_file: RefCell<String>,
    pub cheat_message: RefCell<String>,
    pub cheat_chat: RefCell<Vec<u8>>,
    pub server: Rc<GameServer>,
    pub command_buffer: RefCell<Vec<u8>>,
    pub chat_buffer: RefCell<Vec<u8>>,
    loads: Cell<i32>,
    pub asteroid_systems: RefCell<IndexMap<SystemId, Rc<AsteroidFieldsSystemFields>>>,
    pub phantoms: RefCell<Vec<Rc<PhantomListener>>>,
    pub phantoms_updating: Cell<bool>,
    pub fuse_database: Rc<ServerFuseDatabase>,
    pub free_terminal: Cell<i32>,
    pub jumped_ships: RefCell<Vec<Rc<ServerShip>>>,
    pub homeless_objects: RefCell<Vec<Rc<HomelessObject>>>,
    pub system_map: RefCell<BTreeMap<SystemId, Rc<StarSystem>>>,
    pub global_solar_map: RefCell<IndexMap<ObjectId, Rc<dyn ServerObject>>>,
    pub global_non_solar_map: RefCell<IndexMap<ObjectId, Rc<dyn ServerObject>>>,
}

impl ServerModule {
    const MOST_TIME_SINCE_ELAPSED: f64 = 0.25;
    fn with_static_current<R>(f: impl FnOnce(&RefCell<Option<Rc<ServerModule>>>) -> R) -> R {
        SERVER_MODULE_CURRENT.with(f)
    }
    fn new() -> Rc<Self> {
        let module = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base_database: BaseDatabase::new(),
            character_ids: IdAllocator::new(),
            behavior_ids: IdAllocator::new(),
            ambient_ids: IdAllocator::new(),
            mission_ids: IdAllocator::new(),
            news_ids: IdAllocator::new(),
            last_base_position: BasePosition::new(),
            dll_path: RefCell::new(String::new()),
            controllers: LinkedList::new(),
            pending_controllers: RefCell::new(Vec::new()),
            controller_index: RefCell::new(IndexMap::new()),
            destroyed_controllers: RefCell::new(Vec::new()),
            sending_depth: Cell::new(0),
            timers: LinkedList::new(),
            last_group_id: Cell::new(0),
            start_time: Cell::new(0.0),
            elapsed_time: Cell::new(0.0),
            unelapsed_time: Cell::new(0.0),
            elapsed_at: Cell::new(0.0),
            time_running: Cell::new(false),
            reputation_ids: RefCell::new(vec![false; Reputations::ID_COUNT as usize]),
            last_reputation_id: Cell::new(0),
            client: RefCell::new(None),
            chat_client: RefCell::new(None),
            initial_world: RefCell::new(String::new()),
            max_network_quality: Cell::new(NetworkQuality::High),
            stream_ranges: Cell::new(StreamRanges::default()),
            players: PlayerDatabase::new(),
            last_save_file: RefCell::new(String::new()),
            cheat_message: RefCell::new("Possible cheating detected: ".to_string()),
            cheat_chat: RefCell::new(vec![0; 512]),
            server: GameServer::new(),
            command_buffer: RefCell::new(vec![0; 1024]),
            chat_buffer: RefCell::new(vec![0; 1024]),
            loads: Cell::new(0),
            asteroid_systems: RefCell::new(IndexMap::new()),
            phantoms: RefCell::new(Vec::new()),
            phantoms_updating: Cell::new(false),
            fuse_database: ServerFuseDatabase::new(),
            free_terminal: Cell::new(0),
            jumped_ships: RefCell::new(Vec::new()),
            homeless_objects: RefCell::new(Vec::new()),
            system_map: RefCell::new(BTreeMap::new()),
            global_solar_map: RefCell::new(IndexMap::new()),
            global_non_solar_map: RefCell::new(IndexMap::new()),
        });
        Self::with_static_current(|cell| *cell.borrow_mut() = Some(module.clone()));
        module
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn client(&self) -> Rc<dyn IClient> {
        self.client
            .borrow()
            .clone()
            .expect("The game server has no client interface.")
    }
    pub fn chat_client(&self) -> Rc<dyn IChatClient> {
        self.chat_client
            .borrow()
            .clone()
            .expect("The game server has no chat client interface.")
    }
    pub fn server_time(&self) -> f64 {
        let since = if self.time_running.get() {
            (Timing::read() - self.elapsed_at.get()).clamp(0.0, Self::MOST_TIME_SINCE_ELAPSED)
        } else {
            0.0
        };
        Timing::get_global_time() + self.unelapsed_time.get() + since
    }
    pub fn set_network_quality(&self, client: ClientId, quality: NetworkQuality) {
        self.players
            .get(client)
            .network_quality
            .set(quality.min(self.max_network_quality.get()));
    }
    pub fn current() -> Rc<ServerModule> {
        Self::with_static_current(|cell| cell.borrow().clone()).expect("The server is not loaded.")
    }
    pub fn is_loaded() -> bool {
        Self::with_static_current(|cell| cell.borrow().is_some())
    }
    pub fn load() -> Rc<ServerModule> {
        if !Self::is_loaded() {
            let _ = Self::new();
        }
        let current = Self::current();
        current.loads.set(current.loads.get() + 1);
        current
    }
    pub fn free(&self) {
        self.loads.set(self.loads.get() - 1);
        if self.loads.get() == 0 {
            Self::with_static_current(|cell| *cell.borrow_mut() = None);
        }
    }
}

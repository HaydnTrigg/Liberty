use std::cell::Cell;
use std::cell::RefCell;

const INITIAL_NAMES: [&str; 42] = [
    "HpCM01",
    "HpCargo01",
    "HpCargo02",
    "HpContrail01",
    "HpContrail02",
    "HpDockLight01",
    "HpDockLight02",
    "HpDockLight03",
    "HpHeadlight",
    "HpMine01",
    "HpRunningLight01",
    "HpRunningLight02",
    "HpRunningLight03",
    "HpRunningLight04",
    "HpRunningLight05",
    "HpRunningLight06",
    "HpRunningLight07",
    "HpRunningLight10",
    "HpRunningLight11",
    "HpRunningLight12",
    "HpRunningLight13",
    "HpShield01",
    "HpThruster01",
    "HpTurret01",
    "HpTurret02",
    "HpTurret03",
    "HpTurret04",
    "HpTurret05",
    "HpTurret06",
    "HpTurret07",
    "HpTurret08",
    "HpTurret09",
    "HpTurret_U1_01",
    "HpTurret_U1_02",
    "HpTurret_U1_03",
    "HpTurret_U1_04",
    "HpTurret_U1_05",
    "HpTurret_U3_01",
    "HpWeapon01",
    "HpWeapon02",
    "HpWeapon03",
    "HpWeapon04",
];

thread_local! {
    static HARDPOINT_NAMES_NAMES: RefCell<Vec<Option<String>>> = RefCell::new(INITIAL_NAMES.iter().map(|name| Some(name.to_string())).collect());
    static HARDPOINT_NAMES_COUNT: Cell<u32> = const { Cell::new(INITIAL_NAMES.len() as u32) };
}

pub struct HardpointNames;

impl HardpointNames {
    pub fn with_names<R>(f: impl FnOnce(&RefCell<Vec<Option<String>>>) -> R) -> R {
        HARDPOINT_NAMES_NAMES.with(f)
    }
    pub fn count() -> u32 {
        HARDPOINT_NAMES_COUNT.with(Cell::get)
    }
    pub fn set_count(value: u32) {
        HARDPOINT_NAMES_COUNT.with(|cell| cell.set(value));
    }
    pub fn id_of(name: Option<&str>) -> u32 {
        let count = Self::count();
        Self::with_names(|names| {
            let names = names.borrow();
            for name_index in 0..count {
                if names[name_index as usize].as_deref() == name {
                    return name_index + 1;
                }
            }
            0
        })
    }
    pub fn name_of(id: u32) -> Option<String> {
        if id == 0 || id > Self::count() {
            return None;
        }
        Self::with_names(|names| names.borrow()[(id - 1) as usize].clone())
    }
}

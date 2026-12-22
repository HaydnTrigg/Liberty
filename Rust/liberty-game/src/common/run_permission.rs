use std::cell::Cell;

thread_local! {
    static RUN_PERMISSION_CLIENT_CAN_RUN: Cell<bool> = const { Cell::new(true) };
    static RUN_PERMISSION_SERVER_CAN_RUN: Cell<bool> = const { Cell::new(true) };
}

pub struct RunPermission;

impl RunPermission {
    pub fn client_can_run() -> bool {
        RUN_PERMISSION_CLIENT_CAN_RUN.with(Cell::get)
    }
    pub fn set_client_can_run(value: bool) {
        RUN_PERMISSION_CLIENT_CAN_RUN.with(|cell| cell.set(value));
    }
    pub fn server_can_run() -> bool {
        RUN_PERMISSION_SERVER_CAN_RUN.with(Cell::get)
    }
    pub fn set_server_can_run(value: bool) {
        RUN_PERMISSION_SERVER_CAN_RUN.with(|cell| cell.set(value));
    }
    pub fn wait_for_client() {
        RunPermission::set_server_can_run(false);
        if !RunPermission::client_can_run() {
            RunPermission::set_client_can_run(true);
        }
    }
    pub fn wait_for_server() {
        RunPermission::set_client_can_run(false);
        if !RunPermission::server_can_run() {
            RunPermission::set_server_can_run(true);
        }
    }
    pub fn give_client() {
        RunPermission::set_client_can_run(true);
    }
    pub fn give_server() {
        RunPermission::set_server_can_run(true);
    }
}

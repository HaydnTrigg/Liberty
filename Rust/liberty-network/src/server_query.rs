use liberty_platform::Log;

use crate::list_server_client::{ListServerError, ListServerRequest};
use crate::runtime::tick_count64;
use crate::{HostAnswer, NetworkAddress, Protocol};

pub struct ServerQuery;

struct Target {
    address: String,
    url: String,
    round_trips: i64,
}

impl ServerQuery {
    pub fn start(hosts: &[String], port: u16, secure: bool) -> ListServerRequest<HostAnswer> {
        let targets: Vec<Target> = hosts
            .iter()
            .map(|host| Self::target(host, port, secure))
            .collect();
        let named = hosts.join(", ");
        let failed = move |error: &ListServerError| {
            Log::warning(&format!("Cannot query the server at {named}: {error}"));
        };
        #[cfg(not(target_arch = "wasm32"))]
        let work = move || native::ask(targets);
        #[cfg(target_arch = "wasm32")]
        let work = browser::ask(targets);
        ListServerRequest::spawn(work, failed)
    }

    fn target(host: &str, port: u16, secure: bool) -> Target {
        let (scheme, host) = NetworkAddress::split_scheme(host);
        let secure = match scheme {
            "wss://" | "https://" => true,
            "ws://" | "http://" => false,
            _ => secure,
        };
        let address = host
            .strip_prefix('[')
            .and_then(|bracketed| bracketed.strip_suffix(']'))
            .unwrap_or(host)
            .to_string();
        let url = format!(
            "{}://{}{}",
            if secure { "https" } else { "http" },
            NetworkAddress::join(&address, port as i32),
            Protocol::SERVER_INFO_PATH
        );
        Target {
            address,
            url,
            round_trips: if secure { 3 } else { 2 },
        }
    }

    fn answer(target: Target, round_trip: u32, text: &str) -> Result<HostAnswer, ListServerError> {
        let server =
            serde_json::from_str(text).map_err(|error| ListServerError::new(error.to_string()))?;
        Ok(HostAnswer {
            address: target.address,
            round_trip,
            is_lan: false,
            server,
        })
    }

    fn estimate(target: &Target, started: i64) -> u32 {
        ((tick_count64() - started) / target.round_trips) as u32
    }

    fn no_address() -> ListServerError {
        ListServerError::new("the server has no address")
    }
}

#[cfg(not(target_arch = "wasm32"))]
mod native {
    use std::sync::LazyLock;

    use super::{ServerQuery, Target};
    use crate::list_server_client::{ListServerError, native};
    use crate::runtime::tick_count64;
    use crate::{AddressFamily, HostAnswer, NetworkAddress, Protocol, icmp};

    const ECHOES: usize = 2;
    const ECHO_TIMEOUT: u32 = 1000;

    static HTTP: LazyLock<ureq::Agent> =
        LazyLock::new(|| native::agent(AddressFamily::Unspecified, Protocol::CONNECT_TIMEOUT));

    pub(super) fn ask(targets: Vec<Target>) -> Result<HostAnswer, ListServerError> {
        let mut result = Err(ServerQuery::no_address());
        for target in targets {
            let started = tick_count64();
            result = native::send(
                &HTTP,
                AddressFamily::Unspecified,
                &target.address,
                "GET",
                &target.url,
                None,
            )
            .and_then(|text| {
                let estimate = ServerQuery::estimate(&target, started);
                let round_trip = NetworkAddress::parse(&target.address)
                    .and_then(|(address, scope)| {
                        (0..ECHOES).find_map(|_| icmp::round_trip(address, scope, ECHO_TIMEOUT))
                    })
                    .unwrap_or(estimate);
                ServerQuery::answer(target, round_trip, &text)
            });
            if result.is_ok() {
                break;
            }
        }
        result
    }
}

#[cfg(target_arch = "wasm32")]
mod browser {
    use std::cell::Cell;

    use wasm_bindgen::JsCast;
    use web_sys::{Performance, PerformanceResourceTiming, Url, WorkerGlobalScope};

    use super::{ServerQuery, Target};
    use crate::list_server_client::{ListServerError, browser};
    use crate::runtime::tick_count64;
    use crate::{HostAnswer, Protocol};

    thread_local! {
        static ASKING: Cell<u32> = const { Cell::new(0) };
    }

    fn performance() -> Option<Performance> {
        js_sys::global()
            .unchecked_into::<WorkerGlobalScope>()
            .performance()
    }

    fn measure(url: &str) -> Option<u32> {
        let name = Url::new(url).ok()?.href();
        let entries = performance()?.get_entries_by_name_with_entry_type(&name, "resource");
        let timing: PerformanceResourceTiming = entries
            .get(entries.length().checked_sub(1)?)
            .dyn_into()
            .ok()?;
        (timing.request_start() > 0.0 && timing.response_start() >= timing.request_start())
            .then(|| (timing.response_start() - timing.request_start()).round() as u32)
    }

    pub(super) async fn ask(targets: Vec<Target>) -> Result<HostAnswer, ListServerError> {
        ASKING.set(ASKING.get() + 1);
        let mut result = Err(ServerQuery::no_address());
        for target in targets {
            let started = tick_count64();
            result = browser::send("GET", &target.url, None, Protocol::CONNECT_TIMEOUT)
                .await
                .and_then(|text| {
                    let round_trip = measure(&target.url)
                        .unwrap_or_else(|| ServerQuery::estimate(&target, started));
                    ServerQuery::answer(target, round_trip, &text)
                });
            if result.is_ok() {
                break;
            }
        }
        ASKING.set(ASKING.get() - 1);
        if ASKING.get() == 0
            && let Some(performance) = performance()
        {
            performance.clear_resource_timings();
        }
        result
    }
}

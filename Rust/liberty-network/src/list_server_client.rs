use std::fmt;
use std::sync::{Arc, Mutex};

use liberty_platform::Log;

use crate::{AddressFamily, Announcement, Guid, ListedServer, NetworkAddress, Protocol};

const REQUEST_TIMEOUT: i32 = 10000;

#[derive(Clone, PartialEq, Eq, Debug)]
pub struct ListServerError {
    pub message: String,
}

impl ListServerError {
    pub(crate) fn new(message: impl Into<String>) -> ListServerError {
        ListServerError {
            message: message.into(),
        }
    }
}

impl fmt::Display for ListServerError {
    fn fmt(&self, formatter: &mut fmt::Formatter<'_>) -> fmt::Result {
        formatter.write_str(&self.message)
    }
}

impl std::error::Error for ListServerError {}

struct RequestState<T> {
    result: Mutex<Option<Result<T, ListServerError>>>,
    #[cfg(not(target_arch = "wasm32"))]
    done: std::sync::Condvar,
}

pub struct ListServerRequest<T> {
    state: Arc<RequestState<T>>,
}

impl<T> ListServerRequest<T> {
    fn new() -> ListServerRequest<T> {
        ListServerRequest {
            state: Arc::new(RequestState {
                result: Mutex::new(None),
                #[cfg(not(target_arch = "wasm32"))]
                done: std::sync::Condvar::new(),
            }),
        }
    }

    fn is_dropped(&self) -> bool {
        Arc::strong_count(&self.state) == 1
    }

    fn complete(&self, result: Result<T, ListServerError>) {
        *self.state.result.lock().unwrap() = Some(result);
        #[cfg(not(target_arch = "wasm32"))]
        self.state.done.notify_all();
    }

    fn finish(&self, result: Result<T, ListServerError>, failed: impl FnOnce(&ListServerError)) {
        if let Err(error) = &result
            && !self.is_dropped()
        {
            failed(error);
        }
        self.complete(result);
    }

    fn handle(&self) -> ListServerRequest<T> {
        ListServerRequest {
            state: self.state.clone(),
        }
    }

    #[cfg(not(target_arch = "wasm32"))]
    pub(crate) fn spawn(
        work: impl FnOnce() -> Result<T, ListServerError> + Send + 'static,
        failed: impl FnOnce(&ListServerError) + Send + 'static,
    ) -> ListServerRequest<T>
    where
        T: Send + 'static,
    {
        let request = ListServerRequest::new();
        let completing = request.handle();
        let started = std::thread::Builder::new()
            .name("http".to_string())
            .spawn(move || completing.finish(work(), failed));
        if let Err(error) = started {
            request.complete(Err(ListServerError::new(error.to_string())));
        }
        request
    }

    #[cfg(target_arch = "wasm32")]
    pub(crate) fn spawn(
        work: impl Future<Output = Result<T, ListServerError>> + 'static,
        failed: impl FnOnce(&ListServerError) + 'static,
    ) -> ListServerRequest<T>
    where
        T: 'static,
    {
        let request = ListServerRequest::new();
        let completing = request.handle();
        crate::runtime::spawn(async move { completing.finish(work.await, failed) });
        request
    }

    pub fn is_completed(&self) -> bool {
        self.state.result.lock().unwrap().is_some()
    }

    pub fn take(&self) -> Option<Result<T, ListServerError>> {
        self.state.result.lock().unwrap().take()
    }

    #[cfg(not(target_arch = "wasm32"))]
    pub fn wait(&self, timeout: std::time::Duration) -> bool {
        let result = self.state.result.lock().unwrap();
        let (result, _) = self
            .state
            .done
            .wait_timeout_while(result, timeout, |result| result.is_none())
            .unwrap();
        result.is_some()
    }
}

pub struct ListServerClient {
    address: String,
    family: AddressFamily,
    base_address: String,
    #[cfg(not(target_arch = "wasm32"))]
    http: ureq::Agent,
}

fn check_host_name(host: &str) -> bool {
    if NetworkAddress::parse(host).is_some() {
        return true;
    }
    let name = host.strip_suffix('.').unwrap_or(host);
    !name.is_empty()
        && name.len() <= 255
        && name.split('.').all(|label| {
            !label.is_empty()
                && label.len() <= 63
                && label
                    .bytes()
                    .all(|byte| byte.is_ascii_alphanumeric() || byte == b'-' || byte == b'_')
        })
}

impl ListServerClient {
    fn construct(host: &str, port: i32, family: AddressFamily, secure: bool) -> ListServerClient {
        let address = NetworkAddress::join(host, port);
        let base_address = format!("{}://{address}", if secure { "https" } else { "http" });
        ListServerClient {
            #[cfg(not(target_arch = "wasm32"))]
            http: native::agent(family, REQUEST_TIMEOUT),
            address,
            family,
            base_address,
        }
    }

    pub fn address(&self) -> &str {
        &self.address
    }

    pub fn family(&self) -> AddressFamily {
        self.family
    }

    pub fn create(address: &str, family: AddressFamily) -> Option<ListServerClient> {
        let mut host = String::new();
        let mut port = 0;
        if !NetworkAddress::try_split(address, &mut host, &mut port) {
            return None;
        }
        Self::create_at(
            &host,
            if port == 0 {
                Protocol::LIST_SERVER_PORT
            } else {
                port
            },
            family,
        )
    }

    pub fn create_at(host: &str, port: i32, family: AddressFamily) -> Option<ListServerClient> {
        let (scheme, host) = NetworkAddress::split_scheme(host);
        let secure = match scheme {
            "https://" => true,
            "http://" => false,
            "" => NetworkAddress::page_is_secure(),
            _ => return None,
        };
        (port > 0 && port <= u16::MAX as i32 && check_host_name(host))
            .then(|| Self::construct(host, port, family, secure))
    }

    pub fn announce(&self, server: &ListedServer) -> ListServerRequest<Announcement> {
        let body = serde_json::to_string(server).expect("a listing serializes");
        let parse = |text: &str| Ok(serde_json::from_str::<Announcement>(text).unwrap_or_default());
        self.request(
            "POST",
            Protocol::LIST_SERVER_PATH.to_string(),
            Some(body),
            parse,
            |_| {},
        )
    }

    pub fn withdraw(&self, server: Guid) -> ListServerRequest<()> {
        self.request(
            "DELETE",
            format!("{}/{}", Protocol::LIST_SERVER_PATH, server.hyphenated()),
            None,
            |_| Ok(()),
            |_| {},
        )
    }

    pub fn fetch(&self) -> ListServerRequest<Vec<ListedServer>> {
        let address = self.address.clone();
        let parse = |text: &str| {
            serde_json::from_str::<Option<Vec<ListedServer>>>(text)
                .map(Option::unwrap_or_default)
                .map_err(|error| ListServerError::new(error.to_string()))
        };
        self.request(
            "GET",
            Protocol::LIST_SERVER_PATH.to_string(),
            None,
            parse,
            move |error| {
                Log::warning(&format!(
                    "Cannot read the server list of the list server {address}: {error}"
                ));
            },
        )
    }

    #[cfg(not(target_arch = "wasm32"))]
    fn request<T: Send + 'static>(
        &self,
        method: &'static str,
        path: String,
        body: Option<String>,
        parse: impl FnOnce(&str) -> Result<T, ListServerError> + Send + 'static,
        failed: impl FnOnce(&ListServerError) + Send + 'static,
    ) -> ListServerRequest<T> {
        let http = self.http.clone();
        let url = format!("{}{path}", self.base_address);
        let family = self.family;
        let address = self.address.clone();
        ListServerRequest::spawn(
            move || {
                native::send(&http, family, &address, method, &url, body)
                    .and_then(|text| parse(&text))
            },
            failed,
        )
    }

    #[cfg(target_arch = "wasm32")]
    fn request<T: 'static>(
        &self,
        method: &'static str,
        path: String,
        body: Option<String>,
        parse: impl FnOnce(&str) -> Result<T, ListServerError> + 'static,
        failed: impl FnOnce(&ListServerError) + 'static,
    ) -> ListServerRequest<T> {
        let url = format!("{}{path}", self.base_address);
        ListServerRequest::spawn(
            async move {
                browser::send(method, &url, body, REQUEST_TIMEOUT)
                    .await
                    .and_then(|text| parse(&text))
            },
            failed,
        )
    }
}

fn status_error(status: u16, reason: &str) -> ListServerError {
    ListServerError::new(format!(
        "Response status code does not indicate success: {status} ({reason})."
    ))
}

#[cfg(not(target_arch = "wasm32"))]
pub(crate) mod native {
    use std::net::{IpAddr, ToSocketAddrs};
    use std::time::Duration;

    use super::{ListServerError, status_error};
    use crate::{AddressFamily, NetworkAddress};

    pub(crate) fn agent(family: AddressFamily, timeout: i32) -> ureq::Agent {
        let ip_family = match family {
            AddressFamily::InterNetwork => ureq::config::IpFamily::Ipv4Only,
            AddressFamily::InterNetworkV6 => ureq::config::IpFamily::Ipv6Only,
            AddressFamily::Unspecified => ureq::config::IpFamily::Any,
        };
        ureq::Agent::config_builder()
            .ip_family(ip_family)
            .http_status_as_error(false)
            .timeout_global(Some(Duration::from_millis(timeout as u64)))
            .tls_config(
                ureq::tls::TlsConfig::builder()
                    .provider(ureq::tls::TlsProvider::Rustls)
                    .unversioned_rustls_crypto_provider(crate::tls::provider())
                    .build(),
            )
            .build()
            .new_agent()
    }

    fn check_family(family: AddressFamily, address: &str) -> Result<(), ListServerError> {
        if family == AddressFamily::Unspecified {
            return Ok(());
        }
        let mut host = String::new();
        let mut port = 0;
        NetworkAddress::try_split(address, &mut host, &mut port);
        let addresses: Vec<IpAddr> = match NetworkAddress::parse(&host) {
            Some((literal, _)) => vec![NetworkAddress::normalize(literal)],
            None => (host.as_str(), port as u16)
                .to_socket_addrs()
                .map_err(|error| ListServerError::new(error.to_string()))?
                .map(|found| found.ip())
                .collect(),
        };
        let wanted = |address: &IpAddr| {
            if family == AddressFamily::InterNetworkV6 {
                address.is_ipv6()
            } else {
                address.is_ipv4()
            }
        };
        if !addresses.iter().any(wanted) {
            return Err(ListServerError::new(format!(
                "{host} has no {} address",
                if family == AddressFamily::InterNetworkV6 {
                    "IPv6"
                } else {
                    "IPv4"
                }
            )));
        }
        Ok(())
    }

    pub(crate) fn send(
        http: &ureq::Agent,
        family: AddressFamily,
        address: &str,
        method: &str,
        url: &str,
        body: Option<String>,
    ) -> Result<String, ListServerError> {
        check_family(family, address)?;
        let failed = |error: ureq::Error| ListServerError::new(error.to_string());
        let response = match (method, body) {
            ("POST", Some(body)) => http
                .post(url)
                .content_type("application/json; charset=utf-8")
                .send(body.as_bytes()),
            ("DELETE", _) => http.delete(url).call(),
            _ => http.get(url).call(),
        }
        .map_err(failed)?;
        let status = response.status();
        if !status.is_success() {
            return Err(status_error(
                status.as_u16(),
                status.canonical_reason().unwrap_or(""),
            ));
        }
        response.into_body().read_to_string().map_err(failed)
    }
}

#[cfg(target_arch = "wasm32")]
pub(crate) mod browser {
    use wasm_bindgen::JsCast;
    use wasm_bindgen::prelude::*;
    use wasm_bindgen_futures::JsFuture;
    use web_sys::{AbortController, Request, RequestInit, RequestMode, Response};

    use super::{ListServerError, status_error};

    #[wasm_bindgen]
    extern "C" {
        #[wasm_bindgen(js_name = fetch)]
        fn fetch_with_request(input: &Request) -> js_sys::Promise;

        #[wasm_bindgen(js_name = setTimeout)]
        fn set_timeout(handler: &js_sys::Function, timeout: i32) -> JsValue;
    }

    fn failed(error: JsValue) -> ListServerError {
        let text = js_sys::Reflect::get(&error, &"message".into())
            .ok()
            .and_then(|message| message.as_string());
        ListServerError::new(
            text.or_else(|| error.as_string())
                .unwrap_or_else(|| "the request failed".to_string()),
        )
    }

    pub(crate) async fn send(
        method: &str,
        url: &str,
        body: Option<String>,
        timeout: i32,
    ) -> Result<String, ListServerError> {
        let init = RequestInit::new();
        init.set_method(method);
        init.set_mode(RequestMode::Cors);
        let controller = AbortController::new().map_err(failed)?;
        init.set_signal(Some(&controller.signal()));
        if let Some(body) = &body {
            init.set_body(&JsValue::from_str(body));
        }
        let request = Request::new_with_str_and_init(url, &init).map_err(failed)?;
        if body.is_some() {
            request
                .headers()
                .set("Content-Type", "application/json; charset=utf-8")
                .map_err(failed)?;
        }
        let aborting = controller.clone();
        let abort = Closure::once_into_js(move || aborting.abort());
        set_timeout(abort.unchecked_ref(), timeout);
        let response: Response = JsFuture::from(fetch_with_request(&request))
            .await
            .map_err(failed)?
            .unchecked_into();
        if !response.ok() {
            return Err(status_error(response.status(), &response.status_text()));
        }
        let text = JsFuture::from(response.text().map_err(failed)?)
            .await
            .map_err(failed)?;
        Ok(text.as_string().unwrap_or_default())
    }
}

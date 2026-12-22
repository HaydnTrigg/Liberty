use std::time::{Duration, Instant};

use liberty_network::{
    AddressFamily, Announcement, Guid, ListServerClient, ListServerRequest, ListedServer, Protocol,
};
use liberty_platform::Log;

struct Announcing {
    client: ListServerClient,
    listed: Option<bool>,
    address: String,
    request: Option<ListServerRequest<Announcement>>,
    next_tick: Instant,
}

impl Announcing {
    fn family(&self) -> &'static str {
        if self.client.family() == AddressFamily::InterNetworkV6 {
            "IPv6"
        } else {
            "IPv4"
        }
    }
}

pub struct ListServerAnnouncer {
    clients: Vec<Announcing>,
    listing: Box<dyn Fn() -> ListedServer>,
    secret: Guid,
}

impl ListServerAnnouncer {
    const WITHDRAW_TIMEOUT: Duration = Duration::from_millis(2000);

    const PERIOD: Duration = Duration::from_secs(Protocol::LIST_SERVER_ANNOUNCE_INTERVAL as u64);

    fn new(
        clients: Vec<ListServerClient>,
        listing: Box<dyn Fn() -> ListedServer>,
    ) -> ListServerAnnouncer {
        let started = Instant::now();
        let mut announcer = ListServerAnnouncer {
            clients: clients
                .into_iter()
                .map(|client| Announcing {
                    client,
                    listed: None,
                    address: String::new(),
                    request: None,
                    next_tick: started + Self::PERIOD,
                })
                .collect(),
            listing,
            secret: Guid::new_v4(),
        };
        for index in 0..announcer.clients.len() {
            announcer.announce(index);
        }
        announcer
    }

    pub fn start(
        host: &str,
        port: i32,
        listing: Box<dyn Fn() -> ListedServer>,
    ) -> Option<ListServerAnnouncer> {
        let ipv4 = ListServerClient::create_at(host, port, AddressFamily::InterNetwork);
        let ipv6 = ListServerClient::create_at(host, port, AddressFamily::InterNetworkV6);
        match (ipv4, ipv6) {
            (Some(ipv4), Some(ipv6)) => Some(ListServerAnnouncer::new(vec![ipv4, ipv6], listing)),
            _ => None,
        }
    }

    pub fn poll(&mut self) {
        let now = Instant::now();
        for index in 0..self.clients.len() {
            let announcing = &mut self.clients[index];
            if let Some(request) = &announcing.request {
                let Some(result) = request.take() else {
                    continue;
                };
                announcing.request = None;
                let family = announcing.family();
                match result {
                    Ok(announcement) => {
                        if announcing.listed != Some(true) {
                            Log::notice(&format!(
                                "Listed over {family} on the list server {}.",
                                announcing.client.address()
                            ));
                        }
                        announcing.listed = Some(true);
                        if !announcement.address.is_empty()
                            && announcement.address != announcing.address
                        {
                            Log::notice(&format!(
                                "The list server {} sees this server at {} over {family}.",
                                announcing.client.address(),
                                announcement.address
                            ));
                            announcing.address = announcement.address;
                        }
                    }
                    Err(error) => {
                        if announcing.listed != Some(false) {
                            Log::warning(&format!(
                                "Cannot announce the server over {family} to the list server {}: {}",
                                announcing.client.address(),
                                error.message
                            ));
                        }
                        announcing.listed = Some(false);
                    }
                }
            }
            if now >= announcing.next_tick {
                while announcing.next_tick <= now {
                    announcing.next_tick += Self::PERIOD;
                }
                self.announce(index);
            }
        }
    }

    pub fn addresses(&self) -> Option<Vec<String>> {
        self.clients
            .iter()
            .all(|announcing| announcing.listed.is_some())
            .then(|| {
                self.clients
                    .iter()
                    .map(|announcing| announcing.address.clone())
                    .filter(|address| !address.is_empty())
                    .collect()
            })
    }

    fn announce(&mut self, index: usize) {
        let listing = ListedServer {
            guid: self.secret,
            ..(self.listing)()
        };
        let announcing = &mut self.clients[index];
        announcing.request = Some(announcing.client.announce(&listing));
    }
}

impl Drop for ListServerAnnouncer {
    fn drop(&mut self) {
        for announcing in &mut self.clients {
            announcing.request = None;
        }
        let deadline = Instant::now() + Self::WITHDRAW_TIMEOUT;
        let withdrawals: Vec<ListServerRequest<()>> = self
            .clients
            .iter()
            .map(|announcing| announcing.client.withdraw(self.secret))
            .collect();
        for withdrawal in &withdrawals {
            withdrawal.wait(deadline.saturating_duration_since(Instant::now()));
        }
    }
}

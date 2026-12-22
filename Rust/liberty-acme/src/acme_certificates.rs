use std::net::IpAddr;
use std::sync::Arc;
use std::sync::mpsc::{self, Receiver, RecvTimeoutError, Sender};
use std::time::Duration;

use liberty_files::file_systems::FileSystem;
use rustls::ServerConfig;
use rustls::pki_types::CertificateDer;
use rustls::pki_types::pem::PemObject;
use rustls::sign::CertifiedKey;

use crate::acme_client::AcmeClient;
use crate::certificate_info::CertificateInfo;
use crate::certificate_resolver::{ACME_TLS_ALPN, CertificateResolver, certified_key};
use crate::ec_key::EcKey;
use crate::http_challenge::HttpChallengeListener;

const PRODUCTION: &str = "https://acme-v02.api.letsencrypt.org/directory";
const STAGING: &str = "https://acme-staging-v02.api.letsencrypt.org/directory";
const ACCOUNT_FILE: &str = "account.pem";
const LONGEST_WAIT: i64 = 6 * 3600;
const FIRST_RETRY: i64 = 60;
const LONGEST_RETRY: i64 = 3600;
const SHORT_LIFETIME: i64 = 10 * 86400;

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum AcmeChallenge {
    TlsAlpn01,
    Http01(u16),
}

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum AcmeLogLevel {
    Information,
    Warning,
}

pub type AcmeLog = Arc<dyn Fn(AcmeLogLevel, &str) + Send + Sync>;

#[derive(Clone)]
pub(crate) struct Logger(AcmeLog);

impl Logger {
    pub fn information(&self, message: &str) {
        (self.0)(AcmeLogLevel::Information, message);
    }

    pub fn warning(&self, message: &str) {
        (self.0)(AcmeLogLevel::Warning, message);
    }
}

#[derive(Clone, Debug)]
pub struct AcmeSettings {
    pub identifiers: Vec<String>,
    pub email: String,
    pub directory: String,
    pub profile: String,
    pub cache: String,
    pub root_certificate: Vec<u8>,
    pub challenge: AcmeChallenge,
}

impl AcmeSettings {
    pub fn directory_url(directory: &str) -> String {
        if directory.eq_ignore_ascii_case("production") {
            PRODUCTION.to_string()
        } else if directory.eq_ignore_ascii_case("staging") {
            STAGING.to_string()
        } else {
            directory.to_string()
        }
    }
}

pub struct AcmeCertificates {
    resolver: Arc<CertificateResolver>,
    challenge: AcmeChallenge,
    commands: Sender<Vec<String>>,
}

impl AcmeCertificates {
    pub fn start(settings: AcmeSettings, log: AcmeLog) -> AcmeCertificates {
        let resolver = Arc::new(CertificateResolver::default());
        let (commands, received) = mpsc::channel();
        let challenge = settings.challenge;
        let identifiers = settings.identifiers.clone();
        let folder = FileSystem::join(
            &settings.cache,
            &folder_name(&AcmeSettings::directory_url(&settings.directory)),
        );
        let mut renewal = Renewal {
            settings,
            log: Logger(log),
            resolver: resolver.clone(),
            commands: received,
            folder,
            client: None,
            identifiers: Vec::new(),
            certificate: None,
            window: None,
            announced: 0,
            failures: 0,
        };
        renewal.change(identifiers);
        let _ = std::thread::Builder::new()
            .name("acme".to_string())
            .spawn(move || renewal.run());
        AcmeCertificates {
            resolver,
            challenge,
            commands,
        }
    }

    pub fn set_identifiers(&self, identifiers: Vec<String>) {
        let _ = self.commands.send(identifiers);
    }

    pub fn resolver(&self) -> Arc<CertificateResolver> {
        self.resolver.clone()
    }

    pub fn server_config(&self, protocols: &[&[u8]]) -> Result<Arc<ServerConfig>, String> {
        let mut config = ServerConfig::builder_with_provider(liberty_network::tls::provider())
            .with_safe_default_protocol_versions()
            .map_err(|error| error.to_string())?
            .with_no_client_auth()
            .with_cert_resolver(self.resolver.clone());
        config.alpn_protocols = protocols.iter().map(|protocol| protocol.to_vec()).collect();
        if self.challenge == AcmeChallenge::TlsAlpn01 {
            config.alpn_protocols.push(ACME_TLS_ALPN.to_vec());
        }
        Ok(Arc::new(config))
    }
}

struct Renewal {
    settings: AcmeSettings,
    log: Logger,
    resolver: Arc<CertificateResolver>,
    commands: Receiver<Vec<String>>,
    folder: String,
    client: Option<AcmeClient>,
    identifiers: Vec<String>,
    certificate: Option<CertificateInfo>,
    window: Option<(i64, i64, i64)>,
    announced: i64,
    failures: u32,
}

impl Renewal {
    fn run(mut self) {
        loop {
            let received = if self.identifiers.is_empty() {
                self.commands
                    .recv()
                    .map_err(|_| RecvTimeoutError::Disconnected)
            } else {
                let delay = self.step();
                self.commands
                    .recv_timeout(Duration::from_secs(delay as u64))
            };
            match received {
                Ok(identifiers) => self.change(identifiers),
                Err(RecvTimeoutError::Timeout) => {}
                Err(RecvTimeoutError::Disconnected) => return,
            }
        }
    }

    fn change(&mut self, identifiers: Vec<String>) {
        let mut identifiers: Vec<String> = identifiers
            .iter()
            .map(|identifier| {
                identifier
                    .trim()
                    .parse::<IpAddr>()
                    .map(|address| address.to_string())
                    .unwrap_or_else(|_| identifier.trim().to_ascii_lowercase())
            })
            .filter(|identifier| !identifier.is_empty())
            .collect();
        identifiers.sort();
        identifiers.dedup();
        if identifiers == self.identifiers {
            return;
        }
        self.identifiers = identifiers;
        self.certificate = None;
        self.window = None;
        self.announced = 0;
        self.failures = 0;
        if self.identifiers.is_empty() {
            return;
        }
        let path = self.certificate_path();
        if !FileSystem::file_exists(&path) {
            return;
        }
        match FileSystem::read_all_bytes(&path)
            .map_err(|error| error.to_string())
            .and_then(|pem| parse(&pem))
        {
            Ok((info, certificate)) if info.not_after > now() => {
                self.resolver.set_certificate(certificate);
                self.log.information(&format!(
                    "Loaded the cached certificate {path} for {} (serial {}, valid until {}).",
                    self.names(),
                    info.serial,
                    time_text(info.not_after)
                ));
                self.certificate = Some(info);
            }
            Ok((info, _)) => self.log.information(&format!(
                "The cached certificate {path} expired at {}.",
                time_text(info.not_after)
            )),
            Err(error) => self.log.warning(&format!(
                "Cannot use the cached certificate {path}: {error}"
            )),
        }
    }

    fn step(&mut self) -> i64 {
        if let Some(info) = self.certificate.clone() {
            let renew_at = self.renewal_time(&info);
            let now = now();
            if now < renew_at {
                if renew_at != self.announced {
                    self.log.information(&format!(
                        "The certificate for {} is valid until {}; it will be renewed at {}.",
                        self.names(),
                        time_text(info.not_after),
                        time_text(renew_at)
                    ));
                    self.announced = renew_at;
                }
                return (renew_at - now).min(LONGEST_WAIT);
            }
        }
        match self.issue() {
            Ok(()) => {
                self.failures = 0;
                0
            }
            Err(error) => {
                self.client = None;
                self.failures += 1;
                let delay = (FIRST_RETRY << (self.failures - 1).min(6)).min(LONGEST_RETRY);
                self.log.warning(&format!(
                    "Cannot get a certificate for {}: {error}. Retrying in {delay} s.",
                    self.names()
                ));
                delay
            }
        }
    }

    fn renewal_time(&mut self, info: &CertificateInfo) -> i64 {
        let lifetime = info.not_after - info.not_before;
        let fallback = info.not_before
            + if lifetime < SHORT_LIFETIME {
                lifetime / 2
            } else {
                lifetime * 2 / 3
            };
        if info.renewal_id.is_empty() || self.connect().is_err() {
            return self.window.map_or(fallback, |(_, _, chosen)| chosen);
        }
        let window = match self
            .client
            .as_ref()
            .filter(|client| !client.renewal_info.is_empty())
        {
            Some(client) => client.renewal_window(&info.renewal_id),
            None => return fallback,
        };
        match window {
            Ok((start, end)) => {
                if self.window.is_none_or(|(known_start, known_end, _)| {
                    known_start != start || known_end != end
                }) {
                    let mut random = [0u8; 8];
                    let _ = graviola::random::fill(&mut random);
                    let chosen = start
                        + (u64::from_le_bytes(random) % ((end - start).max(0) as u64 + 1)) as i64;
                    self.window = Some((start, end, chosen));
                }
                self.window.map_or(fallback, |(_, _, chosen)| chosen)
            }
            Err(error) => {
                self.log
                    .warning(&format!("Cannot read the renewal information: {error}"));
                self.window.map_or(fallback, |(_, _, chosen)| chosen)
            }
        }
    }

    fn issue(&mut self) -> Result<(), String> {
        let replaces = match &self.certificate {
            Some(info) if self.failures == 0 => info.renewal_id.clone(),
            _ => String::new(),
        };
        self.connect()?;
        let directory = AcmeSettings::directory_url(&self.settings.directory);
        self.log.information(&format!(
            "Ordering a certificate for {} from {directory}.",
            self.names()
        ));
        let listener = match self.settings.challenge {
            AcmeChallenge::Http01(port) => Some(
                HttpChallengeListener::start(port, self.resolver.clone()).map_err(|error| {
                    format!("cannot answer HTTP-01 challenges on TCP port {port}: {error}")
                })?,
            ),
            AcmeChallenge::TlsAlpn01 => None,
        };
        let client = self.client.as_mut().ok_or("no ACME client")?;
        let replaces = if client.renewal_info.is_empty() {
            String::new()
        } else {
            replaces
        };
        let ordered = client.order(
            &self.identifiers,
            &self.settings.profile,
            &replaces,
            self.settings.challenge,
            &self.resolver,
            &self.log,
        );
        drop(listener);
        self.resolver.clear_challenges();
        let (chain, key) = ordered?;
        let path = self.certificate_path();
        let text = format!("{}\n{}", chain.trim_end(), key.to_pem());
        let (info, certificate) = parse(text.as_bytes())?;
        self.resolver.set_certificate(certificate);
        FileSystem::create_directory(&self.folder)
            .map_err(|error| format!("{}: {error}", self.folder))?;
        if let Err(error) = FileSystem::replace_all_bytes(&path, text.as_bytes()) {
            self.log
                .warning(&format!("Cannot write the certificate {path}: {error}"));
        }
        self.log.information(&format!(
            "Issued a certificate for {} (serial {}, valid from {} until {}), saved in {path}.",
            self.names(),
            info.serial,
            time_text(info.not_before),
            time_text(info.not_after)
        ));
        self.certificate = Some(info);
        self.window = None;
        self.announced = 0;
        Ok(())
    }

    fn connect(&mut self) -> Result<(), String> {
        if self.client.is_some() {
            return Ok(());
        }
        let path = FileSystem::join(&self.folder, ACCOUNT_FILE);
        let key = if FileSystem::file_exists(&path) {
            let pem =
                FileSystem::read_all_bytes(&path).map_err(|error| format!("{path}: {error}"))?;
            EcKey::from_pem(&pem).map_err(|error| format!("{path}: {error}"))?
        } else {
            let key = EcKey::generate()?;
            FileSystem::create_directory(&self.folder)
                .map_err(|error| format!("{}: {error}", self.folder))?;
            FileSystem::replace_all_bytes(&path, key.to_pem().as_bytes())
                .map_err(|error| format!("{path}: {error}"))?;
            self.log
                .information(&format!("Created the ACME account key {path}."));
            key
        };
        let directory = AcmeSettings::directory_url(&self.settings.directory);
        let mut client = AcmeClient::connect(&directory, &self.settings.root_certificate, key)?;
        let (account, created) = client.register(&self.settings.email)?;
        self.log.information(&format!(
            "{} the ACME account {account}.",
            if created { "Registered" } else { "Using" }
        ));
        self.client = Some(client);
        Ok(())
    }

    fn certificate_path(&self) -> String {
        FileSystem::join(
            &self.folder,
            &format!("{}.pem", self.identifiers.join("+").replace(':', "_")),
        )
    }

    fn names(&self) -> String {
        self.identifiers.join(", ")
    }
}

fn parse(pem: &[u8]) -> Result<(CertificateInfo, Arc<CertifiedKey>), String> {
    let chain = CertificateDer::pem_slice_iter(pem)
        .collect::<Result<Vec<_>, _>>()
        .map_err(|error| error.to_string())?;
    let info = chain
        .first()
        .and_then(|certificate| CertificateInfo::read(certificate))
        .ok_or("no readable certificate")?;
    let key = EcKey::from_pem(pem)?;
    Ok((info, certified_key(chain, key.pkcs8())?))
}

fn folder_name(directory: &str) -> String {
    let address = directory
        .split_once("://")
        .map_or(directory, |(_, rest)| rest);
    address
        .trim_end_matches('/')
        .chars()
        .map(|character| {
            if character.is_ascii_alphanumeric() || character == '.' || character == '-' {
                character
            } else {
                '_'
            }
        })
        .collect()
}

fn now() -> i64 {
    chrono::Utc::now().timestamp()
}

fn time_text(time: i64) -> String {
    chrono::DateTime::from_timestamp(time, 0)
        .map(|time| time.format("%Y-%m-%d %H:%M:%S UTC").to_string())
        .unwrap_or_default()
}

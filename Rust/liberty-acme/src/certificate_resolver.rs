use std::collections::HashMap;
use std::net::IpAddr;
use std::sync::{Arc, Mutex, RwLock};

use rustls::pki_types::{CertificateDer, PrivateKeyDer, PrivatePkcs8KeyDer};
use rustls::server::{ClientHello, ResolvesServerCert};
use rustls::sign::CertifiedKey;

use crate::ec_key::{EcKey, sha256};

pub const ACME_TLS_ALPN: &[u8] = b"acme-tls/1";

#[derive(Debug, Default)]
pub struct CertificateResolver {
    current: RwLock<Option<Arc<CertifiedKey>>>,
    challenges: Mutex<HashMap<String, Arc<CertifiedKey>>>,
    tokens: Mutex<HashMap<String, String>>,
}

impl CertificateResolver {
    pub(crate) fn set_certificate(&self, certificate: Arc<CertifiedKey>) {
        *self.current.write().unwrap() = Some(certificate);
    }

    pub(crate) fn add_tls_alpn_challenge(
        &self,
        identifier: &str,
        key_authorization: &str,
    ) -> Result<(), String> {
        let key = EcKey::generate()?;
        let mut params = rcgen::CertificateParams::new(vec![identifier.to_string()])
            .map_err(|error| error.to_string())?;
        params.distinguished_name = rcgen::DistinguishedName::new();
        params.serial_number = Some(rcgen::SerialNumber::from_slice(&[1]));
        params.custom_extensions = vec![rcgen::CustomExtension::new_acme_identifier(&sha256(
            key_authorization.as_bytes(),
        ))];
        let certificate = params
            .self_signed(&key)
            .map_err(|error| error.to_string())?;
        let signing_key = liberty_network::tls::provider()
            .key_provider
            .load_private_key(PrivateKeyDer::Pkcs8(PrivatePkcs8KeyDer::from(
                key.pkcs8().to_vec(),
            )))
            .map_err(|error| error.to_string())?;
        let certified = Arc::new(CertifiedKey::new(
            vec![certificate.der().clone()],
            signing_key,
        ));
        self.challenges
            .lock()
            .unwrap()
            .insert(server_name(identifier), certified);
        Ok(())
    }

    pub(crate) fn add_http_challenge(&self, token: &str, key_authorization: &str) {
        self.tokens
            .lock()
            .unwrap()
            .insert(token.to_string(), key_authorization.to_string());
    }

    pub(crate) fn http_challenge(&self, token: &str) -> Option<String> {
        self.tokens.lock().unwrap().get(token).cloned()
    }

    pub(crate) fn clear_challenges(&self) {
        self.challenges.lock().unwrap().clear();
        self.tokens.lock().unwrap().clear();
    }
}

impl ResolvesServerCert for CertificateResolver {
    fn resolve(&self, hello: ClientHello<'_>) -> Option<Arc<CertifiedKey>> {
        if hello
            .alpn()
            .is_some_and(|mut protocols| protocols.any(|protocol| protocol == ACME_TLS_ALPN))
        {
            let name = hello.server_name()?.to_ascii_lowercase();
            return self.challenges.lock().unwrap().get(&name).cloned();
        }
        self.current.read().unwrap().clone()
    }
}

pub(crate) fn certified_key(
    chain: Vec<CertificateDer<'static>>,
    pkcs8: &[u8],
) -> Result<Arc<CertifiedKey>, String> {
    let key = PrivateKeyDer::Pkcs8(PrivatePkcs8KeyDer::from(pkcs8.to_vec()));
    CertifiedKey::from_der(chain, key, &liberty_network::tls::provider())
        .map(Arc::new)
        .map_err(|error| error.to_string())
}

fn server_name(identifier: &str) -> String {
    match identifier.parse::<IpAddr>() {
        Ok(IpAddr::V4(address)) => {
            let octets = address.octets();
            format!(
                "{}.{}.{}.{}.in-addr.arpa",
                octets[3], octets[2], octets[1], octets[0]
            )
        }
        Ok(IpAddr::V6(address)) => {
            let mut name: String = address
                .octets()
                .iter()
                .rev()
                .map(|byte| format!("{:x}.{:x}.", byte & 0xf, byte >> 4))
                .collect();
            name.push_str("ip6.arpa");
            name
        }
        Err(_) => identifier.to_ascii_lowercase(),
    }
}

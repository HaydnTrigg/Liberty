use base64::Engine;
use base64::engine::general_purpose::{STANDARD, URL_SAFE_NO_PAD};
use graviola::hashing::{Hash, Sha256};
use graviola::signing::ecdsa::{P256, SigningKey};
use rustls::pki_types::PrivatePkcs8KeyDer;
use rustls::pki_types::pem::PemObject;

const POINT_LENGTH: usize = 65;

pub(crate) struct EcKey {
    key: SigningKey<P256>,
    point: Vec<u8>,
    pkcs8: Vec<u8>,
}

impl EcKey {
    pub fn generate() -> Result<EcKey, String> {
        Self::new(SigningKey::<P256>::generate().map_err(|error| error.to_string())?)
    }

    pub fn from_pem(pem: &[u8]) -> Result<EcKey, String> {
        let der = PrivatePkcs8KeyDer::from_pem_slice(pem).map_err(|error| error.to_string())?;
        Self::new(
            SigningKey::<P256>::from_pkcs8_der(der.secret_pkcs8_der())
                .map_err(|error| error.to_string())?,
        )
    }

    fn new(key: SigningKey<P256>) -> Result<EcKey, String> {
        let mut spki = [0u8; 128];
        let spki = key
            .to_spki_der(&mut spki)
            .map_err(|error| error.to_string())?;
        let point = spki[spki.len() - POINT_LENGTH..].to_vec();
        let mut pkcs8 = [0u8; 256];
        let pkcs8 = key
            .to_pkcs8_der(&mut pkcs8)
            .map_err(|error| error.to_string())?
            .to_vec();
        Ok(EcKey { key, point, pkcs8 })
    }

    pub fn pkcs8(&self) -> &[u8] {
        &self.pkcs8
    }

    pub fn to_pem(&self) -> String {
        pem("PRIVATE KEY", &self.pkcs8)
    }

    pub fn jwk(&self) -> String {
        format!(
            r#"{{"crv":"P-256","kty":"EC","x":"{}","y":"{}"}}"#,
            base64_url(&self.point[1..33]),
            base64_url(&self.point[33..])
        )
    }

    pub fn thumbprint(&self) -> String {
        base64_url(&sha256(self.jwk().as_bytes()))
    }

    pub fn sign(&self, message: &[u8]) -> Result<Vec<u8>, String> {
        let mut signature = [0u8; 64];
        Ok(self
            .key
            .sign::<Sha256>(&[message], &mut signature)
            .map_err(|error| error.to_string())?
            .to_vec())
    }
}

impl rcgen::PublicKeyData for EcKey {
    fn der_bytes(&self) -> &[u8] {
        &self.point
    }

    fn algorithm(&self) -> &'static rcgen::SignatureAlgorithm {
        &rcgen::PKCS_ECDSA_P256_SHA256
    }
}

impl rcgen::SigningKey for EcKey {
    fn sign(&self, message: &[u8]) -> Result<Vec<u8>, rcgen::Error> {
        let mut signature = [0u8; 80];
        Ok(self
            .key
            .sign_asn1::<Sha256>(&[message], &mut signature)
            .map_err(|_| rcgen::Error::RemoteKeyError)?
            .to_vec())
    }
}

pub(crate) fn base64_url(bytes: &[u8]) -> String {
    URL_SAFE_NO_PAD.encode(bytes)
}

pub(crate) fn sha256(bytes: &[u8]) -> Vec<u8> {
    Sha256::hash(bytes).as_ref().to_vec()
}

pub(crate) fn pem(label: &str, der: &[u8]) -> String {
    let encoded = STANDARD.encode(der);
    let mut text = format!("-----BEGIN {label}-----\n");
    for line in encoded.as_bytes().chunks(64) {
        text.push_str(std::str::from_utf8(line).unwrap_or_default());
        text.push('\n');
    }
    text.push_str(&format!("-----END {label}-----\n"));
    text
}

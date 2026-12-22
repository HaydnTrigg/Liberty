use std::sync::{Arc, LazyLock};

use rustls::ServerConfig;
use rustls::crypto::CryptoProvider;
use rustls::pki_types::pem::PemObject;
use rustls::pki_types::{CertificateDer, PrivateKeyDer};

static PROVIDER: LazyLock<Arc<CryptoProvider>> =
    LazyLock::new(|| Arc::new(rustls_graviola::default_provider()));

pub fn provider() -> Arc<CryptoProvider> {
    PROVIDER.clone()
}

pub fn server_config(
    certificate_chain: &[u8],
    private_key: &[u8],
    protocols: &[&[u8]],
) -> Result<Arc<ServerConfig>, String> {
    let certificates = CertificateDer::pem_slice_iter(certificate_chain)
        .collect::<Result<Vec<_>, _>>()
        .map_err(|error| format!("the certificate chain: {error}"))?;
    if certificates.is_empty() {
        return Err("the certificate chain has no certificate".to_string());
    }
    let key = PrivateKeyDer::from_pem_slice(private_key)
        .map_err(|error| format!("the private key: {error}"))?;
    let mut config = ServerConfig::builder_with_provider(provider())
        .with_safe_default_protocol_versions()
        .map_err(|error| error.to_string())?
        .with_no_client_auth()
        .with_single_cert(certificates, key)
        .map_err(|error| error.to_string())?;
    config.alpn_protocols = protocols.iter().map(|protocol| protocol.to_vec()).collect();
    Ok(Arc::new(config))
}

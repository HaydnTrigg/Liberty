use std::net::IpAddr;
use std::time::{Duration, Instant};

use serde_json::{Value, json};

use crate::acme_certificates::{AcmeChallenge, Logger};
use crate::certificate_resolver::CertificateResolver;
use crate::ec_key::{EcKey, base64_url};

const REQUEST_TIMEOUT: Duration = Duration::from_secs(30);
const POLL_TIMEOUT: Duration = Duration::from_secs(300);
const BAD_NONCE: &str = "urn:ietf:params:acme:error:badNonce";
const NONCE_ATTEMPTS: u32 = 3;

pub(crate) struct Answer {
    created: bool,
    location: String,
    retry_after: Option<u64>,
    body: Value,
    text: String,
}

pub(crate) struct AcmeClient {
    http: ureq::Agent,
    new_nonce: String,
    new_account: String,
    new_order: String,
    pub renewal_info: String,
    nonce: String,
    key: EcKey,
    kid: String,
}

impl AcmeClient {
    pub fn connect(
        directory: &str,
        root_certificate: &[u8],
        key: EcKey,
    ) -> Result<AcmeClient, String> {
        let mut tls = ureq::tls::TlsConfig::builder()
            .provider(ureq::tls::TlsProvider::Rustls)
            .unversioned_rustls_crypto_provider(liberty_network::tls::provider());
        if !root_certificate.is_empty() {
            let roots = ureq::tls::parse_pem(root_certificate)
                .filter_map(|item| match item {
                    Ok(ureq::tls::PemItem::Certificate(certificate)) => Some(certificate),
                    _ => None,
                })
                .collect::<Vec<_>>();
            if roots.is_empty() {
                return Err("the root certificate file has no certificate".to_string());
            }
            tls = tls.root_certs(ureq::tls::RootCerts::new_with_certs(&roots));
        }
        let http = ureq::Agent::config_builder()
            .http_status_as_error(false)
            .timeout_global(Some(REQUEST_TIMEOUT))
            .tls_config(tls.build())
            .build()
            .new_agent();
        let response = http
            .get(directory)
            .call()
            .map_err(|error| format!("{directory}: {error}"))?;
        let status = response.status();
        let text = response
            .into_body()
            .read_to_string()
            .map_err(|error| format!("{directory}: {error}"))?;
        if !status.is_success() {
            return Err(format!("{directory}: {status}"));
        }
        let body: Value =
            serde_json::from_str(&text).map_err(|error| format!("{directory}: {error}"))?;
        let url = |name: &str| body[name].as_str().unwrap_or("").to_string();
        if url("newNonce").is_empty() || url("newAccount").is_empty() || url("newOrder").is_empty()
        {
            return Err(format!("{directory} is no ACME directory"));
        }
        Ok(AcmeClient {
            http,
            new_nonce: url("newNonce"),
            new_account: url("newAccount"),
            new_order: url("newOrder"),
            renewal_info: url("renewalInfo"),
            nonce: String::new(),
            key,
            kid: String::new(),
        })
    }

    pub fn register(&mut self, email: &str) -> Result<(String, bool), String> {
        let mut account = json!({ "termsOfServiceAgreed": true });
        if !email.is_empty() {
            account["contact"] = json!([format!("mailto:{email}")]);
        }
        let url = self.new_account.clone();
        let answer = self.post(&url, Some(&account))?;
        if answer.location.is_empty() {
            return Err("the ACME server gave no account URL".to_string());
        }
        self.kid = answer.location.clone();
        Ok((answer.location, answer.created))
    }

    pub fn renewal_window(&self, renewal_id: &str) -> Result<(i64, i64), String> {
        let url = format!("{}/{renewal_id}", self.renewal_info.trim_end_matches('/'));
        let response = self
            .http
            .get(&url)
            .call()
            .map_err(|error| error.to_string())?;
        let status = response.status();
        let text = response
            .into_body()
            .read_to_string()
            .map_err(|error| error.to_string())?;
        if !status.is_success() {
            return Err(format!("{url}: {status}"));
        }
        let body: Value = serde_json::from_str(&text).map_err(|error| error.to_string())?;
        let time = |name: &str| {
            body["suggestedWindow"][name]
                .as_str()
                .and_then(|text| chrono::DateTime::parse_from_rfc3339(text).ok())
                .map(|time| time.timestamp())
                .ok_or_else(|| format!("{url} has no suggested window"))
        };
        Ok((time("start")?, time("end")?))
    }

    pub fn order(
        &mut self,
        identifiers: &[String],
        profile: &str,
        replaces: &str,
        challenge: AcmeChallenge,
        resolver: &CertificateResolver,
        log: &Logger,
    ) -> Result<(String, EcKey), String> {
        let mut order = json!({
            "identifiers": identifiers
                .iter()
                .map(|identifier| json!({ "type": if identifier.parse::<IpAddr>().is_ok() { "ip" } else { "dns" }, "value": identifier }))
                .collect::<Vec<_>>()
        });
        if !profile.is_empty() {
            order["profile"] = json!(profile);
        }
        if !replaces.is_empty() {
            order["replaces"] = json!(replaces);
        }
        let url = self.new_order.clone();
        let created = self.post(&url, Some(&order))?;
        let order_url = created.location;
        log.information(&format!("Created the order {order_url}."));
        let authorizations: Vec<String> = created.body["authorizations"]
            .as_array()
            .into_iter()
            .flatten()
            .filter_map(|url| url.as_str().map(str::to_string))
            .collect();
        for authorization in &authorizations {
            self.authorize(authorization, challenge, resolver, log)?;
        }
        let ready = self.wait(&order_url, &["ready", "valid"], "order")?;
        let key = EcKey::generate()?;
        let finished = if ready["status"] == "valid" {
            ready
        } else {
            let mut params = rcgen::CertificateParams::new(identifiers.to_vec())
                .map_err(|error| error.to_string())?;
            params.distinguished_name = rcgen::DistinguishedName::new();
            let request = params
                .serialize_request(&key)
                .map_err(|error| error.to_string())?;
            let finalize = ready["finalize"].as_str().unwrap_or("").to_string();
            self.post(
                &finalize,
                Some(&json!({ "csr": base64_url(request.der()) })),
            )?;
            log.information("Sent the certificate request.");
            self.wait(&order_url, &["valid"], "order")?
        };
        let certificate = finished["certificate"].as_str().unwrap_or("").to_string();
        if certificate.is_empty() {
            return Err("the finished order has no certificate URL".to_string());
        }
        Ok((self.post(&certificate, None)?.text, key))
    }

    fn authorize(
        &mut self,
        url: &str,
        challenge: AcmeChallenge,
        resolver: &CertificateResolver,
        log: &Logger,
    ) -> Result<(), String> {
        let authorization = self.post(url, None)?.body;
        let identifier = authorization["identifier"]["value"]
            .as_str()
            .unwrap_or("")
            .to_string();
        if authorization["status"] == "valid" {
            log.information(&format!(
                "The authorization for {identifier} is still valid."
            ));
            return Ok(());
        }
        let wanted = match challenge {
            AcmeChallenge::TlsAlpn01 => "tls-alpn-01",
            AcmeChallenge::Http01(_) => "http-01",
        };
        let offered = authorization["challenges"]
            .as_array()
            .into_iter()
            .flatten()
            .find(|offered| offered["type"] == wanted);
        let Some(offered) = offered else {
            return Err(format!(
                "the ACME server offers no {wanted} challenge for {identifier}"
            ));
        };
        let token = offered["token"].as_str().unwrap_or("").to_string();
        let challenge_url = offered["url"].as_str().unwrap_or("").to_string();
        let key_authorization = format!("{token}.{}", self.key.thumbprint());
        match challenge {
            AcmeChallenge::TlsAlpn01 => {
                resolver.add_tls_alpn_challenge(&identifier, &key_authorization)?
            }
            AcmeChallenge::Http01(_) => resolver.add_http_challenge(&token, &key_authorization),
        }
        self.post(&challenge_url, Some(&json!({})))?;
        log.information(&format!(
            "Answering the {wanted} challenge for {identifier}."
        ));
        self.wait(url, &["valid"], "authorization")
            .map_err(|error| format!("the {wanted} challenge for {identifier} failed: {error}"))?;
        log.information(&format!("Validated {identifier}."));
        Ok(())
    }

    fn wait(&mut self, url: &str, done: &[&str], what: &str) -> Result<Value, String> {
        let deadline = Instant::now() + POLL_TIMEOUT;
        loop {
            let answer = self.post(url, None)?;
            let status = answer.body["status"].as_str().unwrap_or("");
            if done.contains(&status) {
                return Ok(answer.body);
            }
            if status == "invalid" {
                return Err(problem(&answer.body));
            }
            if Instant::now() >= deadline {
                return Err(format!("the {what} is still {status}"));
            }
            std::thread::sleep(Duration::from_secs(
                answer.retry_after.unwrap_or(2).clamp(1, 10),
            ));
        }
    }

    fn post(&mut self, url: &str, payload: Option<&Value>) -> Result<Answer, String> {
        let mut attempt = 1;
        loop {
            let nonce = self.take_nonce()?;
            let mut protected = json!({ "alg": "ES256", "nonce": nonce, "url": url });
            if self.kid.is_empty() {
                protected["jwk"] =
                    serde_json::from_str(&self.key.jwk()).map_err(|error| error.to_string())?;
            } else {
                protected["kid"] = json!(self.kid);
            }
            let protected = base64_url(protected.to_string().as_bytes());
            let payload = payload
                .map(|payload| base64_url(payload.to_string().as_bytes()))
                .unwrap_or_default();
            let signature =
                base64_url(&self.key.sign(format!("{protected}.{payload}").as_bytes())?);
            let body =
                json!({ "protected": protected, "payload": payload, "signature": signature })
                    .to_string();
            let response = self
                .http
                .post(url)
                .content_type("application/jose+json")
                .send(body.as_bytes())
                .map_err(|error| format!("{url}: {error}"))?;
            let header = |name: &str| {
                response
                    .headers()
                    .get(name)
                    .and_then(|value| value.to_str().ok())
                    .unwrap_or("")
                    .to_string()
            };
            self.nonce = header("Replay-Nonce");
            let location = header("Location");
            let retry_after = header("Retry-After").parse().ok();
            let status = response.status();
            let text = response
                .into_body()
                .read_to_string()
                .map_err(|error| format!("{url}: {error}"))?;
            let body: Value = serde_json::from_str(&text).unwrap_or(Value::Null);
            if status.is_success() {
                return Ok(Answer {
                    created: status == 201,
                    location,
                    retry_after,
                    body,
                    text,
                });
            }
            if body["type"] == BAD_NONCE && attempt < NONCE_ATTEMPTS {
                attempt += 1;
                continue;
            }
            return Err(if body.is_object() {
                problem(&body)
            } else {
                format!("{url}: {status}")
            });
        }
    }

    fn take_nonce(&mut self) -> Result<String, String> {
        if !self.nonce.is_empty() {
            return Ok(std::mem::take(&mut self.nonce));
        }
        let response = self
            .http
            .head(&self.new_nonce)
            .call()
            .map_err(|error| format!("{}: {error}", self.new_nonce))?;
        let nonce = response
            .headers()
            .get("Replay-Nonce")
            .and_then(|value| value.to_str().ok())
            .unwrap_or("")
            .to_string();
        if nonce.is_empty() {
            return Err(format!("{} gave no nonce", self.new_nonce));
        }
        Ok(nonce)
    }
}

fn problem(body: &Value) -> String {
    let error = if body["error"].is_object() {
        &body["error"]
    } else {
        body
    };
    if error["detail"].is_null() {
        for challenge in body["challenges"].as_array().into_iter().flatten() {
            if challenge["error"].is_object() {
                return problem(challenge);
            }
        }
    }
    let detail = error["detail"].as_str().unwrap_or("no detail");
    match error["type"].as_str() {
        Some(kind) => format!("{detail} ({kind})"),
        None => detail.to_string(),
    }
}

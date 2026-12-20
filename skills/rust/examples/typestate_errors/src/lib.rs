//! Original example: typestate session lifecycle, `thiserror` domain errors,
//! `TryFrom` narrowing conversions, and zero-copy borrowed validation.

use core::convert::TryFrom;
use core::marker::PhantomData;
use thiserror::Error;

/// Marker type for a newly created, unverified session.
pub struct Unverified;

/// Marker type for a session whose token passed verification.
pub struct Authenticated;

/// Marker type for a session that has been closed permanently.
pub struct Closed;

/// Validated non-zero TCP port narrowed safely from wider inputs.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct BoundedPort(u16);

impl BoundedPort {
    /// Returns the validated port value.
    pub fn get(self) -> u16 {
        self.0
    }
}

impl TryFrom<u64> for BoundedPort {
    type Error = SessionError;

    fn try_from(raw: u64) -> Result<Self, Self::Error> {
        let port = u16::try_from(raw).map_err(|_| SessionError::PortOutOfRange { raw })?;
        if port == 0 {
            return Err(SessionError::ReservedPortZero);
        }
        Ok(Self(port))
    }
}

/// Typed domain errors returned across session operations.
#[derive(Debug, Error, PartialEq, Eq)]
pub enum SessionError {
    #[error("port {raw} exceeds u16 range")]
    PortOutOfRange { raw: u64 },
    #[error("port 0 is reserved and cannot be used")]
    ReservedPortZero,
    #[error("session token must not be empty")]
    EmptyToken,
    #[error("session token rejected")]
    InvalidToken,
    #[error("request counter overflow")]
    CounterOverflow,
}

/// Compile-time state-checked session handle.
pub struct Session<State> {
    id: u64,
    port: BoundedPort,
    requests_sent: u64,
    _state: PhantomData<State>,
}

impl Session<Unverified> {
    /// Creates an unverified session bound to a validated port.
    pub fn new(id: u64, raw_port: u64) -> Result<Self, SessionError> {
        let port = BoundedPort::try_from(raw_port)?;
        Ok(Self {
            id,
            port,
            requests_sent: 0,
            _state: PhantomData,
        })
    }

    /// Transitions an unverified session into an authenticated session.
    pub fn authenticate(self, token: &str) -> Result<Session<Authenticated>, SessionError> {
        if token.is_empty() {
            return Err(SessionError::EmptyToken);
        }
        if !verify_token_prefix(token) {
            return Err(SessionError::InvalidToken);
        }
        Ok(Session {
            id: self.id,
            port: self.port,
            requests_sent: self.requests_sent,
            _state: PhantomData,
        })
    }
}

impl Session<Authenticated> {
    /// Returns the authenticated session identifier.
    pub fn session_id(&self) -> u64 {
        self.id
    }

    /// Returns the validated target port.
    pub fn port(&self) -> BoundedPort {
        self.port
    }

    /// Records a single outbound request using checked arithmetic.
    pub fn record_request(&mut self) -> Result<u64, SessionError> {
        let next = self
            .requests_sent
            .checked_add(1)
            .ok_or(SessionError::CounterOverflow)?;
        self.requests_sent = next;
        Ok(next)
    }

    /// Consumes the authenticated session and moves it to the closed state.
    pub fn close(self) -> Session<Closed> {
        Session {
            id: self.id,
            port: self.port,
            requests_sent: self.requests_sent,
            _state: PhantomData,
        }
    }
}

impl Session<Closed> {
    /// Returns total requests sent before closure.
    pub fn total_requests(&self) -> u64 {
        self.requests_sent
    }
}

/// Validates token prefix using a zero-copy borrowed `&str` slice.
pub(crate) fn verify_token_prefix(token: &str) -> bool {
    token.starts_with("tok_") && token.len() >= 12
}

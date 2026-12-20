// Minimal original Rust skeleton: DI-free manual composition root wired into
// shared AppState with zero reflection or runtime container overhead.

use std::sync::Arc;

pub trait Clock: Send + Sync {
    fn now_unix_ms(&self) -> i64;
}

pub struct SystemClock;

impl Clock for SystemClock {
    fn now_unix_ms(&self) -> i64 {
        0 // Replace with SystemTime::now() duration conversion.
    }
}

#[derive(Clone)]
pub struct AppState {
    pub clock: Arc<dyn Clock>,
}

pub fn build_state() -> AppState {
    AppState {
        clock: Arc::new(SystemClock),
    }
}

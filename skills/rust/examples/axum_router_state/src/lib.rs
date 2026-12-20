//! Original example: DI-free Axum `Router::with_state`, `Arc<dyn Trait>`
//! dependencies, `thiserror` mapped via `IntoResponse`, `Tower` middleware
//! limits, and graceful shutdown signal helper.

use axum::extract::{Path, State};
use axum::http::StatusCode;
use axum::response::{IntoResponse, Response};
use axum::routing::get;
use axum::{Json, Router};
use core::time::Duration;
use serde::Serialize;
use std::sync::Arc;
use thiserror::Error;
use tower::limit::ConcurrencyLimitLayer;
use tower::timeout::TimeoutLayer;
use tower::ServiceBuilder;
use tower_http::limit::RequestBodyLimitLayer;
use tower_http::trace::TraceLayer;

const MAX_BODY_BYTES: usize = 1024 * 1024;
const MAX_IN_FLIGHT: usize = 128;
const REQUEST_TIMEOUT: Duration = Duration::from_secs(10);

/// Injectable clock trait enabling deterministic tests without a DI container.
pub trait Clock: Send + Sync {
    fn now_unix_ms(&self) -> i64;
}

/// Injectable item lookup port backed by SQLx or an in-memory test fake.
pub trait ItemLookup: Send + Sync {
    fn find_name(&self, id: u64) -> Option<String>;
}

/// Compile-checked shared router state.
#[derive(Clone)]
pub struct AppState {
    pub clock: Arc<dyn Clock>,
    pub items: Arc<dyn ItemLookup>,
}

/// JSON response payload returned by the item endpoint.
#[derive(Debug, Serialize)]
pub struct ItemResponse {
    pub id: u64,
    pub name: String,
    pub served_at_unix_ms: i64,
}

/// Safe public error envelope returned to HTTP clients.
#[derive(Debug, Serialize)]
struct ErrorBody {
    code: &'static str,
    message: &'static str,
}

/// Typed API error mapped cleanly onto HTTP status codes.
#[derive(Debug, Error)]
pub enum ApiError {
    #[error("item identifier must be greater than zero")]
    InvalidId,
    #[error("item {0} not found")]
    NotFound(u64),
}

impl IntoResponse for ApiError {
    fn into_response(self) -> Response {
        let (status, code, message) = match self {
            Self::InvalidId => (
                StatusCode::BAD_REQUEST,
                "invalid_id",
                "Item identifier must be greater than zero.",
            ),
            Self::NotFound(_) => (
                StatusCode::NOT_FOUND,
                "not_found",
                "Requested item was not found.",
            ),
        };
        (status, Json(ErrorBody { code, message })).into_response()
    }
}

/// Builds the typed Axum router with bounded `Tower` layers.
pub fn build_router(state: AppState) -> Router {
    let middleware = ServiceBuilder::new()
        .layer(TraceLayer::new_for_http())
        .layer(TimeoutLayer::new(REQUEST_TIMEOUT))
        .layer(ConcurrencyLimitLayer::new(MAX_IN_FLIGHT))
        .layer(RequestBodyLimitLayer::new(MAX_BODY_BYTES));

    Router::new()
        .route("/items/:id", get(get_item))
        .layer(middleware)
        .with_state(state)
}

async fn get_item(
    State(state): State<AppState>,
    Path(id): Path<u64>,
) -> Result<Json<ItemResponse>, ApiError> {
    if id == 0 {
        return Err(ApiError::InvalidId);
    }
    let name = state.items.find_name(id).ok_or(ApiError::NotFound(id))?;
    Ok(Json(ItemResponse {
        id,
        name,
        served_at_unix_ms: state.clock.now_unix_ms(),
    }))
}

/// Awaits Ctrl-C to trigger `axum::serve(...).with_graceful_shutdown(...)`.
pub async fn shutdown_signal() {
    let _ = tokio::signal::ctrl_c().await;
}

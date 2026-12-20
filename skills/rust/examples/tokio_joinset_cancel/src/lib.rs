//! Original example: bounded `mpsc::channel`, `JoinSet` structured ownership,
//! `spawn_blocking` offload, cancel-safe `tokio::select!`, and tight sync lock
//! scopes released before `.await`.

use std::collections::HashMap;
use std::sync::{Arc, Mutex};
use thiserror::Error;
use tokio::sync::{mpsc, Notify};
use tokio::task::JoinSet;

/// Domain errors emitted by the bounded worker pipeline.
#[derive(Debug, Error)]
pub enum PipelineError {
    #[error("channel capacity must be greater than zero")]
    ZeroCapacity,
    #[error("worker queue closed before item delivery")]
    QueueClosed,
    #[error("blocking computation task failed to join")]
    BlockingJoinFailed,
    #[error("worker task failed: {0}")]
    WorkerJoinFailed(String),
    #[error("internal stats lock was poisoned")]
    LockPoisoned,
}

/// Runs a bounded producer/consumer pipeline with structured shutdown.
pub async fn run_pipeline(
    items: Vec<u64>,
    capacity: usize,
    shutdown: Arc<Notify>,
) -> Result<u64, PipelineError> {
    if capacity == 0 {
        return Err(PipelineError::ZeroCapacity);
    }

    let (tx, mut rx) = mpsc::channel::<u64>(capacity);
    let counts = Arc::new(Mutex::new(HashMap::<u64, u64>::new()));
    let worker_counts = Arc::clone(&counts);
    let worker_shutdown = Arc::clone(&shutdown);

    let mut workers: JoinSet<Result<u64, PipelineError>> = JoinSet::new();
    workers.spawn(async move {
        let mut processed: u64 = 0;
        loop {
            // cancel-safety: rx.recv() and shutdown.notified() are both cancel-safe;
            // omitting `biased;` keeps fairness under sustained ingress bursts.
            let maybe_item = tokio::select! {
                item = rx.recv() => item,
                () = worker_shutdown.notified() => None,
            };

            let Some(item) = maybe_item else {
                break;
            };

            let digest = tokio::task::spawn_blocking(move || compute_digest(item))
                .await
                .map_err(|_| PipelineError::BlockingJoinFailed)?;

            record_bucket(&worker_counts, digest)?;
            processed = processed.saturating_add(1);
        }
        Ok(processed)
    });

    for item in items {
        tx.send(item).await.map_err(|_| PipelineError::QueueClosed)?;
    }
    drop(tx);

    let mut total: u64 = 0;
    while let Some(joined) = workers.join_next().await {
        match joined {
            Ok(Ok(count)) => total = total.saturating_add(count),
            Ok(Err(err)) => {
                workers.abort_all();
                return Err(err);
            }
            Err(join_err) => {
                workers.abort_all();
                return Err(PipelineError::WorkerJoinFailed(join_err.to_string()));
            }
        }
    }

    Ok(total)
}

/// CPU-bound helper intended to run inside `spawn_blocking`.
pub(crate) fn compute_digest(value: u64) -> u64 {
    value.wrapping_mul(0x9E37_79B9_7F4A_7C15).rotate_left(17)
}

/// Updates an in-memory map under a synchronous lock with explicit `drop(guard)`
/// so no guard can ever cross an `.await` point.
pub(crate) fn record_bucket(
    counts: &Mutex<HashMap<u64, u64>>,
    digest: u64,
) -> Result<(), PipelineError> {
    let bucket = digest & 0x0F;
    let mut guard = counts.lock().map_err(|_| PipelineError::LockPoisoned)?;
    let entry = guard.entry(bucket).or_insert(0);
    *entry = entry.saturating_add(1);
    drop(guard);
    Ok(())
}

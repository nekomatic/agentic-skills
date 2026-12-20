# Minimal original Python skeletons: FastAPI lifespan + single-yield Depends,
# paired with hardened JSON-only Celery configuration.
from __future__ import annotations

from collections.abc import AsyncIterator
from contextlib import asynccontextmanager
from typing import Any

CELERY_HARDENED_CONFIG: dict[str, Any] = {
    "accept_content": ["json"],
    "task_serializer": "json",
    "result_serializer": "json",
    "task_acks_late": True,
    "task_reject_on_worker_lost": True,
    "task_soft_time_limit": 50,
    "task_time_limit": 60,
    "task_default_retry_delay": 5,
    "max_retries": 3,
}


@asynccontextmanager
async def app_lifespan(app: Any) -> AsyncIterator[None]:
    # Initialize shared DB/HTTP pools once at startup.
    app.state.pool = object()
    try:
        yield
    finally:
        # Drain in-flight work and close shared pools on SIGTERM.
        app.state.pool = None


async def get_unit_of_work() -> AsyncIterator[object]:
    # Single-yield Depends ensures deterministic cleanup on success or error.
    uow = object()
    try:
        yield uow
    finally:
        pass  # Rollback/close session asynchronously.

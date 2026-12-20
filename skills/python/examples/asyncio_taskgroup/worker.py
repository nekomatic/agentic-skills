"""Minimal structured asyncio.TaskGroup worker with PEP 695 generics."""
from __future__ import annotations

import asyncio
from collections.abc import Awaitable, Callable
from dataclasses import dataclass

__all__ = ["BatchOutcome", "WorkItem", "process_item", "run_batch"]


@dataclass(frozen=True, slots=True)
class WorkItem:
    item_id: str
    payload: bytes


@dataclass(frozen=True, slots=True)
class BatchOutcome[T]:
    item_id: str
    value: T


def _digest_length(payload: bytes) -> int:
    with memoryview(payload) as view:
        return len(view)


async def process_item(item: WorkItem) -> BatchOutcome[int]:
    """Non-blocking boundary delegating synchronous buffer work to a worker thread."""
    await asyncio.sleep(0)
    size = await asyncio.to_thread(_digest_length, item.payload)
    return BatchOutcome(item_id=item.item_id, value=size)


async def run_batch[T](
    items: tuple[WorkItem, ...],
    handler: Callable[[WorkItem], Awaitable[BatchOutcome[T]]],
) -> tuple[BatchOutcome[T], ...]:
    """Run items under structured cancellation via asyncio.TaskGroup."""
    async with asyncio.TaskGroup() as group:
        tasks = [group.create_task(handler(item)) for item in items]
    return tuple(task.result() for task in tasks)

# Minimal original Python skeletons: Qdrant gRPC search with indexed tenant
# filter pushdown, plus ClickHouse query parameter isolation.
from __future__ import annotations

from typing import Any


def search_tenant_vectors(
    client: Any,
    collection: str,
    embedding: list[float],
    tenant_id: str,
    filter_cls: Any,
    field_cond_cls: Any,
    match_val_cls: Any,
    limit: int = 10,
) -> Any:
    # Always push tenant/ACL predicates into HNSW search; never post-filter.
    tenant_filter = filter_cls(
        must=[field_cond_cls(key="tenant_id", match=match_val_cls(value=tenant_id))]
    )
    return client.query_points(
        collection_name=collection,
        query=embedding,
        query_filter=tenant_filter,
        limit=limit,
    )


def build_clickhouse_query_args(tenant_id: str, min_ts: str, limit: int) -> dict[str, Any]:
    # Keep untrusted values strictly in `parameters`, never in HTTP transport settings.
    return {
        "query": (
            "SELECT event_id, occurred_at FROM events "
            "WHERE tenant_id = {tenant_id:String} AND occurred_at >= {min_ts:DateTime64} "
            "ORDER BY occurred_at DESC LIMIT {limit:UInt32}"
        ),
        "parameters": {
            "tenant_id": tenant_id,
            "min_ts": min_ts,
            "limit": min(max(limit, 1), 500),
        },
        "settings": {"readonly": 1, "max_execution_time": 10},
    }

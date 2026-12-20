-- Minimal original SQL skeletons: composite keyset cursor pagination,
-- explicit optimistic concurrency guard, and atomic transactional outbox.

-- 1. Keyset pagination (requires composite B-tree index on (created_at DESC, id DESC))
SELECT id, created_at, title
FROM items
WHERE (created_at, id) < ($1, $2)
ORDER BY created_at DESC, id DESC
LIMIT $3;

-- 2. Optimistic concurrency update + atomic Outbox insert in one ACID transaction
BEGIN;

UPDATE documents
SET body_json = $1,
    version = version + 1,
    updated_at = NOW()
WHERE id = $2
  AND version = $3;
-- Application MUST assert rows_affected == 1; 0 rows => raise conflict error.

INSERT INTO outbox_events (id, aggregate_id, event_type, payload_json, created_at)
VALUES ($4, $2, 'document.updated', $5, NOW());

COMMIT;

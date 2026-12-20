#!/usr/bin/env sh
# Minimal safe Ralph fresh-context loop wrapper (static reference template).
set -eu

export CB_AUTO_RESET=false
MAX_ITERATIONS="${MAX_ITERATIONS:-10}"
MAX_JSONL_BYTES=1048576
ENV_FILE="/run/secrets/agent.env" # 0600 file strictly outside /workspace
LEDGER="state/progress.json"
IMAGE="${RUNNER_IMAGE:-agent-runner:pinned}"

i=1
while [ "$i" -le "$MAX_ITERATIONS" ]; do
  CID="ralph-iter-${i}"
  # One ephemeral container per iteration; reap container explicitly on timeout.
  if timeout 300 docker run --rm --name "$CID" --network=none \
    --env-file "$ENV_FILE" \
    -v "$PWD:/workspace" \
    -v "$PWD/tests:/workspace/tests:ro" \
    "$IMAGE" \
    claude -p "Complete next single task from ledger" \
      --bare --no-session-persistence --output-format json \
      --max-turns 20 --max-budget-usd 2.00 > "state/iter-${i}.jsonl"; then
    rc=0
  else
    rc=$?
    if [ "$rc" -eq 124 ]; then
      docker kill "$CID" >/dev/null 2>&1 || true
      exit 5
    fi
    exit "$rc"
  fi

  size=$(wc -c < "state/iter-${i}.jsonl" | tr -d ' ')
  if [ "$size" -gt "$MAX_JSONL_BYTES" ]; then
    echo "JSONL output exceeded 1 MiB cap (${size} bytes); halting for review." >&2
    exit 3
  fi

  if [ -f "$LEDGER" ] && grep -q '"status": "done"' "$LEDGER"; then
    exit 0
  fi
  i=$((i + 1))
done

exit 5

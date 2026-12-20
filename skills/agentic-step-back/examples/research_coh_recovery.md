# Experiment: Reducing Batch Ingestion Latency

## Hypothesis Tested
H-04: Parallelizing JSON deserialization across worker threads will halve total
batch ingestion time (baseline: 48s per 10,000 records).

## Method
Ran three parameter sweeps adjusting worker pool size (2, 4, 8 threads) and
chunk sizes (50, 250, 1,000 records) while measuring end-to-end wall clock.

## Observations
- 2 threads: 47.4s | 4 threads: 47.1s | 8 threads: 48.9s.
- CPU utilization stayed below 18% during every run.
- Per-record SQLite commit count equaled 10,000 (one `fsync` per row).

## Interpretation
Thread tuning produced zero meaningful improvement because parsing was never
the bottleneck.

## Outcome
Refuted

## Chain of Hindsight

### Failed Trajectory
Spent three iterations adjusting thread count and chunk sizes around JSON
parsing without profiling stage boundaries first.

### Root Cause
Per-row transaction commits triggered 10,000 synchronous disk flushes,
dominating 96% of total runtime. Adding threads only increased lock contention.

### Step-Back Insight
Always measure per-stage elapsed time at component boundaries before tuning
concurrency or micro-optimizing CPU work.

### Pivot Direction
Keep single-threaded parsing and batch inserts inside one transaction per
1,000 records (or WAL mode with explicit durability policy). Re-measure before
considering parallelism.

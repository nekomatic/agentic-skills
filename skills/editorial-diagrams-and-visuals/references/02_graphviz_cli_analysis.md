# 02. Graphviz CLI Analysis & Subgraph Extraction (WSL Docker)

## Contents

- [1. Quick Reference: Analytical Binaries](#1-quick-reference-analytical-binaries)
- [2. WSL Docker Execution Modes](#2-wsl-docker-execution-modes)
- [3. Topological Analysis & Simplification](#3-topological-analysis--simplification)
- [4. Component Decomposition & Loop Isolation](#4-component-decomposition--loop-isolation)
- [5. Path Finding (`dijkstra`)](#5-path-finding-dijkstra)
- [6. Subgraph Extraction with `gvpr`](#6-subgraph-extraction-with-gvpr)
- [7. Composition Pipelines](#7-composition-pipelines)
- [8. Building the Container Image](#8-building-the-container-image)

Use this skill when you need to inspect, query, reduce, or extract subgraphs from text-based Graphviz DOT files without relying on third-party libraries or installing Graphviz binaries directly onto the host OS.

All operations execute inside an isolated, lightweight container image via **WSL Docker** in one-off, non-persistent mode (`--rm`).

The container build definition is stored as a skill resource at `assets/docker/Dockerfile`.

---

## 1. Quick Reference: Analytical Binaries

| Binary | Underlying Algorithm / Purpose | Typical Use Case |
|---|---|---|
| `tred` | Transitive Reduction | Prune redundant transitive edges from DAGs while preserving reachability |
| `acyclic` | Cycle Detection / Feedback Arc Set | Detect cycles and compute minimal edge reversals to enforce a DAG |
| `sccmap` | Tarjan's Strongly Connected Components | Decompose cyclic directed graphs into isolated loops/SCC clusters |
| `ccomps` | Connected Components (DFS/BFS) | Count, index, or isolate disconnected subgraphs |
| `bcomps` | Biconnected Components (Hopcroft-Tarjan) | Find cut vertices (articulation points) and bridge edges |
| `dijkstra` | Dijkstra's Single-Source Shortest Path | Compute shortest paths on weighted/unweighted networks |
| `gvpr` | Graph Pattern Scanner & Evaluator | Script custom graph traversals, degree queries, and node/edge extractions |
| `gc` | Graph Count Statistics | Count total nodes, edges, connected components, and directed flags |
| `nop` | DOT Canonical Formatter & Linter | Validate DOT syntax and normalize structure without modifying topology |
| `unflatten` | Aspect Ratio Optimization | Adjust leaf edge lengths to improve wide/tall layout aspect ratios |

---

## 2. WSL Docker Execution Modes

The container image `graphviz-graph-analysis` must be built once (see [Building the Container Image](#building-the-container-image)). All executions must be run in **one-off non-persistent mode** using `--rm`.

### Pattern A: Workspace Mount (File-in, File-out)
Mounts the current working directory into `/workspace` inside the container.

- **PowerShell (Windows)**:
  ```powershell
  wsl docker run --rm -v "$(wsl wslpath -a .):/workspace" -w /workspace graphviz-graph-analysis <tool> [args]
  ```
- **WSL / Bash**:
  ```bash
  wsl docker run --rm -v "$(pwd):/workspace" -w /workspace graphviz-graph-analysis <tool> [args]
  ```

### Pattern B: Stdin / Stdout Streaming (No Volume Mount Needed)
Streams DOT definitions via standard input (`-i`) and captures stdout. Fast, cleanly isolated, and avoids path translations.

- **PowerShell (Windows)**:
  ```powershell
  Get-Content ./input.dot | wsl docker run --rm -i graphviz-graph-analysis <tool> [args] > ./output.dot
  ```
- **WSL / Bash**:
  ```bash
  Get-Content ./input.dot | wsl docker run --rm -i graphviz-graph-analysis <tool> [args] > output.dot
  ```

### Pattern C: Composite Shell Pipelines (`bash -c`)
Runs multi-stage pipelines (e.g. `ccomps | tred | gvpr | dot`) entirely inside the container before writing the final output back to the workspace.

- **PowerShell (Windows)**:
  ```powershell
  wsl docker run --rm -v "$(wsl wslpath -a .):/workspace" -w /workspace graphviz-graph-analysis bash -c "<pipeline commands>"
  ```

---

## 3. Topological Analysis & Simplification

### Transitive Reduction (`tred`)

Eliminates redundant bypass edges. If $A \to B \to C$ and $A \to C$ exist, $A \to C$ is stripped:

```powershell
# PowerShell: Stream through tred
Get-Content architecture.dot | wsl docker run --rm -i graphviz-graph-analysis tred > reduced.dot

# Render directly to SVG in one step
Get-Content architecture.dot | wsl docker run --rm -i graphviz-graph-analysis bash -c "tred | dot -Tsvg" > reduced.svg
```

### Cycle Detection & Breaking (`acyclic`)

Determines whether a directed graph contains cycles and outputs a topological DAG:

```powershell
# Check if graph is acyclic (-v prints cycle detection diagnostics to stderr)
wsl docker run --rm -v "$(wsl wslpath -a .):/workspace" -w /workspace graphviz-graph-analysis acyclic -v -n input.dot

# Reverse minimal edges to convert a cyclic graph into a DAG
wsl docker run --rm -v "$(wsl wslpath -a .):/workspace" -w /workspace graphviz-graph-analysis acyclic input.dot > dag.dot
```

---

## 4. Component Decomposition & Loop Isolation

### Strongly Connected Components (`sccmap`)

Finds circular dependencies and loops. If nodes mutually reach each other, they belong to the same SCC:

```powershell
# Print diagnostic summary: components, node counts, and cycle counts
wsl docker run --rm -v "$(wsl wslpath -a .):/workspace" -w /workspace graphviz-graph-analysis sccmap -v -s dependencies.dot

# Extract non-trivial SCCs (components with >1 node, representing actual loops)
wsl docker run --rm -v "$(wsl wslpath -a .):/workspace" -w /workspace graphviz-graph-analysis sccmap -S dependencies.dot > loops_only.dot

# Collapse every SCC into a single composite node
wsl docker run --rm -v "$(wsl wslpath -a .):/workspace" -w /workspace graphviz-graph-analysis sccmap -m dependencies.dot > collapsed_dag.dot
```

### Disconnected Components (`ccomps`)

Extracts or enumerates completely isolated subgraphs:

```powershell
# Print total count of disconnected clusters
wsl docker run --rm -v "$(wsl wslpath -a .):/workspace" -w /workspace graphviz-graph-analysis ccomps -v -s network.dot

# Extract only the largest connected component (giant component)
wsl docker run --rm -v "$(wsl wslpath -a .):/workspace" -w /workspace graphviz-graph-analysis ccomps -X network.dot > largest_cluster.dot

# Split a multi-cluster graph into numbered separate files (e.g. cluster_0.dot, cluster_1.dot)
wsl docker run --rm -v "$(wsl wslpath -a .):/workspace" -w /workspace graphviz-graph-analysis ccomps -x -o cluster network.dot
```

### Articulation Points & Single Points of Failure (`bcomps`)

Identifies cut vertices whose removal increases the number of connected components:

```powershell
# Decompose into biconnected blocks and print articulation points to stderr
wsl docker run --rm -v "$(wsl wslpath -a .):/workspace" -w /workspace graphviz-graph-analysis bcomps -v network.dot > blocks.dot
```

---

## 5. Path Finding (`dijkstra`)

Computes shortest paths from a source node using distance attributes (`dist` or edge weights):

```powershell
# Compute shortest path from source node 'NodeA' to destination
# -d enables directed mode, -p annotates predecessor pointers and distances
wsl docker run --rm -v "$(wsl wslpath -a .):/workspace" -w /workspace graphviz-graph-analysis dijkstra -d -p NodeA network.dot > annotated_paths.dot

# Query the path or target distance using gvpr
wsl docker run --rm -v "$(wsl wslpath -a .):/workspace" -w /workspace graphviz-graph-analysis bash -c 'dijkstra -d -p NodeA network.dot | gvpr -c '\''N[$.name == "NodeZ"]{print("Distance: ", $.dist)}'\'''
```

---

## 6. Subgraph Extraction with `gvpr`

`gvpr` (Graph Pattern Recognizer) functions like `awk` for graphs, executing C-like predicate actions over nodes (`N`) and edges (`E`).

### Extract Neighborhood / K-Hop Reachability

Extract a root node and all immediate downstream nodes (1-hop fan-out):

```powershell
wsl docker run --rm -v "$(wsl wslpath -a .):/workspace" -w /workspace graphviz-graph-analysis gvpr -c '
  BEG_G {
    $tvtype = "TV_fwd";
  }
  N[$.name == "TargetNode"] {
    $tvroot = $;
  }
' graph.dot > downstream_subgraph.dot
```

### Prune by Degree / Hotspot Isolation

Extract hub nodes where degree exceeds a threshold:

```powershell
# Keep only nodes with more than 5 outgoing edges (high fan-out)
wsl docker run --rm -v "$(wsl wslpath -a .):/workspace" -w /workspace graphviz-graph-analysis gvpr -c 'N[$.outdegree > 5]' graph.dot > high_fanout.dot

# Keep only nodes with more than 10 total connections
wsl docker run --rm -v "$(wsl wslpath -a .):/workspace" -w /workspace graphviz-graph-analysis gvpr -c 'N[$.degree > 10]' graph.dot > hubs.dot
```

### Filter by Attribute

Extract all nodes matching a specific textual label or category:

```powershell
# Extract only nodes marked as critical or microservices
wsl docker run --rm -v "$(wsl wslpath -a .):/workspace" -w /workspace graphviz-graph-analysis gvpr -c 'N[$.type == "microservice"]' architecture.dot > services_only.dot

# Filter edges exceeding a latency threshold
wsl docker run --rm -v "$(wsl wslpath -a .):/workspace" -w /workspace graphviz-graph-analysis gvpr -c 'E[$.latency > 100]' network.dot > high_latency_edges.dot
```

### Upstream Dependency Trace (Reverse Reachability)

Extract everything that leads into a critical failure point:

```powershell
wsl docker run --rm -v "$(wsl wslpath -a .):/workspace" -w /workspace graphviz-graph-analysis gvpr -c '
  BEG_G {
    $tvtype = "TV_rev";
  }
  N[$.name == "DatabaseCluster"] {
    $tvroot = $;
  }
' system_map.dot > upstream_dependencies.dot
```

---

## 7. Composition Pipelines

Chain multiple analytical tools using UNIX pipes inside a single one-off container execution:

```powershell
# Pipeline:
# 1. Isolate the largest connected component
# 2. Prune redundant transitive bypass edges
# 3. Filter out low-degree leaves
# 4. Render clean SVG
wsl docker run --rm -v "$(wsl wslpath -a .):/workspace" -w /workspace graphviz-graph-analysis bash -c "ccomps -X raw_network.dot | tred | gvpr -c 'N[$.degree > 1]' | dot -Tsvg -o optimized_core.svg"
```

---

## 8. Building the Container Image

If the container image `graphviz-graph-analysis` is not already present on the local machine:

```powershell
wsl docker build -t graphviz-graph-analysis assets/docker
```

The build uses Alpine Linux and completes in ~10 seconds (~57 MB total image footprint).

# CRAP Complexity Risk Scores and `Stryker .NET` Mutation Gates

Provenance: Original `.NET 8/9/10` guidance pairing OpenCover CRAP scoring with `Stryker .NET` mutation testing.

## 1. The Canonical Savoia CRAP Formula

CRAP (Change Risk Anti-Patterns) combines **cyclomatic complexity (`C`)** with **branch/line coverage (`cov` in `0.0..1.0`)** to pinpoint risky untested methods instead of chasing vanity overall percentages:

```text
CRAP(m) = C^2 * (1 - cov)^3 + C
```

| `C` | `cov` | `CRAP` Score | Interpretation |
| ---: | ---: | ---: | --- |
| 1 | `0%` | `2.0` | Trivial getter; low risk even uncovered |
| 5 | `100%` | `5.0` | Complex but fully covered |
| 10 | `50%` | `22.5` | Moderate risk; add branch tests |
| 10 | `0%` | `110.0` | Critical hotspot; refactor or test immediately |
| 20 | `30%` | `157.2` | Very high defect risk |

Target: keep production methods below **`CRAP <= 30`** (ideally `< 15` in billing/auth/security modules).

*(Note: some tools display simplified variants; rely on the canonical formula or your reporting tool's documented definition consistently when comparing snapshots.)*

## 2. Collecting OpenCover + Cyclomatic Complexity (`coverage.runsettings`)

`OpenCover` XML includes cyclomatic complexity per method, which `ReportGenerator` turns into Risk Hotspots HTML/JSON reports.

```xml
<?xml version="1.0" encoding="utf-8" ?>
<RunSettings>
  <DataCollectionRunSettings>
    <DataCollectors>
      <DataCollector friendlyName="XPlat code coverage">
        <Configuration>
          <Format>opencover,cobertura</Format>
          <Exclude>[*.Tests]*,[*.Benchmarks]*</Exclude>
          <ExcludeByFile>**/obj/**/*,**/*.g.cs,**/Migrations/**/*</ExcludeByFile>
          <IncludeTestAssembly>false</IncludeTestAssembly>
        </Configuration>
      </DataCollector>
    </DataCollectors>
  </DataCollectionRunSettings>
</RunSettings>
```

## 3. `Stryker .NET` Mutation Ratchet (`stryker-config.json`)

Coverage proves code ran; mutation testing proves your assertions actually catch injected bugs (`+` -> `-`, `<` -> `<=`, removing statements).

```json
{
  "stryker-config": {
    "solution": "MyApp.sln",
    "mutate": ["src/MyApp.Domain/**/*.cs", "!**/obj/**"],
    "thresholds": {
      "high": 85,
      "low": 70,
      "break": 65
    }
  }
}
```

Run mutation checks incrementally on PRs (`--since:main`) for fast feedback and nightly across full domain assemblies.

## Checklist

- [+] Exclude `**/*.g.cs` and migrations from coverage/CRAP calculations.
- [+] Prioritize tests for high-CRAP (`>30`) methods before chasing getters/DTOs.
- [+] Ratchet `Stryker .NET` `break` thresholds upward as domain tests mature.
- [-] Never treat `90%` line coverage with zero assertions as equivalent to verified behavior.

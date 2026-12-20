# 09. Semgrep Custom YAML SAST Rules for C# (.NET 8--10)

## Contents

- [1. Overview & Local Invocation](#1-overview--local-invocation)
- [2. Security Rules: SQLi, Deserialization, JWT, TLS & PII](#2-security-rules-sqli-deserialization-jwt-tls--pii)
- [3. Reliability Rules: Async Deadlocks & Disposal](#3-reliability-rules-async-deadlocks--disposal)
- [4. Pattern Operators Reference](#4-pattern-operators-reference)
- [5. CI/CD Integration & Rule Testing](#5-cicd-integration--rule-testing)
- [6. Semgrep vs. Roslyn Analyzers](#6-semgrep-vs-roslyn-analyzers)

## 1. Overview & Local Invocation

Semgrep is an AST-aware static analysis scanner (`LGPL-2.1` CLI) that matches
C# source patterns without compiling the project or requiring the .NET SDK. Use
it alongside Roslyn analyzers and banned-API lists for defense in depth.

```powershell
# Isolated install via uv (preferred) or run via container image
uv tool install semgrep

# Community C# ruleset
semgrep scan --config=p/csharp --lang=csharp .

# Repository custom rules
semgrep scan --config=./rules/ .
```

## 2. Security Rules: SQLi, Deserialization, JWT, TLS & PII

```yaml
rules:
  - id: csharp-sql-injection-string-concat
    patterns:
      - pattern: |
          $CMD.CommandText = $PREFIX + $INPUT + $SUFFIX;
      - pattern-not: |
          $CMD.CommandText = $PREFIX + $CONST + $SUFFIX;
        metavariable-type:
          metavariable: $CONST
          type: string
    message: >
      SQL query constructed by string concatenation using '$INPUT'.
      Use parameterized queries instead.
    severity: ERROR
    languages: [csharp]
    metadata:
      cwe: "CWE-89: SQL Injection"
      owasp: "A03:2021 - Injection"

  - id: csharp-binaryformatter-deserialization
    pattern: new BinaryFormatter().Deserialize($STREAM)
    message: >
      BinaryFormatter is unsafe (RCE) and obsolete/removed on modern .NET.
      Migrate to System.Text.Json or MessagePack.
    severity: ERROR
    languages: [csharp]
    metadata:
      cwe: "CWE-502: Deserialization of Untrusted Data"

  - id: csharp-newtonsoft-deserialize-unrestricted
    pattern: JsonConvert.DeserializeObject<$TYPE>($INPUT)
    message: >
      Ensure TypeNameHandling is None or migrate to System.Text.Json to avoid
      polymorphic deserialization gadgets.
    severity: WARNING
    languages: [csharp]
    metadata:
      cwe: "CWE-502: Deserialization of Untrusted Data"

  - id: csharp-jwt-validation-disabled
    pattern-either:
      - pattern: $OPTS.RequireHttpsMetadata = false;
      - pattern: $TVP.ValidateAudience = false;
      - pattern: $TVP.ValidateIssuer = false;
    message: >
      Critical JWT/OIDC validation flag disabled. Keep HTTPS metadata, issuer,
      and audience checks enabled outside isolated local tests.
    severity: ERROR
    languages: [csharp]
    metadata:
      cwe: "CWE-347: Improper Verification of Cryptographic Signature"

  - id: csharp-tls-validation-bypass
    pattern-either:
      - pattern: $OPTS.RevocationMode = X509RevocationMode.NoCheck;
      - pattern: $HTTPS.AllowAnyClientCertificate();
      - pattern: $H.ServerCertificateCustomValidationCallback = ... => true;
    message: >
      TLS certificate or revocation validation bypassed. Use online revocation
      and install private CAs in the OS/container trust store.
    severity: ERROR
    languages: [csharp]
    metadata:
      cwe: "CWE-295: Improper Certificate Validation"

  - id: csharp-identitymodel-showpii
    patterns:
      - pattern: IdentityModelEventSource.ShowPII = true;
      - pattern-not-inside: |
          if ($ENV.IsDevelopment()) { ... }
    message: >
      IdentityModelEventSource.ShowPII leaks tokens and claims into logs.
      Restrict strictly inside IsDevelopment().
    severity: ERROR
    languages: [csharp]
    metadata:
      cwe: "CWE-532: Insertion of Sensitive Information into Log File"
```

## 3. Reliability Rules: Async Deadlocks & Disposal

```yaml
rules:
  - id: csharp-async-void-method
    pattern: |
      async void $METHOD(...)
      {
        ...
      }
    pattern-not: |
      async void $METHOD(object $SENDER, $EVENTARGS_TYPE $E)
      {
        ...
      }
    message: Async void outside event handlers crashes processes on exception; return Task.
    severity: WARNING
    languages: [csharp]
    fix: |
      async Task $METHOD(...)
      {
        ...
      }

  - id: csharp-task-result-blocking-in-async
    patterns:
      - pattern-either:
          - pattern: $TASK.Result
          - pattern: $TASK.GetAwaiter().GetResult()
      - pattern-inside: |
          async $RET $METHOD(...)
          {
            ...
          }
    message: Blocking inside async method risks thread-pool starvation or deadlocks; await $TASK.
    severity: ERROR
    languages: [csharp]

  - id: csharp-httpclient-in-using
    pattern: using var $CLIENT = new HttpClient();
    message: Disposing HttpClient per request causes socket exhaustion; use IHttpClientFactory.
    severity: WARNING
    languages: [csharp]
    metadata:
      cwe: "CWE-404: Improper Resource Shutdown or Release"

  - id: csharp-undisposed-stream
    patterns:
      - pattern: $STREAM = new $STREAM_TYPE(...);
      - metavariable-regex:
          metavariable: $STREAM_TYPE
          regex: "(FileStream|MemoryStream|StreamReader|StreamWriter|NetworkStream)"
      - pattern-not-inside: |
          using ... { ... }
      - pattern-not-inside: |
          using var $STREAM = ...;
    message: Stream '$STREAM' should be wrapped in a using declaration or statement.
    severity: WARNING
    languages: [csharp]
```

## 4. Pattern Operators Reference

| Operator | Purpose | Example |
| --- | --- | --- |
| `pattern` | Exact AST pattern match | `Console.WriteLine($MSG)` |
| `pattern-not` | Exclude safe shapes | Exclude constant string concat |
| `pattern-inside` | Require enclosing context | Inside `async` method or `if (IsDevelopment())` |
| `pattern-not-inside` | Exclude enclosing context | Outside `using` block |
| `pattern-either` | Logical OR across patterns | `$TASK.Result` or `.GetAwaiter().GetResult()` |
| `patterns` | Logical AND across clauses | Combine match + exclusions |
| `metavariable-regex` | Regex filter on captured name | `(FileStream\|NetworkStream)` |
| `metavariable-type` | Type filter (limited in C#) | Require `string` type |
| `focus-metavariable` | Highlight exact token range | Pin finding to unsafe argument |
| `fix` | Template autofix suggestion | `async void` -> `async Task` |

## 5. CI/CD Integration & Rule Testing

Store custom rules under `rules/` at repo root and test every rule with at
least one positive (`// ruleid: <id>`) and one negative (`// ok: <id>`) fixture
via `semgrep --test ./rules/`.

```yaml
name: Semgrep
on: [push, pull_request]
jobs:
  semgrep:
    runs-on: ubuntu-latest
    container:
      image: semgrep/semgrep
    steps:
      - uses: actions/checkout@v4
      - name: Run Semgrep
        run: |
          semgrep scan \
            --config=p/csharp \
            --config=./rules/ \
            --error \
            --json --output=semgrep-results.json \
            .
      - uses: actions/upload-artifact@v4
        if: always()
        with:
          name: semgrep-results
          path: semgrep-results.json
```

## 6. Semgrep vs. Roslyn Analyzers

| Aspect | Semgrep | Roslyn Analyzers |
| --- | --- | --- |
| Compilation required | No (AST pattern-based) | Yes (full semantic model) |
| Cross-file / type info | Limited | Full compilation scope |
| Rule authoring speed | Minutes (YAML) | Hours (C#) |
| IDE feedback | Editor plugin | Visual Studio, Rider, VS Code |
| CI speed | Fast (no build) | Tied to `dotnet build` |
| Best role | Security patterns + cross-language gates | Type-aware correctness & banned symbols |

Combine both: start with `p/csharp`, tag custom rules with `metadata.cwe` and
`metadata.owasp`, set `severity: ERROR` only on blocking security invariants,
and enforce `--error` in CI.

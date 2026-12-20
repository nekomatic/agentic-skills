# GitHub Secrets Configuration

List of GitHub Secrets required to publish to Maven Central and how to obtain them.

> **NOTE**: Registering the 5 Secrets (`gh secret set`) is automated by `scripts/setup-secrets.sh`.
> Normally you only need to run the script; use this document as a manual fallback and background reference when the script cannot run.
> Issuing a Sonatype Central Portal User Token (below) is the only step that remains manual even when using the script.

## Required Secrets

| Secret Name | Description | How to Obtain |
|---|---|---|
| `MAVEN_CENTRAL_USERNAME` | Sonatype Central Portal User Token (username part) | Generate in Central Portal |
| `MAVEN_CENTRAL_PASSWORD` | Sonatype Central Portal User Token (password part) | Generate in Central Portal |
| `SIGNING_KEY_ID` | Short GPG key ID | Last 8 hex characters of fingerprint |
| `SIGNING_PASSWORD` | GPG key passphrase | Set during key generation |
| `GPG_KEY_CONTENTS` | ASCII-armored GPG private key | `gpg --armor --export-secret-keys <KEY_ID>` |

## Sonatype Central Portal Setup

### 1. Create an Account

Go to https://central.sonatype.com/ and sign in with your GitHub account.

### 2. Register a Namespace

1. Central Portal -> Namespaces -> Add Namespace
2. Enter the namespace corresponding to your Group ID (e.g., `com.example`)
3. Verify via GitHub: create the repository with the requested name to prove ownership
4. Once verification completes, the namespace status becomes Verified

### 3. Generate a User Token

1. Central Portal -> top-right avatar icon -> View Account
2. Click Generate User Token
3. Copy the displayed `Username` and `Password`:
 - **Username** -> `MAVEN_CENTRAL_USERNAME`
 - **Password** -> `MAVEN_CENTRAL_PASSWORD`

The token is shown only once, so copy it immediately.

### 4. Register in GitHub Secrets

1. GitHub repository -> Settings -> Secrets and variables -> Actions
2. Click "New repository secret" and register these 5 secrets:
 - `MAVEN_CENTRAL_USERNAME`
 - `MAVEN_CENTRAL_PASSWORD`
 - `SIGNING_KEY_ID`
 - `SIGNING_PASSWORD`
 - `GPG_KEY_CONTENTS`

## Environment Variable Mapping

Inside the GitHub Actions workflow, Secrets are mapped to the following Gradle property environment variables:

```yaml
env:
  ORG_GRADLE_PROJECT_mavenCentralUsername: ${{ secrets.MAVEN_CENTRAL_USERNAME }}
  ORG_GRADLE_PROJECT_mavenCentralPassword: ${{ secrets.MAVEN_CENTRAL_PASSWORD }}
  ORG_GRADLE_PROJECT_signingInMemoryKeyId: ${{ secrets.SIGNING_KEY_ID }}
  ORG_GRADLE_PROJECT_signingInMemoryKeyPassword: ${{ secrets.SIGNING_PASSWORD }}
  ORG_GRADLE_PROJECT_signingInMemoryKey: ${{ secrets.GPG_KEY_CONTENTS }}
```

The Vanniktech Maven Publish plugin automatically reads `ORG_GRADLE_PROJECT_signingInMemoryKey*` environment variables for in-memory signing.

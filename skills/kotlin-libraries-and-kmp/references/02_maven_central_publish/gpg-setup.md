# GPG Key Setup

Steps to generate and export a GPG key for signing artifacts published to Maven Central.

> **NOTE**: This procedure is automated by `scripts/setup-secrets.sh`. Normally you only need to run the script.
> Use this document as a manual fallback and background reference when the script cannot run (for example, when `gpg` or `gh` is unavailable).

## 1. Generate a GPG Key

```bash
gpg --full-generate-key
```

Recommended choices:
- **Key type**: RSA and RSA (default)
- **Key size**: 3072 bits or higher
- **Expiration**: your choice (`0` = does not expire)
- **Real name**: public developer name
- **Email address**: public email address
- **Passphrase**: set a strong passphrase -> use as `SIGNING_PASSWORD`

## 2. Check Key Details

```bash
gpg --list-keys --keyid-format long
```

Example output:
```
pub   rsa3072/3A318B3456DE4680 2026-03-26 [SC]
      B60C75AAF77204CDC5BE8FBC3A318B3456DE4680
uid                 [ultimate] Name (project) <email@example.com>
```

- **Key ID (short)**: last 8 hex characters of the fingerprint -> `56DE4680` -> `SIGNING_KEY_ID`
- **Fingerprint**: `B60C75AAF77204CDC5BE8FBC3A318B3456DE4680`

## 3. Upload the Public Key to a Keyserver

Maven Central requires the public key to be available on a keyserver to verify artifact signatures.

```bash
gpg --keyserver.ubuntu.com --send-keys <FINGERPRINT>
```

Uploading to multiple keyservers improves reliability:

```bash
gpg --keyserver keys.openpgp.org --send-keys <FINGERPRINT>
gpg --keyserver pgp.mit.edu --send-keys <FINGERPRINT>
```

## 4. Export the Private Key

Export the private key in ASCII-armored format for in-memory signing in GitHub Actions:

```bash
gpg --armor --export-secret-keys <KEY_ID>
```

Register the entire output (from `-----BEGIN PGP PRIVATE KEY BLOCK-----` through `-----END PGP PRIVATE KEY BLOCK-----`) as the `GPG_KEY_CONTENTS` GitHub Secret.

## Summary

| Item | How to Obtain | GitHub Secret Name |
|---|---|---|
| GPG Key ID | Last 8 hex characters of fingerprint | `SIGNING_KEY_ID` |
| Passphrase | Set during key generation | `SIGNING_PASSWORD` |
| Private key (ASCII armor) | `gpg --armor --export-secret-keys` | `GPG_KEY_CONTENTS` |

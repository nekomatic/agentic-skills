# Spring Security OAuth2, OIDC, BFF Sessions, and CSRF

## OAuth2, OIDC, and Method Security

## Spring Security: OAuth2, OIDC, Method Security & CSRF

Source basis: (`spring-projects/spring-security @ e2fe949`, `Apache-2.0`).

### OAuth2 Resource Server (JWT vs Opaque)

- `OAuth2ResourceServerConfigurer` wires `BearerTokenAuthenticationFilter` to extract and authenticate bearer tokens automatically.
- Configure explicit issuer and audience validation when using `JwtDecoder` (supplied via `jwkSetUri`, custom bean, or `JwtConfigurer#decoder`).
- Customize `JwtAuthenticationConverter` to map JWT claims/scopes into Spring `GrantedAuthority` instances without ad-hoc manual parsing.
- Enforce stateless session management (`SessionCreationPolicy.STATELESS`) on pure bearer-token APIs so no HTTP session is created or consulted.
- For opaque tokens requiring immediate revocation visibility, wire an introspection endpoint with client credentials and an `OpaqueTokenAuthenticationConverter`.

### OAuth2 / OIDC Login (BFF Pattern)

- `OAuth2LoginConfigurer` implements the OAuth 2.0 Authorization Code Grant flow for OAuth 2.0 and OpenID Connect 1.0 providers.
- Populates `OAuth2AuthorizationRequestRedirectFilter`, `OAuth2LoginAuthenticationFilter`, `ClientRegistrationRepository`, and `OidcSessionRegistry`.
- Keep access and refresh tokens strictly server-side behind a hardened `HttpOnly`, `Secure`, `SameSite` session cookie rather than storing tokens in browser `localStorage` or `sessionStorage`.

### Method-Level Authorization (`@EnableMethodSecurity`)

- Enable `@EnableMethodSecurity` for defense-in-depth service-layer checks (`securedEnabled`, `jsr250Enabled`, `proxyTargetClass`, `AdviceMode`).
- Since Spring Security 6.3, set explicit `offset` on `@EnableMethodSecurity` when multiple advices (such as `@Transactional` and `@PreAuthorize`) execute on the same joinpoint so interceptor precedence is deterministic.
- **Anti-pattern**: Calling a `@PreAuthorize`-annotated method via `this.helper` inside the same Spring bean bypasses AOP proxy interception completely. Extract secured operations to a collaborator bean.

### CSRF Protection Defaults

- `CsrfConfigurer` installs `CsrfFilter` with `HttpSessionCsrfTokenRepository` and `DEFAULT_CSRF_MATCHER` by default.
- Never disable CSRF globally on applications that authenticate any route using cookies.
- **Conditional exemption**: Disable CSRF strictly on isolated filter chains that accept **only** `Authorization: Bearer` headers and never read session or auth cookies.

### Checklist

- [ ] Issuer, audience, and clock skew validated on `JwtDecoder`.
- [ ] Pure API filter chain is stateless; browser BFF chain keeps tokens server-side with CSRF enabled.
- [ ] Zero self-invoked `@PreAuthorize` calls inside the same bean; `offset` verified alongside `@Transactional`.

## Spring Security Details

## Spring Security: OAuth2 JWT, BFF OIDC & Method Security

Distilled from cross-source engineering best practices and official documentation.

### OAuth2 Resource Server & `@EnableMethodSecurity`

- Wire JWT/opaque validation via `OAuth2ResourceServerConfigurer` (`BearerTokenAuthenticationFilter`) with explicit **issuer and audience** checks and stateless sessions.
- Never write ad-hoc manual JWT parsing (misses clock-skew, key rotation, and exception translation).
- With `@EnableMethodSecurity`, set explicit advice **`offset`** (Spring Security 6.3+) so authorization orders predictably relative to `@Transactional`.
- **Self-invocation trap**: calling a `@PreAuthorize` method via `this.helper` inside the same bean bypasses Spring's AOP proxy! Extract secured methods into a separate bean.

### BFF Authorization Code & CSRF Rules

- Prefer `OAuth2LoginConfigurer` (Authorization Code Grant + `OidcSessionRegistry`) to keep access/refresh tokens **server-side** instead of browser `localStorage`.
- **CSRF**: preserve default `CsrfFilter` on every cookie-authenticated endpoint. Disable CSRF **only** on pure stateless `Authorization: Bearer` APIs that never read auth cookies.

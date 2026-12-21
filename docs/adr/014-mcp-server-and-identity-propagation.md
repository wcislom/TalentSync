# ADR 014: MCP server and identity propagation

## Status

Accepted

## Context

A recruiter wants to submit, qualify and check candidates through an AI agent (an MCP client). The agent must act
as the recruiter: the systems behind it must see the recruiter, not "the agent".

## Decision

- **An MCP server, `src/Mcp/TalentSync.Mcp`, as a new driving adapter next to Ingress.** It holds no business
  logic and reuses the pipeline. Submit goes to Teamtailor, never straight to the CRM (ADR 008).
- **Stateless Streamable HTTP**, MCP spec 2026-07-28. The server keeps no session between requests, so any replica
  can handle any request.
- **Keycloak (≥ 26.2) as the local authorization server.** The realm export lives in `deploy/infra/keycloak/`.
  The MCP server is an OAuth 2.1 resource server and accepts only tokens with `aud` = its canonical URI.
- **Scopes:** `candidates.read`, `candidates.write` (write does not imply read), and `profiles.read` downstream.
- **Downstream auth depends on the target:**
  - Teamtailor is an external SaaS outside our identity domain. It gets no user token; the MCP server records the
    user in its audit log.
  - The Matching Platform trusts our IdP. It gets a token from RFC 8693 token exchange: same `sub`,
    `aud = matching-platform`. The incoming token is never forwarded.
- **Simplification:** submit and qualify use FakeTeamtailor's simulator-only `/recruiter` routes, like the Admin app's
  Scenarios page (ADR 012). A real integration would use Teamtailor's write API through `Infrastructure.Teamtailor`.

## Consequences

- FakeMatchingPlatform gets a JWT-protected read endpoint. The open `GET /profiles/{candidateId}` stays for tests
  and the Admin app: an asymmetry accepted because it is a simulator.
- Every status call makes one exchange request to Keycloak. There is no cache of exchanged tokens in the MVP.
- Out of scope: Helm/kind deployment of the MCP server, Testcontainers E2E with Keycloak, OTel spans across the
  exchange, RFC 9207 `iss`, Dynamic Client Registration / Client ID Metadata Documents, securing the Teamtailor
  simulator, Entra ID.

## Alternatives considered

- **Token passthrough** (forward the agent's token). Rejected: forbidden by the MCP spec. It makes the MCP server a
  confused deputy, and downstream would accept tokens meant for someone else.
- **Client credentials to the Matching Platform.** Rejected: the call would carry the MCP server's identity, so the
  recruiter would be lost.
- **Entra ID On-Behalf-Of.** The same idea on Azure. Not used locally; it is the path for an Azure deployment.
- **A separate TalentSync API behind the MCP server.** Rejected: one more deployable with no logic of its own.

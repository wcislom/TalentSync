# Running locally

Requires .NET 10 SDK and Docker.

Tests need nothing else: the integration tests start SQL Server, Azurite and the Event Hubs emulator with
Testcontainers and run the hosts and simulators in process.

```bash
dotnet test
```

For a manual run, set the SQL password once in `deploy/infra/.env` (copy `deploy/infra/.env.example`) and give the three hosts
the connection string in user secrets:

```bash
for p in Ingress/TalentSync.Ingress.Api Sync/TalentSync.Sync.Worker Matching/TalentSync.Matching.Worker; do
  dotnet user-secrets set "ConnectionStrings:Sql" \
    "Server=localhost,1433;Database=TalentSync;User Id=sa;Password=<SQL_SA_PASSWORD>;TrustServerCertificate=True" \
    --project src/$p
done
```

`Llm:Provider` is `Fake` by default, so the system runs without an LLM key. For Claude, keep the key in user secrets
and switch the provider (every real call is billed):

```bash
dotnet user-secrets set "Llm:Anthropic:ApiKey" "<key>" --project src/Matching/TalentSync.Matching.Worker
dotnet user-secrets set "Llm:Provider" "Anthropic" --project src/Matching/TalentSync.Matching.Worker
```

To click through the whole flow by hand (success, CRM outage, candidate without a CV, poison event), run
`deploy/local/run.sh` (Git Bash, Node 22.22.3+, 24.15+ or 26). It starts the containers, builds, applies the EF
migrations and starts the three hosts and the Admin app (on Windows each in its own Windows Terminal tab). Then open
the Scenarios page of the Admin app at [http://localhost:4200](http://localhost:4200) (ADR 012). Traces, metrics and
logs of the three hosts are in the Aspire Dashboard at [http://localhost:18888](http://localhost:18888) (ADR 010).

## Keycloak (authorization server for the MCP server)

Keycloak runs in docker compose at [http://localhost:8080](http://localhost:8080) and imports the realm `talentsync`
from `deploy/infra/keycloak/talentsync-realm.json` on start. Set `KEYCLOAK_ADMIN_PASSWORD` (admin console, user
`admin`) and `TALENTSYNC_MCP_CLIENT_SECRET` (any random string) in `deploy/infra/.env`. The realm is kept only in the
container, so after changing the export or the secret run
`docker compose -f deploy/infra/docker-compose.yml up -d --force-recreate keycloak`.

| User | Password (local demo only, never reuse) | Can get scopes |
|---|---|---|
| `recruiter-read` | `recruiter-read` | `candidates.read` |
| `recruiter-write` | `recruiter-write` | `candidates.read`, `candidates.write` |

A scope the user's role does not allow is dropped from the token without an error. Clients:

| Client | Type | Used for |
|---|---|---|
| `mcp-client` | public, authorization code + PKCE S256 only | the MCP client (MCP Inspector, redirect `http://localhost:6274/oauth/callback`) |
| `talentsync-mcp` | confidential, standard token exchange | the MCP server, exchanges token A for a Matching Platform token |
| `matching-platform` | no flows | only the audience of the exchanged token |

Every `mcp-client` token has `aud` = `["http://localhost:5068/mcp", "talentsync-mcp"]`: the canonical MCP server URI,
and the MCP server's own client id, which token exchange requires. Keycloak ignores the `resource` parameter (the
`resource-indicators` feature is experimental and off), so `aud` comes from an audience mapper.

To get a token as a user, start the MCP Inspector (`npx @modelcontextprotocol/inspector`), then in its OAuth settings
use client id `mcp-client` and scope `candidates.read candidates.write`, and log in as one of the users. Without the
Inspector, open this URL in a browser. Its `code_challenge` is the S256 challenge of the fixed verifier
`talentsync-local-demo-verifier-0123456789abcdef`. A fixed verifier is fine for a local demo only: PKCE needs a new
random one per login.

```text
http://localhost:8080/realms/talentsync/protocol/openid-connect/auth?response_type=code&client_id=mcp-client&redirect_uri=http://localhost:6274/oauth/callback&scope=candidates.read%20candidates.write&code_challenge_method=S256&code_challenge=e8iXwGHfFxh2l8LXmbEGZomLuLzerff56iosVIdYANY
```

Log in, copy `code` from the URL the browser is redirected to (nothing listens there unless the Inspector runs) and
redeem it within a minute:

```bash
curl -s http://localhost:8080/realms/talentsync/protocol/openid-connect/token \
  -d grant_type=authorization_code -d client_id=mcp-client -d redirect_uri=http://localhost:6274/oauth/callback \
  -d code=<code> -d code_verifier=talentsync-local-demo-verifier-0123456789abcdef
```

Exchange the access token (token A) for a Matching Platform token (token B, `aud` = `matching-platform`, same `sub`):

```bash
curl -s http://localhost:8080/realms/talentsync/protocol/openid-connect/token \
  -d grant_type=urn:ietf:params:oauth:grant-type:token-exchange \
  -d client_id=talentsync-mcp -d client_secret=<TALENTSYNC_MCP_CLIENT_SECRET> \
  -d subject_token=<token A> -d subject_token_type=urn:ietf:params:oauth:token-type:access_token \
  -d audience=matching-platform -d scope=profiles.read
```

## In a local Kubernetes cluster

Requires [kind](https://kind.sigs.k8s.io/), Helm and `kubectl`. Only the three hosts run in the cluster; SQL Server,
Event Hubs, Azurite, the simulators and the Aspire Dashboard stay in docker compose (ADR 011).

```bash
docker compose -f deploy/infra/docker-compose.yml up -d
kind create cluster --name talentsync --config deploy/kubernetes/kind/cluster.yaml
deploy/kubernetes/deploy.sh
```

`deploy.sh` creates the Secret from `deploy/infra/.env`, builds the images, loads them into kind and runs
`helm upgrade --install`, which applies the migrations before any host starts. Run it again after a code change.
Extra arguments go to Helm, e.g. `deploy/kubernetes/deploy.sh --set llm.provider=Anthropic` (needs
`ANTHROPIC_API_KEY` in `deploy/infra/.env`; every real call is billed).

Ingress.Api listens on host port 5065 in both modes, so stop the `dotnet run` hosts first. The Admin app (`npm start`
in `src/Admin/TalentSync.Admin.Web`) and the Aspire Dashboard work the same way. To clean up:

```bash
helm uninstall talentsync --kube-context kind-talentsync   # remove the hosts, keep the cluster
kind delete cluster --name talentsync                      # remove the cluster
```

## After a Docker restart

The Event Hubs emulator loses its events on restart, but the checkpoints in Azurite survive. A checkpoint then points
past the end of the new log, and the workers log `The supplied offset '…' is invalid` and read nothing from that
partition, in both modes. Reset both containers and restart the workers:

```bash
docker compose -f deploy/infra/docker-compose.yml up -d --force-recreate -V azurite eventhubs
kubectl --context kind-talentsync rollout restart deployment/sync-worker deployment/matching-worker   # in kind
```

With `dotnet run`, restart the two worker hosts instead. Events published before the reset are gone; run
the scenarios again (each run uses a new candidate id).

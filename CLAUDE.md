# TalentSync

Portfolio project: an event-driven integration that syncs candidate data from an ATS (Teamtailor) to a CRM
and to a consultant matching platform, with LLM enrichment of consultant profiles.
It is a simplified model of a real-world integration. Not production code, but it must behave correctly
under failure: duplicates, retries, crashes, outages.

- Business context, glossary, domain rules D1–D6: @docs/domain.md
- Containers, dependency rules, key flow, limitations: @docs/architecture.md

## Where things are

| Document | Kind | Loaded |
|---|---|---|
| `docs/domain.md` | Normative: business language and domain rules | Always (imported above) |
| `docs/architecture.md` | Dependency rules are normative; flows are descriptive | Always (imported above) |
| `docs/repository-layout.md` | Descriptive: every project and folder, what it holds, what it references | Open it before adding, moving or removing a project, folder or tool. Keep it true in the same change |
| `docs/acceptance-scenarios.md` | Normative: expected behaviour, one integration test per scenario | Open it before writing or changing tests or behaviour |
| `docs/adr/` | Normative: decisions and rationale. Index: `docs/adr/README.md` | Open the relevant ADR before changing what it decides. One-line summary of each: the table in `docs/adr/README.md` |
| `.claude/rules/invariants.md` | Normative | Always |
| Other `.claude/rules/*.md` | Rules for specific paths (`paths:` frontmatter) | When a matching file is read or written |
| `simulators/CLAUDE.md` | Rules for the fake external systems | When a file in `simulators/` is read or written |
| `.claude/settings.json`, `.claude/hooks/` | Enforced by the harness: permissions, and a hook that reports forbidden names and direct clock use after every edit | Always, as configuration, not as text |
| `README.md`, `docs/diagrams.md`, `docs/running-locally.md`, `docs/testing.md`, `tools/agent-flow/README.md` | For humans, descriptive: overview, mermaid diagrams, how to run and test, the agent flow and its setup | Not needed for work. Keep them true when the layout or a flow changes |

Path-scoped rules load only when a matching file is touched, so the first file created in a directory would be
written without them. **Before creating the first file in a project, read the rule files whose `paths:` cover it.**

## How to work in this repo

- **Small steps.** One concern per change. Stop after each step and summarise what changed and why.
- Run `dotnet build` and `dotnet test` before saying something works. Never claim success without running them.
- Do not add NuGet packages, new projects or project references without asking first. Say which and why.
  In an unattended agent-flow run nobody can answer, so the issue body naming them is the answer.
- Do not commit. I review and commit myself.
- Do not edit `docs/domain.md` rules, `docs/acceptance-scenarios.md` or ADRs without asking.
- Some of these rules are also enforced in `.claude/settings.json`. A denied command is a rule, not an obstacle:
  never look for a workaround, say what you wanted to run and why. A "Rule check failed" message from the hook
  means the code you just wrote breaks a rule: fix the code, never the hook.
- When a distributed-systems edge case is involved (duplicates, ordering, crash between two steps,
  timeout after the effect happened), name it explicitly in the explanation.
- If something is uncertain (SDK behaviour, emulator limitation, Teamtailor API detail), say so.
  Do not guess. Facts about Teamtailor live in `.claude/rules/teamtailor.md`.
- Never hide complexity behind a library without saying so.
- Comments say only what the code cannot: a non-obvious reason, a trade-off, a distributed-systems edge case.
  Never restate the code or standard .NET / EF behaviour (e.g. "fresh DbContext per batch",
  "locks are held until commit").
- Tunables (batch sizes, intervals, back-off limits) come from configuration, never constants in code.

## When docs and code disagree

Never resolve a mismatch silently. Say which document and which code disagree.

- **Normative** docs define intended behaviour: `.claude/rules/invariants.md`, `docs/adr/`, domain rules in
  `docs/domain.md`, `docs/acceptance-scenarios.md`, dependency rules in `docs/architecture.md`.
  Code that contradicts them is a bug. Do not change the doc to match the code.
- **Descriptive** docs describe what exists: repository layout, table columns, class and configuration names,
  skeleton pseudocode once it is implemented. If they differ from the code, the code is current.
  Update the doc in the same change.
- If unsure which kind applies, treat it as normative and ask.

## Acceptance scenarios

- Every scenario in `docs/acceptance-scenarios.md` has exactly one integration test named after its ID
  (details in `.claude/rules/testing.md`). Manual scenarios have none.
- Never change a scenario's Then to make a test pass. If you think the scenario is wrong, say so and stop.

## Naming

The repository is public. Use only neutral names:

| Use | Never use |
|---|---|
| broker, the business | real company names |
| Matching Platform, `MatchingPlatformClient` | names of real internal platforms |
| account manager | company-specific role names |
| CRM, `CrmClient` | vendor names for the CRM |

Teamtailor is a public third-party SaaS and keeps its name.

**Ports are named after the need, adapters after the provider.** `IRecruitmentSource` (port) is implemented by
`TeamtailorRecruitmentSource` (adapter). The word "Teamtailor" never appears in `*.Domain` or `*.Application`.
Inside `src/` it may appear only in `TalentSync.Infrastructure.Teamtailor`, in the three hosts (DI registration,
configuration, webhook route) and as the envelope `Source` value. `simulators/FakeTeamtailor` and test projects
are outside this rule.

## Tech stack

- .NET 10, C# 14. Primary constructors (their parameters are not readonly), keyed services,
  `TimeProvider` (never `DateTime.UtcNow` directly), `IExceptionHandler`.
- SQL Server 2025 via EF Core. One schema per container: `ingress`, `sync`, `matching`.
- `Azure.Messaging.EventHubs` directly: `EventProcessorClient` + Blob checkpoint store (Azurite).
  **No MassTransit or other messaging abstraction.**
- Resilience: `Microsoft.Extensions.Http.Resilience` (Polly v8). Who retries what and how failures are
  classified: `.claude/rules/resilience.md`.
  **Retries, back-off, timeouts and circuit breakers come from Polly, never hand-written loops or delay math.**
  HTTP clients use `Microsoft.Extensions.Http.Resilience`; other loops (handler loop, outbox relay) use a
  `Polly.Core` `ResiliencePipeline` built with our `TimeProvider`. One exception: the LLM provider SDK retries its
  own transient errors, inside our Polly timeout (ADR 007). Our code keeps only what Polly does not know:
  failure classification, parking, logging with event ids.
- LLM: `Microsoft.Extensions.AI` `IChatClient`. Claude through the official `Anthropic` SDK (`Llm:Provider = Anthropic`),
  `FakeChatClient` by default locally, in tests and in anomaly scenarios.
- Tests: xUnit v3 on Microsoft.Testing.Platform (opted in via `global.json`; VSTest syntax such as
  `--filter "FullyQualifiedName~..."` does not work). Integration tests run the hosts and simulators in process with
  Testcontainers infrastructure, see `.claude/rules/testing.md`.

## Configuration keys

Key names, owners and gotchas: `.claude/rules/configuration.md` (loads when `appsettings*.json`, `DependencyInjection.cs`,
`*Options.cs`, `deploy/` or the integration test fixture is touched).

## Current stage: MVP

In scope, minimal version of everything:
docker compose (Event Hubs emulator, Azurite, SQL Server), the three simulators, Ingress with outbox and relay,
Sync.Worker (inbox, ACL, CRM upsert, resilience, parking lot), Matching.Worker (Qualified rule, LLM enrichment
with stored results and fallback, profile upsert).
Observability (ADR 010): OpenTelemetry traces, metrics and logs, Aspire Dashboard locally.
Kubernetes deployment (ADR 011): one Helm chart for the hosts on a local kind cluster.
Admin app (ADR 012): Angular app with Parking lot and Scenarios pages, a read-only parking lot endpoint in each
worker, no authentication.

Matching.Worker ignores `candidate.*` events in the MVP (rule D6).

MCP server (ADR 014): OAuth 2.1 resource server with Keycloak, token exchange to FakeMatchingPlatform's protected read endpoint.

Out of scope until asked: the `azure` Helm values (AKS, workload identity, Key Vault), authentication (OIDC / JWT)
anywhere other than the MCP server and that endpoint,
reconciliation job, parking lot replay endpoint, archiving profiles on candidate delete,
architecture tests.

## Commands

- `docker compose -f deploy/infra/docker-compose.yml up -d`
- Everything for a manual run (containers, build, the three hosts and the Admin app in separate tabs): `deploy/local/run.sh`
- Reset local state (SQL data, checkpoints): `docker compose -f deploy/infra/docker-compose.yml down -v`
- Hosts in kind (ADR 011, needs docker compose up): `kind create cluster --name talentsync --config deploy/kubernetes/kind/cluster.yaml` once,
  then `deploy/kubernetes/deploy.sh` (extra arguments go to `helm upgrade`). Remove: `kind delete cluster --name talentsync`
- `dotnet build`
- `dotnet test` (exit code 8 = no tests ran, e.g. a project without tests yet or a filter that matched nothing)
- One scenario: `dotnet test --project tests/TalentSync.IntegrationTests --filter-method "*.S2_*"`
- Unit tests only: `dotnet test --project tests/TalentSync.Matching.Domain.Tests`
- Admin app (in `src/Admin/TalentSync.Admin.Web`, Node from `.nvmrc`): `npm ci` once, `npm start` (http://localhost:4200),
  `npm run build`. Its pid outlives a killed shell: stop `ng serve` by the process listening on 4200
- EF migration, example for Sync (`dotnet-ef` comes from the tool manifest `dotnet-tools.json`, run `dotnet tool restore` once):
  `dotnet ef migrations add <Name> --project src/Sync/TalentSync.Sync.Infrastructure --startup-project src/Sync/TalentSync.Sync.Worker --context SyncDbContext`
- Anthropic key (I set it myself): `dotnet user-secrets set "Llm:Anthropic:ApiKey" "<key>" --project src/Matching/TalentSync.Matching.Worker`,
  then `dotnet user-secrets set "Llm:Provider" "Anthropic" --project src/Matching/TalentSync.Matching.Worker`

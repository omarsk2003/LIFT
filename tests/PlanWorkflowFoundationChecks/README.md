# Plan workflow foundation checks

Run from the repository root:

```powershell
dotnet build tests/PlanWorkflowFoundationChecks/PlanWorkflowFoundationChecks.csproj -p:UseAppHost=false -o artifacts/phase2-checks
dotnet artifacts/phase2-checks/PlanWorkflowFoundationChecks.dll
dotnet artifacts/phase2-checks/PlanWorkflowFoundationChecks.dll --database
```

The database option requires permission to create/drop databases on a local or dedicated test SQL Server.
Default: `localhost` with Windows authentication. Optionally set `LIFT_WORKFLOW_TEST_CONNECTION` for the test server; its database name is always replaced with a fresh `LIFT_PlanWorkflowChecks_<guid>` name.
The fixture uses synthetic users, profiles, subscriptions and plans. It drops its own database in `finally` and never accesses the application's `LIFT` database.

Existing full EF model generation has legacy multiple-cascade paths in messaging. The disposable baseline replaces cascades with `NO ACTION`, then removes the empty workflow foundation, executes the actual expansion SQL twice, and tests the relational constraints and services. Production messaging relationships are not changed.

These checks verify application foundations without calling Ollama or connecting new controllers. See [Phase 2 notes](../../docs/plan-workflow/PHASE-2.md) for cutover and rollback boundaries.

Phase 3 integration checks now also exercise data preparation, the chat workflow confirmation entry, domain generation with a deterministic fake Ollama client, exact specialist notifications, duplicate confirmations, cancellation during generation, validation failure, and the guard against legacy publication of newly managed drafts. They do not call real Ollama or test the running browser UI. See [Phase 3 notes](../../docs/plan-workflow/PHASE-3.md).

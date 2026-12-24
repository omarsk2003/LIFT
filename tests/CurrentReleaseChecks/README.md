# Current local release checks

These tools deliberately target **local LIFT on https://localhost:7253**. They use six synthetic accounts under `releasecheck.20261221.*@workflow.test`, separate from existing users and demo accounts. Do not point them at another environment.

Set `LIFT_RELEASE_CHECK_PASSWORD` to a disposable password without printing it, then:

```powershell
dotnet build tests/CurrentReleaseChecks/CurrentReleaseChecks.csproj -p:UseAppHost=false -o artifacts/phase6-current-checks
dotnet artifacts/phase6-current-checks/CurrentReleaseChecks.dll --install
./tests/CurrentReleaseChecks/http-current.ps1
./tests/CurrentReleaseChecks/http-current.ps1 -VerifyExisting
./tests/CurrentReleaseChecks/calendar-current.ps1
./tests/CurrentReleaseChecks/timed-current.ps1
dotnet artifacts/phase6-current-checks/CurrentReleaseChecks.dll --retire
```

Installation is transactional and refuses to overwrite accounts. It reuses existing packages and active models; it does not change existing users, model settings, prices or payment settings. Test subscriptions last two days and have no billing provider ID. Synthetic specialist profiles must temporarily accept assignments to satisfy the existing database trigger.

HTTP checks use normal login, cookies, forms and anti-forgery tokens. Generated plans are reviewed by synthetic specialist accounts solely to verify software behavior, not to establish professional content suitability. Calendar HTTP checks remove only the entries they create, in `finally`. Browser test entries and immutable plan/review history are retained as evidence under the synthetic owners. Finish with `--retire`, which suspends the six accounts and increments their authentication versions. No existing password is reset and no authentication bypass is used.

The fixture namespace is single-use: a second `--install` intentionally fails, including after retirement. For a new independent run set `LIFT_RELEASE_CHECK_PREFIX` in both fixture-tool and HTTP-test processes (for example `releasecheck.20261222.resume.`); never overwrite the prior history.

For resume, weekly and bounded pressure tests, install a fresh fixture with `--install --extended`, then run:

```powershell
./tests/CurrentReleaseChecks/http-current.ps1 -Period weekly -ResultsPath artifacts/phase6-resume-checks/weekly-final-results.json
dotnet artifacts/phase6-resume-fixture/CurrentReleaseChecks.dll --verify-weekly
./tests/CurrentReleaseChecks/resume-current.ps1
./tests/CurrentReleaseChecks/load-current.ps1
dotnet artifacts/phase6-resume-fixture/CurrentReleaseChecks.dll --verify-load
dotnet artifacts/phase6-resume-fixture/CurrentReleaseChecks.dll --retire
```

Create the results directory first and build the fixture tool into `artifacts/phase6-resume-fixture` for those commands. Extended installation adds three synthetic Premium clients, for nine accounts total. The bounded pressure test uses three real AI-generation clients alongside eight reader workers making 25 authenticated page requests each. Readers share a free test-account session; they are not eight distinct customers. Health probes and sampled application memory are recorded separately. It does not run payments, approve the pressure-test drafts, or change Ollama configuration. Execute weekly, resume and pressure runs sequentially to avoid contaminating AI timing samples.

To measure generation independently of chat-model loading, `--prepare-weekly` or `--prepare-load` runs the actual `PlanGenerationService.PrepareAsync` policy for synthetic profiles and stores only the confirmation data. Follow with `http-current.ps1 -Period weekly -Prepared` or `load-current.ps1 -Prepared`. These modes still confirm through normal authenticated HTTPS forms; their timings exclude chat routing/preparation and must be labeled separately from complete chat-to-generation measurements.

To verify persistence while inference is unavailable, `--seed-resume` creates validated catalog sessions for two synthetic owners through the actual store without claiming exercises were done. `resume-current.ps1 -Seeded` exercises save, fresh-login resume, ownership, CSRF, completion and replay over HTTPS. Omit `-Seeded` for the real model-generated-session test. The isolated SQL suite separately checks that `TimedWorkoutService.GenerateAsync` persists validated model output before returning it.

SQL date/ownership tests run separately in a disposable database through `PlanWorkflowFoundationChecks --database`.

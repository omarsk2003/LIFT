# Client AI workflow prototype checks

## Behavior

- `ClientAiWorkflow` routes requests into a question, clarification, full plan, food entry, limited daily suggestion, or specialist referral. Unknown actions cannot execute.
- Missing plan type/duration prevents generation. Food descriptions are kept verbatim; model paraphrases are never treated as food facts.
- Approved targets take priority. Without approved targets, a healthy adult can obtain an initial **maintenance** estimate after supplying the required profile information and equation inputs. This prototype does not automatically prescribe a weight-loss deficit or medical diet.
- Estimated maintenance uses [Mifflin–St Jeor](https://pubmed.ncbi.nlm.nih.gov/2305711/), with a configurable-in-code activity mapping and an initial 20% protein / 50% carbohydrate / 30% fat split. These are initial application defaults, not individualized clinical recommendations. [NIDDK's adult-planning limitations](https://www.niddk.nih.gov/health-information/weight-management/body-weight-planner) inform the adult/pregnancy/lactation exclusions.
- The server computes meal budgets, 4/4/9 energy totals, portion scaling and remaining values. Scaling applies the same factor to every ingredient quantity and macro in a meal, with the factor disclosed in the preview. Validation still rejects inconsistent meals after one bounded repair attempt.
- Ingredient nutrition and generated quantities remain **estimates for specialist review**, not measurements backed by a food-composition database.
- Food logging and daily suggestions require explicit confirmation. A meal lapse cannot trigger full-plan generation. Existing completed meals are included as unquantified intake, so the assistant cannot silently treat them as zero intake.
- New nutrition plans are saved as `pending_review`; approved plans remain active. The workout path confirms the request before using the existing coach-review generator.
- Drafts expire after one hour and are invalidated by a changed day, profile or approved plan. Single-use confirmation and row-version concurrency protect against replay/stale writes.
- Requests involving a medical/compensatory concern invalidate drafts and ask the client to contact their specialist through Messages. No message is automatically sent on the client's behalf.
- State and food records persist across conversations. Days use Asia/Amman. Word/PDF export is outside this first iteration.

## Database

Apply `LIFT/Data/Sql/2026-12-01-ClientAiWorkflow.sql` during deployment. The development runtime also ensures these two tables exist on first use. Existing tables/data are not replaced.

## Checks

```powershell
dotnet run --project tests/ClientWorkflowChecks/ClientWorkflowChecks.csproj
```

The console checks exercise deterministic calculations, incomplete nutrition information, invalid targets, missing weekly days, and disclosed portion scaling.

With a local development app and seeded AI demo accounts, set `LIFT_AI_DEMO_PASSWORD` and run:

```powershell
pwsh -File tests/ClientWorkflowChecks/smoke.ps1 -BaseUrl http://localhost:5171
pwsh -File tests/ClientWorkflowChecks/nutrition-smoke.ps1 -BaseUrl http://localhost:5171
```

The first script exercises real Arabic conversation routing, food confirmation, replay and cross-conversation memory. It leaves demo messages/food entries for inspection. The second requires access to the local LIFT SQL Server database, temporarily supplies approved targets to the premium AI demo fixture, verifies plan confirmation/review behavior, then removes its temporary plans and restores the profile/session in `finally`. Do not run integration checks against production data.

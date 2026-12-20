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
- State and food records persist across conversations. Days use Asia/Amman. PDF export is available from chat; Word export is not implemented.
- One schema-constrained call decides intent, scope, web search, missing location and record focus. Existing deterministic rules still override unsafe/misclassified meal, plan and referral intents.
- Recent exchanges stay complete within a conservative UTF-8 token budget. Up to 100 recent stored messages supply bounded historical user excerpts; current profile and approved records remain authoritative. This is extractive memory, not a permanent inferred profile.
- General knowledge skips personal record queries. Personal questions retrieve the latest approved nutrition/workout versions or the latest 12 measurements and aggregate logged activity over 28 days. Limits and truncation are explicit.
- Ordinary answers stream through the authenticated, anti-forgery protected POST endpoint. Workflow decisions stay buffered and validated. Only complete model answers are saved. The page reloads persisted state after completion; failed connections never automatically resubmit.
- Admin output uses action-specific JSON schemas. Supplied parameters must pass field validation before a draft is displayed; credentials and execution still use the existing confirmation form.

## Database

Apply `LIFT/Data/Sql/2026-12-01-ClientAiWorkflow.sql` during deployment. The development runtime also ensures these two tables exist on first use. Existing tables/data are not replaced.

## Checks

```powershell
dotnet run --project tests/ClientWorkflowChecks/ClientWorkflowChecks.csproj
node tests/ClientWorkflowChecks/browser-stream-checks.cjs
```

The offline checks cover nutrition calculations, routing contracts, memory budgets, admin parameters, NDJSON/SSE streaming, interrupted answers, controller events and SQL Server query translation with all connections/commands intercepted. The Node checks simulate split UTF-8 chunks, duplicate submits, HTTP errors and connection failures. They require no real account or database.

PDF checks cover English/Arabic requests, requested table layouts, encoded document content, owner-scoped download authorization and attachment headers. To generate a synthetic mixed Arabic/English multi-page sample using the real renderer:

```powershell
dotnet run --project tests/ClientWorkflowChecks/ClientWorkflowChecks.csproj -- --pdf-smoke tmp/pdfs/plan-sample.pdf
```

This smoke check requires installed Edge/Chrome/Chromium and permission to launch its sandboxed subprocesses. Render the resulting PDF pages for visual review of Arabic shaping, tables and pagination. It uses synthetic text and does not access customer records.

Add `--nutrition-table` to the smoke command to generate a synthetic reviewed-plan example with seven columns and numeric daily totals. Offline checks cover per-meal macro association, explicit quantities, missing values, ingredient-vs-meal nutrition, normalization of existing Markdown tables and the landscape layout. Totals tests cover exact sums of rounded displayed numbers, separate daily groups, removal of unreviewed estimates, incomplete days, negative values, inconsistent energy totals, ambiguous thousands separators and Arabic digits. The reviewed fixture is only test data, not a nutrition recommendation or a specialist review performed by the test.

For an end-to-end numeric test in the local application, run `pwsh -File tests/ClientWorkflowChecks/pdf-totals-fixture.ps1 -Action Install`. This adds only a uniquely identified synthetic plan for `client.premium.ai.demo@lift.local` in the local LIFT database. Its three meals contain 450/660/540 kcal, with daily totals of 1650 kcal, 100g protein, 200g carbs and 50g fat. Sign in as that demo customer and request `Export my approved nutrition plan as a PDF table`. Download the actual attachment, then run `python tests/ClientWorkflowChecks/verify-pdf-totals.py "PATH_TO_DOWNLOADED.pdf" "REPORT.json"` (requires `pypdf`). The verifier extracts the PDF, independently sums its displayed meal values with decimals, checks the total row, and checks all four labels and units.

Always finish with `pwsh -File tests/ClientWorkflowChecks/pdf-totals-fixture.ps1 -Action Remove`, including after failed tests. The cleanup verifies the demo owner, fixture ID, title and source before removing only its own temporary plan and meals. Original plans are not edited. Exported chat messages/PDF snapshots remain for inspection. This verifies document arithmetic and delivery, not real ingredient composition.

For a real AI-generated plan, use `ai-plan-pdf-fixture.ps1 -Action Install` to back up the local demo profile/session and temporarily supply healthy-adult test inputs. This does not insert any meal or plan data. In the app, start a new conversation and request a daily nutrition plan, completing the guided clarification. The local AI generates the actual recipes and macros. Run the script with `-Action Capture` to save the generated state under `tmp/pdfs/live-generated-plan-state.json`. Export the generated draft as a PDF table and download the attachment. Run `python tests/ClientWorkflowChecks/verify-pdf-totals.py "DOWNLOADED.pdf" "REPORT.json" tmp/pdfs/live-generated-plan-state.json` to independently compare each PDF nutrition row to the generated JSON, check English food descriptions, add the displayed rows and verify the AI-estimate status label. Arabic text also needs visual review because PDF extraction can reorder glyphs.

The verifier also accepts the Arabic pending-review status and checks Arabic meal names/ingredient tokens within each PDF row. It normalizes presentation glyphs and equivalent font-extracted yeh/heh/kaf characters for comparison; the document itself is not changed. Visually inspect every Arabic PDF page as well to check shaping, RTL order, wrapping and clipping. Capture Arabic drafts to a separate JSON file if preserving English test evidence.

Always run `ai-plan-pdf-fixture.ps1 -Action Remove` afterward to restore the original demo profile and workflow. Generated chat and PDF evidence remain; no specialist approval or publication is performed. Actual AI numbers are estimates, even when all export arithmetic passes.

If a running app locks the normal output directory, use `dotnet run --no-restore --project tests/ClientWorkflowChecks/ClientWorkflowChecks.csproj -p:UseAppHost=false -p:OutputPath=bin/ai-checks/`.

Run the live English/Arabic evaluation against an installed local model:

```powershell
dotnet run --project tests/ClientWorkflowChecks/ClientWorkflowChecks.csproj -- --evaluate qwen3.5:9b http://127.0.0.1:11434/ artifacts/ai-evaluation.json
```

The evaluator reports per-case routing decisions, latency, errors, and overall pass rate, then checks a real admin schema response and streamed answer. Its inputs are public synthetic fixtures in `ai-evaluation.json`; it does not change model activation, use real client data, execute admin actions or write to the database. Use the same cases to compare models. Passing these cases does not establish the factual accuracy or clinical suitability of generated advice. Review generated answers and specialist feedback separately before changing the active model.

To check the location flow with a running model, ask `Find nearby gyms`, then answer `Amman` (also try `عمان`). The search should retain the request for gyms and include the supplied city. Repeat with a new question instead of a city: the new question should take priority. These live routing behaviors require Ollama and configured web search; the console checks do not call either service.

With a local development app and seeded AI demo accounts, set `LIFT_AI_DEMO_PASSWORD` and run:

```powershell
pwsh -File tests/ClientWorkflowChecks/smoke.ps1 -BaseUrl http://localhost:5171
pwsh -File tests/ClientWorkflowChecks/nutrition-smoke.ps1 -BaseUrl http://localhost:5171
```

The first script exercises real Arabic conversation routing, food confirmation, replay and cross-conversation memory. It leaves demo messages/food entries for inspection. The second requires access to the local LIFT SQL Server database, temporarily supplies approved targets to the premium AI demo fixture, verifies plan confirmation/review behavior, then removes its temporary plans and restores the profile/session in `finally`. Do not run integration checks against production data.

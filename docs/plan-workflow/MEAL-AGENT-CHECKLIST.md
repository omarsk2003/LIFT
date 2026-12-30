# Client meal agent

- [x] Inspect existing chat, food history, nutrition references and confirmation flow.
- [x] Identify reusable services and preserve current workspace changes.
- [x] Implement a bounded tool-selection loop.
- [x] Connect approved targets, today's food entries and local nutrition lookup.
- [x] Persist conversation-bound clarification and prepare a meal preview.
- [x] Keep explicit confirmation, stale-state checks and single-use persistence.
- [x] Re-read saved food and report remaining intake using server calculations.
- [x] Add and run offline agent and regression checks.
- [x] Document limitations and live Ollama verification steps.
- [x] Run real Ollama intent routing and tool-use checks with synthetic English/Arabic requests.
- [x] Add read-only shopping and restaurant portion advice with conversation follow-ups.
- [x] Keep future choices separate from food logs, plan generation and actual restaurant location/price lookups.
- [x] Preserve prepared-dish context across ingredient and rice-spoon follow-ups, including colloquial Arabic.
- [x] Show cooked rice grams and level tablespoons together with the dish's protein and sides.

## Implementation

`ClientMealAgent` selects one allowlisted tool per iteration, with at most five iterations and a 90-second
overall deadline. Tools read the approved nutrition target, read today's recorded intake, look up local
food references, ask a question, prepare a preview, or return the server-calculated summary. The model
cannot save food, change targets, publish plans or send messages.

Food requests and clarification answers use the existing workflow JSON state. The active draft is bound
to its conversation, day, profile revision and approved plan. LIFT still supports **one active workflow
draft per client**: preparing another draft supersedes the earlier one; it does not save it. Switching
conversations never reuses the other conversation's clarification or displays its confirmation form.
Reading a daily summary preserves an existing draft.

The existing confirmation button saves once in a serializable transaction, then reads the stored entry
and recomputes the balance. Confirmation messages do not consume an additional free AI reply. Cancel,
expired drafts, changed plans/profiles/days and cross-conversation confirmations cannot save food.
Tool observations are stored in `MealAgentSteps` on the active workflow state; they are a bounded trace,
not a permanent audit history of all past tasks. No new database migration is required.

## Nutrition limits

Only explicit gram amounts copied from the client's text can produce reference-based estimates.
Food IDs must come from a lookup in the current run. References and selected gram quantities appear
in the preview for review. Food identification and recipe completeness still depend on the model and
the client's confirmation; arithmetic and persistence are enforced by the server.

Household amounts are not silently converted to grams. Missing references or explicitly unquantified
food can be saved with unknown nutrition; the UI also accepts complete macros from the client's label.
Unknown calories prevent a remaining-calorie calculation. Known calories with missing macros permit
only the calorie balance. Missing entries never prove that nothing else was eaten.

This initial agent applies to text food logging and daily summaries. Existing photo-meal, suggested-serving,
meal-adjustment and specialist-review flows remain separate.

## Before eating: shopping and takeaway choices

`meal_choice` handles requests such as “اليوم بدي اجيب اكل من السوق شو ممكن اجيب؟” and “بدي شاورما شو الكمية؟”.
It reuses the existing contextual chat, nutrition records and local knowledge retrieval. It is a read-only
recommendation path, not another food-saving tool. It never updates the active workflow draft or food history.
The reply tag preserves short follow-ups about chicken/beef, sandwich/platter size, bread, sauce and sides.
New eaten-food reports return to the confirmed logging agent; old saved suggestions are not mistaken for
the most recent future-food advice.

The assistant offers a few practical shopping options and asks for missing restaurant details before suggesting
an approximate household portion. It considers allergies, instructions, planned meals and the recorded balance;
it must not spend the entire day's remaining energy on one meal. Without approved targets or with incomplete
intake, it provides general options rather than claiming an exact personalized allowance.

Restaurant calorie/macronutrient claims are buffered and checked before display, with one bounded repair.
For shawarma, missing protein, sandwich/platter format, size and sauces/sides trigger a compact clarification
before generation; supplied details are retained across the choice conversation. Planned meals are not
treated as consumed meals, and common unsupported past-meal claims are checked before display.
If the client explicitly asks for the remaining balance alongside a choice, that balance is appended by the
server from existing calculations. Advice cannot create an order, purchase, food entry or approved plan.

Synthetic live evaluation for shopping, shawarma clarification and the subsequent portion-detail reply:

```powershell
dotnet run --project tests/ClientWorkflowChecks/ClientWorkflowChecks.csproj -- --meal-choice-evaluate qwen3.5:9b http://127.0.0.1:11434/ tmp/meal-choice-live.json
```

## Verification

```powershell
dotnet run --project tests/ClientWorkflowChecks/ClientWorkflowChecks.csproj
node tests/ClientWorkflowChecks/browser-stream-checks.cjs
# Creates and removes a uniquely named disposable SQL database, never the application database:
dotnet run --project tests/PlanWorkflowFoundationChecks/PlanWorkflowFoundationChecks.csproj -- --database
# Synthetic requests only; no client data or food writes:
dotnet run --project tests/ClientWorkflowChecks/ClientWorkflowChecks.csproj -- --meal-agent-evaluate qwen3.5:9b http://127.0.0.1:11434/ tmp/meal-agent-live.json
```

Offline tests cover tool ordering, unknown tools, cancellation, step limits, Arabic digits, invented quantities,
unretrieved references, duplicate evidence and incomplete nutrition. SQL integration tests cover clarification,
preview-only behavior, confirmation ownership, replay, label math, verified post-save balance, cancellation,
stale inputs and persisted unknown nutrition. The live runner checks model decisions in Arabic and English.

Verified in this implementation session: 184 client workflow checks, 275 isolated SQL integration/regression
checks (with the disposable database removed afterward), browser stream checks, and four live
`qwen3.5:9b` cases (daily summary, Arabic clarification, quantified rice, explicitly unquantified Arabic food).
The live evaluation uses synthetic fixtures and writes its report to `tmp/meal-agent-live.json`.
The three additional Arabic meal-choice cases also passed; their responses and routing decisions are in
`tmp/meal-choice-live.json` (shopping options, shawarma clarification, and the supplied-portion follow-up).

## Prepared-dish follow-up regression

The reported sequence “اليوم طبخنا مقلوبه كم اوكل” → “دجاج وفي سلطه” → “كم معلقه ارز” now retains
the maqluba identity using bounded literal user messages from the same conversation. It does not rely on
the model remembering a compacted exchange or on the client repeating “الغداء”. New unrelated topics,
new dishes and eaten-food reports end or replace that topic; another conversation cannot inherit it.
Dish identity survives later visits, while nutrition targets are always read from the current approved plan.

Missing maqluba vegetables prompt a named clarification rather than silently omitting rice or inventing
ingredients. After the ingredient answer, the existing server calculator lists rice grams and approximate
level tablespoons, edible protein, salad and confirmed vegetables separately. When no meal type was stated,
using the lunch target is explicitly disclosed as an assumption. Unknown targets require clarification.

Verified through the actual signed-in UI on a separate test conversation: chicken and salad remained attached
to maqluba, the rice question stayed in context, and confirming eggplant produced the complete component
breakdown. The original conversation messages were preserved. Client checks now include 197 passing cases.

Optional manual acceptance after restarting the application: sign in as a test client, ask to log a meal,
review the preview, confirm once, inspect the food calendar, then request today's remaining balance.
Try another conversation and repeat the confirmation to verify the visible ownership/replay behavior.

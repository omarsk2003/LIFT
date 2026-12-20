# LIFT

LIFT is a web platform for fitness and nutrition coaching. Clients can track their progress, communicate with coaches and nutrition specialists, and receive AI-assisted workout and nutrition plan drafts. Specialists review those drafts before they are published. An admin workspace manages accounts, applications, subscriptions, promo codes, and support requests.

## Technology stack

| Area | Technology |
| --- | --- |
| Backend | ASP.NET Core MVC on .NET 10, C# |
| Frontend | Razor Views, HTML, CSS, JavaScript |
| Database | SQL Server with Entity Framework Core |
| Authentication | ASP.NET Core cookie authentication and role-based authorization |
| AI | Ollama models accessed through the application service layer |
| Payments | PayPal Checkout integration in Sandbox mode |

## Main features

- **Client:** registration, profile, subscription, progress tracking, messaging, and AI-assisted plan requests.
- **Coach and nutrition specialist:** certificate-based registration, assigned clients, messaging, plan editing, and review of AI-generated drafts.
- **Admin:** account and application review, specialist change requests, subscription prices, promo codes, support messages, and dashboard reports.

AI-generated workout and nutrition plans are validated by the application and sent to the assigned specialist for review. The AI does not publish plans directly to clients.

Specialist videos are stored privately in `LIFT/App_Data/coach-videos` and `LIFT/App_Data/nutrition-videos` and served only through authorized MVC endpoints. On first use, the app runs the additive scripts in `LIFT/Data/Sql/` against the configured SQL Server database. If the app's database account cannot create tables, apply those scripts with a database administrator account; guidance pages remain available while video storage is unavailable.

## Run locally

1. Install the .NET 10 SDK and SQL Server.
2. Configure `ConnectionStrings:DefaultConnection` for your local database. Keep credentials in .NET user secrets or local environment configuration, outside source control.
3. Restore and run the MVC project from the repository root:

   ```powershell
   dotnet restore LIFT/LIFT.csproj
   dotnet run --project LIFT/LIFT.csproj
   ```

For development, run `./run-dev.ps1` from the repository root. It uses `dotnet watch` to build the current source, apply supported edits on save, and restart when necessary. Open `https://localhost:7253` (or `http://localhost:5170`). Stop the previous run with Ctrl+C before starting another instance. Avoid `--no-build` when you expect saved C# or Razor changes to appear: it runs the last compiled version. In Visual Studio, stop debugging, build successfully, and run the `https` project profile; do not continue with an old build after a build failure.
You can also open `LIFT.slnx` in Visual Studio. Development launch settings are in `LIFT/Properties/launchSettings.json`.

### Google client sign-in

Clients can use **Continue with Google** on the login and registration pages. New clients confirm their name and accept the existing onboarding terms before receiving a Free Plan account. Existing password accounts must confirm their current LIFT password once before linking. Subsequent sign-ins use Google's stable account ID. Google sign-in only permits active clients; specialist and admin accounts continue to use their LIFT credentials. Google-only accounts have no local password.

1. Create a **Web application** OAuth client in Google Cloud and configure the consent screen. During testing, add the intended Google accounts as test users.
2. Add `https://localhost:7253/signin-google` as an authorized redirect URI for local development. Add the exact public HTTPS origin plus `/signin-google` for deployment. The callback is handled by ASP.NET Core's Google middleware.
3. Store credentials outside source control:

   ```powershell
   dotnet user-secrets set "Authentication:Google:ClientId" "YOUR_GOOGLE_CLIENT_ID" --project LIFT/LIFT.csproj
   dotnet user-secrets set "Authentication:Google:ClientSecret" "YOUR_GOOGLE_CLIENT_SECRET" --project LIFT/LIFT.csproj
   dotnet run --project LIFT/LIFT.csproj --launch-profile https
   ```

   In production use `Authentication__Google__ClientId` and `Authentication__Google__ClientSecret` in the server's secret configuration. Restart after setting credentials. If deployed behind a proxy, configure trusted forwarded headers so the application sees the public HTTPS scheme and host.
4. On first use the app applies `LIFT/Data/Sql/2026-12-01-GoogleLogins.sql`. A DBA can apply this idempotent script beforehand when the app account has no schema permissions. Existing user tables are unchanged.

Without both credentials the button is disabled with an explanation, and password login remains available. Google cancellation, expired tickets, unverified emails, and database conflicts return a readable sign-in error. OAuth state, correlation cookies and PKCE are handled by the official ASP.NET Core provider; the short-lived Google ticket is separate from the LIFT session and Google tokens are not persisted.

Provider configuration reference: [Microsoft's Google authentication guide](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/social/google-logins?view=aspnetcore-10.0).

### Gmail SMTP and password recovery

The **Forgot password?** link now opens a real recovery form. LIFT sends a 30-minute password reset link through Gmail SMTP (`smtp.gmail.com:587`, required STARTTLS). Unknown, inactive and Google-only accounts receive the same public response; Google-only clients continue signing in through Google. Requests are limited to five per minute per IP and one per minute per normalized email within the running instance. Shared rate-limit storage is needed when scaling to multiple instances.

Enable 2-Step Verification on the sending Google account and create a [Google App Password](https://support.google.com/accounts/answer/185833?hl=en). Use that App Password, rather than the regular Google account password. Configure secrets locally:

```powershell
dotnet user-secrets set "Email:Gmail:Address" "YOUR_SENDER@gmail.com" --project LIFT/LIFT.csproj
dotnet user-secrets set "Email:Gmail:AppPassword" "YOUR_GOOGLE_APP_PASSWORD" --project LIFT/LIFT.csproj
dotnet user-secrets set "Email:PublicBaseUrl" "https://localhost:7253" --project LIFT/LIFT.csproj
```

For deployment set `Email__Gmail__Address`, `Email__Gmail__AppPassword`, and `Email__PublicBaseUrl` to the public HTTPS origin (without a path or query). Email links use this trusted configuration, never the incoming Host header. Without complete settings, the recovery form explains that email recovery is unavailable. Actual delivery requires valid Gmail credentials; no credentials are committed and no real email is sent by the automated checks.

Reset tokens are protected by ASP.NET Core Data Protection and tied to the current password hash and authentication version. The update checks both values atomically, consumes the link and invalidates previous LIFT sessions. No database schema change is needed for recovery. Persist and protect the Data Protection key ring in production and share it between instances. Reset pages disable caching and referrer forwarding; configure hosting/proxy logs to redact the `token` query parameter. Google sign-in and Gmail SMTP use separate credentials.

Run the authentication and recovery checks (with a fake Google backchannel, an in-memory relational database, and captured mail instead of sending real email):

```powershell
dotnet run --project tests/GoogleAuthChecks/GoogleAuthChecks.csproj
```

### AI journey test accounts

After the four subscription plans are available in the development database, run the fixture once from the repository root:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:LIFT_SEED_AI_DEMO = '1'
$env:LIFT_AI_DEMO_PASSWORD = 'Choose-a-local-test-password'
dotnet run --project LIFT/LIFT.csproj --no-launch-profile
Remove-Item Env:LIFT_SEED_AI_DEMO, Env:LIFT_AI_DEMO_PASSWORD
```

The fixture creates `client.free.ai.demo@lift.local`, `client.coach.ai.demo@lift.local`, `client.nutrition.ai.demo@lift.local`, and `client.premium.ai.demo@lift.local`. Each has a completed profile and an active subscription to its matching plan. The free account has no specialist; the coach and nutrition accounts each have the matching specialist; Premium has both. Specialist accounts are `coach.ai.demo@lift.local` and `nutrition.ai.demo@lift.local`. All new accounts use `LIFT_AI_DEMO_PASSWORD`. This is synthetic development data and does not create a payment. Re-running validates existing demo records and adds missing assignments without changing a conflicting subscription or assignment. The command is rejected outside Development.

### Activate the local AI model

With Ollama running and `qwen3.5:9b` installed, activate it for client chat and lifestyle analysis in the development database:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:LIFT_ACTIVATE_AI_MODEL = '1'
dotnet run --project LIFT/LIFT.csproj --no-launch-profile
Remove-Item Env:LIFT_ACTIVATE_AI_MODEL
```

This command checks Ollama's local model list, activates `qwen3.5:9b` for the `chat` and `analysis` purposes, and deactivates other models for those two purposes. It can be run again safely. Workout and nutrition plan generation have separate model purposes and are not activated by this command.

The free plan includes 10 successful AI chat replies per UTC calendar month. The counter resets on the first day of the next month; failed model requests do not count. Paid plans have unrestricted chat in the current implementation and retain access to analysis and eligible specialist-reviewed drafts.

Client chat accepts one PNG, JPEG, WebP, PDF, TXT, or MD attachment per message (up to 5 MB). Images are sent to the active Ollama chat model for that request. PDF text (up to 10 pages) and UTF-8 text are extracted and included in the conversation, capped at 12,000 characters. Image bytes are not stored, so the client should attach an image again for later questions. Image-only scanned PDFs do not have extractable text and are rejected with a clear message.

For current information in client chat, configure `Ollama:WebSearchApiKey` on the server (for example, the `Ollama__WebSearchApiKey` environment variable). Obtain the key from an Ollama account. LIFT classifies the question before searching, calls Ollama's web search API only for in-scope questions needing current information, and appends the returned source URLs to the answer. The key is never sent to the browser. Nearby-place questions require the user to provide a city or neighborhood; web search cannot reliably identify the user's exact position or guarantee the nearest result. Precise proximity search requires a separate places provider.

Chat now combines workflow/scope/search routing into one validated model call, retrieves records relevant to the question, and keeps complete recent exchanges plus bounded excerpts from earlier user messages. Current profile and approved records take priority over chat history. Large attachments may require a shorter excerpt to fit the context budget. Ordinary answers stream as they arrive; workflow drafts remain buffered until validated. The non-JavaScript form still works. Admin action parameters are validated before confirmation drafts appear. See [AI checks and model evaluation](tests/ClientWorkflowChecks/README.md) for offline checks and the English/Arabic live evaluation runner. Ollama logs request duration and output length without logging prompt bodies.

Customers can request `Export my plan as PDF` or `حط الخطة في ملف`. The chat returns a private **Download PDF** attachment containing the plan discussed in that conversation, or their latest approved plan when no conversation plan is available. `Put it in a PDF table` / `بدي الخطة بجدول في ملف` selects a table layout; a table follow-up immediately after a PDF creates a new attachment. Existing Markdown tables are preserved. Exports keep source status and quantities intact and do not approve or modify plans. They do not consume the monthly model-reply allowance. Downloads require the owning customer's session; files are stored under `App_Data/ai-plan-pdfs` and should be included in private storage backups.

PDF generation uses installed Edge/Chrome on Windows or Chromium/Chrome on Linux for Arabic shaping and pagination. For deployment, install a supported browser and optionally set `Pdf:BrowserPath` / `Pdf__BrowserPath` to its executable. The application identity needs permission to run it and write to temporary storage and `App_Data`. Customer text is encoded into a local HTML template with external resources blocked. No database migration or additional NuGet package is needed.

Nutrition PDF tables use separate **meal, food, quantity, calories (kcal), protein (g), carbs (g), and fat (g)** columns on landscape pages. A highlighted daily total sums the displayed meal figures; weekly plans get a separate total for each day. For specialist-approved saved plans, numeric nutrition requires complete, nonnegative values whose calorie–macro arithmetic agrees within rounding tolerance (5 kcal or 2%). Otherwise the meal's four nutrition cells are omitted, and an incomplete day's total stays blank. Conversation copies never acquire approval from text claiming they are approved. Targets are excluded from the table's calculated totals, and missing quantities are marked “Not stated / غير مذكور”. These checks do not verify ingredient composition against a food database; no missing figures are guessed.

Fresh AI nutrition drafts can also export their structured meal estimates when the exact conversation preview matches the server's current draft, the profile/day still match, the draft is under one hour old, and the saved meals pass plan validation. These PDFs are explicitly labeled **AI estimates - pending specialist review**. Calories are computed from the displayed macro grams; daily totals sum the displayed meal values. This does not approve or publish a plan. Free-form chat numbers, stale drafts and failed validation do not get this estimate status.

Each meal and total row repeats the nutrient name beside its value, with `kcal` for calories and `g` for protein, carbs and fat. The live PDF test can install a temporary synthetic plan for the existing local demo customer, then independently add the downloaded PDF's displayed meal rows using [the PDF arithmetic verifier](tests/ClientWorkflowChecks/verify-pdf-totals.py). See the [test guide](tests/ClientWorkflowChecks/README.md) for setup and cleanup.

### Client personalization form schema

Before running a build with the four-step client profile form against an existing database, apply its additive schema once:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:LIFT_APPLY_PROFILE_SCHEMA = '1'
dotnet run --project LIFT/LIFT.csproj --no-launch-profile
Remove-Item Env:LIFT_APPLY_PROFILE_SCHEMA
```

The idempotent SQL is in `LIFT/Data/Sql/2026-11-26-ClientProfileContext.sql`. Apply that script with the database administrator account in environments where the application account cannot alter tables. Profile edits increment a revision. When a relevant change affects a published workout or nutrition plan, that plan is hidden and sent back for specialist review; the specialist must publish an updated version before it appears to the client again.

## Project structure

| Path | Purpose |
| --- | --- |
| `LIFT/Controllers/` | MVC endpoints and request handling |
| `LIFT/Services/` | Application and integration logic |
| `LIFT/Models/` | Domain and view models |
| `LIFT/Data/` | Entity Framework Core database context |
| `LIFT/Views/` | Razor pages for each workspace |
| `LIFT/wwwroot/` | Styles, scripts, images, and other static assets |

## Development status

### Payment checkout setup

The specialist checkout offers Card (interactive demo), PayPal, and CliQ (development Sandbox).
Card demo accepts only `4242 4242 4242 4242`, security code `123`, and a future expiry.
Its unnamed fields are never submitted or stored; a preview never charges or activates membership.
Real card acceptance requires a payment provider's hosted/tokenized fields.

PayPal requires merchant app credentials. Set them locally using User Secrets (never commit them):

```powershell
dotnet user-secrets set "PayPal:ClientId" "<sandbox-client-id>" --project LIFT
dotnet user-secrets set "PayPal:ClientSecret" "<sandbox-client-secret>" --project LIFT
```

Restart LIFT after configuring credentials. Use a Sandbox business app and a separate Sandbox buyer account;
the default API URL is `https://api-m.sandbox.paypal.com/`. Deployment can use
`PayPal__ClientId`, `PayPal__ClientSecret`, and `PayPal__BaseUrl` environment variables.
Missing credentials disable PayPal in checkout. Capture requests explicitly request full representations
so the backend can verify the captured amount, currency, and capture ID.
CliQ uses `jopacc.sandbox.json` in Development only; initiation/status are not proof of settlement
and never activate a subscription. Its configured conversion rate is for test amounts only.

Local checks (no real payments): `node tests/payment-checkout-checks.cjs` and
`dotnet run --project tests/CliqPaymentChecks`.

The project is under active development. PayPal supports Sandbox testing once merchant credentials are supplied; live billing and automatic renewal are not complete. Some frontend preview pages are still being migrated to database-backed MVC flows. Kaggle datasets and Google Colab are being considered for future AI evaluation; they are not part of the current production AI pipeline.

# Arabic and English

The site shares Arabic/English controls across public, account and all four role workspaces. MVC documents receive language assets through `LanguageAssetsTagHelper`, including pages with no layout. `DocumentLanguageTagHelper` sets the document language and direction from the cookie. HTML previews use `theme.js` or explicit language assets. The button saves `lift.language` in local storage and `LIFT.Language` in a SameSite cookie. Arabic uses RTL. Switching preserves form values and conversation contents. The page guide follows the same preference; page search includes translated labels; suggested chat questions use the displayed language. Dates, native validation, server errors and CSS-generated password/theme labels support both languages.

`wwwroot/Shared/Locales/ar.json` maps English/mixed source copy to Arabic. `en.json` maps original Arabic/mixed copy to English. Reverse mappings also restore server-localized messages. Keys normalize whitespace; `{{0}}` placeholders preserve names, dates and amounts. Rendering uses text nodes and attributes, never translated HTML. `SiteText` and `LocalizedUiResultFilter` localize server validation and notices. User-authored records and files retain their original content. `translate=no`, `data-no-translate`, and `dir=auto` opt out of UI translation; conversation bodies use `dir=auto`. Existing billing PDFs retain their bilingual receipt layout.

`AiResponseLanguage` uses the actual current question independently of the interface and conversation history. Client/admin chat, analysis, photo questions, extraction and plan generation receive a per-turn instruction. Wrong-language ordinary replies are corrected before saving; correction rejects changed or missing numeric facts. Serialized photo data and canonical plan confirmation bodies preserve their integrity. Photo replies persist their response language. Existing conversation messages retain their original language.

Checks:

```powershell
node tests/LanguageChecks/browser-language-checks.cjs
node scripts/localization-inventory.cjs --check
node tests/LanguageChecks/catalog-checks.cjs
dotnet run --project tests/LanguageChecks/LanguageChecks.csproj --no-restore
node tests/ClientWorkflowChecks/browser-stream-checks.cjs
dotnet build LIFT/LIFT.csproj --no-restore -o artifacts/language-build
```

DOM tests cover switching, inserted/updated text, placeholders, accessibility attributes, blocked storage, native validation, form values and chat isolation. C# tests cover alternating question languages, mixed terminology, reply correction and preserved numbers. The client and workflow regression suites are also run.

`tests/LanguageChecks/live-site-checks.ps1 -SmokePages` checks 88 rendered page/language combinations across public, account, client, coach, nutritionist and admin pages. It creates and removes a unique disposable local fixture. Without switches it asks the real client chat four alternating Arabic/English questions in one conversation, with the UI language opposite to the question. Results are saved in `artifacts/localization/live-ai-results.json`. Two additional alternating-language turns, including live streaming, were verified through the in-app browser. The configured chat model was `gemma4:12b`.

Run the isolated server on `http://127.0.0.1:5186` in Development mode so .NET static web assets are enabled. Checks require local SQL Server/Ollama. Do not modify existing accounts or substitute production data.

When adding UI copy, run the inventory, translate missing entries using `node scripts/translate-locales.cjs qwen3.5:4b`, apply `node scripts/finalize-locales.cjs`, and run the coverage checks. The build-time tool assigns a stable ID to each source and validates placeholders. Reviewed terminology and templates are in `scripts/locale-overrides.json`. There are no model calls at runtime for the language switch. New copy must have catalog entries; generated and user-authored prose is separate from UI copy.

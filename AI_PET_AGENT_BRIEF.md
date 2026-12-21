# LIFT — AI Pet Design and Implementation Brief

## Request for the agent

Create an AI pet to replace the existing floating AI icon in LIFT's client workspace. Make the assistant feel like a friendly fitness companion while keeping the interface clean, professional, and easy to use. The pet should open the existing AI assistant when clicked.

This document is a handoff brief. The character direction below is a proposal; the project facts and source paths describe the existing application.

## What LIFT is

LIFT is a fitness and nutrition coaching web platform. Clients review workout and nutrition plans, track progress, communicate with coaches and nutrition specialists, manage subscriptions, and attend meetings. Coaches, nutrition specialists, and administrators have separate workspaces.

The AI assistant answers questions and helps prepare workout and nutrition plan drafts. Specialists review AI-generated plans before publication. The pet represents this existing assistant; its appearance must not imply that it replaces professional review.

Technology: ASP.NET Core MVC on .NET 10, C#, Razor views, HTML, CSS, JavaScript, SQL Server, Entity Framework Core, and Ollama through the application service layer.

## Visual concept

Proposed working name: **Lifty**. The name and exact species are flexible.

Design a small, rounded creature inspired by a forest companion, with a soft body, expressive eyes, tiny feet or paws, and a subtle leaf or upward-pointing tuft that suggests growth. It should look encouraging, curious, and energetic. Keep its silhouette recognizable at a small size.

- Use a simple, original character with a few large shapes and minimal detail.
- Prefer a polished vector or softly shaded illustration with a transparent background.
- Use forest green, lime, and warm off-white from LIFT's palette.
- Keep expressions friendly and calm. Avoid an oversized cartoon face, excessive glow, or distracting effects.
- Let the character itself become the launcher, rather than placing another generic icon inside a large circle.
- Do not add text inside the artwork. Put labels and tooltips in HTML.

## Project colors

The shared semantic palette is defined in `LIFT/wwwroot/Shared/CSS/theme.css`:

| Purpose / CSS token | Dark theme | Light theme |
| --- | --- | --- |
| Page background `--bg` | `#0D1712` | `#F5F7F1` |
| Surface `--surface` | `#14231A` | `#FFFFFF` |
| Raised surface `--surface-raised` | `#1B2C20` | `#FBFCF8` |
| Border `--border` | `#38503A` | `#CFD9CE` |
| Main text `--text-primary` | `#F0F5EA` | `#0A1711` |
| Secondary text `--text-secondary` | `#C2D0C1` | `#506057` |
| Brand `--brand` | `#C8E46A` | `#2F6845` |
| Brand hover `--brand-hover` | `#D8F27D` | `#25583A` |
| Soft brand background `--brand-soft` | `#30412A` | `#E0EFE2` |
| Text on brand `--brand-contrast` | `#14210E` | `#FFFFFF` |

Suggested pet artwork: forest green body/details, lime `#C8E46A` accents, off-white `#F0F5EA` highlights, and dark `#14210E` facial details. Ensure the silhouette remains visible against both themes; use a subtle outline if needed.

The current client shell also uses `--admin-*` tokens. In `admin-polish.css`, the accent values are mint `#62DFB5` in dark mode and green `#087C63` in light mode. The existing launcher uses `--admin-accent`, `--admin-on-accent`, `--admin-border`, and `--admin-shadow`. Inspect the live cascade before implementation and reuse the active tokens for the surrounding UI. Do not change the application's global theme to accommodate the pet.

## Interaction and animation

First version:

1. Replace the floating sparkle icon on client pages with the pet.
2. Keep the current link to `Client/AiAssistant` and existing subscription/access behavior.
3. Idle: occasional blink and very gentle breathing or bobbing.
4. Hover or keyboard focus: a small attentive expression or wave, with the label “Open AI chat”.
5. Activation: open the current AI assistant using normal link behavior.
6. On mobile, keep the pet compact and clear of important controls and the device safe area.

If the pet is later reused inside the chat, add thinking, response-ready, and unavailable states only when connected to real application state. Do not simulate unread messages, active thinking, or progress events.

Avoid automatic speech, repeated message bubbles, roaming across the page, or sounds. Respect `prefers-reduced-motion`; the static pet must remain fully usable.

## Existing implementation and useful files

- `README.md`: platform overview and setup.
- `LIFT/Views/Shared/_SpecialistLayout.cshtml`: contains the floating AI link inside `if (title == "Client")`. Despite the filename, this layout serves the client shell too. The link has class `client-ai-floating`, label “Open AI chat”, and an inline sparkle SVG.
- `LIFT/wwwroot/Shared/CSS/client-ui.css`: existing launcher position, size, hover, focus, and responsive rules.
- `LIFT/wwwroot/Shared/CSS/theme.css`: shared semantic palette.
- `LIFT/wwwroot/Shared/CSS/admin-polish.css`: shell theme tokens.
- `LIFT/wwwroot/Shared/JS/theme.js`: current theme switching behavior.
- `LIFT/Views/Client/AiAssistant.cshtml`: existing AI assistant page.
- `LIFT/wwwroot/Shared/CSS/client-ai-assistant.css`: AI page styles.
- `LIFT/wwwroot/Shared/JS/client-ai-assistant.js`: AI page interactions.
- `LIFT/Views/Client/Index.cshtml`: dashboard also has an AI assistant quick-action icon; updating that visual is optional after the floating launcher is complete.

The existing launcher sits at bottom right, 24px from the edges on desktop and 16px on narrow screens, with safe-area support. Its current size is 58px desktop and 52px mobile. Start with a similar footprint; a slightly larger silhouette is acceptable if it does not obscure content.

## Implementation expectations

- Use the existing Razor/CSS/JavaScript stack. Prefer SVG and CSS animation for a lightweight first version.
- Store reusable artwork locally under an appropriate folder in `wwwroot/Shared/Assets/`.
- Keep the launcher as a semantic link with an accessible name and visible keyboard focus. Mark decorative artwork `aria-hidden="true"`.
- Preserve a comfortable touch target of at least 44 × 44px.
- Scope styles to the pet component and client workspace.
- Keep the first version focused on the visual companion and launcher behavior; new backend services or pet-care mechanics are outside this request.
- Inspect repository instructions and current changes before editing. Preserve unrelated work.

## Deliverables and acceptance

Deliver the pet artwork, integrated launcher, animation styles, and a short explanation of changed files. Include screenshots in light and dark mode on desktop and mobile if the app can run locally.

The result is complete when the pet replaces the client floating icon, opens the existing assistant, looks consistent with LIFT's colors in both themes, works with keyboard and touch, respects reduced motion, and does not cover navigation or important page actions. Existing AI workflows and specialist workspaces should continue to behave as before.

"use strict";

// Static HTML previews share the same language controls as the MVC pages.
if (!document.querySelector('script[src*="/Shared/JS/language.js"]')) {
  const languageStyle = document.createElement('link');
  languageStyle.rel = 'stylesheet'; languageStyle.href = '/Shared/CSS/language.css?v=29';
  const languageScript = document.createElement('script');
  languageScript.src = '/Shared/JS/language.js?v=29';
  document.head.append(languageStyle, languageScript);
}

// Theme preference and admin-approved site appearance are stored locally.
(() => {
  const key = "lift-color-theme";
  const root = document.documentElement;
  let transition, reveal, requested, revision = 0;
  // Keep the transition rules with the controller: some workspaces use their own CSS.
  const transitionStyle = document.createElement("style");
  transitionStyle.textContent = `
    /* One icon control (sun or moon) across public, account and workspace navigation. */
    html body [data-theme-toggle] {
      display: inline-flex !important;
      align-items: center !important;
      justify-content: center !important;
      flex: 0 0 auto !important;
      box-sizing: border-box !important;
      width: 44px !important;
      min-width: 44px !important;
      height: 44px !important;
      min-height: 44px !important;
      padding: 0 !important;
      border: 1px solid var(--border, #38503A) !important;
      border-radius: 12px !important;
      background: transparent !important;
      color: var(--text-primary, #F0F5EA) !important;
      font: 500 13px/1 Arial, sans-serif !important;
      letter-spacing: normal !important;
      text-transform: none !important;
      cursor: pointer;
      box-shadow: none !important;
    }
    html[data-theme="light"] body [data-theme-toggle] {
      border-color: var(--border, #CFD9CE) !important;
      color: var(--text-primary, #243C2D) !important;
    }
    html body [data-theme-toggle] > * { display: none !important; }
    html body [data-theme-toggle]::before { content: none !important; }
    html body [data-theme-toggle]::after { content: "" !important; display: block; width: 20px; height: 20px; background: currentColor; --lift-theme-icon: url(\"data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='1.8' stroke-linecap='round'%3E%3Ccircle cx='12' cy='12' r='4'/%3E%3Cpath d='M12 2v2M12 20v2M2 12h2M20 12h2M5 5l1.5 1.5M17.5 17.5 19 19M19 5l-1.5 1.5M6.5 17.5 5 19'/%3E%3C/svg%3E\"); -webkit-mask: var(--lift-theme-icon) center / contain no-repeat; mask: var(--lift-theme-icon) center / contain no-repeat; }
    html[data-theme="light"] body [data-theme-toggle]::after { --lift-theme-icon: url(\"data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='1.8' stroke-linejoin='round'%3E%3Cpath d='M20 14.5A8.5 8.5 0 0 1 9.5 4a8.5 8.5 0 1 0 10.5 10.5Z'/%3E%3C/svg%3E\"); }
    html body [data-theme-toggle]:hover { border-color: var(--brand, #A9C876) !important; }
    html body [data-theme-toggle]:focus-visible {
      outline: 2px solid var(--focus-ring, #A9C876);
      outline-offset: 3px;
    }
    /* One LIFT wordmark everywhere: the text logo of the home page, also where a page still ships the old image. */
    html body :is(a.logo, a.auth-wordmark, a.footer-brand, a.navbar-brand, a:has(> img[src*="lift-logo"])) { display: inline-flex !important; align-items: baseline; width: auto !important; padding: 0 !important; background: none !important; color: var(--text-primary, #F0F5EA) !important; font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Arial, sans-serif !important; font-size: 30px !important; font-weight: 800 !important; line-height: 1 !important; letter-spacing: -.09em !important; text-decoration: none !important; }
    html body :is(a.logo, a.auth-wordmark, a.footer-brand) > span { color: var(--brand, #D5F36B) !important; font: inherit !important; }
    html body a:has(> img[src*="lift-logo"]) > img { display: none !important; }
    html body a:has(> img[src*="lift-logo"])::before { content: "LIFT"; }
    html body :is(a.navbar-brand, a:has(> img[src*="lift-logo"]))::after { content: "."; color: var(--brand, #D5F36B); }
    html[data-lift-theme-transition]::view-transition { pointer-events: none; }
    html[data-lift-theme-transition]::view-transition-old(root),
    html[data-lift-theme-transition]::view-transition-new(root) { animation: none; mix-blend-mode: normal; }
    html[data-lift-theme-transition]::view-transition-old(root) { z-index: 0; }
    html[data-lift-theme-transition]::view-transition-new(root) { z-index: 1; }
  `;
  document.head.append(transitionStyle);
  let theme = "dark";
  try {
    const saved = localStorage.getItem(key);
    if (saved === "light" || saved === "dark") theme = saved;
  } catch {
    // Storage can be unavailable when previewing local files.
  }

  function syncButtons() {
    document.querySelectorAll("[data-theme-toggle]").forEach((button) => {
      const next = theme === "dark" ? "light" : "dark";
      button.setAttribute("aria-label", `Switch to ${next} mode`);
      button.setAttribute("title", `Switch to ${next} mode`);
      const icon = button.querySelector("[data-theme-icon]");
      if (icon) icon.textContent = theme === "dark" ? "☼" : "☾";
    });
  }

  function commitTheme(next) {
    if (next !== "light" && next !== "dark") return;
    theme = next;
    document.documentElement.dataset.theme = theme;
    const meta = document.querySelector('meta[name="theme-color"]');
    if (meta) meta.content = theme === "light" ? "#F5F7F1" : "#0D1712";
    try { localStorage.setItem(key, theme); } catch { /* UI still switches. */ }
    syncButtons();
    document.dispatchEvent(new CustomEvent("lift:theme-change", { detail: { theme } }));
  }

  function stopTransition() {
    reveal?.cancel();
    transition?.skipTransition();
    reveal = transition = undefined;
    root.removeAttribute("data-lift-theme-transition");
  }

  function setTheme(next) {
    if (next !== "light" && next !== "dark") return;
    revision++;
    stopTransition();
    requested = null;
    commitTheme(next);
  }

  async function toggleTheme(button = document.querySelector("[data-theme-toggle]")) {
    const next = (requested || theme) === "dark" ? "light" : "dark";
    const id = ++revision;
    stopTransition();
    requested = next;
    const reduced = matchMedia("(prefers-reduced-motion: reduce)");
    if (!button?.isConnected || document.visibilityState === "hidden" || reduced.matches ||
        typeof document.startViewTransition !== "function" || typeof root.animate !== "function") {
      commitTheme(next);
      requested = null;
      return;
    }
    const { left, top, width, height } = button.getBoundingClientRect();
    const x = left + width / 2, y = top + height / 2;
    const radius = Math.hypot(Math.max(x, innerWidth - x), Math.max(y, innerHeight - y));
    root.setAttribute("data-lift-theme-transition", "");
    const onReduce = () => { if (reduced.matches && id === revision) stopTransition(); };
    reduced.addEventListener("change", onReduce);
    let current;
    try {
      current = document.startViewTransition(() => { if (id === revision) commitTheme(next); });
      transition = current;
      void current.finished.catch(() => {});
      await current.ready;
      if (id !== revision) return;
      if (reduced.matches || !button.isConnected) { current.skipTransition(); return; }
      reveal = root.animate({
        clipPath: [`circle(0px at ${x}px ${y}px)`, `circle(${radius}px at ${x}px ${y}px)`]
      }, { duration: 700, easing: "ease-in-out", pseudoElement: "::view-transition-new(root)" });
      await reveal.finished;
      await current.finished;
    } catch {
      current?.skipTransition();
      if (id === revision) commitTheme(next);
    } finally {
      reduced.removeEventListener("change", onReduce);
      if (id === revision) { stopTransition(); requested = null; }
    }
  }

  window.addEventListener("pagehide", () => { revision++; stopTransition(); requested = null; });

  // Apply before the body paints so navigation does not flash the wrong theme.
  document.documentElement.dataset.theme = theme;
  const initialMeta = document.querySelector('meta[name="theme-color"]');
  if (initialMeta) initialMeta.content = theme === "light" ? "#F5F7F1" : "#0D1712";
  window.LiftTheme = { get: () => theme, set: setTheme, toggle: toggleTheme };

  document.addEventListener("click", (event) => {
    const button = event.target.closest("[data-theme-toggle]");
    if (button) window.LiftTheme.toggle(button);
  });

  document.addEventListener("DOMContentLoaded", () => {
    // Structural placeholder pages have no navigation yet.
    if (!document.querySelector("[data-theme-toggle]")) {
      const button = document.createElement("button");
      button.type = "button";
      button.className = "floating-theme-toggle";
      button.setAttribute("data-theme-toggle", "");
      button.innerHTML = '<span data-theme-icon aria-hidden="true"></span>';
      const adminTopbar = document.querySelector(".admin-shell .topbar-account") ||
        document.querySelector(".admin-shell .admin-topbar");
      (adminTopbar || document.body).append(button);
    }
    syncButtons();
  });
})();

// Shared action feedback for every workspace. Messages are only shown after callers
// know whether an action succeeded; destructive actions can ask first.
(() => {
  function container() {
    const dialogs = document.querySelectorAll("dialog[open]");
    const parent = dialogs.length ? dialogs[dialogs.length - 1] : document.body;
    let host = parent.querySelector(":scope > .lift-notices");
    if (!host) {
      host = document.createElement("div");
      host.className = "lift-notices";
      host.setAttribute("aria-live", "polite");
      parent.append(host);
    }
    return host;
  }
  function show(message, type = "info") {
    const notice = document.createElement("div");
    notice.className = `lift-notice lift-notice--${type}`;
    notice.setAttribute("role", type === "error" ? "alert" : "status");
    const content = document.createElement("span");
    content.textContent = String(message);
    const close = document.createElement("button");
    close.type = "button";
    close.textContent = "×";
    close.setAttribute("aria-label", "Dismiss notification");
    close.addEventListener("click", () => notice.remove());
    notice.append(content, close);
    container().append(notice);
    const timer = setTimeout(() => notice.remove(), type === "error" ? 8000 : 5000);
    close.addEventListener("click", () => clearTimeout(timer), { once: true });
    return notice;
  }
  function confirm(message, options = {}) {
    return new Promise(resolve => {
      const dialog = document.createElement("dialog");
      dialog.className = "lift-confirm-dialog";
      const title = document.createElement("h2");
      title.textContent = options.title || "Please confirm";
      const copy = document.createElement("p");
      copy.textContent = message;
      const actions = document.createElement("div");
      actions.className = "lift-confirm-actions";
      const cancel = document.createElement("button");
      cancel.type = "button";
      cancel.textContent = options.cancelText || "Keep it";
      const accept = document.createElement("button");
      accept.type = "button";
      accept.className = options.danger === false ? "lift-confirm-accept" : "lift-confirm-danger";
      accept.textContent = options.confirmText || "Confirm";
      actions.append(cancel, accept);
      dialog.append(title, copy, actions);
      document.body.append(dialog);
      let chosen = false;
      cancel.addEventListener("click", () => dialog.close());
      accept.addEventListener("click", () => { chosen = true; dialog.close(); });
      dialog.addEventListener("close", () => { dialog.remove(); resolve(chosen); }, { once: true });
      dialog.showModal();
      cancel.focus();
    });
  }
  window.LiftNotice = {
    show,
    success: message => show(message, "success"),
    warning: message => show(message, "warning"),
    error: message => show(message, "error"),
    confirm,
    flash(message, type = "success") {
      try { sessionStorage.setItem("lift-next-notice", JSON.stringify({ message, type })); } catch { /* Navigation can continue. */ }
    }
  };
  document.addEventListener("DOMContentLoaded", () => {
    try {
      const pending = JSON.parse(sessionStorage.getItem("lift-next-notice") || "null");
      sessionStorage.removeItem("lift-next-notice");
      if (pending?.message) show(pending.message, pending.type);
    } catch { /* No pending message. */ }
  });
})();

// Browser-local account states shared by login and every workspace preview.
(() => {
  const key = "lift-account-status-v1";
  const read = () => { try { return JSON.parse(localStorage.getItem(key) || "{}"); } catch { return {}; } };
  const id = (role, email) => `${role}:${String(email || "").trim().toLowerCase()}`;
  const get = (role, email, fallback = "active") => read()[id(role, email)] || fallback;
  const set = (role, email, status) => {
    if (!email || !["active", "pending", "suspended", "blocked", "rejected"].includes(status)) return false;
    try {
      const values = read();
      values[id(role, email)] = status;
      localStorage.setItem(key, JSON.stringify(values));
      window.dispatchEvent(new Event("lift:account-status-change"));
      return true;
    } catch { return false; }
  };
  window.LiftAccountStatus = { key, get, set };
  function guard() {
    const area = location.pathname.match(/\/(Admin|Coach|Nutrition|Client)\//)?.[1];
    if (!area) return;
    if (area === "Client" && /\/(Registration|SubscriptionSelection)\//.test(location.pathname)) return;
    let role, email;
    try {
      if (area === "Admin") { role = "admin"; email = localStorage.getItem("lift-admin-session-email"); }
      else if (area === "Coach" || area === "Nutrition") {
        role = area === "Coach" ? "coach" : "nutritionist";
        if (localStorage.getItem("lift-specialist-session-role") !== role) return;
        email = localStorage.getItem("lift-specialist-session-email");
      } else {
        role = "client";
        email = JSON.parse(localStorage.getItem("lift-preview-member-v1") || sessionStorage.getItem("lift-preview-member-v1") || "null")?.email;
      }
    } catch { return; }
    if (!email || (role === "admin" && email === "admin@lift.demo")) return;
    const status = get(role, email);
    if (!["suspended", "blocked", "rejected"].includes(status)) return;
    try {
      if (role === "admin") localStorage.removeItem("lift-admin-session-email");
      if (role === "coach" || role === "nutritionist") {
        localStorage.removeItem("lift-specialist-session-email");
        localStorage.removeItem("lift-specialist-session-role");
      }
    } catch { /* Continue to the sign-in page even if storage is unavailable. */ }
    location.replace(new URL(`../../Shared/Login/login.html?account=${encodeURIComponent(status)}`, location.href).href);
  }
  if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", guard);
  else guard();
  window.addEventListener("storage", event => { if (event.key === key) guard(); });
  window.addEventListener("lift:account-status-change", guard);
})();

// Admin-managed theme colors and selected landing-page copy.
(() => {
  const storageKey = "lift-site-settings-v1";
  const colorDefaults = {
    dark: { background: "#0D1712", surface: "#0F1E18", accent: "#00E894", text: "#F2F5F1" },
    light: { background: "#F5F7F1", surface: "#FFFFFF", accent: "#2F6845", text: "#0A1711" }
  };
  const oldColorDefaults = {
    dark: { background: "#0D1613", surface: "#162822", accent: "#00F59B", text: "#FFFFFF" },
    light: { background: "#F8FAFA", surface: "#FFFFFF", accent: "#00F59B", text: "#0D1613" }
  };
  const copyFields = [
    { key: "heroKicker", section: "Hero", label: "Eyebrow", value: "LIFT / LIFESTYLE & INTELLIGENT FITNESS TECHNOLOGY" },
    { key: "heroTitleTop", section: "Hero", label: "Headline · first line", value: "YOUR LIFE" },
    { key: "heroTitleAccent", section: "Hero", label: "Headline · accent line", value: "SETS THE PACE." },
    { key: "heroDescription", section: "Hero", label: "Description", value: "Fitness should fit the life you live. LIFT turns your goals, schedule and daily reality into a plan that moves with you.", multiline: true },
    { key: "dayTitleTop", section: "Your day", label: "Headline · first line", value: "REAL LIFE IS" },
    { key: "dayTitleAccent", section: "Your day", label: "Headline · second line", value: "THE INPUT." },
    { key: "dayDescription", section: "Your day", label: "Description", value: "Home. Work. Movement. Food. Rest. We start with the whole day, because a plan only works when it has room to live.", multiline: true },
    { key: "goalsTitleTop", section: "Your direction", label: "Headline · first line", value: "YOU SET THE" },
    { key: "goalsTitleMiddle", section: "Your direction", label: "Headline · second line", value: "DIRECTION." },
    { key: "goalsTitleAccent", section: "Your direction", label: "Headline · accent line", value: "LIFT BUILDS THE WAY." },
    { key: "goalsDescription", section: "Your direction", label: "Description", value: "Different goals. Different starting points. One system that adapts to you.", multiline: true },
    { key: "inputsTitleTop", section: "How LIFT builds your plan", label: "Headline · first line", value: "YOUR LIFE IN." },
    { key: "inputsTitleAccent", section: "How LIFT builds your plan", label: "Headline · accent line", value: "YOUR PLAN OUT." },
    { key: "inputsDescription", section: "How LIFT builds your plan", label: "Description", value: "Tell LIFT about your goals, schedule, sleep, health, food habits and where you train. LIFT turns those details into a workout and nutrition plan built around your real life.", multiline: true },
    { key: "pillarsTitleTop", section: "Whole life approach", label: "Headline · first line", value: "MOVE. FUEL." },
    { key: "pillarsTitleAccent", section: "Whole life approach", label: "Headline · second line", value: "RECOVER. GROW." },
    { key: "pillarsDescription", section: "Whole life approach", label: "Description", value: "Training, nutrition, recovery and progress belong in one rhythm. Each part informs the next.", multiline: true },
    { key: "expertsTitleTop", section: "Experts", label: "Headline · first line", value: "TECHNOLOGY" },
    { key: "expertsTitleAccent", section: "Experts", label: "Headline · second line", value: "WITH PEOPLE IN IT." },
    { key: "expertsDescription", section: "Experts", label: "Description", value: "AI builds and adapts the foundation. With Premium, a coach can focus on training and a nutritionist can focus on food. You stay at the center of every decision.", multiline: true },
    { key: "ctaTitleTop", section: "Final call to action", label: "Headline · first line", value: "ONE LIFE." },
    { key: "ctaTitleAccent", section: "Final call to action", label: "Headline · accent line", value: "A PLAN BUILT AROUND IT." },
    { key: "ctaDescription", section: "Final call to action", label: "Description", value: "Start where you are. LIFT will meet you there.", multiline: true },
    { key: "plansTitleTop", section: "Plans overview", label: "Headline · first part", value: "See how the plans" },
    { key: "plansTitleAccent", section: "Plans overview", label: "Headline · accent part", value: "compare." },
    { key: "plansDescription", section: "Plans overview", label: "First paragraph", value: "Free covers tracking and general guidance. AI Plan adds personalized workout and nutrition plans shaped by your goals, schedule and progress.", multiline: true },
    { key: "plansDescriptionMore", section: "Plans overview", label: "Second paragraph", value: "Premium includes everything in AI Plan, plus a coach and nutritionist who review and support your plan.", multiline: true },
    { key: "freePlanTitle", section: "Free Plan", label: "Heading", value: "Build your foundation." },
    { key: "freePlanDescription", section: "Free Plan", label: "First paragraph", value: "Free Plan gives you a simple place to build consistency. You can record workouts and meals, follow your activity, and see how your progress changes over time. The workout and nutrition areas offer general guidance that helps you start and maintain a routine.", multiline: true },
    { key: "freePlanLimit", section: "Free Plan", label: "Second paragraph", value: "This plan works without a detailed lifestyle profile. Its guidance stays broad, so it does not create a workout or nutrition plan around your personal schedule, goals, or food preferences. A coach and nutritionist are not part of this level.", multiline: true },
    { key: "aiPlanTitle", section: "AI Plan", label: "Heading", value: "Make the plan yours." },
    { key: "aiPlanDescription", section: "AI Plan", label: "First paragraph", value: "AI Plan includes the activity and progress tools in Free Plan, then adds personalization. When you first use the AI Assistant, you provide your goals, fitness level, available days and time, training location, health considerations, and food habits. LIFT uses that context to shape workout and nutrition plan previews for your routine.", multiline: true },
    { key: "aiPlanLimit", section: "AI Plan", label: "Second paragraph", value: "As your schedule or progress changes, the guidance can reflect the details you have saved and the activity you log. You can update your context in the AI Assistant whenever your routine changes. This level gives you personalized AI guidance without professional review or specialist conversations.", multiline: true },
    { key: "premiumPlanTitle", section: "Premium", label: "Heading", value: "Add people to your plan." },
    { key: "premiumPlanDescription", section: "Premium", label: "First paragraph", value: "Premium includes the personalized AI experience and adds professional support. A coach focuses on your training plan, while a nutritionist focuses on your food plan. They can review the relevant guidance and help you adjust it when your needs change.", multiline: true },
    { key: "premiumPlanDetails", section: "Premium", label: "Second paragraph", value: "You can message each specialist separately about your training or nutrition. Your coach can also propose a meeting time, which you can accept or decline in the Meetings page. Premium is for people who want human guidance alongside the AI plan.", multiline: true },
    { key: "aboutTitleTop", section: "About teaser", label: "Headline · first part", value: "Fitness that starts" },
    { key: "aboutTitleAccent", section: "About teaser", label: "Headline · accent part", value: "with your life." },
    { key: "aboutDescription", section: "About teaser", label: "Description", value: "LIFT — Lifestyle & Intelligent Fitness Technology — is a personalized fitness and nutrition platform built around the way you actually live.", multiline: true },
    { key: "contactTitleTop", section: "Contact teaser", label: "Headline · first part", value: "Questions?" },
    { key: "contactTitleAccent", section: "Contact teaser", label: "Headline · accent part", value: "We’re here to help." },
    { key: "contactDescription", section: "Contact teaser", label: "Description", value: "Have a question about LIFT, your plan, or support options? Get in touch with us.", multiline: true }
  ];
  const defaults = () => ({
    copyVersion: 2,
    colors: { dark: { ...colorDefaults.dark }, light: { ...colorDefaults.light } },
    copy: Object.fromEntries(copyFields.map(field => [field.key, field.value]))
  });
  const validColor = value => typeof value === "string" && /^#[0-9a-fA-F]{6}$/.test(value);
  function clean(input) {
    const next = defaults();
    for (const mode of ["dark", "light"]) {
      for (const token of ["background", "surface", "accent", "text"]) {
        const value = input?.colors?.[mode]?.[token];
        if (validColor(value) && value.toUpperCase() !== oldColorDefaults[mode][token]) next.colors[mode][token] = value.toUpperCase();
      }
    }
    if (input?.copyVersion === 2) {
      for (const field of copyFields) {
        const value = input?.copy?.[field.key];
        if (typeof value === "string" && value.trim()) next.copy[field.key] = value.trim().slice(0, field.multiline ? 500 : 140);
      }
    }
    return next;
  }
  let settings = defaults();
  try {
    const stored = localStorage.getItem(storageKey);
    if (stored) settings = clean(JSON.parse(stored));
  } catch { /* Use the original design if storage is unavailable. */ }
  const colorProperties = ["--bg", "--deep", "--surface", "--surface-2", "--panel", "--panel-2", "--input", "--text", "--text-primary", "--accent", "--brand", "--brand-hover", "--green", "--nav-bg"];
  function applyColors() {
    const style = document.documentElement.style;
    colorProperties.forEach(property => style.removeProperty(property));
    const mode = document.documentElement.dataset.theme === "light" ? "light" : "dark";
    const palette = settings.colors[mode];
    const customized = Object.keys(palette).some(key => palette[key].toLowerCase() !== colorDefaults[mode][key].toLowerCase());
    document.documentElement.dataset.siteCustom = String(customized);
    const meta = document.querySelector('meta[name="theme-color"]');
    if (meta) meta.content = customized ? palette.background : mode === "light" ? "#F5F7F1" : "#0D1712";
    if (!customized) return;
    style.setProperty("--bg", palette.background);
    style.setProperty("--deep", palette.background);
    style.setProperty("--surface", palette.surface);
    style.setProperty("--surface-2", `color-mix(in srgb, ${palette.surface} 85%, ${palette.accent})`);
    style.setProperty("--panel", palette.surface);
    style.setProperty("--panel-2", `color-mix(in srgb, ${palette.surface} 85%, ${palette.accent})`);
    style.setProperty("--input", palette.surface);
    style.setProperty("--text", palette.text);
    style.setProperty("--text-primary", palette.text);
    style.setProperty("--accent", palette.accent);
    style.setProperty("--brand", palette.accent);
    style.setProperty("--brand-hover", `color-mix(in srgb, ${palette.accent} 82%, ${palette.background})`);
    style.setProperty("--green", palette.accent);
    style.setProperty("--nav-bg", `color-mix(in srgb, ${palette.background} 90%, ${palette.text})`);
  }
  function applyCopy() {
    document.querySelectorAll("[data-site-copy]").forEach(node => {
      const value = settings.copy[node.dataset.siteCopy];
      if (value !== undefined) node.textContent = value;
    });
  }
  function save(input) {
    const next = clean(input);
    try { localStorage.setItem(storageKey, JSON.stringify(next)); }
    catch { return false; }
    settings = next;
    applyColors();
    applyCopy();
    document.dispatchEvent(new Event("lift:site-settings-change"));
    return true;
  }
  function reset() {
    try { localStorage.removeItem(storageKey); }
    catch { return false; }
    settings = defaults();
    applyColors();
    applyCopy();
    document.dispatchEvent(new Event("lift:site-settings-change"));
    return true;
  }
  window.LiftSiteSettings = { get: () => clean(settings), defaults, copyFields, save, reset };
  applyColors();
  document.addEventListener("lift:theme-change", applyColors);
  window.addEventListener("storage", event => {
    if (event.key !== storageKey) return;
    try { settings = event.newValue ? clean(JSON.parse(event.newValue)) : defaults(); }
    catch { settings = defaults(); }
    applyColors();
    applyCopy();
  });
  if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", applyCopy);
  else applyCopy();
})();










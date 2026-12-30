"use strict";
(() => {
  if (window.LiftLanguage) return;
  const key = "lift.language";
  const root = document.documentElement;
  let language = /(?:^|;\s*)LIFT.Language=ar(?:;|$)/.test(document.cookie || "") ? "ar" : root.lang === "ar" ? "ar" : "en";
  try { const saved = localStorage.getItem(key); if (saved === "ar" || saved === "en") language = saved; } catch {}
  root.lang = language;
  root.dir = language === "ar" ? "rtl" : "ltr";
  const normalize = value => value.replace(/\s+/g, " ").trim();
  const dictionary = new Map();
  const english = new Map();
  const patterns = { ar: [], en: [] };
  const originals = new WeakMap();
  const attributes = new WeakMap();
  const validation = new WeakMap();
  const excluded = "script,style,code,pre,textarea,[translate=no],[data-no-translate],[dir=auto],.lift-language-switch";
  let observer, button;
  const escape = value => value.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");
  function loadCatalog(data, target, language) {
    for (const [source, translation] of Object.entries(data)) {
      const key = normalize(source);
      target.set(key, translation);
      if (/\{\{\d+\}\}/.test(key)) {
        const indices = [];
        const expression = key.split(/(\{\{\d+\}\})/).map(part => {
          if (!/^\{\{\d+\}\}$/.test(part)) return escape(part);
          indices.push(part); return "([\\s\\S]+?)";
        }).join("");
        if (key.replace(/\{\{\d+\}\}/g, "").replace(/[^\p{L}\p{N}]/gu, "").length >= 5)
          patterns[language].push({ regex: new RegExp("^" + expression + "$"), indices, translation, length:key.length });
      }
    }
    patterns[language].sort((a,b) => b.length-a.length);
  }
  function translated(value) {
    const text = normalize(value);
    let result = (language === "ar" ? dictionary : english).get(text);
    if (!result) for (const pattern of patterns[language]) {
      const match = text.match(pattern.regex);
      if (!match) continue;
      const values = Object.fromEntries(pattern.indices.map((key,index) => [key,match[index+1]]));
      result = pattern.translation.replace(/\{\{\d+\}\}/g, key => values[key] ?? key);
      break;
    }
    if (!result && / [|·] /.test(text)) {
      result = text.split(/( [|·] )/).map(part => /^ [|·] $/.test(part) ? part : translated(part)).join("");
    }
    if (language === "ar") {
      const months = {Jan:"يناير",Feb:"فبراير",Mar:"مارس",Apr:"أبريل",May:"مايو",Jun:"يونيو",Jul:"يوليو",Aug:"أغسطس",Sep:"سبتمبر",Oct:"أكتوبر",Nov:"نوفمبر",Dec:"ديسمبر"};
      const dated = (result || text).replace(/\b(\d{1,2}) (Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec)\b/g,(_,day,month) => `${day} ${months[month]}`);
      if (dated !== text || result) result = dated;
    }
    return result ? value.replace(text === value ? value : /\S[\s\S]*\S|\S/, result) : value;
  }
  function textNode(node) {
    if (!node.parentElement || node.parentElement.closest(excluded)) return;
    const previous = originals.get(node);
    const source = previous && node.nodeValue === previous.rendered ? previous.source : node.nodeValue;
    const rendered = translated(source);
    originals.set(node, { source, rendered });
    if (node.nodeValue !== rendered) node.nodeValue = rendered;
  }
  function element(node) {
    // What a person types is never translated, but the hint and label of the field are.
    const field = node.tagName === "TEXTAREA" || node.tagName === "INPUT";
    if (field ? node.closest("[translate=no],[data-no-translate]") || node.parentElement?.closest(excluded) : node.closest(excluded)) return;
    let values = attributes.get(node);
    if (!values) { values = {}; attributes.set(node, values); }
    const names = ["placeholder", "aria-label", "title", "alt", "data-label"];
    if (node.tagName === "META" && /^(description|og:title|og:description)$/.test(node.getAttribute("name") || node.getAttribute("property") || "")) names.push("content");
    for (const name of names) {
      if (!node.hasAttribute(name)) continue;
      const current = node.getAttribute(name), previous = values[name];
      const source = previous && previous.rendered === current ? previous.source : current;
      const rendered = translated(source);
      values[name] = { source, rendered };
      if (current !== rendered) node.setAttribute(name, rendered);
    }
  }
  function apply(node) {
    if (node.nodeType === Node.TEXT_NODE) return textNode(node);
    if (node.nodeType !== Node.ELEMENT_NODE) return;
    element(node);
    const walker = document.createTreeWalker(node, NodeFilter.SHOW_ELEMENT | NodeFilter.SHOW_TEXT);
    while (walker.nextNode()) {
      if (walker.currentNode.nodeType === Node.TEXT_NODE) textNode(walker.currentNode);
      else element(walker.currentNode);
    }
  }
  function watch() {
    observer.observe(root, { subtree:true, childList:true, characterData:true, attributes:true,
      attributeFilter:["placeholder","aria-label","title","alt","content"] });
  }
  function update() {
    observer?.disconnect();
    root.lang = language; root.dir = language === "ar" ? "rtl" : "ltr";
    apply(root);
    if (button) {
      const name = language === "ar" ? "English" : "العربية";
      const label = button.querySelector?.(".lift-side-label");
      if (label) { label.textContent = name; button.title = name; } else button.textContent = name;
      button.lang = language === "ar" ? "en" : "ar";
      button.setAttribute("aria-label", language === "ar" ? "Switch to English" : "التبديل إلى العربية");
    }
    if (observer) watch();
  }
  function setLanguage(value) {
    if (value !== "en" && value !== "ar") return;
    language = value;
    try { localStorage.setItem(key, value); } catch {}
    document.cookie = `LIFT.Language=${value};path=/;max-age=31536000;SameSite=Lax`;
    update();
    window.dispatchEvent(new CustomEvent("lift:languagechange", { detail: { language } }));
  }
  window.LiftLanguage = { get current() { return language; }, set: setLanguage,
    t: value => translated(value) };
  const catalog = Promise.all(["ar", "en"].map(async locale => {
      const response = await fetch(`/Shared/Locales/${locale}.json?v=29`);
      if (!response.ok) throw new Error("Language catalog unavailable");
      return response.json();
    }))
    .then(([ar,en]) => {
      const reverse = {};
      for (const [source,translation] of Object.entries(ar)) if (!Object.hasOwn(reverse,translation)) reverse[translation] = source;
      loadCatalog(ar, dictionary, "ar");
      loadCatalog({...reverse,...en}, english, "en");
      update(); window.dispatchEvent(new CustomEvent("lift:translationsready"));
    })
    .catch(error => console.warn("LIFT language:", error.message));
  // Signing in and registering stay free of the switch; they follow the language already chosen.
  const isAccountPage = () => /^\/account(\/|$)|login|regist/i.test(window.location?.pathname || "");
  // Public pages keep the switch in the header, or inside the menu where the header is narrow.
  function placeInPublicHeader() {
    const actions = document.querySelector?.("lift-navbar .nav-actions");
    if (!actions) return false;
    const menu = document.querySelector("lift-navbar nav"), toggle = actions.querySelector(".public-menu-toggle");
    button.className = "lift-header-language";
    button.setAttribute("data-no-translate", "");
    const place = () => {
      const narrow = Boolean(menu && toggle) && getComputedStyle(toggle).display !== "none";
      const target = narrow ? menu : actions;
      if (button.parentElement !== target) target[narrow ? "append" : "prepend"](button);
    };
    place();
    window.addEventListener("resize", place);
    window.addEventListener("load", place);
    return true;
  }
  // Workspaces keep the switch in their sidebar; other pages without a header keep the floating button.
  function placeInSidebar() {
    const nav = document.querySelector?.("lift-admin-sidebar .admin-sidebar nav");
    if (!nav || button.closest?.(".admin-sidebar")) return Boolean(nav);
    const group = document.createElement("div");
    group.className = "lift-side-group";
    button.className = "lift-side-link lift-side-language";
    button.setAttribute("data-no-translate", "");
    button.innerHTML = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3c2.500 2.600 3.800 5.600 3.800 9s-1.300 6.400-3.800 9c-2.500-2.600-3.800-5.600-3.800-9S9.500 5.600 12 3Z"/></svg><span class="lift-side-label"></span>';
    group.append(button); nav.append(group);
    update();
    return true;
  }
  function start() {
    document.cookie = `LIFT.Language=${language};path=/;max-age=31536000;SameSite=Lax`;
    button = document.createElement("button");
    button.type = "button"; button.className = "lift-language-switch";
    button.addEventListener("click", () => setLanguage(language === "ar" ? "en" : "ar"));
    if (isAccountPage()) { /* No switch here. */ }
    else if (document.querySelector?.("lift-navbar")) {
      if (!placeInPublicHeader()) window.customElements.whenDefined("lift-navbar").then(() => { if (!placeInPublicHeader()) document.body.append(button); });
    }
    else if (!document.querySelector?.("lift-admin-sidebar")) document.body.append(button);
    else if (!placeInSidebar()) {
      window.customElements.whenDefined("lift-admin-sidebar").then(placeInSidebar);
      // If the sidebar script never arrives, the switch must still be reachable.
      window.addEventListener("load", () => { if (!placeInSidebar()) document.body.append(button); });
    }
    document.addEventListener?.("invalid", event => {
      const field = event.target;
      if (!field?.validity || !field.setCustomValidity) return;
      const previous = validation.get(field);
      if (previous) field.setCustomValidity("");
      const state = field.validity;
      let message = state.customError ? field.validationMessage : "";
      if (!message) {
        if (state.valueMissing) message = "Please fill out this field.";
        else if (state.typeMismatch) message = field.type === "email" ? "Enter a valid email address." : "Enter a valid value.";
        else if (state.tooShort) message = `Enter at least ${field.minLength} characters.`;
        else if (state.tooLong) message = `Enter no more than ${field.maxLength} characters.`;
        else if (state.rangeUnderflow) message = `Enter a value of at least ${field.min}.`;
        else if (state.rangeOverflow) message = `Enter a value no greater than ${field.max}.`;
        else if (state.patternMismatch || state.stepMismatch || state.badInput) message = "Enter a valid value.";
      }
      if (message) { field.setCustomValidity(translated(message)); validation.set(field,message); }
    }, true);
    document.addEventListener?.("input", event => {
      if (validation.has(event.target)) { event.target.setCustomValidity(""); validation.delete(event.target); }
    }, true);
    observer = new MutationObserver(records => {
      observer.disconnect();
      for (const record of records) {
        if (record.type === "childList") record.addedNodes.forEach(apply);
        else apply(record.target);
      }
      watch();
    });
    update();
    window.addEventListener("storage", event => { if (event.key === key) {
      language = event.newValue === "ar" ? "ar" : "en";
      document.cookie = `LIFT.Language=${language};path=/;max-age=31536000;SameSite=Lax`;
      update(); window.dispatchEvent(new CustomEvent("lift:languagechange", {detail:{language}}));
    } });
  }
  if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", start, {once:true});
  else start();
})();

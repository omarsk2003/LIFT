"use strict";

document.addEventListener("DOMContentLoaded", () => {
  const shell = document.querySelector("[data-admin-messages]");
  if (!shell) return;
  const status = document.querySelector(".admin-thread-status");
  const drafts = new Map();
  let selected = shell.querySelector("[data-thread-link].active")?.href || location.href;
  let request;
  let version = 0;

  const log = shell.querySelector(".conversation-content");
  if (log) log.scrollTop = log.scrollHeight;

  const saveDraft = () => {
    const input = shell.querySelector("textarea[name=Body]");
    if (input) drafts.set(selected, input.value);
  };

  async function openConversation(url, push) {
    saveDraft();
    request?.abort();
    request = new AbortController();
    const current = ++version;
    const panel = document.getElementById("support-conversation");
    panel.setAttribute("aria-busy", "true");
    status.textContent = "Loading conversation…";
    try {
      const target = new URL(url, location.href);
      target.searchParams.set("conversationOnly", "true");
      const response = await fetch(target, { signal: request.signal, credentials: "same-origin", cache: "no-store" });
      if (!response.ok || response.redirected) throw new Error("Conversation unavailable");
      const html = new DOMParser().parseFromString(await response.text(), "text/html");
      const next = html.getElementById("support-conversation");
      if (!next) throw new Error("Conversation unavailable");
      if (current !== version) return;
      panel.replaceWith(document.importNode(next, true));
      const activeLink = [...shell.querySelectorAll("[data-thread-link]")].find(link => new URL(link.href).pathname.endsWith("/" + next.dataset.conversationId));
      selected = activeLink?.href || url;
      const input = shell.querySelector("textarea[name=Body]");
      if (input) input.value = drafts.get(selected) || "";
      shell.querySelectorAll("[data-thread-link]").forEach(link => {
        const active = link.href === selected;
        link.classList.toggle("active", active);
        if (active) link.setAttribute("aria-current", "page");
        else link.removeAttribute("aria-current");
      });
      if (push) history.pushState(null, "", url);
      status.textContent = "Conversation loaded.";
      const messages = shell.querySelector(".conversation-content");
      if (messages) messages.scrollTop = messages.scrollHeight;
    } catch (error) {
      if (error.name === "AbortError" || current !== version) return;
      status.textContent = "Could not load this conversation. Try again or ";
      const retry = document.createElement("a");
      retry.href = url; retry.textContent = "open the conversation directly";
      status.append(retry, ".");
    } finally {
      if (current === version) document.getElementById("support-conversation")?.removeAttribute("aria-busy");
    }
  }

  shell.addEventListener("click", event => {
    const link = event.target.closest("[data-thread-link]");
    if (!link || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    event.preventDefault();
    if (link.href === selected) { request?.abort(); version++; document.getElementById("support-conversation")?.removeAttribute("aria-busy"); status.textContent = ""; return; }
    openConversation(link.href, true);
  });
  window.addEventListener("popstate", () => openConversation(location.href, false));
});

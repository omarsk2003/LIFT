"use strict";
document.addEventListener("DOMContentLoaded", () => {
  const log = document.getElementById("ai-chat-history");
  const composer = document.getElementById("ai-chat-composer");
  const input = document.getElementById("admin-ai-question");
  const status = document.getElementById("ai-chat-status");
  if (!log || !composer) return;
  const workspace = document.querySelector("[data-conversation-id]");
  const conversationId = workspace.dataset.conversationId;
  const conversationUrl = url => {
    const target = new URL(url, location.href);
    target.searchParams.set("conversationId", conversationId);
    return target.href;
  };
  // Keep the selected conversation in the URL, including the first visit.
  history.replaceState(null, "", conversationUrl(location.href));
  document.querySelectorAll("[data-ai-prompt]").forEach(button => {
    button.addEventListener("click", () => {
      // Ask in the language the admin is reading.
      input.value = (button.querySelector("strong") || button).textContent.trim();
      composer.requestSubmit();
    });
  });
  const fit = () => { input.style.height = "auto"; input.style.height = Math.min(input.scrollHeight, 160) + "px"; };
  input.addEventListener("input", fit);
  const side = document.querySelector("[data-ai-side]");
  const toggleSide = open => { workspace.classList.toggle("side-open", open); side.setAttribute("aria-expanded", String(open)); };
  side?.addEventListener("click", () => toggleSide(!workspace.classList.contains("side-open")));
  document.addEventListener("click", event => { if (!event.target.closest(".ai-side, [data-ai-side]")) toggleSide(false); });
  document.addEventListener("keydown", event => { if (event.key === "Escape" && workspace.classList.contains("side-open")) { toggleSide(false); side.focus(); } });
  let busy = false;
  let readingHistory = false;
  const preserveReadingPosition = () => { if (busy) readingHistory = true; };
  log.addEventListener("wheel", preserveReadingPosition, { passive: true });
  log.addEventListener("touchstart", preserveReadingPosition, { passive: true });
  log.addEventListener("keydown", event => {
    if (["ArrowUp", "ArrowDown", "PageUp", "PageDown", "Home", "End"].includes(event.key)) preserveReadingPosition();
  });
  async function send(url, options, form) {
    if (busy) return;
    busy = true;
    readingHistory = false;
    const buttons = [...document.querySelectorAll("[data-ai-chat-submit] button[type=submit]")];
    buttons.forEach(button => button.disabled = true);
    log.setAttribute("aria-busy", "true");
    const waiting = document.createElement("div");
    let pendingMessage;
    let received;
    if (form === composer) {
      pendingMessage = document.createElement("div");
      pendingMessage.className = "ai-user";
      const label = document.createElement("span"); label.className = "admin-visually-hidden"; label.textContent = "You";
      const body = document.createElement("p"); body.dir = "auto"; body.textContent = input.value;
      pendingMessage.append(label, body);
      log.querySelector(".ai-welcome")?.remove();
      log.append(pendingMessage);
    }
    waiting.className = "ai-chat-thinking";
    waiting.textContent = "Looking in the database…";
    log.append(waiting);
    log.scrollTop = log.scrollHeight;
    status.textContent = "Waiting for the assistant…";
    try {
      const response = await fetch(conversationUrl(url), { ...options, credentials: "same-origin", headers: { "X-Requested-With": "XMLHttpRequest" } });
      if (response.redirected) { location.assign(response.url); return; }
      if (!response.ok) throw new Error("Request failed");
      const doc = new DOMParser().parseFromString(await response.text(), "text/html");
      const turn = doc.querySelector("[data-ai-turn]");
      if (!turn) throw new Error("Response unavailable");
      log.querySelector(".ai-welcome")?.remove();
      received = document.importNode(turn, true);
      log.append(received);
      pendingMessage?.remove();
      const error = turn.dataset.aiError === "true";
      if (!error && form === composer) { input.value = ""; fit(); }
      if (!error && form?.id === "ai-quick-form") {
        form.reset();
      }
      if (form?.action.includes("ConfirmAi")) {
        form.querySelectorAll("input[type=password]").forEach(field => field.value = "");
        form.dataset.completed = "true";
      }
      document.dispatchEvent(new Event("admin-ai-turn-added"));
      try {
        const listResponse = await fetch(conversationUrl(workspace.dataset.conversationsUrl), { credentials: "same-origin" });
        if (listResponse.ok && !listResponse.redirected) document.getElementById("ai-conversations-list").innerHTML = await listResponse.text();
      } catch { /* The saved conversation remains available on the next page visit. */ }
      status.textContent = error ? "Check the assistant’s reply." : "Enter to send · Shift+Enter for a new line";
    } catch {
      pendingMessage?.remove();
      status.textContent = "Could not reach the assistant. Your message is still here; try sending again.";
    } finally {
      waiting.remove();
      busy = false;
      log.removeAttribute("aria-busy");
      buttons.forEach(button => button.disabled = button.closest("form")?.dataset.completed === "true");
      if (!readingHistory) {
        if (received) log.scrollTop += received.getBoundingClientRect().top - log.getBoundingClientRect().top - 16;
        else log.scrollTop = log.scrollHeight;
      }
      if (form === composer) input.focus({ preventScroll: true });
    }
  }
  document.addEventListener("submit", event => {
    const form = event.target.closest("[data-ai-chat-submit]");
    if (!form) return;
    event.preventDefault();
    if (busy || !form.reportValidity()) return;
    form.closest("dialog")?.close();
    toggleSide(false);
    send(form.action, { method: "POST", body: new FormData(form) }, form);
  });
  log.addEventListener("click", event => {
    const link = event.target.closest("[data-ai-person-link], [data-ai-directory-link]");
    if (!link || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    event.preventDefault();
    send(link.href, { method: "GET" });
  });
  input.addEventListener("keydown", event => {
    if (event.key === "Enter" && !event.shiftKey && !event.isComposing) {
      event.preventDefault();
      if (!busy) composer.requestSubmit();
    }
  });
  log.scrollTop = log.scrollHeight;
});

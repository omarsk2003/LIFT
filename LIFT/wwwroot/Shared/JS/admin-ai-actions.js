"use strict";
document.addEventListener("DOMContentLoaded", () => {
  const menu = document.querySelector(".ai-actions");
  const dialog = document.getElementById("ai-action-dialog");
  const form = document.getElementById("ai-quick-form");
  const picker = document.getElementById("ai-task-picker");
  if (!menu || !dialog || !form || !picker) return;
  const titles = { create_client: "Add client", create_coach: "Add coach", create_nutritionist: "Add nutritionist", create_promo: "Create promo code" };
  const show = action => {
    document.getElementById("ai-quick-action").value = action;
    document.getElementById("ai-quick-title").textContent = titles[action];
    const groups = { account: action !== "create_promo", specialist: action === "create_coach" || action === "create_nutritionist", promo: action === "create_promo" };
    form.querySelectorAll("[data-ai-fields]").forEach(group => { group.hidden = group.disabled = !groups[group.dataset.aiFields]; });
    dialog.close();
    dialog.showModal();
    form.querySelector("fieldset:not([disabled]) input")?.focus();
  };
  picker.addEventListener("click", event => {
    const action = event.target.closest("[data-ai-task]")?.dataset.aiTask;
    if (!titles[action]) return;
    event.preventDefault();
    menu.open = false;
    show(action);
  });
  menu.querySelector("[data-ai-chat-submit]").addEventListener("submit", () => { menu.open = false; });
  document.addEventListener("click", event => { if (!menu.contains(event.target)) menu.open = false; });
  menu.addEventListener("keydown", event => { if (event.key === "Escape") { menu.open = false; menu.querySelector("summary")?.focus(); } });
  document.getElementById("ai-quick-cancel").addEventListener("click", () => dialog.close());
  const requested = document.getElementById("ai-quick-action").value;
  if (dialog.open && titles[requested]) show(requested);
});

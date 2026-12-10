"use strict";
document.addEventListener("DOMContentLoaded", () => {
  const form = document.getElementById("ai-quick-form");
  const picker = document.getElementById("ai-task-picker");
  if (!form || !picker) return;
  const titles = { create_client: "Add client", create_coach: "Add coach", create_nutritionist: "Add nutritionist", create_promo: "Create promo code" };
  picker.addEventListener("click", event => {
    const button = event.target.closest("[data-ai-task]");
    if (!button) return;
    event.preventDefault();
    const action = button.dataset.aiTask;
    if (!titles[action]) return;
    document.getElementById("ai-quick-action").value = action;
    document.getElementById("ai-quick-title").textContent = titles[action];
    form.querySelectorAll("[data-ai-fields]").forEach(group => {
      const show = group.dataset.aiFields === "promo" ? action === "create_promo" : group.dataset.aiFields === "account" ? action !== "create_promo" : action === "create_coach" || action === "create_nutritionist";
      group.hidden = !show;
      group.disabled = !show;
    });
    picker.querySelectorAll("[data-ai-task]").forEach(item => item.setAttribute("aria-expanded", String(item === button)));
    form.hidden = false;
    form.querySelector("fieldset:not([disabled]) input")?.focus();
  });
  document.getElementById("ai-quick-cancel")?.addEventListener("click", () => {
    form.hidden = true;
    const active = picker.querySelector('[aria-expanded="true"]');
    picker.querySelectorAll("[data-ai-task]").forEach(button => button.setAttribute("aria-expanded", "false"));
    active?.focus();
  });
});

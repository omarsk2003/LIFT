"use strict";
document.addEventListener("DOMContentLoaded", () => {
  const menus = [...document.querySelectorAll("[data-admin-menu]")];
  const close = () => menus.forEach(button => {
    button.setAttribute("aria-expanded", "false");
    document.getElementById(button.getAttribute("aria-controls"))?.setAttribute("hidden", "");
  });
  menus.forEach(button => button.addEventListener("click", event => {
    event.stopPropagation();
    const open = button.getAttribute("aria-expanded") !== "true";
    close();
    if (open) {
      button.setAttribute("aria-expanded", "true");
      document.getElementById(button.getAttribute("aria-controls"))?.removeAttribute("hidden");
    }
  }));
  document.addEventListener("click", event => { if (!event.target.closest(".admin-header-popover")) close(); });
  document.addEventListener("keydown", event => { if (event.key === "Escape") close(); });
  document.querySelectorAll("[data-admin-dialog-open]").forEach(button => button.addEventListener("click", () => {
    const dialog = document.getElementById(button.dataset.adminDialogOpen);
    if (!(dialog instanceof HTMLDialogElement)) return;
    button.closest("dialog")?.close();
    dialog.showModal();
    dialog.querySelector("input:not([type=hidden])")?.focus();
  }));
  document.querySelectorAll("[data-admin-dialog-close]").forEach(button => button.addEventListener("click", () => button.closest("dialog")?.close()));
  document.querySelectorAll("[data-growth-period]").forEach(button => button.addEventListener("click", () => {
    const chart = button.closest("[data-growth-chart]");
    const months = Number(button.dataset.growthPeriod);
    chart?.querySelectorAll("[data-growth-month]").forEach((item, index, all) => { item.hidden = index < all.length - months; });
    chart?.querySelectorAll("[data-growth-period]").forEach(item => item.setAttribute("aria-pressed", String(item === button)));
  }));
  document.querySelector('[data-growth-period="6"]')?.click();
  const promoList = document.getElementById("promo-list");
  if (promoList) {
    const rows = [...promoList.querySelectorAll("[data-promo-code]")];
    const applyPromoFilters = () => {
      const query = document.getElementById("promo-search").value.trim().toLowerCase();
      const plan = document.getElementById("promo-plan-filter").value;
      const direction = document.getElementById("promo-order").value === "oldest" ? 1 : -1;
      const ordered = [...rows].sort((a, b) => direction * (Number(a.dataset.promoStart) - Number(b.dataset.promoStart)));
      ordered.forEach(row => { row.hidden = !row.dataset.promoCode.toLowerCase().includes(query) || (plan !== "all" && row.dataset.promoPlan !== plan); promoList.append(row); });
      const none = document.getElementById("promo-none");
      if (none) none.hidden = rows.some(row => !row.hidden);
    };
    document.querySelectorAll("#promo-search, #promo-order, #promo-plan-filter").forEach(control => control.addEventListener(control.id === "promo-search" ? "input" : "change", applyPromoFilters));
  }
  // Approving a change needs a new specialist; declining does not.
  document.querySelectorAll("[data-change-decision]").forEach(form => {
    const choice = form.elements.ReplacementSpecialistId;
    form.querySelectorAll("button[name=Decision]").forEach(button => button.addEventListener("click", () => {
      choice.required = button.value === "complete";
      choice.setCustomValidity("");
    }));
  });
  const yearControl = document.getElementById("revenue-year");
  const periodControl = document.getElementById("revenue-month");
  const currencyControl = document.getElementById("revenue-currency");
  const applyRevenueFilters = () => {
    if (!yearControl || !periodControl || !currencyControl) return;
    const year = yearControl.value.trim();
    const period = periodControl.value.trim();
    const currency = currencyControl.value.trim().toUpperCase();
    let matched = false;
    document.querySelectorAll("[data-revenue-period]").forEach(panel => {
      const visible = panel.dataset.revenueYear === year && panel.dataset.revenuePeriod === period && panel.dataset.revenueCurrency.toUpperCase() === currency;
      panel.hidden = !visible;
      if (visible) matched = true;
    });
    const status = document.getElementById("revenue-filter-status");
    if (status) status.textContent = matched ? "Showing " + currency + " · " + (period === "all" ? "Full year" : periodControl.selectedOptions[0].textContent) + " " + year + "." : "Data is unavailable for this selection. Choose another period or currency.";
  };
  document.querySelectorAll("#revenue-year, #revenue-month, #revenue-currency").forEach(control => control.addEventListener("change", applyRevenueFilters));
  document.querySelectorAll("[data-revenue-full-year]").forEach(button => button.addEventListener("click", () => {
    periodControl.value = "all";
    applyRevenueFilters();
    periodControl.focus({ preventScroll: true });
  }));
  window.addEventListener("pageshow", applyRevenueFilters);
  applyRevenueFilters();
});

"use strict";
function initializeAdminAiCharts(root = document) {
  root.querySelectorAll(".ai-statistics").forEach(chart => {
    if (chart.dataset.initialized) return;
    const year = chart.querySelector("[data-ai-year-select]");
    const currency = chart.querySelector("[data-ai-currency-select]");
    if (!year || !currency) return;
    chart.dataset.initialized = "true";
    const update = () => chart.querySelectorAll("[data-ai-revenue-year]").forEach(panel => {
      panel.hidden = panel.dataset.aiRevenueYear !== year.value || panel.dataset.aiRevenueCurrency !== currency.value;
    });
    year.addEventListener("change", update);
    currency.addEventListener("change", update);
    update();
  });
}
document.addEventListener("DOMContentLoaded", () => initializeAdminAiCharts());
document.addEventListener("admin-ai-turn-added", () => initializeAdminAiCharts());

"use strict";
(() => {
  document.querySelectorAll("[data-meeting-dialog-open]").forEach(button => {
    button.addEventListener("click", () => {
      document.getElementById(button.dataset.meetingDialogOpen)?.showModal();
    });
  });
  document.querySelectorAll(".meeting-time-dialog").forEach(dialog => {
    dialog.querySelectorAll("[data-meeting-dialog-close]").forEach(button => {
      button.addEventListener("click", () => dialog.close());
    });
    dialog.addEventListener("click", event => {
      if (event.target !== dialog) return;
      const bounds = dialog.getBoundingClientRect();
      if (event.clientX < bounds.left || event.clientX > bounds.right || event.clientY < bounds.top || event.clientY > bounds.bottom) dialog.close();
    });
  });
  const renderTimes = () => document.querySelectorAll("[data-meeting-time]").forEach(time => {
    const value = new Date(time.dateTime);
    const locale = window.LiftLanguage?.current === "ar" ? "ar-JO" : "en-GB";
    if (!Number.isNaN(value.getTime())) time.textContent = value.toLocaleString(locale, { dateStyle: "medium", timeStyle: "short" });
  });
  renderTimes();
  window.addEventListener('lift:languagechange', renderTimes);
  document.querySelectorAll("[data-meeting-time-form]").forEach(form => {
    form.addEventListener("submit", event => {
      const local = form.querySelector("[data-meeting-local-time]");
      const date = new Date(local.value);
      if (Number.isNaN(date.getTime()) || date.getTime() <= Date.now() + 5 * 60 * 1000) {
        event.preventDefault();
        local.setCustomValidity("Choose a time at least five minutes in the future.");
        local.reportValidity();
        return;
      }
      form.querySelector('[name="ProposedStartsAt"]').value = date.toISOString();
    });
    form.querySelector("[data-meeting-local-time]").addEventListener("input", event => event.target.setCustomValidity(""));
  });
})();

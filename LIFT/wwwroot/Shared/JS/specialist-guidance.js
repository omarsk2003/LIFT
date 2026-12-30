"use strict";
(() => {
  const text = value => window.LiftLanguage?.t(value) ?? value;

  // A menu opens in the top layer, so the scrolling table cannot cut it off.
  document.querySelectorAll(".guide-menu").forEach(menu => {
    const button = document.querySelector(`[popovertarget="${menu.id}"]`);
    menu.addEventListener("toggle", event => {
      if (event.newState !== "open") return;
      const at = button.getBoundingClientRect(), box = menu.getBoundingClientRect();
      const left = document.documentElement.dir === "rtl" ? at.left : at.right - box.width;
      menu.style.left = `${Math.max(8, Math.min(left, innerWidth - box.width - 8))}px`;
      menu.style.top = `${at.bottom + box.height + 8 > innerHeight ? Math.max(8, at.top - box.height - 6) : at.bottom + 6}px`;
    });
  });
  const closeMenus = () => document.querySelectorAll(".guide-menu:popover-open").forEach(menu => menu.hidePopover());
  window.addEventListener("scroll", closeMenus, { passive: true, capture: true });

  const syncAudience = box => {
    const everyone = box.querySelector('[name="ShareWithAll"][value="true"]');
    box.querySelector(".guide-client-list").hidden = everyone.checked;
    const clients = [...box.querySelectorAll('[name="ClientIds"]')];
    clients.forEach(input => { input.disabled = everyone.checked; });
    clients[0]?.setCustomValidity(everyone.checked || clients.some(input => input.checked) ? "" : text("Choose at least one client."));
    const chosen = clients.filter(input => input.checked).length;
    box.querySelector("[data-guide-count]").textContent = chosen;
    box.querySelector("[data-guide-all]").textContent = text(clients.length > 0 && chosen === clients.length ? "Clear all" : "Select all");
  };
  document.querySelectorAll("[data-guide-audience]").forEach(box => {
    box.addEventListener("change", () => syncAudience(box));
    box.querySelector("[data-guide-all]").addEventListener("click", () => {
      const clients = [...box.querySelectorAll('[name="ClientIds"]')], check = clients.some(input => !input.checked);
      clients.forEach(input => { input.checked = check; });
      syncAudience(box);
    });
    const find = box.querySelector("[data-guide-find]");
    const filter = () => box.querySelectorAll(".guide-client").forEach(row => { row.hidden = !row.textContent.toLowerCase().includes((find?.value ?? "").trim().toLowerCase()); });
    find?.addEventListener("input", filter);
    // Enter in the search must not save the dialog.
    find?.addEventListener("keydown", event => { if (event.key === "Enter") event.preventDefault(); });
    box.closest("form").addEventListener("reset", () => setTimeout(filter));
    syncAudience(box);
  });

  const syncSource = box => {
    const link = box.querySelector('[name="VideoUrl"]'), file = box.querySelector('[name="Video"]');
    const hasLink = Boolean(link.value.trim()), hasFile = file.files.length > 0;
    link.setCustomValidity(hasLink && hasFile ? text("Choose a video file or a YouTube link, not both.") : hasLink || hasFile ? "" : text("Add a video file or a YouTube link."));
  };
  document.querySelectorAll("[data-guide-source]").forEach(box => {
    ["input", "change"].forEach(name => box.addEventListener(name, () => syncSource(box)));
    syncSource(box);
  });

  document.addEventListener("click", event => {
    const open = event.target.closest("[data-guide-open]");
    if (open) {
      closeMenus();
      const dialog = document.getElementById(open.dataset.guideOpen);
      dialog.querySelector("form")?.reset();
      if (open.dataset.id) {
        dialog.querySelector("[data-guide-id]").value = open.dataset.id;
        dialog.querySelector("[data-guide-name]").textContent = open.dataset.name;
      }
      if (open.dataset.clients !== undefined) {
        const chosen = open.dataset.clients.split(",");
        dialog.querySelector(`[name="ShareWithAll"][value="${open.dataset.all === "true"}"]`).checked = true;
        dialog.querySelectorAll('[name="ClientIds"]').forEach(input => { input.checked = chosen.includes(input.value); });
      }
      dialog.querySelectorAll("[data-guide-audience]").forEach(syncAudience);
      dialog.querySelectorAll("[data-guide-source]").forEach(syncSource);
      dialog.showModal();
    }
    if (event.target.closest("[data-guide-close]") || event.target.matches(".guide-dialog")) event.target.closest("dialog").close();
  });

  document.querySelectorAll("[data-guide-remove]").forEach(form => form.addEventListener("submit", async event => {
    if (form.dataset.confirmed || !window.LiftNotice) return;
    event.preventDefault();
    closeMenus();
    if (!await window.LiftNotice.confirm(text("Your clients will no longer see it. This cannot be undone."),
      { title: text("Remove this item?"), cancelText: text("Cancel"), confirmText: text("Remove") })) return;
    form.dataset.confirmed = "true";
    form.submit();
  }));

  const search = document.querySelector("[data-guide-search]");
  search?.addEventListener("input", () => {
    const wanted = search.value.trim().toLowerCase();
    let found = 0;
    document.querySelectorAll("[data-guide-row]").forEach(row => {
      row.hidden = !row.textContent.toLowerCase().includes(wanted);
      if (!row.hidden) found++;
    });
    document.querySelector("[data-guide-nothing]").hidden = found > 0;
  });
})();

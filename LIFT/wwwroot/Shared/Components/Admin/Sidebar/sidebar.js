"use strict";

(() => {
  const icons = {
    overview: '<rect x="3" y="3" width="7" height="7" rx="1"/><rect x="14" y="3" width="7" height="7" rx="1"/><rect x="3" y="14" width="7" height="7" rx="1"/><rect x="14" y="14" width="7" height="7" rx="1"/>',
    clients: '<circle cx="9" cy="8" r="3"/><path d="M3 20v-2a6 6 0 0 1 12 0v2"/><path d="M17 5a3 3 0 0 1 0 6M17 14a5 5 0 0 1 4 5v1"/>',
    specialists: '<path d="M12 21s8-4 8-10V5l-8-3-8 3v6c0 6 8 10 8 10Z"/><path d="M9 11h6m-3-3v6"/>',
    admins: '<circle cx="12" cy="8" r="4"/><path d="M4 21v-2a8 8 0 0 1 16 0v2M18 4l1-2 1 2"/>',
    changes: '<path d="M4 7h15m-4-4 4 4-4 4M20 17H5m4-4-4 4 4 4"/>',
    ai: '<path d="m12 2 2.2 6.8L21 11l-6.8 2.2L12 20l-2.2-6.8L3 11l6.8-2.2L12 2Z"/>',
    finance: '<path d="M3 3v18h18M7 16v-4M12 16V8M17 16V5"/>',
    subscriptions: '<rect x="3" y="5" width="18" height="14" rx="2"/><path d="M3 10h18M7 15h4"/>',
    messages: '<rect x="3" y="5" width="18" height="14" rx="2"/><path d="m4 7 8 6 8-6"/>',
    profile: '<circle cx="12" cy="8" r="4"/><path d="M4 21v-2a8 8 0 0 1 16 0v2"/>',
    nutrition: '<path d="M12 8c-2-2.4-7-1.6-7 4 0 4.500 3 9 5.200 9 .8 0 1.100-.5 1.800-.5s1 .5 1.800.5C16 21 19 16.500 19 12c0-5.600-5-6.400-7-4ZM12 8c0-2.500 1-4.200 3-5"/>',
    notifications: '<path d="M18 8a6 6 0 0 0-12 0c0 7-3 7-3 9h18c0-2-3-2-3-9M10 21h4"/>',
    calendar: '<rect x="3" y="5" width="18" height="16" rx="2"/><path d="M3 10h18M8 3v4M16 3v4"/>',
    video: '<rect x="2" y="6" width="13" height="12" rx="2"/><path d="m15 11 6-4v10l-6-4"/>',
    workout: '<path d="M7 7v10M17 7v10M4 9.5v5M20 9.5v5M7 12h10"/>',
    progress: '<path d="m3 17 6-6 4 4 8-9M15 6h6v6"/>',
    invoice: '<path d="M6 3h12v18l-3-2-3 2-3-2-3 2V3ZM9 8h6M9 12h6"/>',
    chevron: '<path d="m9 18 6-6-6-6"/>'
  };
  icons.feedback = '<path d="M21 11.5a8.4 8.4 0 0 1-.9 3.8 8.5 8.5 0 0 1-7.6 4.7 8.4 8.4 0 0 1-3.8-.9L3 21l1.9-5.7a8.4 8.4 0 0 1-.9-3.8 8.5 8.5 0 0 1 4.7-7.6 8.4 8.4 0 0 1 3.8-.9h.5a8.5 8.5 0 0 1 8 8v.5Z"/><path d="M8 10h8M8 14h5"/>';
  const icon = key => `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${icons[key]}</svg>`;
  // Hidden from the menu on request; the page still works at its address. To show it again, add this under "People & access":
  // ["/Admin/AdminAccounts", "Admins", "admins"]
  const adminItems = [
    { group: "Workspace", links: [["/Admin", "Overview", "overview"], ["/Admin/AiAssistant", "AI assistant", "ai"], ["/Admin/Notifications", "Notifications", "notifications"]] },
    { group: "People & access", links: [["/Admin/Clients", "Clients", "clients"], ["/Admin/Specialists", "Coaches & nutritionists", "specialists"], ["/Admin/AdminChanges", "Change requests", "changes"]] },
    { group: "Platform", links: [["/Admin/Subscriptions", "Subscriptions", "subscriptions"], ["/Admin/Finance", "Financial reports", "finance"], ["/Admin/Support", "Messages", "messages"], ["/Admin/Feedback", "Client feedback", "feedback"]] },
    { group: "Account", links: [["/Admin/Profile", "My profile", "profile"]] }
  ];
  const coachItems = [
    { group: "Workspace", links: [["/Coach", "Overview", "overview"], ["/Coach/MyClients", "My clients", "clients"], ["/Coach/Guidance", "Exercise coaching", "workout"]] },
    { group: "Communication", links: [["/Coach/Messages", "Messages", "messages"], ["/Coach/Meetings", "Meetings", "video"]] },
    { group: "Account", links: [["/Coach/Earnings", "My earnings", "finance"], ["/Coach/Profile", "My profile", "profile"]] }
  ];
  const nutritionItems = [
    { group: "Workspace", links: [["/Nutritionist", "Overview", "overview"], ["/Nutritionist/MyClients", "My clients", "clients"], ["/Nutritionist/Guidance", "Nutrition guidance", "nutrition"]] },
    { group: "Communication", links: [["/Nutritionist/Messages", "Messages", "messages"], ["/Nutritionist/Meetings", "Meetings", "video"]] },
    { group: "Account", links: [["/Nutritionist/Earnings", "My earnings", "finance"], ["/Nutritionist/Profile", "My profile", "profile"]] }
  ];
  const clientItems = [
    { group: "Workspace", links: [["/Client", "Overview", "overview"]] },
    { group: "My plan", links: [["/Client/Workout", "Workout", "workout"], ["/Client/Nutrition", "Nutrition", "nutrition"], ["/Client/FoodHistory", "Food & workout calendar", "calendar"], ["/Client/Progress", "Progress", "progress"], ["/Client/AiAssistant", "AI assistant", "ai"]] },
    { group: "Communication", links: [["/Client/Messages", "Messages", "messages"], ["/Client/Meetings", "Meetings", "video"], ["/Client/Notifications", "Notifications", "notifications"], ["/Client/Feedback", "My feedback", "feedback"]] },
    { group: "Membership", links: [["/Client/Subscription", "Subscription", "subscriptions"], ["/Client/Billing", "Billing & invoices", "invoice"]] }
  ];

  class LiftAdminSidebar extends HTMLElement {
    connectedCallback() {
      const path = location.pathname.toLowerCase();
      const role = this.dataset.role;
      const items = role === "coach" ? coachItems : role === "nutritionist" ? nutritionItems : role === "client" ? clientItems : adminItems;
      const clientCurrent = path.includes("/profile") ? "profile" : (path.includes("/billing") || path.includes("/invoice")) ? "invoice" : path.includes("/subscription") || path.includes("/specialists") ? "subscriptions"
        : path.includes("/workout") ? "workout" : path.includes("/nutrition") ? "nutrition" : path.includes("/foodhistory") ? "calendar"
        : path.includes("/progress") ? "progress" : path.includes("/aiassistant") ? "ai"
        : path.includes("/feedback") ? "feedback" : path.includes("/messages") ? "messages" : path.includes("/meetings") ? "video"
        : path.includes("/notifications") ? "notifications" : "overview";
      const current = role === "client" ? clientCurrent : path.includes("/profile") ? "profile"
        : path.includes("/aiassistant") ? "ai"
        : path.includes("/myclients") || path.includes("/coach/client") || path.includes("/nutritionist/client") ? "clients"
        : path.includes("/guidance") ? (role === "nutritionist" ? "nutrition" : "workout")
        : path.includes("/finance") ? "finance"
        : path.includes("/earnings") ? "finance"
        : path.includes("/feedback") ? "feedback" : path.includes("/messages") ? "messages"
        : path.includes("/meetings") ? "video"
        : path.includes("/clients") ? "clients"
        : path.includes("/specialists") ? "specialists"
        : path.includes("/adminaccounts") ? "admins"
        : path.includes("/adminchanges") ? "changes"
        : path.includes("/notifications") ? "notifications"
        : path.includes("/subscriptions") ? "subscriptions"
        : path.includes("/support") ? "messages"
        : path.includes("/review") ? "specialists"
        : location.hash === "#accounts" ? "clients"
        : location.hash === "#specialists" ? "specialists" : "overview";
      const item = ([href, label, key]) => `<a class="lift-side-link${current === key ? " current" : ""}" href="${href}" title="${label}" aria-label="${label}"${current === key ? ' aria-current="page"' : ""}>${icon(key)}<span class="lift-side-label">${label}</span></a>`;
      this.innerHTML = `<aside class="admin-sidebar" id="admin-sidebar" aria-label="Workspace navigation"><nav aria-label="Workspace pages">${items.map(group => `<div class="lift-side-group"><p class="lift-side-heading">${group.group}</p>${group.links.map(item).join("")}</div>`).join("")}</nav><button class="lift-side-collapse" type="button" aria-label="Expand sidebar" aria-expanded="false" title="Expand sidebar">${icon("chevron")}<span class="lift-side-label">Collapse menu</span></button></aside>`;
      const shell = this.closest(".admin-shell");
      const button = this.querySelector(".lift-side-collapse");
      const menuToggle = document.querySelector(".admin-menu-toggle");
      const setExpanded = value => {
        this.dataset.expanded = String(value);
        shell?.classList.toggle("sidebar-expanded", value);
        shell?.classList.toggle("sidebar-collapsed", !value);
        menuToggle?.setAttribute("aria-expanded", String(value));
        button?.setAttribute("aria-expanded", String(value));
        button?.setAttribute("aria-label", value ? "Collapse sidebar" : "Expand sidebar");
        button?.setAttribute("title", value ? "Collapse sidebar" : "Expand sidebar");
      };
      // Desktop navigation expands on hover; smaller screens use the menu buttons.
      const wideLayout = window.matchMedia("(min-width: 1101px)");
      const syncLayout = () => setExpanded(false);
      syncLayout();
      wideLayout.addEventListener("change", syncLayout);
      this.addEventListener("mouseenter", () => { if (wideLayout.matches) setExpanded(true); });
      this.addEventListener("mouseleave", () => { if (wideLayout.matches) setExpanded(false); });
      this.addEventListener("focusin", () => { if (wideLayout.matches) setExpanded(true); });
      this.addEventListener("focusout", event => {
        if (wideLayout.matches && !this.contains(event.relatedTarget)) setExpanded(false);
      });
      const toggle = () => setExpanded(this.dataset.expanded !== "true");
      button?.addEventListener("click", toggle);
      menuToggle?.addEventListener("click", toggle);
      document.addEventListener("click", event => {
        if (!wideLayout.matches && this.dataset.expanded === "true" && !this.contains(event.target) && !menuToggle?.contains(event.target)) setExpanded(false);
      });
      document.addEventListener("keydown", event => {
        if (event.key !== "Escape" || wideLayout.matches || this.dataset.expanded !== "true") return;
        setExpanded(false);
        (menuToggle?.offsetParent ? menuToggle : button)?.focus();
      });
      this.querySelectorAll(".lift-side-link").forEach(link => link.addEventListener("click", () => {
        if (location.pathname.toLowerCase() === "/admin" && link.hash) {
          this.querySelectorAll(".lift-side-link").forEach(item => { item.classList.remove("current"); item.removeAttribute("aria-current"); });
          link.classList.add("current"); link.setAttribute("aria-current", "page");
        }
        this.classList.remove("open");
        if (!wideLayout.matches) setExpanded(false);
      }));
    }
  }
  if (!customElements.get("lift-admin-sidebar")) customElements.define("lift-admin-sidebar", LiftAdminSidebar);
})();


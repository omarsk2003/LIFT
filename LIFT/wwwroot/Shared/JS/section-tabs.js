// Pages split into sections: one is open at a time. The address names it, so a link or a save can return to it.
(() => {
  const panels = [...document.querySelectorAll('[data-profile-panel]')];
  const tabs = [...document.querySelectorAll('[data-profile-tab]')];
  if (!tabs.length || !panels.length) return;
  tabs.forEach(tab => { tab.hidden = !panels.some(panel => '#' + panel.id === tab.hash); });
  const show = id => {
    if (!panels.some(panel => panel.id === id)) return false;
    panels.forEach(panel => { panel.hidden = panel.id !== id; });
    tabs.forEach(tab => { if (tab.hash === '#' + id) tab.setAttribute('aria-current', 'true'); else tab.removeAttribute('aria-current'); });
    return true;
  };
  const named = () => { try { return location.hash.length > 1 ? document.getElementById(decodeURIComponent(location.hash.slice(1))) : null; } catch { return null; } };
  const target = named(), linked = target?.closest('[data-profile-panel]');
  const problem = panels.find(panel => panel.querySelector('.account-error:not([hidden]), .validation-summary-errors'));
  const first = document.querySelector('[data-default-section]')?.dataset.defaultSection;
  show((problem || linked)?.id) || show(first) || show(panels[0].id);
  if (linked) window.addEventListener('load', () => setTimeout(() => {
    // Something inside the section was linked: go to it. Otherwise keep a saved message in view.
    if (target !== linked) target.scrollIntoView({ block: 'start', behavior: 'instant' });
    else if (innerWidth <= 1000 && !document.querySelector('.admin-notice')) linked.scrollIntoView({ block: 'start', behavior: 'instant' });
    else scrollTo({ top: 0, behavior: 'instant' });
  }), { once: true });
  tabs.forEach(tab => tab.addEventListener('click', event => { event.preventDefault(); show(tab.hash.slice(1)); history.replaceState(null, '', tab.hash); }));
  window.addEventListener('hashchange', () => { const panel = named()?.closest('[data-profile-panel]'); if (panel) show(panel.id); });
  // A field that stops the save may sit in a closed section: open it so the browser can point to it.
  let checking = false;
  document.addEventListener('invalid', event => {
    const panel = event.target.closest('[data-profile-panel]');
    if (checking || !panel) return;
    checking = true; setTimeout(() => { checking = false; });
    if (panel.hidden) show(panel.id);
  }, true);
  document.addEventListener('lift:section', event => show(event.detail));
})();

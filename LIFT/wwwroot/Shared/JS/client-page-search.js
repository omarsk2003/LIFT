"use strict";
(() => {
  const form = document.querySelector('.client-page-search');
  if (!form) return;
  const input = form.querySelector('input');
  const results = form.querySelector('.client-search-results');
  const links = [...results.querySelectorAll('a')];
  const close = () => { results.hidden = true; input.setAttribute('aria-expanded', 'false'); };
  const filter = () => {
    const query = input.value.trim().toLowerCase();
    const words = query.split(/\s+/);
    links.forEach(link => {
      const searchable = `${link.dataset.keywords} ${link.textContent}`.toLowerCase();
      link.hidden = !query || !words.every(word => searchable.includes(word));
    });
    results.querySelector('p').hidden = links.some(link => !link.hidden);
    results.hidden = !query;
    input.setAttribute('aria-expanded', String(!!query));
  };
  input.addEventListener('input', filter);
  input.addEventListener('focus', filter);
  window.addEventListener('lift:languagechange', () => { if (input.value) filter(); });
  form.addEventListener('submit', event => {
    event.preventDefault();
    filter();
    const match = links.find(link => !link.hidden);
    if (match) window.location.assign(match.href);
  });
  form.addEventListener('keydown', event => {
    if (event.key === 'Escape') { close(); input.focus(); }
    if (event.key === 'ArrowDown' && event.target === input) {
      const match = links.find(link => !link.hidden);
      if (match && !results.hidden) { event.preventDefault(); match.focus(); }
    }
  });
  document.addEventListener('click', event => { if (!form.contains(event.target)) close(); });
  form.addEventListener('focusout', event => { if (!form.contains(event.relatedTarget)) close(); });
})();

// Calendar: "Add food" is a button too, like adding an exercise. Runs before the popup conversion below.
(() => {
  const form = document.querySelector('.client-workspace .food-history .history-panel > form.history-form');
  const heading = form?.previousElementSibling;
  if (heading?.tagName !== 'H3') return;
  const details = document.createElement('details');
  const summary = document.createElement('summary');
  summary.textContent = heading.textContent.trim();
  heading.replaceWith(details);
  details.append(summary, form);
})();

// Client pages: anything that used to expand in place opens in a popup instead.
// The popup stays where the <details> was, so forms keep their fields and tokens.
(() => {
  const make = (tag, className, text) => {
    const node = document.createElement(tag);
    if (className) node.className = className;
    if (text) node.textContent = text;
    return node;
  };
  document.querySelectorAll('.client-workspace .admin-page details').forEach((details, index) => {
    if (details.closest('.plan-preview')) return;
    const summary = details.querySelector(':scope > summary');
    if (!summary) return;
    const label = summary.cloneNode(true);
    label.querySelectorAll('[aria-hidden="true"]').forEach(node => node.remove());
    const title = label.textContent.trim();

    const host = make('div', `lift-popup-host ${details.className}`);
    const trigger = make('button', 'lift-popup-trigger', title);
    trigger.type = 'button';
    trigger.setAttribute('aria-haspopup', 'dialog');
    const dialog = make('dialog', 'lift-popup');
    const heading = make('h2', '', details.dataset.popupTitle || title);
    heading.id = `lift-popup-title-${index}`;
    dialog.setAttribute('aria-labelledby', heading.id);
    const close = make('button', 'lift-popup-close', '×');
    close.type = 'button';
    close.setAttribute('aria-label', 'Close');
    const head = make('div', 'lift-popup-head');
    head.append(heading, close);
    const body = make('div', 'lift-popup-body');
    summary.remove();
    body.append(...details.childNodes);
    dialog.append(head, body);
    if (!body.querySelector('button[type="submit"], button:not([type])')) {
      const done = make('button', `lift-popup-done${details.dataset.popupDone ? '' : ' secondary-action'}`, details.dataset.popupDone || 'Close');
      done.type = 'button';
      done.addEventListener('click', () => dialog.close());
      dialog.append(done);
    }
    host.append(trigger, dialog);
    details.replaceWith(host);

    const open = () => {
      if (dialog.open) return;
      dialog.showModal();
      // With a keyboard, start in the first field; on a phone that would cover the dialog with the on-screen keyboard.
      if (matchMedia('(pointer: fine)').matches) body.querySelector('input:not([type=hidden]), select, textarea')?.focus();
    };
    trigger.addEventListener('click', open);
    close.addEventListener('click', () => dialog.close());
    dialog.querySelectorAll('[data-popup-close]').forEach(button => button.addEventListener('click', () => dialog.close()));
    dialog.addEventListener('click', event => { if (event.target === dialog) dialog.close(); });
    dialog.addEventListener('invalid', open, true); // never hide a validation message
  });
})();

// Calendar: the chosen day's records and forms open in a popup instead of sitting below the calendar.
(() => {
  const history = document.querySelector('.client-workspace .food-history');
  const panel = history?.querySelectorAll('.history-grid > .history-panel')[1];
  if (!panel) return;
  const key = 'lift-open-day';
  const dialog = document.createElement('dialog');
  dialog.className = 'lift-popup lift-day-popup';
  const title = panel.querySelector(':scope > h2');
  dialog.setAttribute('aria-label', title?.textContent.trim() || 'Day details');
  const head = document.createElement('div');
  head.className = 'lift-popup-head';
  const close = document.createElement('button');
  close.type = 'button';
  close.className = 'lift-popup-close';
  close.setAttribute('aria-label', 'Close');
  close.textContent = '×';
  if (title) head.append(title);
  head.append(close);
  // Save and error messages belong where the person is looking.
  const notices = [...document.querySelectorAll('.admin-page > .admin-notice')];
  dialog.append(head, panel);
  history.append(dialog);
  history.classList.add('has-day-popup');

  close.addEventListener('click', () => dialog.close());
  dialog.addEventListener('click', event => { if (event.target === dialog) dialog.close(); });

  // Picking a day (or saving inside the popup) reloads the page; remember to open it again.
  const remember = () => sessionStorage.setItem(key, '1');
  history.querySelectorAll('a.history-day, .history-calendar ~ p a').forEach(link => link.addEventListener('click', remember));
  dialog.addEventListener('submit', remember);
  if (sessionStorage.getItem(key)) {
    sessionStorage.removeItem(key);
    panel.prepend(...notices);
    dialog.showModal();
  }
})();

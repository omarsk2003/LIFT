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
    links.forEach(link => { link.hidden = !query || !words.every(word => link.dataset.keywords.includes(word)); });
    results.querySelector('p').hidden = links.some(link => !link.hidden);
    results.hidden = !query;
    input.setAttribute('aria-expanded', String(!!query));
  };
  input.addEventListener('input', filter);
  input.addEventListener('focus', filter);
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

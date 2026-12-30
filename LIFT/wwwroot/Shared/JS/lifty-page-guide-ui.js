(() => {
  const launcher = document.querySelector('.client-workspace .lifty-launcher');
  const panel = document.querySelector('.lifty-page-guide');
  const main = document.querySelector('main');
  if (!launcher || !panel || !main || !globalThis.LiftyPageGuides) return;
  const content = panel.querySelector('[data-lifty-content]');
  const closeButton = panel.querySelector('[data-lifty-close]');
  let language = globalThis.LiftLanguage?.current || document.documentElement.lang || 'en';
  const guide = globalThis.LiftyPageGuides.forPath(location.pathname);
  const text = value => value[language === 'ar' ? 0 : 1];
  const visible = element => element && element.getClientRects().length && !element.closest('[hidden],dialog:not([open])');
  let restoreHighlight = () => {};
  let openedManually = false;
  function open(moveFocus) {
    restoreHighlight(); render(); panel.hidden = false; launcher.setAttribute('aria-expanded', 'true');
    panel.scrollTop = 0;
    if (moveFocus) closeButton.focus();
  }
  function close(returnFocus = true) {
    panel.hidden = true; launcher.setAttribute('aria-expanded', 'false');
    if (returnFocus) launcher.focus();
  }
  function show(element) {
    restoreHighlight(); close(false);
    element.classList.add('lifty-highlight');
    const previous = element.getAttribute('tabindex');
    if (!element.matches('a,button,input,select,textarea')) element.tabIndex = -1;
    element.scrollIntoView({ behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'instant' : 'smooth', block: 'center' });
    element.focus({ preventScroll: true });
    let timer;
    restoreHighlight = () => {
      clearTimeout(timer); element.classList.remove('lifty-highlight');
      if (previous === null) element.removeAttribute('tabindex');
      else element.setAttribute('tabindex', previous);
    };
    timer = setTimeout(restoreHighlight, 6000);
  }
  function render() {
    panel.lang = language; panel.dir = language === 'ar' ? 'rtl' : 'ltr';
    panel.querySelector('#lifty-guide-title').textContent = language === 'ar' ? 'Lifty · دليل الصفحة' : 'Lifty · Page guide';
    const heading = document.createElement('h2'); heading.textContent = text(guide.title);
    const description = document.createElement('p'); description.textContent = text(guide.description);
    const stepsTitle = document.createElement('h3'); stepsTitle.textContent = language === 'ar' ? 'كيف تستخدم هذه الصفحة؟' : 'How to use this page';
    const steps = document.createElement('ol'); steps.className = 'lifty-guide-steps';
    for (const step of guide.steps) {
      const target = step.selector ? [...main.querySelectorAll(step.selector)].find(visible) : null;
      if (step.selector && !target) continue;
      const item = document.createElement('li');
      const body = document.createElement('p'); body.textContent = text(step.body); item.append(body);
      if (target) {
        const button = document.createElement('button'); button.type = 'button';
        button.textContent = language === 'ar' ? 'انتقل إلى القسم' : 'Go to section';
        button.setAttribute('aria-label', `${button.textContent}: ${body.textContent}`);
        button.addEventListener('click', () => show(target)); item.append(button);
      }
      steps.append(item);
    }
    content.replaceChildren(heading, description, stepsTitle, steps);
    panel.querySelector('[data-lifty-reminder]').textContent = language === 'ar'
      ? 'يمكنك إغلاق هذا الدليل بعد الاطلاع عليه، وإعادة فتحه في أي وقت عبر أيقونة Lifty أسفل الصفحة.'
      : 'You can close this guide after reviewing it and reopen it anytime using the Lifty icon at the bottom of the page.';
    panel.querySelector('[data-lifty-assistant]').textContent = language === 'ar'
      ? 'للأسئلة عن خطتك، افتح مساعد Lifty' : 'For questions about your plan, open the full Lifty assistant';
  }
  launcher.addEventListener('click', () => {
    openedManually = true;
    if (!panel.hidden) { close(); return; }
    open(true);
  });
  closeButton.addEventListener('click', () => close());
  window.addEventListener('lift:languagechange', event => { language = event.detail.language; render(); });
  panel.addEventListener('keydown', event => { if (event.key === 'Escape') close(); });
  async function firstVisit() {
    const page = panel.dataset.pageKey;
    if (!globalThis.LiftyPageGuides.importantPages.includes(page)) return;
    // Do not interrupt a form or a dialog the client is already using.
    if (document.querySelector('dialog[open]') || document.activeElement?.matches('input,textarea,select')) return;
    const data = new FormData();
    data.set('page', page);
    data.set('__RequestVerificationToken', panel.querySelector('[name="__RequestVerificationToken"]').value);
    try {
      const response = await fetch(panel.dataset.firstVisitUrl, {
        method: 'POST', body: data, credentials: 'same-origin', headers: { Accept: 'application/json' }
      });
      if (!response.ok || !(response.headers.get('content-type') || '').includes('application/json')) return;
      const result = await response.json();
      if (result.show && !openedManually && !document.querySelector('dialog[open]') &&
          !document.activeElement?.matches('input,textarea,select')) open(false);
    } catch { /* The guide remains available from the launcher if persistence is unavailable. */ }
  }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', firstVisit, { once: true });
  else firstVisit();
})();

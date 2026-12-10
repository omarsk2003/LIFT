"use strict";
(() => {
  const setup = () => {
    const main = document.querySelector('.client-workspace #main');
    if (!main || !window.IntersectionObserver || !Element.prototype.animate) return;
    const motion = window.matchMedia('(prefers-reduced-motion: reduce)');
    const seen = new WeakSet();
    const counted = new WeakSet();
    const running = new Set();
    const easing = 'cubic-bezier(.22,1,.36,1)';
    const animate = (element, frames, options) => {
      if (motion.matches) return;
      const animation = element.animate(frames, { duration: 650, easing, ...options });
      running.add(animation);
      animation.finished.then(() => running.delete(animation), () => running.delete(animation));
    };
    const count = element => {
      if (motion.matches || counted.has(element)) return;
      counted.add(element);
      const original = element.textContent.trim();
      if (!/^\d+(\.\d+)?$/.test(original) || Number(original) === 0) return;
      const decimals = original.includes('.') ? original.split('.')[1].length : 0;
      const accessible = document.createElement('span');
      accessible.className = 'client-motion-sr';
      accessible.textContent = original;
      const visual = document.createElement('span');
      visual.setAttribute('aria-hidden', 'true');
      visual.textContent = (0).toFixed(decimals);
      element.replaceChildren(accessible, visual);
      const start = performance.now();
      const tick = now => {
        if (!visual.isConnected) return;
        const progress = motion.matches || document.hidden ? 1 : Math.min((now - start) / 850, 1);
        visual.textContent = progress === 1 ? original : (Number(original) * (1 - Math.pow(1 - progress, 3))).toFixed(decimals);
        if (progress < 1) requestAnimationFrame(tick);
      };
      requestAnimationFrame(tick);
    };
    const reveal = (element, delay) => {
      if (motion.matches) return;
      element.querySelectorAll('polyline').forEach(line => {
        const length = line.getTotalLength();
        if (length > 0) animate(line, [{ strokeDasharray: `${length}`, strokeDashoffset: length }, { strokeDasharray: `${length}`, strokeDashoffset: 0 }], { duration: 1100, delay: delay + 100 });
      });
      if (element.matches('[role="progressbar"], .progress-bar-fill, .progress-fill')) {
        animate(element, [{ transform: 'scaleX(0)', transformOrigin: 'left' }, { transform: 'scaleX(1)', transformOrigin: 'left' }], { duration: 900, delay });
      }
    };
    const observer = new IntersectionObserver(entries => {
      const visible = entries.filter(entry => entry.isIntersecting);
      visible.forEach((entry, index) => {
        observer.unobserve(entry.target);
        reveal(entry.target, Math.min(index * 65, 260));
      });
    }, { threshold: 0, rootMargin: '0px 0px -20px 0px' });
    const collect = () => {
      main.querySelectorAll('.coach-metric > strong, .dashboard-week-totals strong').forEach(count);
      const candidates = [...main.querySelectorAll('.dashboard-weight-chart, .progress-line-chart, [role="progressbar"], .progress-bar-fill, .progress-fill')];
      candidates.filter(element => !element.closest('dialog')).forEach(element => {
        if (seen.has(element)) return;
        seen.add(element);
        observer.observe(element);
      });
    };
    collect();
    const updates = new MutationObserver(records => {
      if (records.some(record => record.type === 'childList' && [...record.addedNodes].some(node => node.nodeType === 1))) collect();
      records.filter(record => record.type === 'attributes' && record.target.matches('dialog[open]')).forEach(record => {
        animate(record.target, [{ opacity: 0, transform: 'translateY(16px) scale(.97)' }, { opacity: 1, transform: 'translateY(0) scale(1)' }], { duration: 320 });
      });
    });
    updates.observe(main, { subtree: true, childList: true, attributes: true, attributeFilter: ['open'] });
    motion.addEventListener('change', () => {
      if (motion.matches) running.forEach(animation => animation.cancel());
    });
  };
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', setup, { once: true });
  else setup();
})();

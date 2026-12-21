"use strict";
(() => {
  const reduced = matchMedia("(prefers-reduced-motion: reduce)");
  // Visible-first enhancement: no content waits for JavaScript or animation.
  const active = new Set();
  if ("IntersectionObserver" in window && Element.prototype.animate && !reduced.matches) {
    const observer = new IntersectionObserver(entries => {
      entries.forEach(entry => {
        if (!entry.isIntersecting) return;
        observer.unobserve(entry.target);
        if (reduced.matches) return;
        const animation = entry.target.animate([{ opacity: .5, transform: "translateY(20px)" }, { opacity: 1, transform: "none" }], { duration: 620, easing: "cubic-bezier(.22,1,.36,1)" });
        active.add(animation);
        animation.finished.then(() => active.delete(animation), () => active.delete(animation));
      });
    }, { threshold: 0.12 });
    document.querySelectorAll("[data-public-reveal], .followup-heading, .about-copy, .real-life-heading").forEach(node => observer.observe(node));
    reduced.addEventListener("change", () => {
      if (reduced.matches) { observer.disconnect(); active.forEach(animation => animation.cancel()); active.clear(); }
    });
    window.addEventListener("pagehide", () => { observer.disconnect(); active.forEach(animation => animation.cancel()); });
  }
  document.addEventListener("visibilitychange", () => {
    if (document.hidden) document.querySelectorAll("video").forEach(video => video.pause());
  });
})();

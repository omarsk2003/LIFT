"use strict";
(() => {
  const dialog = document.getElementById("plan-video-dialog");
  if (!dialog || typeof dialog.showModal !== "function") return; // The link still opens YouTube.
  const frame = dialog.querySelector(".plan-video-frame");
  const title = dialog.querySelector("#plan-video-title");
  const external = dialog.querySelector(".plan-video-external");

  document.addEventListener("click", event => {
    const link = event.target.closest("[data-plan-video], [data-plan-video-file]");
    if (!link || event.ctrlKey || event.metaKey || event.shiftKey) return;
    event.preventDefault();
    // The player is created only when asked for, so the table loads no videos.
    const file = link.dataset.planVideoFile;
    const player = document.createElement(file ? "video" : "iframe");
    if (file) {
      player.src = file; player.controls = true; player.autoplay = true; player.playsInline = true;
    } else {
      player.src = `https://www.youtube-nocookie.com/embed/${encodeURIComponent(link.dataset.planVideo)}?autoplay=1`;
      player.allow = "autoplay; encrypted-media; picture-in-picture; fullscreen";
      player.allowFullscreen = true;
      player.referrerPolicy = "strict-origin-when-cross-origin";
    }
    player.title = link.dataset.planVideoName;
    external.hidden = Boolean(file);
    frame.replaceChildren(player);
    title.textContent = link.dataset.planVideoName;
    external.href = link.href;
    dialog.showModal();
  });
  dialog.addEventListener("click", event => {
    if (event.target === dialog || event.target.closest("[data-plan-video-close]")) dialog.close();
  });
  dialog.addEventListener("close", () => frame.replaceChildren());
})();

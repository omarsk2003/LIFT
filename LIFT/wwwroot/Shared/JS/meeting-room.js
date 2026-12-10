"use strict";
(() => {
  const container = document.getElementById("meet");
  const status = document.getElementById("meeting-status");
  if (typeof JitsiMeetExternalAPI !== "function") {
    status.textContent = "The video service could not load. Check your connection, reload, or use the meeting link below.";
    return;
  }
  try {
    const api = new JitsiMeetExternalAPI("meet.jit.si", {
      roomName: container.dataset.room,
      width: "100%",
      height: Math.max(400, Math.min(window.innerHeight * .7, 760)),
      parentNode: container,
      userInfo: { displayName: container.dataset.displayName }
    });
    api.addListener("videoConferenceJoined", () => { status.textContent = "You are in the meeting."; });
    api.addListener("readyToClose", () => { status.textContent = "You left the meeting. Return to Meetings when you are finished."; });
    window.addEventListener("pagehide", () => api.dispose(), { once: true });
  } catch {
    status.textContent = "The video meeting could not start. Reload or use the meeting link below.";
  }
})();

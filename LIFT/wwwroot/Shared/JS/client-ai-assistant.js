(() => {
  const thread = document.getElementById('ai-thread');
  if (thread) thread.scrollTop = thread.scrollHeight;
  document.querySelectorAll('[data-ai-open]').forEach(button => button.addEventListener('click', () => document.getElementById(button.dataset.aiOpen)?.showModal()));
  document.querySelectorAll('.ai-action-dialog').forEach(dialog => {
    dialog.querySelector('[data-ai-close]')?.addEventListener('click', () => dialog.close());
    dialog.addEventListener('click', event => { if(event.target === dialog) { const bounds = dialog.getBoundingClientRect(); if(event.clientX < bounds.left || event.clientX > bounds.right || event.clientY < bounds.top || event.clientY > bounds.bottom) dialog.close(); } });
  });
  const form = document.getElementById('ai-chat-form');
  if (!form) return;
  const message = document.getElementById('ai-message');
  const attachment = document.getElementById('ai-attachment');
  const fileName = document.getElementById('ai-file-name');
  const button = form.querySelector('button[type="submit"]');
  attachment.addEventListener('change', () => {
    const file = attachment.files?.[0];
    fileName.textContent = file ? `${file.name} · ${(file.size / 1024 / 1024).toFixed(1)} MB` : 'PNG, JPG, WebP, PDF or text · 5 MB max';
  });
  form.addEventListener('submit', event => {
    const file = attachment.files?.[0];
    if (!message.value.trim() && !file) { event.preventDefault(); message.focus(); return; }
    if (file && file.size > 5 * 1024 * 1024) { event.preventDefault(); fileName.textContent = 'Choose a file smaller than 5 MB.'; return; }
    button.disabled = true;
    button.textContent = 'Sending…';
  });
})();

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
  const addMessage = (text, fromUser) => {
    thread?.querySelector('.ai-empty')?.remove();
    const article = document.createElement('article');
    article.className = `ai-message ai-message-${fromUser ? 'user' : 'assistant'}`;
    const avatar = document.createElement('div');
    avatar.className = 'ai-avatar';
    avatar.setAttribute('aria-hidden', 'true');
    avatar.textContent = fromUser ? 'YOU' : '✳';
    const bubble = document.createElement('div');
    bubble.className = 'ai-bubble';
    const name = document.createElement('strong');
    name.textContent = fromUser ? 'You' : 'LIFT AI';
    const content = document.createElement('p');
    content.dir = 'auto';
    content.textContent = text;
    bubble.append(name, content);
    article.append(avatar, bubble);
    thread?.append(article);
    return content;
  };
  let sending = false;
  form.addEventListener('submit', async event => {
    const file = attachment.files?.[0];
    if (!message.value.trim() && !file) { event.preventDefault(); message.focus(); return; }
    if (file && file.size > 5 * 1024 * 1024) { event.preventDefault(); fileName.textContent = 'Choose a file smaller than 5 MB.'; return; }
    if (sending) { event.preventDefault(); return; }
    if (!window.fetch || !window.ReadableStream || !form.dataset.streamUrl || !thread) {
      button.disabled = true;
      button.textContent = 'Sending…';
      return;
    }
    event.preventDefault();
    sending = true;
    const body = new FormData(form);
    const originalButton = button.textContent;
    button.disabled = true;
    button.textContent = 'Sending…';
    message.disabled = true;
    attachment.disabled = true;
    addMessage(message.value.trim() + (file ? `\n[Attached file: ${file.name}]` : ''), true);
    const reply = addMessage('Understanding your request…', false);
    reply.setAttribute('aria-busy', 'true');
    let text = '';
    let completed = false;
    let reader;
    try {
      const response = await fetch(form.dataset.streamUrl, { method: 'POST', body,
        credentials: 'same-origin', headers: { Accept: 'text/event-stream' } });
      if (!response.ok || !response.headers.get('Content-Type')?.startsWith('text/event-stream') || !response.body)
        throw new Error('The request could not be started. Reload the page and try again.');
      reader = response.body.getReader();
      const decoder = new TextDecoder();
      let buffer = '';
      while (true) {
        const { value, done } = await reader.read();
        buffer += decoder.decode(value, { stream: !done });
        let end;
        while ((end = buffer.indexOf('\n\n')) >= 0) {
          const block = buffer.slice(0, end);
          buffer = buffer.slice(end + 2);
          const lines = block.split('\n');
          const name = lines.find(line => line.startsWith('event: '))?.slice(7);
          const data = lines.filter(line => line.startsWith('data: ')).map(line => line.slice(6)).join('\n');
          if (!data) continue;
          const item = JSON.parse(data);
          if (name === 'delta') {
            text += item.text;
            reply.textContent = text;
            button.textContent = 'Responding…';
          } else if (name === 'complete') {
            completed = true;
            if (!item.success) throw new Error(item.error || 'The answer could not be completed.');
            // Reload persisted state, quota, food entries and confirmation controls.
            window.location.assign(item.redirectUrl);
            return;
          }
          thread.scrollTop = thread.scrollHeight;
        }
        if (done) break;
      }
      if (!completed) throw new Error('The connection ended before the reply was saved. Reload the conversation before retrying.');
    } catch (error) {
      reply.textContent = `${text ? text + '\n\n[Incomplete reply]\n' : ''}${error.message}`;
      // Never automatically resubmit: the server may already have saved this turn.
    } finally {
      await reader?.cancel().catch(() => {});
      reply.removeAttribute('aria-busy');
      sending = false;
      button.disabled = false;
      button.textContent = originalButton;
      message.disabled = false;
      attachment.disabled = false;
    }
  });
})();

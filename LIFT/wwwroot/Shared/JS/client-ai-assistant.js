// Replies are plain text with **bold** and web addresses. Build nodes, never HTML, so a reply cannot add markup.
const renderReply = (target, text) => {
  target.replaceChildren(...text.split(/(\*\*[^*\n]+\*\*|https?:\/\/[^\s<>"]+)/).filter(Boolean).map(part => {
    if (/^\*\*[^*]+\*\*$/.test(part)) { const bold = document.createElement('strong'); bold.textContent = part.slice(2, -2); return bold; }
    if (/^https?:\/\//.test(part)) {
      const link = document.createElement('a'); link.href = part; link.textContent = part; link.target = '_blank'; link.rel = 'noopener noreferrer'; link.dir = 'ltr';
      return link;
    }
    return document.createTextNode(part.replace(/^- /gm, '• '));
  }));
};
document.querySelectorAll('.ai-message-assistant .ai-bubble > p').forEach(body => renderReply(body, body.textContent));
(() => {
  const thread = document.getElementById('ai-thread');
  if (thread) thread.scrollTop = thread.scrollHeight;
  document.querySelectorAll('[data-ai-open]').forEach(button => button.addEventListener('click', () => document.getElementById(button.dataset.aiOpen)?.showModal()));
  document.querySelectorAll('.ai-action-dialog').forEach(dialog => {
    dialog.querySelector('[data-ai-close]')?.addEventListener('click', () => dialog.close());
    dialog.addEventListener('click', event => { if(event.target === dialog) { const bounds = dialog.getBoundingClientRect(); if(event.clientX < bounds.left || event.clientX > bounds.right || event.clientY < bounds.top || event.clientY > bounds.bottom) dialog.close(); } });
  });
  // Notifications link to one plan request, which is listed inside the plan dialog.
  const showRequest = () => {
    const hash = window.location?.hash || '';
    if (hash === '#new-plan') {
      const planDialog = document.getElementById('ai-plan-dialog');
      if (planDialog && !planDialog.open) planDialog.showModal();
      return;
    }
    const request = /^#plan-request-[\w-]+$/.test(hash) ? document.getElementById(hash.slice(1)) : null;
    const dialog = request?.closest('dialog');
    if (!dialog) return;
    request.open = true;
    if (!dialog.open) dialog.showModal();
    request.scrollIntoView({ block: 'nearest' });
  };
  showRequest();
  document.querySelectorAll('[data-ai-request]').forEach(button => button.addEventListener('click', () => {
    const request = document.getElementById(`plan-request-${button.dataset.aiRequest}`);
    request.open = true;
    request.closest('dialog').showModal();
    request.scrollIntoView({ block: 'nearest' });
  }));
  window.addEventListener?.('hashchange', showRequest);
  const form = document.getElementById('ai-chat-form');
  if (!form) return;
  const message = document.getElementById('ai-message');
  const attachment = document.getElementById('ai-attachment');
  const fileName = document.getElementById('ai-file-name');
  const button = form.querySelector('button[type="submit"]');
  const uprightPhoto = async file => {
    button.disabled = true;
    try {
      const image = await createImageBitmap(file, { imageOrientation: 'from-image' });
      const scale = Math.min(1, 1600 / Math.max(image.width, image.height));
      if (file.type !== 'image/jpeg' && scale === 1) return;
      const canvas = document.createElement('canvas');
      canvas.width = Math.round(image.width * scale); canvas.height = Math.round(image.height * scale);
      const pen = canvas.getContext('2d');
      pen.fillStyle = '#fff'; pen.fillRect(0, 0, canvas.width, canvas.height);
      pen.drawImage(image, 0, 0, canvas.width, canvas.height);
      const blob = await new Promise(resolve => canvas.toBlob(resolve, 'image/jpeg', .9));
      if (!blob || attachment.files?.[0] !== file) return;
      const files = new DataTransfer();
      files.items.add(new File([blob], file.name.replace(/\.[^.]+$/, '') + '.jpg', { type: 'image/jpeg' }));
      attachment.files = files.files;
    } catch { /* The original photo is sent unchanged. */ }
    finally { button.disabled = false; }
  };
  attachment.addEventListener('change', () => {
    const file = attachment.files?.[0];
    // A phone photo may be stored sideways and be larger than the limit: send it upright and smaller.
    if (file && /^image\/(jpeg|webp|png)$/.test(file.type) && window.createImageBitmap && window.DataTransfer) uprightPhoto(file);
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
  // Enter sends and Shift+Enter starts a new line. A phone keyboard has no Shift+Enter, so there Enter stays a new line.
  message.addEventListener('keydown', event => {
    if (event.key !== 'Enter' || event.shiftKey || event.isComposing || event.keyCode === 229 || window.matchMedia?.('(pointer: coarse)').matches) return;
    event.preventDefault();
    if (!sending && !button.disabled) form.requestSubmit();
  });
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
    const reply = addMessage(window.LiftLanguage?.t('Understanding your request…') || 'Understanding your request…', false);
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
            renderReply(reply, text);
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

// Presentation only: a drawer for the side cards, and starter prompts that fill (never send) the message box.
(() => {
  const side = document.querySelector('.ai-page .ai-side');
  const toolbar = document.querySelector('.ai-page .ai-toolbar');
  if (side && toolbar) {
    const make = (className, text) => {
      const button = document.createElement('button');
      button.type = 'button';
      button.className = className;
      button.textContent = text;
      return button;
    };
    const open = make('ai-secondary-button', 'Today & profile');
    const close = make('ai-side-close', '×');
    close.setAttribute('aria-label', 'Close');
    open.setAttribute('aria-expanded', 'false');
    const set = shown => { side.classList.toggle('is-open', shown); open.setAttribute('aria-expanded', String(shown)); };
    open.addEventListener('click', () => { set(!side.classList.contains('is-open')); if (side.classList.contains('is-open')) close.focus(); });
    close.addEventListener('click', () => { set(false); open.focus(); });
    document.addEventListener('keydown', event => { if (event.key === 'Escape' && side.classList.contains('is-open') && !side.querySelector('dialog[open]')) set(false); });
    toolbar.append(open);
    side.prepend(close);
  }
  const empty = document.querySelector('.ai-page .ai-empty');
  const input = document.getElementById('ai-message');
  if (!empty || !input) return;
  const list = document.createElement('div');
  list.className = 'ai-suggestions';
  for (const prompt of ['How is my progress?', 'What is in my workout plan?', 'What should I eat today?', 'When is my next meeting?']) {
    const button = document.createElement('button');
    button.type = 'button';
    button.textContent = prompt;
    button.addEventListener('click', () => { input.value = window.LiftLanguage?.t(prompt) || prompt; input.dispatchEvent(new Event('input', { bubbles: true })); input.focus(); });
    list.append(button);
  }
  empty.append(list);
})();

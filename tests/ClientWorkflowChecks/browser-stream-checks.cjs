const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const source = fs.readFileSync(path.join(__dirname, '../../LIFT/wwwroot/Shared/JS/client-ai-assistant.js'), 'utf8');

class Element {
  constructor() { this.children = []; this.listeners = {}; this.attributes = {}; this.value = ''; this.textContent = ''; this.disabled = false; }
  append(...items) { this.children.push(...items); }
  addEventListener(name, callback) { this.listeners[name] = callback; }
  setAttribute(name, value) { this.attributes[name] = value; }
  removeAttribute(name) { delete this.attributes[name]; }
  querySelector() { return null; }
  focus() {}
}

async function scenario(events, expectedSuccess, status = 200) {
  const form = new Element(), thread = new Element(), message = new Element(), attachment = new Element(), button = new Element(), fileName = new Element();
  message.value = 'What is protein?';
  attachment.files = [];
  button.textContent = 'Send';
  form.dataset = { streamUrl: '/Client/AiChatStream' };
  form.querySelector = () => button;
  const nodes = { 'ai-thread': thread, 'ai-chat-form': form, 'ai-message': message, 'ai-attachment': attachment, 'ai-file-name': fileName };
  let redirects = [], calls = 0, cancelled = false, captured = false;
  const bytes = new TextEncoder().encode(events);
  let offset = 0;
  const fetch = async (url, request) => {
    calls++;
    assert.equal(url, form.dataset.streamUrl);
    assert.equal(request.method, 'POST');
    return { ok: status === 200, headers: { get: () => 'text/event-stream; charset=utf-8' }, body: { getReader: () => ({
      // Byte-by-byte delivery deliberately splits SSE frames and Arabic UTF-8 characters.
      read: async () => offset === bytes.length ? { done: true } : { value: bytes.slice(offset, ++offset), done: false },
      cancel: async () => { cancelled = true; }
    }) } };
  };
  const sandbox = {
    document: { getElementById: id => nodes[id], querySelectorAll: () => [], createElement: () => new Element() },
    window: { fetch, ReadableStream, location: { assign: url => redirects.push(url) } }, fetch, TextDecoder,
    FormData: class { constructor() { assert.equal(message.disabled, false); captured = true; } }
  };
  vm.runInNewContext(source, sandbox);
  const event = { preventDefault() {} };
  const pending = form.listeners.submit(event);
  await form.listeners.submit(event); // double submit while the first request is pending
  await pending;
  assert.equal(calls, 1);
  assert.equal(captured, true);
  assert.equal(button.disabled, false);
  assert.equal(message.disabled, false);
  assert.equal(attachment.disabled, false);
  const reply = thread.children[1].children[1].children[1];
  assert.equal(reply.attributes['aria-busy'], undefined);
  if (expectedSuccess) {
    assert.deepEqual(redirects, ['/Client/AiAssistant?conversationId=test']);
    assert.equal(reply.textContent, 'مرحبا <script> world');
    assert.equal(cancelled, true);
  } else {
    assert.equal(redirects.length, 0);
    assert.match(reply.textContent, status === 200 ? /Incomplete reply|could not be completed/ : /could not be started/);
  }
}

(async () => {
  const delta = 'event: delta\ndata: {"text":"مرحبا <script>"}\n\nevent: delta\ndata: {"text":" world"}\n\n';
  await scenario(delta + 'event: complete\ndata: {"success":true,"redirectUrl":"/Client/AiAssistant?conversationId=test"}\n\n', true);
  console.log('PASS UTF8/SSE chunk splitting, plain text rendering, duplicate submit protection and persisted-state navigation');
  await scenario(delta, false);
  console.log('PASS interrupted stream leaves an incomplete reply, restores controls and never retries');
  await scenario('event: complete\ndata: {"success":false,"error":"The answer could not be completed."}\n\n', false);
  console.log('PASS server failure does not navigate away or report success');
  await scenario('', false, 400);
  console.log('PASS HTTP failure restores composer without automatic resubmission');
})().catch(error => { console.error(error); process.exitCode = 1; });

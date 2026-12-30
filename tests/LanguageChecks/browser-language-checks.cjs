const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const source = fs.readFileSync(path.join(__dirname, '../../LIFT/wwwroot/Shared/JS/language.js'), 'utf8');
const catalog = JSON.parse(fs.readFileSync(path.join(__dirname, '../../LIFT/wwwroot/Shared/Locales/ar.json'), 'utf8'));
catalog['Welcome back, {{0}}'] = 'أهلًا بعودتك، {{0}}';
catalog['Please fill out this field.'] = 'يرجى تعبئة هذا الحقل.';
const englishCatalog = { 'مرحبا': 'Hello' };

class Element {
  nodeType = 1; children = []; attributes = {}; listeners = {};
  constructor(tag) { this.tag = tag; this.tagName = tag.toUpperCase(); }
  append(...nodes) { for (const node of nodes) { node.parentElement = this; this.children.push(node); } }
  closest() {
    if (['script', 'style', 'code', 'pre', 'textarea'].includes(this.tag) ||
        this.attributes.translate === 'no' || this.attributes.dir === 'auto' ||
        this.className === 'lift-language-switch') return this;
    return this.parentElement?.closest() || null;
  }
  hasAttribute(key) { return key in this.attributes; }
  getAttribute(key) { return this.attributes[key]; }
  setAttribute(key, value) { this.attributes[key] = value; }
  addEventListener(key, callback) { this.listeners[key] = callback; }
}
const text = nodeValue => ({ nodeType: 3, nodeValue });

async function scenario(blockStorage = false) {
  const root = new Element('html'), body = new Element('body'); root.append(body);
  const title = new Element('h1'), label = text('  Dashboard  '); title.append(label); body.append(title);
  const input = new Element('input'); input.setAttribute('placeholder', 'Enter your password');
  input.value = 'my actual password'; body.append(input);
  const meta = new Element('meta');meta.setAttribute('name','description');meta.setAttribute('content','Welcome back.');root.append(meta);
  const chat = new Element('p'), chatText = text('Progress'); chat.setAttribute('dir', 'auto'); chat.append(chatText); body.append(chat);
  const script = new Element('script'), scriptText = text('Dashboard'); script.append(scriptText); body.append(script);
  let mutation, stored, storageListener;
  class MutationObserver {
    constructor(callback) { mutation = callback; }
    disconnect() {}
    observe() {}
  }
  const documentListeners = {};
  const document = {
    documentElement: root, body, readyState: 'complete',
    addEventListener(name,listener) { documentListeners[name] = listener; },
    createElement: tag => new Element(tag),
    createTreeWalker(node) {
      const nodes = [];
      function walk(parent) { for (const child of parent.children || []) { nodes.push(child); walk(child); } }
      walk(node); let index = -1;
      return { nextNode() { return ++index < nodes.length; }, get currentNode() { return nodes[index]; } };
    }
  };
  const window = { dispatchEvent() {}, addEventListener(name, fn) { if (name === 'storage') storageListener = fn; } };
  const context = { window, document, Node: { TEXT_NODE:3, ELEMENT_NODE:1 },
    NodeFilter: { SHOW_ELEMENT:1, SHOW_TEXT:4 }, MutationObserver, CustomEvent: class {}, console,
    localStorage: { getItem() { if (blockStorage) throw Error('blocked'); return 'ar'; },
      setItem(key, value) { if (blockStorage) throw Error('blocked'); stored = value; } },
    fetch: async url => ({ ok:true, json:async () => url.includes('/en.json') ? englishCatalog : catalog }) };
  vm.runInNewContext(source, context);
  await new Promise(resolve => setImmediate(resolve));
  const api = window.LiftLanguage;
  if (!blockStorage) {
    assert.equal(root.dir, 'rtl'); assert.equal(label.nodeValue, '  لوحة التحكم  ');
    assert.equal(input.getAttribute('placeholder'), 'أدخل كلمة المرور');
  }
  api.set('ar');
  assert.equal(meta.getAttribute('content'),catalog['Welcome back.'],'Page descriptions translate with the interface');
  const requiredField = { value:'', validity:{valueMissing:true}, setCustomValidity(message) {this.error=message;} };
  documentListeners.invalid({target:requiredField});
  assert.equal(requiredField.error,'يرجى تعبئة هذا الحقل.','Native form validation uses Arabic copy');
  requiredField.value='Sam'; documentListeners.input({target:requiredField});
  assert.equal(requiredField.error,'','Editing clears only localization-owned validation errors');
  const greeting = new Element('span'), greetingText = text('Welcome back, Sam'); greeting.append(greetingText); body.append(greeting);
  mutation([{type:'childList',addedNodes:[greeting]}]);
  assert.equal(greetingText.nodeValue,'أهلًا بعودتك، Sam','Interpolated names stay intact');
  const arabicElement = new Element('span'), arabicText = text('مرحبا'); arabicElement.append(arabicText);body.append(arabicElement);
  assert.equal(chatText.nodeValue, 'Progress', 'Chat contents must keep their own language');
  assert.equal(scriptText.nodeValue, 'Dashboard');
  assert.equal(input.value, 'my actual password', 'Form values must not be translated');
  api.set('en'); assert.equal(root.dir, 'ltr'); assert.equal(label.nodeValue, '  Dashboard  ');
  assert.equal(meta.getAttribute('content'),'Welcome back.');
  assert.equal(arabicText.nodeValue,'Hello','Arabic source UI also translates into English');
  assert.equal(greetingText.nodeValue,'Welcome back, Sam');
  assert.equal(input.getAttribute('placeholder'), 'Enter your password');
  api.set('ar');
  const dynamic = new Element('span'), dynamicText = text('Save'); dynamic.append(dynamicText); body.append(dynamic);
  mutation([{type:'childList', addedNodes:[dynamic]}]); assert.equal(dynamicText.nodeValue, 'حفظ');
  dynamicText.nodeValue = 'Cancel'; mutation([{type:'characterData', target:dynamicText}]);
  assert.equal(dynamicText.nodeValue, 'إلغاء');
  api.set('en'); assert.equal(dynamicText.nodeValue, 'Cancel', 'Restore latest dynamic source');
  storageListener({key:'lift.language', newValue:'ar'}); assert.equal(root.lang, 'ar');
  const languageButton = body.children.find(item => item.className === 'lift-language-switch');
  assert.equal(languageButton.textContent, 'English'); languageButton.listeners.click();
  assert.equal(root.lang, 'en'); assert.equal(languageButton.textContent, 'العربية');
  if (!blockStorage) assert.equal(stored, 'en');
}
(async () => {
  await scenario(); await scenario(true);
  console.log(`PASS: ${Object.keys(catalog).length} translations; switching, persistence, dynamic updates, attributes, chat isolation and blocked storage.`);
})().catch(error => { console.error(error); process.exitCode = 1; });

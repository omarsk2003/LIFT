const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
class Control {
  constructor() { this.value = ''; this.listeners = {}; this.dataset = {}; this.hidden = false; this.disabled = false; this.validationMessage = ''; }
  addEventListener(type, fn) { (this.listeners[type] ??= []).push(fn); }
  fire(type, event = {}) { for (const fn of this.listeners[type] ?? []) fn(event); }
  setCustomValidity(value) { this.validationMessage = value; }
  focus() { this.focused = true; }
}
const number = new Control(), expiry = new Control(), code = new Control();
const inputs = [number, expiry, code];
const fields = new Control(), button = new Control(), result = new Control(), form = new Control();
const cliqFields = new Control(), cliqType = new Control(), cliqIdentifier = new Control(), cliqLabel = new Control();
cliqType.value = 'alias';
cliqFields.querySelectorAll = () => [cliqIdentifier];
const choices = ['card_demo', 'paypal', 'cliq'].map(value => Object.assign(new Control(), { value }));
let selected = choices[0];
fields.querySelector = selector => ({ '[data-card-number]': number, '[data-card-expiry]': expiry, '[data-card-code]': code })[selector];
fields.querySelectorAll = () => inputs;
form.querySelector = selector => ({ '[data-demo-card]': fields, '[data-payment-submit]': button, '[data-payment-result]': result,
  '[data-cliq-fields]': cliqFields, '[data-cliq-identifier-type]': cliqType,
  '[data-cliq-identifier]': cliqIdentifier, '[data-cliq-identifier-label]': cliqLabel,
  'input[name="Provider"]:checked': selected })[selector];
form.querySelectorAll = selector => selector === '[data-method-note]' ? [] : choices;
form.reportValidity = () => inputs.every(input => input.value && !input.validationMessage);
const context = { document: { querySelector: () => form }, window: { addEventListener() {} }, Date,
  fetch() { throw Error('Card demo must never use the network'); }, localStorage: { setItem() { throw Error('Card data must never be saved'); } } };
vm.runInNewContext(fs.readFileSync('LIFT/wwwroot/Shared/JS/payment-checkout.js', 'utf8'), context);
function enter(control, value) { control.value = value; control.fire('input'); }
function submit() { let prevented = false; form.fire('submit', { preventDefault() { prevented = true; } }); return prevented; }
enter(number, '4111111111111111');
assert(number.validationMessage, 'Real/non-demo numbers must be rejected');
enter(number, '4242424242424242'); assert.equal(number.value, '4242 4242 4242 4242');
enter(code, '456'); assert(code.validationMessage);
enter(code, '123'); enter(expiry, '0120');
assert(submit()); assert(expiry.validationMessage, 'Expired card must fail even on Enter submission');
assert(result.hidden);
const future = String((new Date().getFullYear() + 1) % 100).padStart(2, '0');
enter(expiry, '12' + future); assert(submit());
assert(!result.hidden && result.textContent.includes('No charge'));
assert(inputs.every(input => input.value === ''), 'Demo clears entered data after completion');
enter(number, '4242424242424242'); selected = choices[1]; selected.fire('change');
assert(fields.hidden && fields.disabled); assert.equal(number.value, '');
assert(!submit(), 'PayPal must proceed to the normal server checkout');
selected = choices[2]; selected.fire('change'); assert(button.textContent.includes('CliQ'));
assert(!cliqFields.hidden && !cliqFields.disabled && fields.disabled);
assert(new RegExp('^(?:' + cliqIdentifier.pattern + ')$').test('alex.test'));
cliqType.value = 'mobile'; cliqType.fire('change');
const phonePattern = new RegExp('^(?:' + cliqIdentifier.pattern + ')$');
assert(phonePattern.test('0790000000') && phonePattern.test('+962790000000'));
assert(!phonePattern.test('123') && !phonePattern.test('alex.test'));
cliqIdentifier.value = '0790000000'; selected = choices[0]; selected.fire('change');
assert(cliqFields.hidden && cliqFields.disabled && cliqIdentifier.value === '');
const markup = fs.readFileSync('LIFT/Views/Shared/_DemoCardFields.cshtml', 'utf8');
assert(!/<(?:input|select)\b[^>]*\bname\s*=/i.test(markup), 'Demo controls must not serialize into a payment request');
console.log('Passed card demo checks: formatting, test-only input, expiry, no network/storage, cleared values, and provider switching.');

// The real PayPal checkout has no local card fields: initialization must still enable submission.
selected = choices[1];
const originalQuery = form.querySelector;
form.querySelector = selector => selector === '[data-demo-card]' ? null : originalQuery(selector);
vm.runInNewContext(fs.readFileSync('LIFT/wwwroot/Shared/JS/payment-checkout.js', 'utf8'), context);
assert.equal(button.disabled, false);
assert(button.textContent.includes('PayPal'));
assert(!submit(), 'PayPal without demo fields must submit to the server');
const checkoutMarkup = fs.readFileSync('LIFT/Views/Client/Specialists.cshtml', 'utf8');
assert(checkoutMarkup.includes('value="paypal"') && !checkoutMarkup.includes('value="card_demo"'));
assert(!checkoutMarkup.includes('_DemoCardFields'));
console.log('Passed PayPal checkout checks without local card inputs.');

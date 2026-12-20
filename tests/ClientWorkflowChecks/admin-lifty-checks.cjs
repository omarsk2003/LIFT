const assert = require('node:assert/strict');
const fs = require('node:fs');
const {find,targets} = require('../../LIFT/wwwroot/Shared/JS/admin-lifty-destinations.js');
for (const [question,key] of [
  ['Where do I find clients?','clients'],
  ['Show promo codes','promos'],
  ['Review coaches','specialists'],
  ['Where are subscriptions?','subscriptions'],
  ['Show support messages','support'],
  ['Change the site logo','appearance'],
  ['Open admin accounts','admins'],
  ['Show change requests','changes'],
  ['See my profile','profile'],
  ['Show dashboard statistics','overview'],
  ['وين رسائل الدعم؟','support']
]) assert.ok(find(question).some(x=>x.key===key),question);
assert.equal(new Set(targets.map(x=>x.key)).size,targets.length);
for(const target of targets){assert.match(target.page,/^[A-Za-z]+$/);assert.equal(target.open,undefined);}
const partial=fs.readFileSync('LIFT/Views/Shared/_AdminLiftyLauncher.cshtml','utf8');
assert.ok(partial.includes('"PageHelp", "Admin"'));
assert.ok(!partial.includes('"Client"'));
assert.ok(partial.includes('admin-lifty-destinations.js'));
console.log('PASS admin destinations, Arabic navigation, role-specific endpoint, and no automatic action openers');

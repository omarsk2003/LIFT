const assert = require('node:assert/strict');
const {find,targets} = require('../../LIFT/wwwroot/Shared/JS/lifty-destinations.js');
for (const [question,key] of [
  ['Do I have any meetings?','meetings'],
  ['Show my recent messages','messages'],
  ['Is my subscription active?','subscription'],
  ['What is my latest weight?','progress'],
  ['How do I record my weight?','weight'],
  ['What is my workout plan?','workout'],
  ['Show my nutrition plan','nutrition'],
  ['عندي مواعيد؟','meetings'],
  ['كيف اسجل وزني؟','progress']
]) assert.ok(find(question).some(x=>x.key===key),question);
assert.deepEqual(find('hello there'),[]);
assert.ok(find('javascript:alert(1)').every(x => targets.includes(x))); 
assert.equal(new Set(targets.map(x=>x.key)).size,targets.length);
for(const target of targets) {
  assert.match(target.page,/^[A-Za-z]+$/);
  assert.ok(!target.open || target.open === '#add-progress');
}
assert.deepEqual(find('record weight').map(x=>x.key),['weight']);
console.log('PASS client destination routing, Arabic questions, weight form precedence, and fixed destination allowlist');


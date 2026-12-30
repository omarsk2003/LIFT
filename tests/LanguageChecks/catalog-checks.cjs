const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const root=path.resolve(__dirname,'../..');
const ar=JSON.parse(fs.readFileSync(path.join(root,'LIFT/wwwroot/Shared/Locales/ar.json'),'utf8'));
const en=JSON.parse(fs.readFileSync(path.join(root,'LIFT/wwwroot/Shared/Locales/en.json'),'utf8'));
const inventory=JSON.parse(fs.readFileSync(path.join(root,'artifacts/localization/inventory.json'),'utf8'));
const placeholders=value=>[...value.matchAll(/\{\{\d+\}\}/g)].map(x=>x[0]).sort().join();
for(const [language,catalog]of Object.entries({ar,en}))for(const [source,value]of Object.entries(catalog)) {
  assert.equal(typeof value,'string');assert.ok(value.trim(),`Empty ${language} translation: ${source}`);
  assert.equal(placeholders(source),placeholders(value),`Changed ${language} placeholders: ${source}`);
}
const missing=[];
for(const row of inventory.entries) {
  if(!Object.hasOwn(row.language==='ar'?en:ar,row.source))missing.push(row.source);
  if(row.mixed&&!Object.hasOwn(ar,row.source))missing.push('ar: '+row.source);
}
assert.deepEqual(missing,[],'Every inventoried UI string must have its target locale');
assert.equal(ar.Sun,'الأحد');assert.equal(ar.Sat,'السبت');
assert.equal(ar['Search client pages'],'البحث في صفحات العميل');
assert.equal(ar['Welcome back, {{0}}'],'أهلًا بعودتك، {{0}}');
console.log(`PASS: ${inventory.entries.length} inventoried strings covered; ${Object.keys(ar).length} Arabic and ${Object.keys(en).length} English entries; placeholders and reviewed labels intact.`);

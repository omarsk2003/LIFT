const fs=require('node:fs'),path=require('node:path');
const folder=path.resolve(__dirname,'../LIFT/wwwroot/Shared/Locales');
const overrides=JSON.parse(fs.readFileSync(path.join(__dirname,'locale-overrides.json'),'utf8'));
const inventory=JSON.parse(fs.readFileSync(path.resolve(__dirname,'../artifacts/localization/inventory.json'),'utf8'));
for(const language of ['ar','en']) {
  const file=path.join(folder,language+'.json');
  const catalog=JSON.parse(fs.readFileSync(file,'utf8'));
  const valid=new Set(inventory.entries.filter(x=>x.language!==(language)).map(x=>x.source));
  for(const key of Object.keys(catalog)) {
    // Remove accidentally extracted source-code fragments, never actual UI copy.
    if(/(?:^[),;]|\.className|\.append\(|\.Body|\.LastIndexOf|\.Value|\.Count|\bheadingActions\b|\$\(|`|\basp-)/.test(key)||/^[a-z][a-z0-9-]+(?: [a-z][a-z0-9-]+)+$/.test(key)&&!valid.has(key))delete catalog[key];
  }
  Object.assign(catalog,overrides[language]);
  for(const [key,value]of Object.entries(catalog)) {
    const tokens=s=>[...s.matchAll(/\{\{\d+\}\}/g)].map(x=>x[0]).sort().join();
    if(!value||tokens(key)!==tokens(value))throw Error('Invalid locale placeholders: '+key);
  }
  fs.writeFileSync(file,JSON.stringify(catalog,null,2)+'\n');
  console.log(language+': '+Object.keys(catalog).length+' validated entries');
}

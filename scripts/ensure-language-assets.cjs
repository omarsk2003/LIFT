const fs = require('node:fs');
const path = require('node:path');
let changed=0;
function walk(folder) {
  for(const item of fs.readdirSync(folder,{withFileTypes:true})) {
    const file=path.join(folder,item.name);
    if(item.isDirectory()) {if(!/^(vendor|lib|assets)$/i.test(item.name))walk(file);}
    else if(item.name.endsWith('.html')) {
      const source=fs.readFileSync(file,'utf8');
      if(/<html[\s>]/i.test(source)&&/<head[\s>]/i.test(source)&&!/(?:theme|language)\.js/i.test(source)) {
        fs.writeFileSync(file,source.replace(/<\/head>/i,'<link rel="stylesheet" href="/Shared/CSS/language.css?v=2"><script src="/Shared/JS/language.js?v=2"></script></head>'));
        changed++;
      }
    }
  }
}
walk(path.resolve(__dirname,'../LIFT/wwwroot'));
console.log(`Added language assets to ${changed} standalone documents.`);

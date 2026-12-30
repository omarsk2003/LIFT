// Collect application-owned display copy; excludes vendor code, assets and private configuration.
const fs = require('node:fs');
const path = require('node:path');
const root = path.resolve(__dirname, '..');
const normalize = text => text.replace(/\s+/g, ' ').trim();
const decode = text => text.replace(/&amp;/g,'&').replace(/&nbsp;/g,' ').replace(/&lt;/g,'<').replace(/&gt;/g,'>').replace(/&quot;/g,'"').replace(/&#39;|&apos;/g,"'");
const entries = new Map();
function add(text, file) {
  text = normalize(decode(text));
  if (!text || text.length > 1800 || !/[a-zA-Z\u0600-\u06ff]/.test(text)) return;
  if (/(?:^[),;]|\.className|\.append\(|\.Body|\.LastIndexOf|\.Value|\.Count|\bheadingActions\b|\$\(|`|\basp-)/.test(text)) return;
  if (/(?:[a-z-]+:[^ ]+;|^data-|^aria-|^--|^\.[a-z]|^#|\bpx\b|\!important|\\u[0-9a-f]{4})/i.test(text)) return;
  if (/^[\d\s\W]*$/.test(text) || /(?:=>|\bfunction\s*\(|\b(?:const|var)\s+\w+\s*=|\bdocument\.|\bSELECT\s+(?:\*|\[)|\bORDER BY\b|\b(?:CREATE|ALTER) TABLE\b|\bINSERT INTO\b|\bDELETE FROM\b|^using [A-Z]|\breturn\s+(?:null|true|false|new|\w+\.)|\bnew [A-Z]\w+\(|@|[<>]|\\[dswp]|https?:|^\/|\.(?:png|jpg|webp|svg|css|js|mp4|pdf)$)/.test(text)) return;
  if (/^[\w.#/:[\]%-]+$/.test(text) && !/^[A-Z][a-z]+$/.test(text)) return;
  if (/[{}]/.test(text.replace(/\{\{\d+\}\}/g,''))) return;
  if (!entries.has(text)) entries.set(text, new Set());
  entries.get(text).add(path.relative(root,file).replaceAll('\\','/'));
}
function html(source,file) {
  source=source.replace(/<!--[^]*?-->/g,'').replace(/<(script|style)\b[^>]*>[^]*?<\/\1>/gi,'');
  for (const match of source.matchAll(/>([^<>]+)</g)) {
    let value=match[1];
    if (!value.includes('@') && !/[{}]/.test(value)) add(value,file);
    // Literal fragments beside Razor values remain separate DOM text nodes in many views.
    if (value.includes('@')) {
      const prefix=value.split('@')[0];
      if (prefix.length>3 && !/[{};=]/.test(prefix)) add(prefix,file);
      if (prefix.trim().length>4 && !/[{};=]/.test(prefix)) add(prefix+'{{0}}',file);
    }
  }
  for (const match of source.matchAll(/\b(?:placeholder|aria-label|alt|title)\s*=\s*"([^"]+)"/gi)) add(match[1],file);
  for (const match of source.matchAll(/<meta\b[^>]*(?:name|property)="(?:description|og:title|og:description)"[^>]*content="([^"]+)"/gi)) add(match[1],file);
}
function literals(source,file) {
  for (const match of source.matchAll(/(["'`])((?:\\.|(?!\1)[^\\])*?)\1/g)) {
    let value=match[2].replace(/\\n|\\r|\\t/g,' ').replace(/\\(["'`])/g,'$1');
    if (value.includes('<')) { html(value,file); continue; }
    let i=0;
    value=value.replace(/\$\{[^}]+\}|\{[^{}]+\}/g,()=>`{{${i++}}}`);
    if (/\s/.test(value) || /^[A-Z][a-z]{2,}$/.test(value) || /[\u0600-\u06ff]/.test(value)) add(value,file);
  }
}
function walk(folder) {
  for (const item of fs.readdirSync(folder,{withFileTypes:true})) {
    const full=path.join(folder,item.name);
    if (item.isDirectory()) { if (!/^(vendor|lib|Assets|assets|bin|obj|Locales)$/i.test(item.name)) walk(full); }
    else if (/\.(?:cshtml|html)$/.test(item.name)) { const s=fs.readFileSync(full,'utf8');html(s,full); if(item.name.endsWith('.cshtml')) {
      // Conditional UI labels, title metadata and validation messages.
      for(const m of s.matchAll(/(?:\?|:|ViewData\["Title"\]\s*=)\s*"([^"\r\n]+)"/g)) if(!/[<>={}]/.test(m[1])) add(m[1],full);
    }}
    else if (/\.js$/.test(item.name) && !/language\.js/.test(item.name)) literals(fs.readFileSync(full,'utf8'),full);
    else if (/\.cs$/.test(item.name) && /[\\/](Controllers|Models|Services)[\\/]/.test(full)) {
      const source=fs.readFileSync(full,'utf8');
      for(const m of source.matchAll(/(?:ErrorMessage\s*=\s*|TempData\[[^\]]+\]\s*=\s*|ModelState.AddModelError\([^,]+,\s*|new\(false,\s*|new ValidationResult\(\s*|throw new InvalidDataException\()"([^"\r\n]+)"/g)) add(m[1],full);
      if (/[\\/]Services[\\/]/.test(full)) {
        for(const m of source.matchAll(/(?:reply\s*=\s*|return\s+|Body\s*=\s*|\?\s*|:\s*)\$?"([^"\r\n]+)"/g)) {
          let i=0;add(m[1].replace(/\\n/g,' ').replace(/\{[^{}]+\}/g,()=>`{{${i++}}}`),full);
        }
      }
    }
  }
}
walk(path.join(root,'LIFT','Views'));walk(path.join(root,'LIFT','wwwroot'));walk(path.join(root,'LIFT','Models'));walk(path.join(root,'LIFT','Controllers'));walk(path.join(root,'LIFT','Services'));
const ar=JSON.parse(fs.readFileSync(path.join(root,'LIFT/wwwroot/Shared/Locales/ar.json'),'utf8'));
const enPath=path.join(root,'LIFT/wwwroot/Shared/Locales/en.json');
const en=fs.existsSync(enPath)?JSON.parse(fs.readFileSync(enPath,'utf8')):{};
const rows=[...entries].map(([source,files])=>({source,language:/[\u0600-\u06ff]/.test(source)?'ar':'en',mixed:/[\u0600-\u06ff]/.test(source)&&/[a-zA-Z]{2,}/.test(source),files:[...files]}));
const missing=rows.filter(row=>!Object.hasOwn(row.language==='ar'?en:ar,row.source)||(row.mixed&&!Object.hasOwn(ar,row.source)));
fs.mkdirSync(path.join(root,'artifacts/localization'),{recursive:true});
fs.writeFileSync(path.join(root,'artifacts/localization/inventory.json'),JSON.stringify({total:rows.length,missing:missing.length,entries:rows},null,2));
fs.writeFileSync(path.join(root,'artifacts/localization/missing.json'),JSON.stringify(missing,null,2));
console.log(JSON.stringify({total:rows.length,missing:missing.length,arabic:missing.filter(x=>x.language==='ar').length}));
if(process.argv.includes('--check')&&missing.length)process.exitCode=1;

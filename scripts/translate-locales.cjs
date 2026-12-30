// Build-time translation using the locally installed Ollama model. No runtime translation requests.
const fs = require('node:fs');
const path = require('node:path');
const root = path.resolve(__dirname,'..');
const folder = path.join(root,'LIFT/wwwroot/Shared/Locales');
const missing = JSON.parse(fs.readFileSync(path.join(root,'artifacts/localization/inventory.json'),'utf8')).entries;
const files={en:path.join(folder,'en.json'),ar:path.join(folder,'ar.json')};
const catalogs=Object.fromEntries(Object.entries(files).map(([key,file])=>[key,fs.existsSync(file)?JSON.parse(fs.readFileSync(file,'utf8')):{}]));
const model=process.argv[2] || 'qwen3.5:4b';
const reviewedFile=path.join(root,'artifacts/localization/reviewed.json');
const reviewed=fs.existsSync(reviewedFile)?JSON.parse(fs.readFileSync(reviewedFile,'utf8')):{ar:[],en:[]};
const originalReviewed=new Set(Object.keys(catalogs.ar).slice(0,499));
const curated=JSON.parse(fs.readFileSync(path.join(__dirname,'locale-overrides.json'),'utf8'));
const reviewAll=process.argv.includes('--review');
const placeholders=text=>[...text.matchAll(/\{\{\d+\}\}/g)].map(x=>x[0]).sort().join(',');
let done=0;
async function batch(rows,attempt=0) {
  const arabic=rows[0].language==='en'; const target=arabic?'ar':'en';
  const response=await fetch('http://127.0.0.1:11434/api/chat',{method:'POST',headers:{'Content-Type':'application/json'},
    body:JSON.stringify({model,think:false,stream:false,keep_alive:'30m',format:{type:'object',properties:Object.fromEntries(rows.map((x,i)=>['key'+i,{type:'string'}])),required:rows.map((x,i)=>'key'+i),additionalProperties:false},
      messages:[{role:'system',content:`Translate each fitness website UI string into ${arabic?'accurate Modern Standard Arabic':'English'}. Return a JSON object with exactly the SAME key IDs as the input, replacing each value with its translation. Each key ID identifies one independent source: never shift values between IDs. Preserve LIFT brand, names, currency codes and ALL {{0}}, {{1}} placeholders exactly. Keep punctuation, quantities and arrows. For mixed-language labels produce ONE clean label in the target language, without repeating it in both languages. Code and selectors stay unchanged. No explanations.`},
        {role:'user',content:JSON.stringify(Object.fromEntries(rows.map((x,i)=>['key'+i,x.source])))+'\n/no_think'}],options:{temperature:0,num_predict:5000,num_ctx:8192}}),signal:AbortSignal.timeout(300000)});
  if(!response.ok)throw new Error(`Ollama HTTP ${response.status}`);
  const body=await response.json();
  let translated;
  try { const values=JSON.parse(body.message.content); translated=Object.fromEntries(rows.map((row,i)=>[row.source,values['key'+i]])); }catch{}
  if(!translated||typeof translated!=='object'||rows.some(row=>typeof translated[row.source]!=='string')) {
    if(rows.length>1){const middle=Math.ceil(rows.length/2);await batch(rows.slice(0,middle));await batch(rows.slice(middle));return;}
    if(attempt<2)return batch(rows,attempt+1);
    throw Error('Incomplete translation '+rows[0].source);
  }
  const retry=[];
  for(let i=0;i<rows.length;i++) {
    const source=rows[i].source,text=translated[source]?.trim();
    if(!text || placeholders(text)!==placeholders(source)) {retry.push(rows[i]);continue;}
    catalogs[target][source]=text;
    if(!reviewed[target].includes(source))reviewed[target].push(source);
    done++;
  }
  fs.writeFileSync(files[target],JSON.stringify(catalogs[target],null,2)+'\n');
  fs.writeFileSync(reviewedFile,JSON.stringify(reviewed,null,2)+'\n');
  console.log(JSON.stringify({done,source:rows[0].source,count:rows.length,catalog:target,total:Object.keys(catalogs[target]).length,tokens:body.eval_count,seconds:Math.round((body.total_duration||0)/1e9)}));
  if(retry.length){if(attempt>=2)throw Error('Placeholder mismatch '+retry[0].source);await batch(retry,attempt+1);}
}
(async()=>{
  for(const target of ['ar','en']) {
    const rows=missing.filter(x=>(target==='ar'?(x.language==='en'||x.mixed):x.language==='ar')&&
      (reviewAll?!reviewed[target].includes(x.source):!Object.hasOwn(catalogs[target],x.source))&&!Object.hasOwn(curated[target],x.source)&&!(target==='ar'&&originalReviewed.has(x.source)))
      .map(x=>({...x,language:target==='ar'?'en':'ar'}));
    let group=[],chars=0;
    for(const row of rows){if(group.length>=40||chars+row.source.length>3200){await batch(group);group=[];chars=0;}group.push(row);chars+=row.source.length;}
    if(group.length)await batch(group);
  }
  console.log('Translation catalog generation complete.');
})().catch(error=>{console.error(error);process.exitCode=1;});

// Has Gemini write down what it hears in finished lines and compares that with the script.
const fs=require('fs'),cp=require('child_process');
const k=(process.env.GEMINI_API_KEY||(/REG_\w+\s+(\S+)/.exec(cp.spawnSync('reg',['query','HKCU\\Environment','/v','GEMINI_API_KEY'],{encoding:'utf8'}).stdout)||[])[1]||'').trim();
const B='https://generativelanguage.googleapis.com/v1beta/',H={'x-goog-api-key':k,'Content-Type':'application/json'};
const rows=Object.fromEntries(fs.readFileSync(__dirname+'/lines.tsv','utf8').trim().split(/\r?\n/).map(l=>{const p=l.split('\t');return[p[0],p[2]]}));
const norm=s=>s.normalize('NFC').replace(/[^\u0900-\u0963\u0966-\u097F]/g,'').replace(/ी/g,'ि').replace(/ू/g,'ु').replace(/[ँं\u094D]/g,'');
const dist=(a,b)=>{let p=[...Array(b.length+1).keys()];for(let i=1;i<=a.length;i++){const q=[i];for(let j=1;j<=b.length;j++)q[j]=Math.min(p[j]+1,q[j-1]+1,p[j-1]+(a[i-1]===b[j-1]?0:1));p=q;}return p[b.length];};
(async()=>{let model=process.env.EAR;if(!model){const m=await(await fetch(B+'models?pageSize=200',{headers:H})).json();const n=(m.models||[]).filter(x=>(x.supportedGenerationMethods||[]).includes('generateContent')).map(x=>x.name.replace('models/','')).filter(x=>/^gemini-[\d.]+-flash(-lite)?$/.test(x));console.log('models:',n.join(' '));model=n.filter(x=>!/lite/.test(x)).sort().pop()||n[0];}
 console.log('ear:',model);
 await Promise.all(process.argv.slice(2).map(async id=>{try{
  const r=await fetch(B+'models/'+model+':generateContent',{method:'POST',headers:H,signal:AbortSignal.timeout(50000),body:JSON.stringify({contents:[{parts:[{text:'Transcribe this Nepali speech exactly as spoken, in Devanagari. Then on a second line, in English and at most 12 words, describe the emotion and whether it sounds human or robotic.'},{inline_data:{mime_type:'audio/wav',data:fs.readFileSync(`${process.env.DIR||"voice"}/${id}.wav`).toString('base64')}}]}]})});
  const j=await r.json();if(!r.ok){console.log(id,r.status,String(j.error&&j.error.message).split(k).join('***').slice(0,900));return;}
  const t=(j.candidates[0].content.parts||[]).map(p=>p.text||'').join('').trim(),[a,...b]=t.split(/\n+/);const w=norm(rows[id]),h=norm(a);
  console.log(id,Math.round(100-100*dist(w,h)/w.length)+'%','|',a,'|',b.join(' '));}catch(e){console.log(id,'no answer:',e.name);}}));})();

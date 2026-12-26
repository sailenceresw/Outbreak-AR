// Speaks several lines of one character in a single request, then cuts the recording at the long pauses.
//   node batch.js ask <name> <voice line ids...>    one request, saved as raw/<name>.wav with its list
//   node batch.js cut <name>                        cuts it into voice/<id>.wav, no request
const g=require('./gemini.js'),fs=require('fs');const SR=24000,MODEL=process.env.TTS_MODEL||'gemini-3.8-flash-tts';
const table=f=>fs.readFileSync(__dirname+'/'+f,'utf8').trim().split(/\r?\n/).map(l=>l.split('\t'));
const rows=Object.fromEntries(table('lines.tsv').map(r=>[r[0],r])),style=Object.fromEntries(table('styles.tsv'));
const VOICE={MIRA:'Leda',ASHA:'Kore',SURAJ:'Puck',DINESH:'Enceladus',NARRATOR:'Charon',BROADCAST:'Alnilam',KAMALA:'Gacrux'};
async function ask(name,ids){const who=rows[ids[0]][1];if(ids.some(i=>rows[i][1]!==who))throw Error('one character at a time');
 const content=ids.map((i,n)=>({type:'text',text:rows[i][2]+(n<ids.length-1?' <long pause> <long pause>':''),annotations:[{type:'speech_metadata',style:style[i]}]}));
 const t=Date.now(),r=await fetch('https://generativelanguage.googleapis.com/v1beta/interactions',{method:'POST',headers:{'x-goog-api-key':g.key(),'Content-Type':'application/json'},body:JSON.stringify({model:MODEL,input:[{type:'user_input',content}],response_format:{type:'audio'},generation_config:{speech_config:[{voice:VOICE[who]}]}}),signal:AbortSignal.timeout(150000)});
 const j=await r.json().catch(()=>({}));if(!r.ok){console.log(name,r.status,String(j.error&&j.error.message).split(g.key()).join('***').slice(0,300));process.exitCode=1;return;}
 const parts=(j.steps||[]).flatMap(s=>s.content||[]).filter(c=>c.data);console.log(name,MODEL,parts.length,'recording(s) in',((Date.now()-t)/1000).toFixed(0)+'s');
 parts.forEach((p,i)=>fs.writeFileSync(`raw/${name}${i?'_'+i:''}.wav`,Buffer.from(p.data,'base64')));fs.writeFileSync(`raw/${name}.json`,JSON.stringify(ids));cut(name);}
function cut(name){const ids=JSON.parse(fs.readFileSync(`raw/${name}.json`)),x=g.samples(fs.readFileSync(`raw/${name}.wav`)),w=SR/100;
 const loud=[];for(let i=0;i+w<=x.length;i+=w){let e=0;for(let k=0;k<w;k++)e+=x[i+k]**2;loud.push(Math.sqrt(e/w)>0.006);}
 let first=loud.indexOf(true),last=loud.lastIndexOf(true);const gaps=[];for(let i=first,q=0;i<=last;i++){if(!loud[i])q++;else{if(q>=25)gaps.push({at:i-q/2,len:q,from:i-q,to:i});q=0;}}
 const chars=ids.map(i=>rows[i][2].length),sum=chars.reduce((a,b)=>a+b),speech=last-first-0;
 // the best set of cuts: long pauses, and pieces about as long as their words
 const pts=[{at:first,len:0},...gaps,{at:last,len:0}],N=ids.length,best=[...Array(N+1)].map(()=>Array(pts.length).fill(null));best[0][0]={c:0};
 for(let n=1;n<=N;n++)for(let j=n;j<pts.length;j++){if((n===N)!==(j===pts.length-1))continue;for(let i=n-1;i<j;i++){const p=best[n-1][i];if(!p)continue;const want=chars[n-1]/sum*speech,got=pts[j].at-pts[i].at;const c=p.c+Math.log(got/want)**2*6-(n<N?Math.min(pts[j].len,200)/60:0);if(!best[n][j]||c<best[n][j].c)best[n][j]={c,i};}}
 let j=pts.length-1;const cuts=[j];if(!best[N][j]){console.log(name,'could not cut: only',gaps.length,'pauses');process.exitCode=1;return;}for(let n=N;n>0;n--){j=best[n][j].i;cuts.unshift(j);}
 console.log(name,'pauses',gaps.map(q=>(q.len/100).toFixed(1)).join(' '));
 ids.forEach((id,n)=>{const y=g.finish(x.slice(Math.max(0,pts[cuts[n]].at*w-SR*0.1|0),(pts[cuts[n+1]].at*w+(n===N-1?SR*0.3:0))|0),rows[id][1]);fs.writeFileSync(`${process.env.TO||"voice"}/${id}.wav`,g.wav(y));console.log(' ',id,(y.length/22050).toFixed(1)+'s',(chars[n]/(y.length/22050)).toFixed(0)+' letters/s','pause after',n<N-1?(pts[cuts[n+1]].len/100).toFixed(1):'-');});}
const[cmd,name,...ids]=process.argv.slice(2);if(cmd==='ask')ask(name,ids).catch(e=>{console.log(name,'FAILED',e.name,e.message);process.exitCode=1;});else cut(name);

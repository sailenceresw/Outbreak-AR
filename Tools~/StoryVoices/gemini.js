// Speaks the story lines with Google's Gemini voices. The key comes from the GEMINI_API_KEY environment
// variable of the Windows account and is never printed or saved.
//   node gemini.js 01b1 05a1 ...   those lines      node gemini.js all   every line not made yet
const fs=require('fs'),cp=require('child_process');
const MODEL=process.env.TTS_MODEL||'gemini-3.8-flash-tts',SR=24000,OUT=22050;
const VOICE={MIRA:'Leda',ASHA:'Kore',SURAJ:'Puck',DINESH:'Enceladus',NARRATOR:'Charon',BROADCAST:'Alnilam',KAMALA:'Gacrux'};
const table=f=>fs.readFileSync(__dirname+'/'+f,'utf8').trim().split(/\r?\n/).map(l=>l.split('\t'));
const rows=table('lines.tsv'),style=Object.fromEntries(table('styles.tsv'));
for(const[id]of rows)if(!style[id])throw Error('no style for '+id);
function key(){if(process.env.GEMINI_API_KEY)return process.env.GEMINI_API_KEY.trim();
 const r=cp.spawnSync('reg',['query','HKCU\\Environment','/v','GEMINI_API_KEY'],{encoding:'utf8'});const m=/REG_\w+\s+(\S+)/.exec(r.stdout||'');return m&&m[1];}
const samples=b=>{let p=12,at=0,n=b.length;if(b.toString('latin1',0,4)==='RIFF')while(p<b.length-8){const l=b.readUInt32LE(p+4);if(b.toString('latin1',p,p+4)==='data'){at=p+8;n=Math.min(b.length,at+l);break;}p+=8+l+(l&1);}
 const x=new Float32Array((n-at)>>1);for(let i=0;i<x.length;i++)x[i]=b.readInt16LE(at+2*i)/32768;return x;};
const wav=x=>{const b=Buffer.alloc(44+2*x.length);b.write('RIFF',0);b.writeUInt32LE(36+2*x.length,4);b.write('WAVEfmt ',8);b.writeUInt32LE(16,16);b.writeUInt16LE(1,20);b.writeUInt16LE(1,22);b.writeUInt32LE(OUT,24);b.writeUInt32LE(2*OUT,28);b.writeUInt16LE(2,32);b.writeUInt16LE(16,34);b.write('data',36);b.writeUInt32LE(2*x.length,40);x.forEach((v,i)=>b.writeInt16LE(Math.round(Math.max(-1,Math.min(1,v))*32767),44+2*i));return b;};
const resample=(x,r)=>{const y=new Float32Array(Math.max(0,Math.floor((x.length-1)/r)));for(let i=0;i<y.length;i++){const p=i*r,k=p|0;y[i]=x[k]*(1-p+k)+x[k+1]*(p-k);}return y;};
const lp=(x,hz)=>{const a=1-Math.exp(-2*Math.PI*hz/OUT);let o=0;return x.map(v=>o+=a*(v-o));};
const hp=(x,hz)=>{const l=lp(x,hz);return x.map((v,i)=>v-l[i]);};
function finish(x,who){x=resample(x,SR/OUT);if(who==='BROADCAST')x=lp(hp(hp(x,450),450),2600).map(v=>Math.tanh(v*5)*0.5);
 let a=0,b=x.length-1;while(a<b&&Math.abs(x[a])<0.008)a++;while(b>a&&Math.abs(x[b])<0.008)b--;x=x.slice(Math.max(0,a-OUT*0.04|0),Math.min(x.length,b+OUT*0.15|0));
 let e=0,n=0,pk=0;for(const v of x){if(Math.abs(v)>0.02){e+=v*v;n++;}pk=Math.max(pk,Math.abs(v));}if(!n)throw Error('silent');
 const g=Math.min(0.17/Math.sqrt(e/n),0.97/pk),f=OUT*0.01|0;x=x.map(v=>v*g);for(let i=0;i<f;i++){x[i]*=i/f;x[x.length-1-i]*=i/f;}return x;}
async function speak(k,who,text,how){for(let t=0;;t++){
 const r=await fetch('https://generativelanguage.googleapis.com/v1beta/interactions',{method:'POST',headers:{'x-goog-api-key':k,'Content-Type':'application/json'},body:JSON.stringify({model:MODEL,input:[{type:'user_input',content:[{type:'text',text,annotations:[{type:'speech_metadata',style:how}]}]}],response_format:{type:'audio'},generation_config:{speech_config:[{voice:VOICE[who]||who}]}}),signal:AbortSignal.timeout(60000)});
 const j=await r.json().catch(()=>({}));if(r.ok){const c=(j.steps||[]).flatMap(s=>s.content||[]).find(c=>c.data);if(!c)throw Error('no sound in the answer: '+JSON.stringify(j).slice(0,300));return Buffer.from(c.data,'base64');}
 const say=String((j.error&&j.error.message)||r.status).split(k).join('***').slice(0,400);if((r.status!==429&&r.status<500)||t>=2)throw Error(r.status+' '+say);await new Promise(d=>setTimeout(d,21000));}}
module.exports={finish,wav,samples,speak,key};
if(require.main===module)(async()=>{const want=process.argv.slice(2);for(const d of['raw','voice'])fs.mkdirSync(d,{recursive:true});
 const list=rows.filter(r=>want.includes('all')?!fs.existsSync(`voice/${r[0]}.wav`):want.includes(r[0]));if(process.env.DRY){console.log(list.map(r=>`${r[0]} ${VOICE[r[1]]}: ${style[r[0]]}`).join('\n'));return;}
 const k=key();if(!k){console.log('No key yet.');process.exitCode=2;return;}
 const stop=Date.now()+100000;for(const[id,who,text]of list){if(Date.now()>stop){console.log('more to do');break;}
  try{const b=await speak(k,who,text,style[id]);fs.writeFileSync(`raw/${id}.wav`,b);const x=finish(samples(b),who);fs.writeFileSync(`voice/${id}.wav`,wav(x));console.log(id,who,(x.length/OUT).toFixed(1)+'s');}catch(e){console.log(id,'FAILED',e.message);if(/^4/.test(e.message))break;}}})();

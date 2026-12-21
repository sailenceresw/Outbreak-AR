// Mixes the background of the panic scenes: Nepali shouts by many voices, real screams, running feet, a siren and banging.
// Run in the same folder as speak.js, with the screams as wav files in scream/. Writes sounds/Street.wav and sounds/Siege.wav, which loop.
const fs=require('fs'),cp=require('child_process');const SR=22050;
let seed=7;const rnd=(a=1,b)=>{seed=(seed*1103515245+12345)&0x7fffffff;const r=seed/0x7fffffff;return b===undefined?r*a:a+r*(b-a);};
const calls=['भाग! भाग!','बचाऊ! बचाऊ!','छिटो! यता आऊ!','उनीहरू आए! भाग!','आमा! आमा!','ढोका बन्द गर! छिटो!','छोड मलाई! छोड!','कोही छ? बचाऊ!'];
const jobs=[];for(let i=0;i<20;i++)jobs.push({text:calls[i%calls.length],speaker_id:(i*5)%18,output_file:`shouts/w${i}.wav`});
const men=[];for(let i=0;i<8;i++)men.push({text:calls[(i*3)%calls.length],output_file:`shouts/m${i}.wav`});
for(const[model,list]of[['google',jobs],['chitwan',men]]){const r=cp.spawnSync('zip/piper/piper.exe',['-m',`voices/${model}.onnx`,'--json-input','--espeak_data','zip/piper/espeak-ng-data','--noise_scale','0.9','--noise_w','0.9','--length_scale','0.72','-q'],{input:list.map(x=>JSON.stringify(x)).join('\n')+'\n',timeout:100000});if(r.status)throw Error(String(r.stderr));}
// any 16 or 24 bit PCM wav, first channel, at SR
const read=f=>{const b=fs.readFileSync(f);let p=12,c=1,r=SR,bits=16,d,n;while(p<b.length-8){const id=b.toString('latin1',p,p+4),l=b.readUInt32LE(p+4);if(id==='fmt '){c=b.readUInt16LE(p+10);r=b.readUInt32LE(p+12);bits=b.readUInt16LE(p+22);}if(id==='data'){d=p+8;n=Math.min(l,b.length-d);break;}p+=8+l+(l&1);}
 const s=bits/8*c,m=Math.floor(n/s),x=new Float32Array(m);for(let i=0;i<m;i++)x[i]=bits===24?b.readIntLE(d+i*s,3)/8388608:b.readInt16LE(d+i*s)/32768;return r===SR?x:resample(x,r/SR);};
const resample=(x,r)=>{if(r>1.5){const k=Math.round(r);x=x.map((v,i)=>{let s=0;for(let j=0;j<k;j++)s+=x[i+j]||0;return s/k;});}const y=new Float32Array(Math.floor((x.length-1)/r));for(let i=0;i<y.length;i++){const p=i*r,k=p|0;y[i]=x[k]*(1-p+k)+(x[k+1]||0)*(p-k);}return y;};
const lp=(x,hz)=>{const a=1-Math.exp(-2*Math.PI*hz/SR);let o=0;return x.map(v=>o+=a*(v-o));};
const hp=(x,hz)=>{const l=lp(x,hz);return x.map((v,i)=>v-l[i]);};
const even=(x,to)=>{let e=0,n=0;for(const v of x)if(Math.abs(v)>0.02){e+=v*v;n++;}const g=to/Math.sqrt(e/Math.max(n,1));return x.map(v=>v*g);};
const strain=x=>x.map(v=>Math.tanh(v*3)*0.5);
// split a long take into its separate screams
const takes=x=>{const w=SR/50|0,out=[];let from=-1,quiet=0;for(let i=0;i+w<x.length;i+=w){let e=0;for(let j=0;j<w;j++)e+=x[i+j]**2;const loud=Math.sqrt(e/w)>0.05;if(loud){if(from<0)from=i;quiet=0;}else if(from>=0&&++quiet>10){if(i-from>SR*0.5&&i-from<SR*4)out.push(x.slice(from,i));from=-1;quiet=0;}}return out;};
const screams=[...takes(hp(read('scream/men.wav'),250)),read('scream/ahhh.wav'),read('scream/demon.wav')].map(x=>even(x,0.2));
const shouts=[];for(let i=0;i<20;i++)shouts.push(even(strain(resample(read(`shouts/w${i}.wav`),rnd(1.08,1.25))),0.2));for(let i=0;i<8;i++)shouts.push(even(strain(resample(read(`shouts/m${i}.wav`),rnd(1.05,1.3))),0.2));
console.log(screams.length,'screams',shouts.length,'shouts');
function mix(name,seconds,build,room){const n=seconds*SR|0,dry=new Float32Array(n),wet=new Float32Array(n);
 // everything wraps round the end, so the loop has no seam
 const add=(x,at,g,send)=>{const o=at*SR|0;for(let i=0;i<x.length;i++){const k=(o+i)%n;dry[k]+=x[i]*g;wet[k]+=x[i]*g*send;}};build(add);
 const out=dry.slice();for(let t=0;t<40;t++){const d=(0.02+t*t*room/1600)*SR|0,g=0.32*Math.exp(-t/12)*(t%2?-1:1);for(let i=0;i<n;i++)out[(i+d)%n]+=wet[i]*g;}
 let pk=0,e=0;for(const v of out){pk=Math.max(pk,Math.abs(v));e+=v*v;}const g=Math.min(0.13/Math.sqrt(e/n),2.2/pk);const y=out.map(v=>Math.tanh(v*g*1.1)*0.9);
 const b=Buffer.alloc(44+2*n);b.write('RIFF',0);b.writeUInt32LE(36+2*n,4);b.write('WAVEfmt ',8);b.writeUInt32LE(16,16);b.writeUInt16LE(1,20);b.writeUInt16LE(1,22);b.writeUInt32LE(SR,24);b.writeUInt32LE(2*SR,28);b.writeUInt16LE(2,32);b.writeUInt16LE(16,34);b.write('data',36);b.writeUInt32LE(2*n,40);y.forEach((v,i)=>b.writeInt16LE(Math.round(v*32767),44+2*i));fs.writeFileSync(`sounds/${name}.wav`,b);console.log(name,seconds+'s',(b.length/1e6).toFixed(2)+'MB');}
const noise=(s,f)=>{const x=new Float32Array(s*SR|0);for(let i=0;i<x.length;i++)x[i]=(rnd(2)-1)*f(i/SR);return x;};
const step=()=>lp(noise(0.09,t=>Math.exp(-t*60)),rnd(700,1500));
const bang=()=>{const x=lp(noise(0.5,t=>Math.exp(-t*14)),420);for(let i=0;i<x.length;i++){const t=i/SR;x[i]=x[i]*2.2+Math.sin(2*Math.PI*78*t)*Math.exp(-t*13)*0.9;}return x;};
mix('Street',16,add=>{
 for(let i=0;i<26;i++)add(lp(shouts[i%shouts.length],rnd(1500,4500)),rnd(16),rnd(0.25,0.8),0.9);
 for(let i=0;i<9;i++)add(lp(resample(screams[i%screams.length],rnd(0.95,1.2)),rnd(2500,6000)),i*1.75+rnd(0.8),rnd(0.35,0.75),1);
 for(let r=0;r<7;r++){let t=rnd(14);const pace=rnd(0.25,0.33);for(let k=0;k<11;k++)add(step(),(t+k*pace+rnd(0.02))%16,0.9*Math.sin(Math.PI*(k+1)/12),0.3);}
 const wail=new Float32Array(16*SR);let ph=0;for(let i=0;i<wail.length;i++){const t=i/SR;ph+=2*Math.PI*(560+170*Math.sin(2*Math.PI*t/4))/SR;wail[i]=(Math.sin(ph)+0.3*Math.sin(2*ph))*0.035;}add(wail,0,1,0.6);
},0.7);
mix('Siege',14,add=>{
 let t=0.4;while(t<13.4){const k=2+rnd(3)|0;for(let i=0;i<k;i++)add(bang(),(t+i*rnd(0.26,0.34))%14,rnd(0.35,0.6),0.8);t+=k*0.3+rnd(0.5,1.5);}
 for(let i=0;i<12;i++)add(lp(shouts[(i*3+1)%shouts.length],rnd(500,1000)),rnd(14),rnd(0.3,0.7),1);
 for(let i=0;i<4;i++)add(lp(screams[(i*2+1)%screams.length],rnd(700,1300)),i*3.4+rnd(1),rnd(0.35,0.6),1);
},0.45);

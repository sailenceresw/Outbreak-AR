// Finishes the spoken lines: Dinesh lower, Suraj higher, the broadcast through a loudspeaker; silence trimmed, loudness evened.
const fs=require('fs');const SR=22050;
const rows=fs.readFileSync(__dirname+'/lines.tsv','utf8').trim().split('\n').map(l=>l.split('\t'));
const read=f=>{const b=fs.readFileSync(f),n=(b.length-44)>>1,x=new Float32Array(n);for(let i=0;i<n;i++)x[i]=b.readInt16LE(44+2*i)/32768;return x;};
const write=(f,x)=>{const b=Buffer.alloc(44+2*x.length);b.write('RIFF',0);b.writeUInt32LE(36+2*x.length,4);b.write('WAVEfmt ',8);b.writeUInt32LE(16,16);b.writeUInt16LE(1,20);b.writeUInt16LE(1,22);b.writeUInt32LE(SR,24);b.writeUInt32LE(2*SR,28);b.writeUInt16LE(2,32);b.writeUInt16LE(16,34);b.write('data',36);b.writeUInt32LE(2*x.length,40);x.forEach((v,i)=>b.writeInt16LE(Math.round(Math.max(-1,Math.min(1,v))*32767),44+2*i));fs.writeFileSync(f,b);};
// playing faster raises the voice; the lines were spoken slower to make up for it
const resample=(x,r)=>{const y=new Float32Array(Math.floor(x.length/r)-1);for(let i=0;i<y.length;i++){const p=i*r,k=p|0,f=p-k;y[i]=x[k]*(1-f)+(x[k+1]||0)*f;}return y;};
const hp=(x,hz)=>{const a=Math.exp(-2*Math.PI*hz/SR);let p=0,o=0;return x.map(v=>{o=a*(o+v-p);p=v;return o;});};
const lp=(x,hz)=>{const a=1-Math.exp(-2*Math.PI*hz/SR);let o=0;return x.map(v=>o+=a*(v-o));};
let total=0;for(const[id,who]of rows){let x=read(`raw/${id}.wav`);
 if(who==='DINESH')x=resample(x,0.9);if(who==='SURAJ')x=resample(x,1.16);if(who==='BROADCAST')x=lp(hp(hp(x,450),450),2600).map(v=>Math.tanh(v*5)*0.5);
 let a=0,b=x.length-1;while(a<b&&Math.abs(x[a])<0.012)a++;while(b>a&&Math.abs(x[b])<0.012)b--;x=x.slice(Math.max(0,a-SR*0.04|0),Math.min(x.length,b+SR*0.12|0));
 let e=0,n=0,pk=0;for(const v of x){if(Math.abs(v)>0.02){e+=v*v;n++;}pk=Math.max(pk,Math.abs(v));}const g=Math.min(0.17/Math.sqrt(e/n),0.97/pk);x=x.map(v=>v*g);
 const fade=SR*0.01|0;for(let i=0;i<fade;i++){x[i]*=i/fade;x[x.length-1-i]*=i/fade;}
 write(`voice/${id}.wav`,x);total+=x.length/SR;}
console.log(rows.length,'lines',total.toFixed(0)+'s',(fs.readdirSync('voice').reduce((s,f)=>s+fs.statSync('voice/'+f).size,0)/1e6).toFixed(1)+'MB');

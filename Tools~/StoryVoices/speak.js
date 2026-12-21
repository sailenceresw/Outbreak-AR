const fs=require('fs'),cp=require('child_process');
// who speaks with which voice: model, speaker, pace
const cast={ASHA:['google',8,1.0],MIRA:['google',11,0.95],BROADCAST:['google',16,1.05],NARRATOR:['chitwan',0,1.1],DINESH:['chitwan',0,1.2],SURAJ:['chitwan',0,1.05]};
const rows=fs.readFileSync(__dirname+'/lines.tsv','utf8').trim().split('\n').map(l=>l.split('\t'));
console.log('lines',rows.length);
const groups={};for(const[id,who,text]of rows){const[m,s,p]=cast[who];(groups[m+'|'+p]??=[]).push({text,...(m==='google'?{speaker_id:s}:{}),output_file:`raw/${id}.wav`});}
let k=0;for(const g in groups){const[m,p]=g.split('|'),t=Date.now();
 const r=cp.spawnSync('zip/piper/piper.exe',['-m','voices/'+m+'.onnx','--json-input','--espeak_data','zip/piper/espeak-ng-data','--noise_scale','0.5','--noise_w','0.333','--length_scale',p,'--sentence_silence','0.35','-q'],{input:groups[g].map(r=>JSON.stringify(r)).join('\n')+'\n',timeout:100000});
 console.log(g,groups[g].length,'lines exit',r.status,Date.now()-t+'ms',r.status?String(r.stderr).slice(-300):'');}
let tot=0,bad=[];for(const[id]of rows){const f=`raw/${id}.wav`;if(!fs.existsSync(f)){bad.push(id);continue;}const s=(fs.statSync(f).size-44)/44100;tot+=s;if(s<0.6||s>10)bad.push(id+':'+s.toFixed(1));}
console.log('total',tot.toFixed(0)+'s','odd:',bad.join(' ')||'none');

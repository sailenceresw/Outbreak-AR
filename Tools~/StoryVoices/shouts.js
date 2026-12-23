// Makes the shouts of the crowd in the panic scenes, each by another voice. Run after gemini.js, then crowd.js.
const g=require('./gemini.js'),fs=require('fs');
const S=[['Zephyr','भाग! भाग!','screaming in panic while running'],['Fenrir','बचाऊ! बचाऊ!','screaming for help, terrified'],['Aoede','छिटो! यता आऊ!','shouting urgently to others over noise'],['Orus','उनीहरू आए! भाग!','yelling a warning in terror'],['Autonoe','आमा! आमा!','crying out desperately, sobbing'],['Alnilam','ढोका बन्द गर! छिटो!','shouting an order in panic'],['Laomedeia','छोड मलाई! छोड!','screaming, struggling'],['Algenib','कोही छ? बचाऊ!','hoarse shouting for help'],['Pulcherrima','बचाऊ! बचाऊ!','screaming for help, voice cracking'],['Iapetus','भाग! भाग!','shouting out of breath, running']];
(async()=>{const k=g.key(),todo=S.map((s,i)=>[i,...s]).filter(s=>!fs.existsSync('shouts/s'+s[0]+'.wav'));
 const work=async()=>{for(let s;s=todo.shift();){try{fs.writeFileSync('shouts/s'+s[0]+'.wav',await g.speak(k,s[1],s[2],s[3]));console.log(s[0],s[1],'ok');}catch(e){console.log(s[0],'FAILED',e.message);if(/^4/.test(e.message))todo.length=0;}}};
 await work();})();

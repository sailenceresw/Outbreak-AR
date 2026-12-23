// node piece.js <raw name> <from s> <to s> <out id> <who> : cuts one piece of a raw recording into try/<out id>.wav
const g=require('./gemini.js'),fs=require('fs');const[name,a,b,id,who]=process.argv.slice(2);fs.mkdirSync('try',{recursive:true});
const x=g.samples(fs.readFileSync(`raw/${name}.wav`)),SR=24000;fs.writeFileSync(`try/${id}.wav`,g.wav(g.finish(x.slice(Math.max(0,a*SR-SR*0.1|0),b*SR+SR*0.1|0),who)));

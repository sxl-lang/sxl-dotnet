import fs from 'node:fs';
import assert from 'node:assert/strict';
import {spawnSync} from 'node:child_process';
import {resolve} from 'node:path';
import {pathToFileURL} from 'node:url';
const upstream=resolve(process.argv[2]);
const {parse,stringify,canonicalize}=await import(pathToFileURL(resolve(upstream,'dist/index.js')));
const profile='sxl-core-0.3-canonical-1';
const canonical=v=>canonicalize(v,{profile});
const options=[{}, {tables:false,structural:false},{tables:false},{structural:false}];
const fixture=JSON.parse(fs.readFileSync(resolve(upstream,'conformance/core-0.3.json'),'utf8'));
const cases=[...fixture.valid.map((c,i)=>({id:'valid-'+i,sxl:c.sxl,expected:c.canonical})),...fixture.invalid.map((c,i)=>({id:'invalid-'+i,sxl:c.sxl,status:'syntax'}))];
let seed=30203;
const next=n=>{seed=(Math.imul(seed,1664525)+1013904223)>>>0;return seed%n};
const atom=()=>['null','true','-0','1.25','"a/b"','"é"','@int(9007199254740993)','@decimal(-0.0001200)','@date("2024-02-29")','@timestamp("2024-01-01T01:00:00.123456789+01:00")'][next(10)];
function generate(d){if(!d)return atom();switch(next(5)){case 0:return '['+Array.from({length:next(6)},()=>generate(d-1)).join(',')+']';case 1:return '{z:'+generate(d-1)+',a:'+generate(d-1)+'}';case 2:return '@array(int?)[1,null,'+next(10000)+']';case 3:return '@table(id:int,cost:decimal?)[1|1.20\n2|null]';default:return atom();}}
for(let i=0;i<500;i++)cases.push({id:'seed-'+i,sxl:generate(4)});
for(const [sxl,limits,limit] of [['[1]',{maxDepth:0},'maxDepth'],['[1,2]',{maxNodes:2},'maxNodes'],['@int(123)',{maxExactNumberDigits:2},'maxExactNumberDigits'],['@table(a)[1\n2]',{maxTableRows:1},'maxTableRows'],['"abc"',{maxStringLength:2},'maxStringLength'],['[1,2]',{maxArrayElements:1},'maxArrayElements']])cases.push({id:'limit-'+cases.length,sxl,limits,status:'limit',limit});
const requests=[],expected=new Map();
for(const c of cases){
 if(c.status){let error;try{parse(c.sxl,{limits:c.limits})}catch(e){error=e}assert.ok(error,c.id);if(c.limit)assert.equal(error.limit??(error.constructor.name==='ExactNumberLimitError'?'maxExactNumberDigits':undefined),c.limit,c.id);requests.push(c);expected.set(c.id,c);continue;}
 const v=parse(c.sxl),canon=canonical(v);if(c.expected!==undefined)assert.equal(canon,c.expected,c.id);
 for(const [i,sxl] of [c.sxl,...options.map(o=>stringify(v,o))].entries()){const id=c.id+'/'+i;requests.push({id,sxl});expected.set(id,{status:'ok',canonical:canon});}
}
fs.writeFileSync('native-requests.jsonl',requests.map(x=>JSON.stringify(x)).join('\n')+'\n');
const run=spawnSync('dotnet',['run','--project','conformance/Probe/Probe.csproj','-c','Release','--no-build','--','native-requests.jsonl'],{encoding:'utf8',maxBuffer:64*1024*1024});
assert.equal(run.status,0,run.stderr||String(run.error));
const seen=new Set();let reverse=0;
for(const line of run.stdout.trim().split('\n')){const r=JSON.parse(line),e=expected.get(r.id);assert.ok(e&&!seen.has(r.id),r.id);seen.add(r.id);assert.equal(r.status,e.status,r.id);if(e.limit)assert.equal(r.limit,e.limit,r.id);if(r.status==='ok'){assert.equal(r.canonical,e.canonical,r.id);assert.equal(r.wires.length,4);for(const wire of r.wires){assert.equal(canonical(parse(wire)),e.canonical,r.id);reverse++;}}}
assert.equal(seen.size,expected.size);
console.log(JSON.stringify({sourceCases:cases.length,forwardChecks:seen.size,reverseChecks:reverse,seed:30203}));

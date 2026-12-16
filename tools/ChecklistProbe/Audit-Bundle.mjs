// Local evidence only: list source paths from generated JS sourcemaps, without source contents.
import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
const dist=process.argv[2];
if(!dist) throw new Error('Usage: node Audit-Bundle.mjs <TemplateApp/dist>');
const maps=[];
function scan(dir) {
  for(const entry of fs.readdirSync(dir,{withFileTypes:true})) {
    const file=path.join(dir,entry.name);
    if(entry.isDirectory()) scan(file);
    else if(entry.isFile() && entry.name.endsWith('.js.map')) {
      const raw=fs.readFileSync(file);
      const map=JSON.parse(raw.toString('utf8').replace(/^\uFEFF/,''));
      const js=file.slice(0,-4);
      const sources=(map.sources??[]).map(String);
      maps.push({file:path.relative(dist,file),sha256:crypto.createHash('sha256').update(raw).digest('hex'),
        javascriptSHA256:fs.existsSync(js)?crypto.createHash('sha256').update(fs.readFileSync(js)).digest('hex'):null,
        sourceCount:sources.length,sources});
    }
  }
}
scan(dist);
if(!maps.length) throw new Error('No external JS sourcemap found; bundled-source attribution remains unverified.');
console.log(JSON.stringify({localAuditOnly:true,redistributionCleared:false,maps},null,2));

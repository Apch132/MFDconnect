import { readFileSync } from 'node:fs';

const lock = JSON.parse(readFileSync(process.argv[2], 'utf8').replace(/^\uFEFF/, ''));
if (!lock.packages || typeof lock.packages !== 'object' || Array.isArray(lock.packages)) {
    throw new Error('Expected npm lockfile with a packages map (v2 or v3)');
}
// Root package is audited separately. An array avoids empty or case-colliding
// property names when Windows PowerShell 5.1 parses the JSON.
const packages = Object.entries(lock.packages)
    .filter(([name]) => name !== '')
    .map(([name, value]) => ({ Name: name, Link: value.link === true }));
// ASCII JSON also avoids Windows PowerShell native stdout code-page issues.
process.stdout.write(JSON.stringify({ packages }).replace(/[^\x20-\x7e]/g,
    c => '\\u' + c.charCodeAt(0).toString(16).padStart(4, '0')));

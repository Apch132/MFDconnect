import {readFileSync} from "node:fs";
import assert from "node:assert/strict";
const bytes=readFileSync(process.argv[2]);
assert.equal(bytes.subarray(0,8).toString("hex"),"0061736d01000000");
const mod=new WebAssembly.Module(bytes);
const exports=WebAssembly.Module.exports(mod).map(x=>x.name);
const imports=WebAssembly.Module.imports(mod);
console.log("Exports",exports,"Imports",imports);
for(const symbol of ["module_init","module_deinit","mfd_efb_protocol_2","malloc","free","GetSimConnectVersion"])
    assert(exports.includes(symbol),"Missing export "+symbol);
assert(!imports.some(x=>x.name.includes("__stack_chk_fail")),"Unresolved stack guard");
for(const name of ["fsCommBusRegister","fsCommBusCall","fsPlannedRouteGetEfbRoute"])
    assert(imports.some(x=>x.name.includes(name)),"Missing import "+name);

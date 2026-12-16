// Run against the CommonJS output compiled from Probe.ts. No simulator in this test.
import vm from 'node:vm';
import fs from 'node:fs';
import assert from 'node:assert/strict';
let AppClass, callback, status, mode, fault = '', pixels = 'clear';
let drawCount = 0;
const fail = name => { throw Object.assign(new Error('synthetic'),{name}); };
class AppView { onOpen() {} onPause() {} onClose() {} onResume() {} destroy() {} }
class BingComponent {
    static rgbaColor(...values) { return values.reduce((n,x,i)=>n+x*256**i,0); }
    wake() {} sleep() {} destroy() {} isBound() { return true; }
    setPositionRadius(_,radius) { assert.equal(radius,74080); }
}
const sdk = {
    BingComponent, ArraySubject:{create:x=>x}, Subject:{create:x=>({set:v=>{mode=v.mode;}})},
    FSComponent:{
        createRef:()=>({getOrDefault(){ return this.instance; }}),
        buildComponent:(type,props)=>{
            const element = type==='div' ? {querySelector:()=>({})} : new type(props);
            if (props.ref) props.ref.instance = element;
            if (props.style?.includes('pre-wrap')) status=element;
            return {instance:element};
        }
    }
};
const context = {
    clearRect(){pixels='clear';},
    fillRect(){if(fault==='local-draw') fail('NotSupportedError'); pixels='local';},
    drawImage(){drawCount++; if(fault==='draw') fail('NotSupportedError'); pixels='radar';},
    getImageData(){
        if(pixels==='local') {
            if(fault==='local-read') fail('NotSupportedError');
            return {data:[255,0,0,255]};
        }
        if(fault==='security') fail('SecurityError');
        if(fault==='read') fail('NotSupportedError');
        if(fault==='transient') fail('InvalidStateError');
        return {data:mode==='top'?[0,255,0,255]:[0,0,0,0]};
    }
};
const runtime = {
    exports:{}, Error, require:id=>id.endsWith('efb-api') ? {App:class {},AppView,Efb:{use:c=>AppClass=c}} : sdk,
    window:{setInterval(fn,ms){assert.equal(ms,1000); callback=fn; return 1;},clearInterval(){callback=null;}},
    document:{createElement:()=>({getContext:()=>{if(fault==='init') fail('NotSupportedError'); return fault==='null-context'?null:context;}})},
    SimVar:{GetSimVarValue:()=>1}, LatLong:class {}, EBingMode:{PLANE:1}, EWeatherRadar:{OFF:'off',TOPVIEW:'top'}
};
vm.runInNewContext(fs.readFileSync(process.argv[2],'utf8'),runtime);
const page = new AppClass().render().instance;
page.render();
page.onOpen();
for(let i=0;i<20;i++) callback();
assert.match(status.textContent,/OFF A 0 RGB 0 PAL 0/);
assert.match(status.textContent,/ON  A 1 RGB 1 PAL 1/);
page.onPause();
assert.equal(callback,null);
for(const [kind,stage] of [['init','CANVAS INIT'],['null-context','CANVAS INIT'],['local-draw','CANVAS TEST DRAW'],['local-read','CANVAS TEST READ'],['draw','DRAW IMAGE'],['read','READ PIXELS']]) {
    fault=kind;
    page.onResume();
    callback();
    assert.match(status.textContent,/RENDER ONLY/);
    assert.ok(status.textContent.includes(stage),status.textContent);
    const calls=drawCount;
    for(let i=0;i<19;i++) callback();
    assert.match(status.textContent,/TOPVIEW/);
    assert.ok(status.textContent.includes(stage),status.textContent);
    assert.equal(drawCount,calls);
    page.onPause();
}
fault='transient';
page.onResume();
callback();
assert.match(status.textContent,/READ RETRY/);
fault='';
callback();
assert.match(status.textContent,/READ OK/);
fault='security';
callback();
assert.match(status.textContent,/READ PIXELS \/ SecurityError/);
assert.match(status.textContent,/STOPPED \/ SECURITY/);
assert.equal(callback,null);
page.destroy();
console.log('PASS synthetic OFF/ON, stage diagnostics, render-only cycle, retry and security stop');

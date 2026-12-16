// Proof-only, local simulator transport. No production dependencies or storage.
export const readEvent="mfd.chk.probe.v1.read";
export const dataEvent="mfd.chk.probe.v1.data";
const id=v=>Number.isSafeInteger(v)&&v>=0&&v<=2147483647;
const text=v=>{
    if (typeof v!=="string") return "";
    if (v.length>512) throw Error("TEXT LIMIT");
    return v;
};
export function snapshot(raw,visible) {
    if (!raw || !Array.isArray(raw.aGroups)||raw.aGroups.length>16) throw Error("GROUPS");
    let budget=2000;
    function rows(input,depth) {
        if (!Array.isArray(input)||depth>5) throw Error("ROWS");
        return input.map(r=>{
            if (--budget<0||!r||!id(r.nCheckpointId)) throw Error("NODE");
            if (r.bIsActualCheckpoint===true)
                return {id:r.nCheckpointId,subject:text(r.sSubject),expectation:text(r.sExpectation),
                    checked:typeof r.bIsChecked==="boolean"?r.bIsChecked:null,
                    level:id(r.iLvlOfDetail)?r.iLvlOfDetail:null};
            if (Array.isArray(r.aChildren))
                return {id:r.nCheckpointId,subject:text(r.sSubject),optional:r.bIsFacultative===true,
                    link:Number.isSafeInteger(r.nLinkId)?r.nLinkId:null,children:rows(r.aChildren,depth+1)};
            throw Error("UNKNOWN NODE");
        });
    }
    const pages=[];
    for (const g of raw.aGroups) {
        if (!g||typeof g.sId!=="string"||!g.sId||g.sId.length>128||!Array.isArray(g.aSteps)) throw Error("GROUP");
        const cached=new Map();
        for (const p of (Array.isArray(g.aPages)?g.aPages:[]).slice(0,512))
            if (p&&id(p.nPageId)) cached.set(p.nPageId,p);
        const seen=new Set();
        for (const step of g.aSteps) {
            if (!step||!Array.isArray(step.aPages)) throw Error("STEP");
            for (const p of step.aPages) {
                if (!p||!id(p.nPageId)||seen.has(p.nPageId)) continue;
                seen.add(p.nPageId);
                if (pages.length>=128) throw Error("PAGE LIMIT");
                const c=cached.get(p.nPageId);
                const loaded=!!c&&Array.isArray(c.aCheckpoints)&&c.aCheckpoints.length>0;
                pages.push({group:g.sId,id:p.nPageId,title:text(p.sDesc),loaded,rows:loaded?rows(c.aCheckpoints,0):[]});
            }
        }
    }
    return {v:1,visible:!!visible,pages};
}
export function frames(nonce,value) {
    if (!/^[0-9a-f]{32}$/.test(nonce)) throw Error("NONCE");
    const ascii=JSON.stringify(value).replace(/[^\x20-\x7e]/g,c=>"\\u"+("0000"+c.charCodeAt(0).toString(16)).slice(-4));
    if (ascii.length>48000) throw Error("SIZE");
    const total=Math.max(1,Math.ceil(ascii.length/700));
    return Array.from({length:total},(_,i)=>nonce+"|"+i+"|"+total+"|"+ascii.slice(i*700,(i+1)*700));
}

// Accept exactly 32 lowercase hex characters, optionally followed by one NUL.
export function parseNonce(value) {
    if (typeof value!=="string") return null;
    const candidate=value.length===33 && value.charCodeAt(32)===0?value.slice(0,32):value;
    return /^[0-9a-f]{32}$/.test(candidate)?candidate:null;
}

// Version 2 runtime only. The diagnostic v1 protocol above remains unchanged.
export function parseSyncRequest(arg) {
    if(typeof arg!=="string"||arg.length>240)return null;
    if(arg.charCodeAt(arg.length-1)===0)arg=arg.slice(0,-1);
    const p=arg.split("|"),nonce=parseNonce(p[0]);
    if(!nonce)return null;
    if(p.length===1)return {kind:"read",nonce,reset:false};
    if(p.length===2&&p[1]==="reset")return {kind:"read",nonce,reset:true};
    if(p.length!==6||!parseNonce(p[1])||!/^[A-Z_]{1,64}$/.test(p[2])||
       !/^\d{1,10}$/.test(p[3])||!/^\d{1,10}$/.test(p[4])||!["0","1"].includes(p[5]))return null;
    const page=Number(p[3]),step=Number(p[4]);
    return id(page)&&id(step)?{kind:"set",nonce,token:p[1],group:p[2],page,step,checked:p[5]==="1"}:null;
}
export function completionRows(args) {
    const out=[];
    let budget=2200;
    function visit(node,depth) {
        if(--budget<0||depth>5||!node||typeof node!=="object")return;
        if(Array.isArray(node)){for(const entry of node.slice(0,2000))visit(entry,depth+1);return;}
        if(id(node.nPageId)&&id(node.nCheckpointId)&&typeof node.bUIChecked==="boolean")
            out.push({key:node.nPageId+":"+node.nCheckpointId,checked:node.bUIChecked,skipped:node.bUISkipped===true});
        for(const key of ["aPages","aCheckpoints"])if(Array.isArray(node[key]))visit(node[key],depth+1);
    }
    visit(args,0);
    return out;
}
export function structure(value) {
    return JSON.stringify(value.pages,(key,v)=>["checked","skipped"].includes(key)?undefined:v);
}
export function withCompletion(value,changes) {
    const counts=new Map();
    for(const page of value.pages)counts.set(page.id,(counts.get(page.id)||0)+1);
    for(const page of value.pages) {
        if(counts.get(page.id)!==1)continue;
        for(const row of page.rows) {
            if(row.children)continue;
            const state=changes.get(page.id+":"+row.id);
            if(state){row.checked=state.checked;row.skipped=state.skipped;}
        }
    }
    return value;
}
export function writeTarget(value,request) {
    if(request.kind!=="set")return null;
    const pages=value.pages.filter(p=>p.id===request.page);
    if(pages.length!==1||pages[0].group!==request.group||!pages[0].loaded||pages[0].rows.some(r=>r.children))return null;
    const rows=pages[0].rows.filter(r=>r.id===request.step);
    return rows.length===1?rows[0]:null;
}

// Bounded native page comparison: diagnostic state only; actions can fill missing metadata.
function actionText(value) {
    return typeof value==="string"&&value.length<=512&&value.trim().length>0&&!/^(?:@|TT:)/i.test(value)&&!/[\x00-\x1f\x7f-\x9f]/.test(value);
}
export function selectComparisonPage(value,attempted,request) {
    const pages=value.pages.filter(p=>p.loaded&&["ID_NORMAL","ID_ABNORMAL","ID_EMERGENCY"].includes(p.group)&&p.rows.length>0&&p.rows.every(r=>!r.children)&&new Set(p.rows.map(r=>r.id)).size===p.rows.length);
    if(request?.kind==="set"){
        const matches=pages.filter(p=>p.group===request.group&&p.id===request.page);
        return matches.length===1&&value.pages.filter(p=>p.id===request.page).length===1?{group:request.group,page:request.page}:null;
    }
    const available=pages.filter(p=>!attempted.has(p.group+":"+p.id));
    const selected=available.find(p=>p.rows.some(r=>!actionText(r.expectation)))??(attempted.size===0?available[0]:null);
    return selected?{group:selected.group,page:selected.id}:null;
}
export function compareNativePage(value,target,raw,step) {
    const matches=value.pages.filter(p=>p.group===target.group&&p.id===target.page);
    if(matches.length!==1||!raw||!Array.isArray(raw.aCheckpoints)||
        (raw.nPageId!==undefined&&raw.nPageId!==target.page))return null;
    const page=matches[0];
    if(!page.loaded||page.rows.some(r=>r.children)||page.rows.length!==raw.aCheckpoints.length||
        new Set(page.rows.map(r=>r.id)).size!==page.rows.length)return null;
    const byId=new Map();
    for(const row of raw.aCheckpoints){
        if(!row||row.bIsActualCheckpoint!==true||!Number.isSafeInteger(row.nCheckpointId)||byId.has(row.nCheckpointId))return null;
        byId.set(row.nCheckpointId,row);
    }
    let groupActions=0,pageActions=0,checkedMismatches=0,unknown=0,groupChecked=null,pageChecked=null;
    const actions=[];
    for(const row of page.rows){
        const native=byId.get(row.id);
        if(!native||native.sSubject!==row.subject)return null;
        if(actionText(row.expectation))groupActions++;
        if(actionText(native.sExpectation)){pageActions++;actions.push([row.id,native.sExpectation]);}
        const checked=typeof native.bIsChecked==="boolean"?native.bIsChecked:null;
        if(typeof row.checked!=="boolean"||checked===null)unknown++;
        else if(row.checked!==checked)checkedMismatches++;
        if(row.id===step){groupChecked=typeof row.checked==="boolean"?row.checked:null;pageChecked=checked;}
    }
    return {rows:page.rows.length,groupActions,pageActions,checkedMismatches,unknown,groupChecked,pageChecked,actions};
}
export function applyPageExpectations(value,cache) {
    for(const page of value.pages){
        const actions=cache.get(page.group+":"+page.id);
        if(!actions||!page.loaded||page.rows.some(r=>r.children))continue;
        for(const row of page.rows){
            const action=actions.get(row.id);
            if(!actionText(row.expectation)&&actionText(action))row.expectation=action;
        }
    }
    return value;
}

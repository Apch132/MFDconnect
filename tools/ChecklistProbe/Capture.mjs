// Passive, bounded shape diagnostics. No raw payload retention or network export.
export const events = ["ChecklistWholeData","ChecklistConfig","ChecklistCompletion","ChecklistEvaluation","ChecklistFeedback"];
export function describeArgs(args) {
    let budget=60;
    const visited=new WeakSet();
    function visit(value,depth) {
        if (--budget<0) return "...";
        if (value===null) return "null";
        if (typeof value==="string") {
            if (depth===0 && value.length<=65536 && /^[\s]*[\[{]/.test(value)) {
                try { return "json:"+visit(JSON.parse(value),depth+1); } catch { /* not JSON */ }
            }
            return "str("+value.length+")";
        }
        if (typeof value!=="object") return typeof value;
        if (visited.has(value)) return "cycle";
        visited.add(value);
        if (Array.isArray(value)) {
            if (depth>=4 || !value.length) return "array["+value.length+"]";
            return "array["+value.length+"]:"+visit(value[0],depth+1);
        }
        if (depth>=4) return "object";
        const keys=Object.keys(value);
        return "{"+keys.slice(0,8).map(key=> {
            const descriptor=Object.getOwnPropertyDescriptor(value,key);
            return key.slice(0,40)+":"+(descriptor && "value" in descriptor?visit(descriptor.value,depth+1):"accessor");
        }).join(",")+(keys.length>8?",...":"")+"}";
    }
    return args.slice(0,4).map(v=>visit(v,0)).join(" | ").slice(0,500) || "(no arguments)";
}

// Independently validate the response fields observed at the native EFB call sites.
// No raw checklist is retained. The local probe displays at most two short examples.
const isObject=v=>v!==null && typeof v==="object";
const validId=v=>Number.isSafeInteger(v) && v>=0 && v<=2147483647;
const short=v=>typeof v==="string"?v.replace(/[\r\n\t]/g," ").slice(0,100):"";
export function inspectPage(value) {
    if (!isObject(value) || !Array.isArray(value.aCheckpoints))
        return {valid:false,items:0,blocks:0,samples:[],truncated:false};
    let items=0,blocks=0,budget=1000,truncated=false;
    const samples=[];
    function walk(rows,depth) {
        if (depth>5) {truncated=true;return;}
        for (const row of rows) {
            if (--budget<0) {truncated=true;return;}
            if (!isObject(row)) continue;
            if (row.bIsActualCheckpoint===true) {
                items++;
                if (samples.length<2 && typeof row.sSubject==="string")
                    samples.push(short(row.sSubject)+" / "+short(row.sExpectation));
            } else if (Array.isArray(row.aChildren)) {
                blocks++;
                walk(row.aChildren,depth+1);
                if (budget<0) return;
            }
        }
    }
    walk(value.aCheckpoints,0);
    return {valid:true,items,blocks,samples,truncated};
}
export function inspectGroups(value) {
    if (!isObject(value) || !Array.isArray(value.aGroups)) return null;
    const lines=[];
    let pages=0,embedded=0,first=null,missing=null;
    let inspected=0,items=0,blocks=0,truncated=false;
    const samples=[];
    for (const group of value.aGroups.slice(0,16)) {
        if (!isObject(group)) continue;
        const id=short(group.sId);
        // ID_NORMAL observed in the live EFB response. Its numeric enum is 0.
        // Other prefixed IDs are not yet observed; leave them unmapped.
        const normalized=id.trim().toLowerCase();
        const groupId=normalized==="id_normal"?0:["normal","special","emergency"].indexOf(normalized);
        const known=new Map();
        if (Array.isArray(group.aPages)) for (const page of group.aPages.slice(0,512))
            if (isObject(page) && validId(page.nPageId)) known.set(page.nPageId,page);
        const seen=new Set();
        let count=0,ready=0;
        if (Array.isArray(group.aSteps)) for (const step of group.aSteps.slice(0,32)) {
            if (!isObject(step) || !Array.isArray(step.aPages)) continue;
            for (const page of step.aPages.slice(0,512)) {
                if (!isObject(page)||!validId(page.nPageId)||seen.has(page.nPageId)||seen.size>=512) continue;
                seen.add(page.nPageId);
                count++;
                const cached=known.get(page.nPageId);
                const hasData=!!cached && Array.isArray(cached.aCheckpoints) && cached.aCheckpoints.length>0;
                if (hasData) {
                    ready++;
                    if (inspected<128) {
                        const result=inspectPage(cached);
                        inspected++;
                        items+=result.items; blocks+=result.blocks;
                        truncated=truncated||result.truncated;
                        for (const sample of result.samples)
                            if (samples.length<2) samples.push(sample);
                    } else truncated=true;
                }
                if (groupId<0) continue;
                const target={groupId,pageId:page.nPageId,title:short(page.sDesc)};
                if (!first) first=target;
                if (!hasData&&!missing) missing=target;
            }
        }
        pages+=count;embedded+=ready;
        lines.push((id||"(unknown id)")+": "+count+" pages / "+ready+" embedded"+(groupId<0?" / unmapped":" / enum "+groupId));
    }
    return {groups:value.aGroups.length,pages,embedded,lines,target:missing||first,inspected,items,blocks,samples,truncated};
}

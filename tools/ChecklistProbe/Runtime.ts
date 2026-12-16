import { App, AppBootMode, AppSuspendMode, AppView, AppViewProps, Efb, TVNode } from '@microsoft/msfs-efb-api';
import { FSComponent, NodeInstance, VNode } from '@microsoft/msfs-sdk';
import { snapshot, frames, parseSyncRequest, completionRows, structure, withCompletion, writeTarget, selectComparisonPage, compareNativePage, applyPageExpectations } from './Transport.mjs';
import type { SyncRequest } from './Transport.mjs';

type Listener = {call(method:string,...args:unknown[]):Promise<unknown>;
    on(name:string,handler:(...args:unknown[])=>void):unknown;
    off?(name:string,handler:(...args:unknown[])=>void):unknown;
    trigger(name:string,...args:unknown[]):unknown};
type Bus = {on(name:string,handler:(...args:unknown[])=>void):unknown;
    off?(name:string,handler:(...args:unknown[])=>void):unknown;
    callSimConnect(name:string,data:string):Promise<unknown>};
declare const RegisterViewListener:(name:string,ready:()=>void)=>Listener;
declare const RegisterCommBusListener:(ready:()=>void)=>Bus;
declare const Include:{addScript(path:string):unknown};
const read='mfd.chk.v2.read', data='mfd.chk.v2.data', changed='mfd.chk.v2.changed';

// Experimental DevMode bridge: native checklist state only. No aircraft controls or storage.
class ChkView extends AppView {
    private readonly status=FSComponent.createRef<HTMLDivElement>();
    private listener?:Listener;
    private comm?:Bus;
    private checklistReady=false;
    private busReady=false;
    private disposed=false;
    private started=false;
    private scriptRequested=false;
    private timer?:number;
    private attempts=0;
    private busy=false;
    private visible=false;
    private lastRequest=0;
    private lastStatus='WAIT';
    private token='';
    private signature='';
    private lastRawChecked:boolean|null=null;
    private lastWrite='No write yet';
    private completionCount=0;
    private pageAttempted=new Set<string>();
    private pageActions=new Map<string,Map<number,string>>();
    private pageReadInFlight?:Promise<unknown>;
    private lastCompare='No page comparison yet';
    private completion=new Map<string,{key:string;checked:boolean;skipped:boolean}>();
    private changedTimer?:number;
    private readonly completionHandler=(...args:unknown[])=>{
        if(this.disposed)return;
        this.completionCount++;
        for(const state of completionRows(args)) {
            if(this.completion.size>=2000&&!this.completion.has(state.key))continue;
            this.completion.set(state.key,state);
        }
        // Coalesce native notifications. Never send checklist text unsolicited.
        if(this.token&&this.comm&&this.busReady&&this.changedTimer===undefined) {
            this.changedTimer=window.setTimeout(()=>{
                this.changedTimer=undefined;
                if(!this.disposed&&this.comm) {
                    try {void Promise.resolve(this.comm.callSimConnect(changed,'CHANGED')).catch(()=>{});} catch { /* disconnected */ }
                }
            },250);
        }
    };
    private readonly handler=(...args:unknown[])=>{void this.respond(args[0]);};

    public render():TVNode<NodeInstance,AppViewProps> {
        return FSComponent.buildComponent('div',{ref:this.rootRef,style:'width:100%;height:100%;background:black;color:white;padding:72px 24px;box-sizing:border-box;'},
            FSComponent.buildComponent('div',{ref:this.status,style:'font-size:30px;white-space:pre-wrap;'},'MFDConnect-CHK-Runtime / WAIT')) as TVNode<NodeInstance,AppViewProps>;
    }
    private show(message:string):void {
        this.lastStatus=message;
        if (this.visible && this.status.getOrDefault()) this.status.instance.textContent=
            'MFDConnect-CHK-Runtime\n'+message+'\nNative checklist sync / v2\nHOT boot / background bridge\n'+this.lastWrite+'\nCompletion events: '+this.completionCount+'\n'+this.lastCompare;
    }
    private stopTimer():void {
        if(this.timer!==undefined) window.clearInterval(this.timer);
        this.timer=undefined;
    }
    private registerBus():void {
        if(this.disposed||this.comm) return;
        try {
            if(typeof RegisterCommBusListener!=='function') {
                if(!this.scriptRequested) {
                    this.scriptRequested=true;
                    if(typeof Include==='undefined'||typeof Include.addScript!=='function') throw Error('NO INCLUDE');
                    Include.addScript('/JS/Services/CommBus.js');
                }
                if(++this.attempts>=30){this.stopTimer();this.show('BUS UNAVAILABLE');}
                return;
            }
            this.stopTimer();
            this.comm=RegisterCommBusListener(()=>{
                if(this.disposed) return;
                this.busReady=true;
                this.show(this.checklistReady?'READY':'WAIT CHECKLIST');
            });
            if(!this.comm||typeof this.comm.on!=='function'||typeof this.comm.callSimConnect!=='function') throw Error('NO BUS API');
            this.comm.on(read,this.handler);
        } catch {this.busReady=false;this.stopTimer();this.show('BUS FAILED');}
    }
    private start():void {
        if(this.started||this.disposed){this.show(this.lastStatus);return;}
        this.started=true;
        try {
            if(typeof RegisterViewListener!=='function') throw Error('NO LISTENER');
            this.listener=RegisterViewListener('JS_LISTENER_CHECKLIST',()=>{
                if(this.disposed) return;
                this.checklistReady=true;
                this.show(this.busReady?'READY':'WAIT BUS');
            });
            if(!this.listener||typeof this.listener.call!=='function'||typeof this.listener.on!=='function') throw Error('NO CALL');
            this.listener.on('ChecklistCompletion',this.completionHandler);
            this.timer=window.setInterval(()=>this.registerBus(),1000);
            this.registerBus();
        } catch {this.stopTimer();this.show('CHECKLIST FAILED');}
    }
    // Diagnostic page reads use the exact textual group identifier seen in the EFB call site.
    // A slow/rejected optional page read must not block or replace the established group path.
    private async comparePage(listener:Listener,value:unknown,request:SyncRequest|undefined,phase:string):Promise<void> {
        const target=selectComparisonPage(value,this.pageAttempted,request);
        if(!target||this.pageReadInFlight||this.disposed)return;
        const key=target.group+':'+target.page;
        this.pageAttempted.add(key);
        let timer:number|undefined;
        let result:string;
        try {
            const pending=Promise.resolve(listener.call('GET_CHECKLIST_PAGE',target.group,target.page));
            this.pageReadInFlight=pending;
            const release=()=>{if(this.pageReadInFlight===pending)this.pageReadInFlight=undefined;};
            void pending.then(release,release);
            const timeout={};
            const raw=await Promise.race([pending,new Promise<unknown>(resolve=>{timer=window.setTimeout(()=>resolve(timeout),650);})]);
            if(this.disposed)return;
            if(raw===timeout) result='TIMEOUT';
            else {
                const comparison=compareNativePage(value,target,raw,request?.kind==='set'?request.step:undefined);
                if(!comparison) result='IDENTITY/SHAPE MISMATCH';
                else {
                    this.pageActions.set(key,new Map(comparison.actions));
                    result='rows='+comparison.rows+' actions groups='+comparison.groupActions+' page='+comparison.pageActions+
                        ' checkedDiff='+comparison.checkedMismatches+' unknown='+comparison.unknown+
                        (request?.kind==='set'?' step='+request.step+' groupsChecked='+comparison.groupChecked+' pageChecked='+comparison.pageChecked:'');
                }
            }
        } catch {result='PAGE REJECTED';}
        finally {if(timer!==undefined)window.clearTimeout(timer);}
        if(this.disposed)return;
        this.lastCompare='PAGE '+phase+' '+key+' '+result;
        console.info('[MFD-CHK] '+this.lastCompare);
    }
    private clearPageComparison():void {
        this.pageAttempted.clear();this.pageActions.clear();this.lastCompare='No page comparison yet';
    }
    private async readNative(listener:Listener,request?:SyncRequest,phase?:string):Promise<unknown> {
        const value=snapshot(await listener.call('GET_CHECKLIST_GROUPS'),this.visible);
        const signature=structure(value);
        if(this.signature&&this.signature!==signature){this.completion.clear();this.token='';this.clearPageComparison();}
        this.signature=signature;
        this.lastRawChecked=request?writeTarget(value,request)?.checked??null:null;
        if(phase)await this.comparePage(listener,value,request,phase);
        // Keep the signature and check-state authority based on the original group data.
        applyPageExpectations(value,this.pageActions);
        return withCompletion(value,this.completion);
    }
    private async respond(arg:unknown):Promise<void> {
        const request=parseSyncRequest(arg), listener=this.listener,bus=this.comm;
        if(!request||this.disposed||!this.checklistReady||!this.busReady||!listener||!bus||
           this.busy||Date.now()-this.lastRequest<250) return;
        this.lastRequest=Date.now();this.busy=true;
        try {
            if(request.kind==='read'&&request.reset){this.token='';this.signature='';this.completion.clear();this.clearPageComparison();}
            let value=await this.readNative(listener,request,request.kind==='set'?'BEFORE':'READ');
            if(this.disposed)return;
            let command='NONE';
            if(request.kind==='set') {
                const row=writeTarget(value,request);
                if(request.token!==this.token||!row||typeof row.checked!=='boolean'||row.skipped||
                    typeof listener.trigger!=='function') command='REJECTED';
                else if(row.checked===request.checked&&this.lastRawChecked===request.checked) command='CONFIRMED';
                else {
                    // Invalidate the write token BEFORE dispatch; no automatic replay.
                    this.token='';
                    const expectedSignature=this.signature;
                    const key=request.page+":"+request.step;
                    // Do not acknowledge using an event cached BEFORE this write.
                    this.completion.delete(key);
                    const eventCountBefore=this.completionCount;
                    console.info("[MFD-CHK] SEND page="+request.page+" step="+request.step+" desired="+request.checked+" rawBefore="+this.lastRawChecked);
                    listener.trigger('CHECKLIST_MANUAL_CHECK',request.page,request.step,request.checked);
                    command='NOT CONFIRMED';
                    for(let attempt=0;attempt<3;attempt++) {
                        await new Promise<void>(resolve=>window.setTimeout(resolve,300));
                        if(this.disposed)return;
                        value=await this.readNative(listener,request,'AFTER-'+(attempt+1));
                        if(this.signature!==expectedSignature)break;
                        const observed=writeTarget(value,request);
                        if(observed&&this.lastRawChecked===request.checked&&observed.checked===request.checked&&!observed.skipped){command='CONFIRMED';break;}
                    }
                    const event=this.completion.get(key);
                    this.lastWrite="page="+request.page+" step="+request.step+" want="+request.checked+
                        "\nraw="+this.lastRawChecked+" event="+(event?.checked??"none")+
                        " eventsDelta="+(this.completionCount-eventCountBefore)+" "+command;
                    console.info("[MFD-CHK] "+this.lastWrite);
                    if(command!=='CONFIRMED') {
                        // Until native UI semantics are qualified, do not let an unconfirmed
                        // write's cached event masquerade as an authoritative result.
                        this.completion.delete(key);
                        value=await this.readNative(listener,request);
                    }
                }
                if(command==='REJECTED') {
                    this.lastWrite="REJECTED page="+request.page+" step="+request.step+" want="+request.checked;
                    console.info("[MFD-CHK] "+this.lastWrite);
                }
            }
            const result=Object.assign({},value,{v:2,token:request.nonce,command});
            const parts=frames(request.nonce,result);
            for(const part of parts) {
                if(this.disposed)return;
                await bus.callSimConnect(data,part);
            }
            this.token=request.nonce;
            this.show('READY / '+(request.kind==='set'?command:'SENT '+parts.length+' parts'));
        } catch {
            this.token='';
            if(!this.disposed) {
                this.show('READ/SYNC FAILED');
                try {await bus.callSimConnect(data,frames(request.nonce,{v:2,error:'READ FAILED'})[0]);} catch { /* no transport */ }
            }
        } finally {this.busy=false;}
    }
    public onAfterRender(node:VNode):void {
        super.onAfterRender(node);
        // HOT mounts the view before the pilot opens it. Register only once.
        this.start();
    }
    public onOpen():void {super.onOpen();this.visible=true;this.start();}
    public onResume():void {super.onResume();this.visible=true;this.start();}
    public onPause():void {this.visible=false;super.onPause();}
    public onClose():void {this.visible=false;super.onClose();}
    public destroy():void {
        this.disposed=true;this.visible=false;this.stopTimer();
        if(this.changedTimer!==undefined)window.clearTimeout(this.changedTimer);
        this.completion.clear();this.token='';this.clearPageComparison();
        try {this.listener?.off?.('ChecklistCompletion',this.completionHandler);} catch { /* guarded */ }
        try {this.comm?.off?.(read,this.handler);} catch { /* guarded */ }
        super.destroy();
    }
}
class ChkApp extends App {
    public override BootMode = AppBootMode.HOT;
    public override SuspendMode = AppSuspendMode.SLEEP;
    public get name():string {return 'MFDConnect CHK';}
    public get icon():string {return 'data:image/svg+xml,%3Csvg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64"%3E%3Crect x="10" y="6" width="44" height="52" rx="4" fill="black" stroke="lime" stroke-width="3"/%3E%3Cpath d="M19 22l5 5 10-12M19 39l5 5 10-12" fill="none" stroke="lime" stroke-width="4"/%3E%3C/svg%3E';}
    public render():TVNode<AppView> {
        return FSComponent.buildComponent<typeof ChkView,AppViewProps>(ChkView,{bus:this.bus}) as TVNode<AppView>;
    }
}
Efb.use(ChkApp);

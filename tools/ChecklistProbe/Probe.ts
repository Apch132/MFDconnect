import { App, AppView, AppViewProps, Efb, TVNode } from '@microsoft/msfs-efb-api';
import { FSComponent, NodeInstance } from '@microsoft/msfs-sdk';
import { events, describeArgs, inspectGroups, inspectPage } from './Capture.mjs';
import { readEvent, dataEvent, snapshot, frames, parseNonce } from './Transport.mjs';

type Handler = (...args: unknown[]) => void;
type Listener = {
    on(event: string, handler: Handler): unknown;
    off?(event: string, handler: Handler): unknown;
    call?(method: string, ...args: unknown[]): Promise<unknown>;
};
declare const RegisterViewListener: (name: string, ready: () => void) => Listener;
type Count = { count: number; shape: string; sampled: number };
type CommBus = Listener & {callSimConnect(name:string,data:string):Promise<unknown>};
declare const Include: {addScript(path:string):unknown};
declare const RegisterCommBusListener: (ready:()=>void)=>CommBus;

// DevMode only. Two bounded read calls; never trigger any checklist mutation.
class ChecklistProbeView extends AppView {
    private readonly status=FSComponent.createRef<HTMLDivElement>();
    private readonly counts=new Map<string,Count>();
    private readonly handlers=new Map<string,Handler>();
    private listener?: Listener;
    private timer?: number;
    private deadline=0;
    private visible=false;
    private closed=false;
    private attempted=false;
    private ready=false;
    private message='WAIT';
    private total=0;
    private readStarted=false;
    private contentLines=['READ: WAIT FOR LISTENER'];
    private comm?:CommBus;
    private commReady=false;
    private commAttempted=false;
    private scriptRequested=false;
    private busy=false;
    private transportStatus='BUS WAIT';
    private replies=0;
    private incoming=0;
    private rejected=0;
    private lastShape='-';
    private heartbeatSent=0;
    private heartbeatBusy=false;
    private lastHeartbeat=0;
    private heartbeatStatus='WAIT';
    private readonly transportHandler:Handler=(...args)=>{
        if (!this.active()) return;
        this.incoming++;
        this.lastShape=describeArgs(args);
        void this.reply(args[0]);
    };

    public render(): TVNode<NodeInstance,AppViewProps> {
        return FSComponent.buildComponent('div',{ref:this.rootRef,style:'width:100%;height:100%;background:black;color:white;padding:72px 24px 70px;box-sizing:border-box;overflow:auto;'},
            FSComponent.buildComponent('div',{ref:this.status,style:'font-size:30px;line-height:1.35;white-space:pre-wrap;overflow-wrap:anywhere;'},'MFDConnect-CHK-Isolated-Probe / WAIT')
        ) as TVNode<NodeInstance,AppViewProps>;
    }

    private show(): void {
        if (!this.visible || !this.status.getOrDefault()) return;
        const remaining=Math.max(0,Math.ceil((this.deadline-Date.now())/1000));
        this.status.instance.textContent=[
            'CHK PROBE / READ ONLY',
            this.message+' / READY '+(this.ready?'YES':'NO')+' / '+remaining+'s',
            'Open native checklist, change page or manually check one item, then return.',
            'Capture ends after 120s or 2000 events. No mutation.',
            this.transportStatus+' / RX '+this.incoming+' / REJECT '+this.rejected+' / REPLIES '+this.replies,
            'BUS PING '+this.heartbeatStatus+' / '+this.heartbeatSent,
            'LAST RX '+this.lastShape,
            ...this.contentLines,
            '--- EVENTS ---',
            ...events.map(name=>{
                const c=this.counts.get(name);
                return name+': '+(c?.count??0)+(c?.shape?'\n  '+c.shape:'');
            }),
            'TOTAL '+this.total
        ].join('\n');
    }

    private stop(message: string): void {
        this.deadline=0;
        this.message=message;
        if (this.timer!==undefined) window.clearInterval(this.timer);
        this.timer=undefined;
        // Remove only this view's callbacks; do not unregister a potentially shared listener.
        if (this.listener?.off) {
            for (const [name,handler] of this.handlers) {
                try { this.listener.off(name,handler); } catch { /* guarded callbacks remain inert */ }
            }
        }
        this.handlers.clear();
        try { this.comm?.off?.(readEvent,this.transportHandler); } catch { /* inactive callback */ }
        this.show();
    }

    private active(): boolean {
        return !this.closed && this.deadline>0 && Date.now()<this.deadline;
    }

    private async readContent(): Promise<void> {
        if (this.readStarted || !this.active()) return;
        this.readStarted=true;
        const listener=this.listener;
        if (!listener || typeof listener.call!=='function') {
            this.contentLines=['READ: NO CALL API']; this.show(); return;
        }
        let stage='GROUPS';
        this.contentLines=['READ: GROUPS REQUESTED'];
        this.show();
        try {
            const raw=await listener.call('GET_CHECKLIST_GROUPS');
            if (!this.active()) return;
            const groups=inspectGroups(raw);
            if (!groups) {
                this.contentLines=['GROUPS: UNEXPECTED SHAPE',describeArgs([raw])];
                this.show(); return;
            }
            this.contentLines=[
                'GROUPS: '+groups.groups+' / PAGES: '+groups.pages+' / EMBEDDED: '+groups.embedded,
                ...groups.lines,
                'EMBEDDED READ: '+groups.inspected+'/'+groups.embedded+' pages / '+groups.items+' checkpoints / '+groups.blocks+' blocks'+(groups.truncated?' / TRUNCATED':''),
                ...groups.samples
            ];
            const target=groups.target;
            if (groups.pages>0 && groups.embedded===groups.pages) {
                this.contentLines.push('PAGE: ALL EMBEDDED / no extra request'); this.show(); return;
            }
            if (!target) {
                this.contentLines.push('PAGE: NO MAPPED ID / inspect group identifiers');
                this.show(); return;
            }
            stage='PAGE';
            this.contentLines.push('PAGE REQUEST: '+target.groupId+' / '+target.pageId+' / '+target.title);
            this.show();
            const page=await listener.call('GET_CHECKLIST_PAGE',target.groupId,target.pageId);
            if (!this.active()) return;
            const result=inspectPage(page);
            if (!result.valid) this.contentLines.push('PAGE: UNEXPECTED SHAPE',describeArgs([page]));
            else {
                this.contentLines.push('PAGE: '+result.items+' checkpoints / '+result.blocks+' blocks'+(result.truncated?' / TRUNCATED':''));
                for (const sample of result.samples) this.contentLines.push(sample);
            }
        } catch (error) {
            if (!this.active()) return;
            const reason=error instanceof Error?error.name:'unknown';
            this.contentLines.push(stage+' READ FAILED / '+reason);
        }
        this.show();
    }

    private startComm(): void {
        if (!this.active() || this.commAttempted) return;
        try {
            if (typeof RegisterCommBusListener!=='function') {
                if (!this.scriptRequested) {
                    this.scriptRequested=true;
                    if (typeof Include==='undefined' || typeof Include.addScript!=='function') {
                        this.commAttempted=true; this.transportStatus='BUS NO INCLUDE'; return;
                    }
                    Include.addScript('/JS/Services/CommBus.js');
                    this.transportStatus='BUS SCRIPT REQUESTED';
                }
                return;
            }
            this.commAttempted=true;
            this.comm=RegisterCommBusListener(()=>{
                if (!this.active()) return;
                this.commReady=true;
                this.transportStatus='BUS READY';
                this.show();
            });
            if (!this.comm || typeof this.comm.on!=='function' || typeof this.comm.callSimConnect!=='function') {
                this.commReady=false; this.transportStatus='BUS API MISSING'; return;
            }
            this.comm.on(readEvent,this.transportHandler);
        } catch { this.commAttempted=true; this.commReady=false; this.transportStatus='BUS REGISTER FAILED'; }
    }

    private async heartbeat():Promise<void> {
        if (!this.active() || !this.commReady || !this.comm || this.heartbeatBusy ||
            this.busy || this.heartbeatSent>=24 || Date.now()-this.lastHeartbeat<5000) return;
        this.lastHeartbeat=Date.now();
        this.heartbeatBusy=true;
        this.heartbeatSent++;
        this.heartbeatStatus='SENDING';
        try {
            await this.comm.callSimConnect('mfd.chk.probe.v1.ping','CHK-PING');
            this.heartbeatStatus='SENT';
        } catch { this.heartbeatStatus='FAILED'; }
        finally { this.heartbeatBusy=false; this.show(); }
    }

    private async reply(arg:unknown):Promise<void> {
        const nonce=parseNonce(arg);
        if (!this.active() || !this.commReady || !this.ready || this.busy || this.replies>=6 || nonce===null) {
            this.rejected++;
            this.transportStatus=nonce===null?'BUS REJECT NONCE':'BUS NOT READY/BUSY/LIMIT';
            this.show(); return;
        }
        const listener=this.listener, comm=this.comm;
        if (!listener || typeof listener.call!=='function' || !comm) return;
        this.busy=true;
        const visible=this.visible;
        this.transportStatus='BUS READING';
        try {
            const raw=await listener.call('GET_CHECKLIST_GROUPS');
            if (!this.active()) return;
            const parts=frames(nonce,snapshot(raw,visible));
            for (const part of parts) {
                if (!this.active()) return;
                await comm.callSimConnect(dataEvent,part);
            }
            this.replies++;
            this.transportStatus='BUS SENT '+parts.length+' parts';
        } catch (error) {
            this.transportStatus='BUS READ/SEND FAILED';
            if (this.active()) {
                try { await comm.callSimConnect(dataEvent,frames(nonce,{v:1,error:error instanceof Error?error.message.slice(0,80):'READ FAILED'})[0]); } catch { /* no transport */ }
            }
        } finally { this.busy=false; this.show(); }
    }

    private start(): void {
        if (this.attempted || this.closed) { this.show(); return; }
        this.attempted=true;
        this.deadline=Date.now()+120000;
        this.message='LISTENING';
        try {
            // Coherent GT does not expose globalThis on the installed MSFS runtime.
            // Use the simulator global directly; typeof also handles an absent API.
            if (typeof RegisterViewListener !== 'function') {
                this.stop('NO REGISTER VIEW LISTENER'); return;
            }
            this.listener=RegisterViewListener('JS_LISTENER_CHECKLIST',()=>{
                if (this.closed || !this.deadline) return;
                this.ready=true;
                this.show();
            });
            if (!this.listener || typeof this.listener.on!=='function') {
                this.stop('NO LISTENER ON'); return;
            }
            for (const name of events) {
                const state:Count={count:0,shape:'',sampled:0};
                this.counts.set(name,state);
                const handler:Handler=(...args)=>{
                    const now=Date.now();
                    if (this.closed || !this.deadline || now>=this.deadline) return;
                    state.count++;
                    this.total++;
                    if (!state.shape || now-state.sampled>=1000) {
                        state.sampled=now;
                        try { state.shape=describeArgs(args); }
                        catch { state.shape='SHAPE ERROR'; }
                    }
                    if (this.total>=2000) this.stop('EVENT LIMIT');
                };
                this.handlers.set(name,handler);
                this.listener.on(name,handler);
            }
            this.timer=window.setInterval(()=>{
                if (Date.now()>=this.deadline) this.stop('CAPTURE ENDED');
                else {
                    this.startComm();
                    void this.heartbeat();
                    if (this.ready && !this.readStarted) void this.readContent();
                    this.show();
                }
            },1000);
        } catch (error) {
            const reason=error instanceof Error?error.name:'unknown';
            this.stop('REGISTER FAILED / '+reason);
        }
        this.show();
    }
    public onOpen():void { super.onOpen(); this.visible=true; this.start(); }
    public onResume():void { super.onResume(); this.visible=true; this.start(); }
    // Deliberately keep passive bounded observation during app switches.
    public onPause():void { this.visible=false; super.onPause(); }
    public onClose():void { this.visible=false; super.onClose(); }
    public destroy():void { this.closed=true; this.visible=false; this.stop('DESTROYED'); super.destroy(); }
}
class MfdConnectChkProbe extends App {
    public get name():string { return 'CHK Probe'; }
    public get icon():string {
        return 'data:image/svg+xml,%3Csvg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64"%3E%3Crect x="10" y="6" width="44" height="52" rx="4" fill="black" stroke="lime" stroke-width="3"/%3E%3Cpath d="M19 22l5 5 10-12M19 39l5 5 10-12" fill="none" stroke="lime" stroke-width="4"/%3E%3C/svg%3E';
    }
    public render():TVNode<AppView> {
        return FSComponent.buildComponent<typeof ChecklistProbeView,AppViewProps>(ChecklistProbeView,{bus:this.bus}) as TVNode<AppView>;
    }
}
Efb.use(MfdConnectChkProbe);

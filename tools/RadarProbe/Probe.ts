import { App, AppView, AppViewProps, Efb, TVNode } from '@microsoft/msfs-efb-api';
import { ArraySubject, BingComponent, BingComponentProps, FSComponent, NodeInstance, Subject, WxrMode } from '@microsoft/msfs-sdk';

// DevMode only. No listener on stock instruments, no bridge, no storage, no network export.
class RadarProbeView extends AppView {
    private readonly host = FSComponent.createRef<HTMLDivElement>();
    private readonly status = FSComponent.createRef<HTMLDivElement>();
    private readonly radar = FSComponent.createRef<BingComponent>();
    private readonly mode = Subject.create<WxrMode>({mode: EWeatherRadar.OFF, arcRadians: Math.PI});
    private canvasContext?: CanvasRenderingContext2D;
    private readFailure?: string;
    private timer?: number;
    private n = 0;
    private previous = -1;
    private changes = 0;
    private lastOn = '-';
    private lastOff = '-';

    public render(): TVNode<NodeInstance, AppViewProps> {
        const props: BingComponentProps = {
            ref: this.radar, id: 'MFDConnect-WXR-Isolated-Probe', mode: EBingMode.PLANE,
            resolution: Subject.create(new Float64Array([256,256])),
            earthColors: ArraySubject.create([0,0]), isoLines: Subject.create(false),
            wxrMode: this.mode,
            // Test palette, rates in mm/h. Do not infer measured rates from rendered RGB.
            wxrColors: ArraySubject.create<readonly [number,number]>([
                [0,0.01], [BingComponent.rgbaColor(0,255,0,255),3],
                [BingComponent.rgbaColor(255,255,0,255),15], [BingComponent.rgbaColor(255,0,0,255),100]
            ])
        };
        return FSComponent.buildComponent('div', {ref:this.rootRef,style:'width:100%;height:100%;background:black;color:white;font-size:22px;'},
            FSComponent.buildComponent('div', {ref:this.host,style:'width:320px;height:320px;position:relative;'},
                FSComponent.buildComponent(BingComponent, props)),
            FSComponent.buildComponent('div', {ref:this.status,style:'white-space:pre-wrap;'}, 'WXR PROBE / WAIT')
        ) as TVNode<NodeInstance, AppViewProps>;
    }

    private start(): void {
        if (this.timer !== undefined || !this.radar.getOrDefault()) return;
        this.canvasContext = undefined;
        this.readFailure = undefined;
        try {
            this.radar.instance.wake();
        } catch (error) {
            this.status.instance.textContent = 'WXR PROBE / WAKE FAILED / ' + this.describeError(error);
            this.stop();
            return;
        }
        this.n = this.changes = 0;
        this.previous = -1;
        this.lastOn = this.lastOff = '-';
        this.mode.set({mode:EWeatherRadar.OFF,arcRadians:Math.PI});
        this.timer = window.setInterval(() => this.tick(),1000);
    }

    private stop(): void {
        if (this.timer !== undefined) window.clearInterval(this.timer);
        this.timer = undefined;
        this.radar.getOrDefault()?.sleep();
    }

    private describeError(error: unknown): string {
        if (typeof error === 'object' && error !== null && 'name' in error && typeof error.name === 'string') {
            const message = 'message' in error && typeof error.message === 'string' ? error.message : '';
            return error.name + (message ? ': ' + message.slice(0,160) : '');
        }
        return String(error).slice(0,160);
    }

    private tick(): void {
        const label = this.status.instance;
        let title = 'WXR PROBE';
        let stage = 'BIND';
        let reading = false;
        try {
            const component = this.radar.instance;
            if (!component.isBound()) { label.textContent = 'WAIT / NO BIND'; return; }
            stage = 'POSITION';
            const lat = SimVar.GetSimVarValue('PLANE LATITUDE','degrees');
            const lon = SimVar.GetSimVarValue('PLANE LONGITUDE','degrees');
            if (!Number.isFinite(lat) || Math.abs(lat)>90 || !Number.isFinite(lon) || Math.abs(lon)>180) {
                label.textContent = 'NO POSITION'; return;
            }
            const phase = this.n % 45;
            const on = phase >= 15;
            stage = 'SET MODE';
            if (phase === 0 || phase === 15) {
                this.mode.set({mode:on ? EWeatherRadar.TOPVIEW : EWeatherRadar.OFF, arcRadians:Math.PI});
                this.previous = -1;
            }
            this.n++;
            title = 'WXR PROBE   40 NM   ' + (on ? 'TOPVIEW' : 'OFF') + '   #' + this.n;
            stage = 'SET POSITION';
            component.setPositionRadius(new LatLong(lat,lon),40*1852);
            stage = 'FIND IMG';
            // Only our own rendered child. Never inspect a URL, a private field or another app.
            const img = this.host.instance.querySelector('img');
            const imageStatus = img ? 'IMG PRESENT' : 'NO IMG';
            if (this.readFailure) {
                label.textContent = [title, 'RENDER ONLY / ' + imageStatus, this.readFailure].join('\n');
                return;
            }
            // Test ordinary Canvas independently of the simulator texture.
            reading = true;
            if (!this.canvasContext) {
                stage = 'CANVAS INIT';
                const canvas = document.createElement('canvas');
                canvas.width = canvas.height = 128;
                const ctx = canvas.getContext('2d');
                if (!ctx) {
                    this.readFailure = 'CANVAS INIT / NO CANVAS';
                    label.textContent = [title, 'RENDER ONLY / ' + imageStatus, this.readFailure].join('\n');
                    return;
                }
                stage = 'CANVAS TEST DRAW';
                ctx.fillStyle = '#ff0000';
                ctx.fillRect(0,0,1,1);
                stage = 'CANVAS TEST READ';
                const sample = ctx.getImageData(0,0,1,1).data;
                if (sample[0] !== 255 || sample[1] !== 0 || sample[2] !== 0 || sample[3] !== 255) {
                    throw new Error('Local red pixel mismatch');
                }
                this.canvasContext = ctx;
            }
            if (!img) { label.textContent = title + ' / CANVAS TEST OK / NO IMG'; return; }
            const ctx = this.canvasContext;
            stage = 'CANVAS CLEAR';
            ctx.clearRect(0,0,128,128);
            stage = 'DRAW IMAGE';
            ctx.drawImage(img,0,0,128,128);
            stage = 'READ PIXELS';
            const data = ctx.getImageData(0,0,128,128).data;
            stage = 'PIXEL STATS';
            let alpha = 0, rgb = 0, colors = 0, hash = 0;
            for (let i=0; i<data.length; i+=4) {
                const r=data[i], g=data[i+1], b=data[i+2], a=data[i+3];
                if (a) alpha++;
                if (a && (r || g || b)) rgb++;
                if (a && b<30 && (r>200 || g>200)) colors++;
                hash = (Math.imul(hash,31) + ((r<<24)|(g<<16)|(b<<8)|a)) >>> 0;
            }
            if (this.previous !== -1 && hash !== this.previous) this.changes++;
            this.previous = hash;
            const stats = 'A ' + alpha + ' RGB ' + rgb + ' PAL ' + colors + ' / ' + hash.toString(16);
            if (phase % 15 >= 3) {
                if (on) this.lastOn = stats;
                else this.lastOff = stats;
            }
            label.textContent = [title, 'CANVAS TEST OK / READ OK / changes ' + this.changes, 'OFF ' + this.lastOff,
                'ON  ' + this.lastOn, 'Compare with visible returns. No export.'].join('\n');
        } catch (error) {
            const reason = this.describeError(error);
            const name = typeof error === 'object' && error !== null && 'name' in error ? error.name : undefined;
            const failure = stage + ' / ' + reason;
            if (name === 'SecurityError') {
                label.textContent = [title, failure, 'STOPPED / SECURITY'].join('\n');
                this.stop();
                return;
            }
            if (reading) {
                if (name !== 'InvalidStateError') this.readFailure = failure;
                label.textContent = [title, this.readFailure ? 'RENDER ONLY' : 'READ RETRY', failure].join('\n');
                return;
            }
            label.textContent = [title, 'RENDER FAILED', failure].join('\n');
            if (name !== 'InvalidStateError') this.stop();
        }
    }

    public onOpen(): void { super.onOpen(); this.start(); }
    public onResume(): void { super.onResume(); this.start(); }
    public onPause(): void { this.stop(); super.onPause(); }
    public onClose(): void { this.stop(); super.onClose(); }
    public destroy(): void { this.stop(); this.radar.getOrDefault()?.destroy(); super.destroy(); }
}

class MfdConnectWxrProbe extends App {
    public get name(): string { return 'WXR Probe'; }
    public get icon(): string {
        return 'data:image/svg+xml,%3Csvg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64"%3E%3Ccircle cx="32" cy="32" r="26" fill="black" stroke="lime" stroke-width="4"/%3E%3Cpath d="M32 32L50 14" stroke="lime" stroke-width="4"/%3E%3C/svg%3E';
    }
    public render(): TVNode<AppView> {
        return FSComponent.buildComponent<typeof RadarProbeView, AppViewProps>(RadarProbeView, {bus:this.bus}) as TVNode<AppView>;
    }
}
Efb.use(MfdConnectWxrProbe);

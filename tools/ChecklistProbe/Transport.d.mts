export const readEvent:string;
export const dataEvent:string;
export function snapshot(raw:unknown,visible:boolean):unknown;
export function frames(nonce:string,value:unknown):string[];

export function parseNonce(value:unknown):string|null;

export type SyncRequest = {kind:"read";nonce:string;reset:boolean} |
    {kind:"set";nonce:string;token:string;group:string;page:number;step:number;checked:boolean};
export type CompletionState = {key:string;checked:boolean;skipped:boolean};
export function parseSyncRequest(arg:unknown):SyncRequest|null;
export function completionRows(args:unknown[]):CompletionState[];
export function structure(value:unknown):string;
export function withCompletion(value:unknown,changes:Map<string,CompletionState>):unknown;
export function writeTarget(value:unknown,request:SyncRequest):{checked:boolean|null;skipped?:boolean}|null;

export type ComparisonTarget = {group:string;page:number};
export type PageComparison = {rows:number;groupActions:number;pageActions:number;checkedMismatches:number;unknown:number;groupChecked:boolean|null;pageChecked:boolean|null;actions:[number,string][]};
export function selectComparisonPage(value:unknown,attempted:Set<string>,request?:SyncRequest|null):ComparisonTarget|null;
export function compareNativePage(value:unknown,target:ComparisonTarget,raw:unknown,step?:number):PageComparison|null;
export function applyPageExpectations(value:unknown,cache:Map<string,Map<number,string>>):unknown;

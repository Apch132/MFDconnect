export const events: readonly string[];
export function describeArgs(args: readonly unknown[]): string;

export function inspectPage(value: unknown): {valid:boolean;items:number;blocks:number;samples:string[];truncated:boolean};
export function inspectGroups(value: unknown): null | {
    groups:number;pages:number;embedded:number;lines:string[];
    inspected:number;items:number;blocks:number;samples:string[];truncated:boolean;
    target:null|{groupId:number;pageId:number;title:string};
};

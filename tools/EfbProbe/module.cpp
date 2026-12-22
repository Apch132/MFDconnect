// MFDConnect EFB bridge. Same transport names as v1; compatible v2 / opt-in v3 response.
#include <MSFS.h>
#include <MSFS_CommBus.h>
#include <MSFS_PlannedRoute.h>
#include <cstdio>
#include <cstdlib>
#include <cstring>

static bool subscribed, registered;
static constexpr auto readEvent = "mfd.efb.v1.read";
static void changed(const FsPlannedRoute*, void*) {
    // Borrowed callback argument never retained. The next request obtains its own copy.
    fsCommBusCall("mfd.efb.v1.changed","2",2,FsCommBusBroadcast_SimConnect);
}
struct Hex {
    char value[193]{};
    Hex(const char* p, unsigned limit=96) {
        const char* digits="0123456789ABCDEF";
        for(unsigned i=0;p && i<limit && i<96 && p[i];++i) {
            unsigned char c=p[i];
            value[2*i]=digits[c>>4]; value[2*i+1]=digits[c&15];
        }
    }
};
static void readRoute(const char* args, unsigned size, void*) {
    if (!args) return;
    bool v3=(size==33 || size==34) && args[32]=='3' && (size==33 || args[33]==0);
    if (!v3 && ((size!=32 && size!=33) || (size==33 && args[32]))) return;
    char token[33]{};
    memcpy(token,args,32);
    if (strspn(token,"0123456789abcdef")!=32) return;
    FsFlightAltitude altitude{}, cruise{};
    auto emit=[&](int i,int count,const char* text) {
        char packet[896];
        int n=v3 && strcmp(text,"EMPTY") && strcmp(text,"UNKNOWN") && strcmp(text,"LIMIT")
            ? snprintf(packet,sizeof packet,"3|%s|%d|%d|%s;%d:%d;%d:%d",token,i,count,text,
                int(altitude.type),altitude.type==FsFlightAltitudeType_None?0:altitude.altitude,
                int(cruise.type),cruise.type==FsFlightAltitudeType_None?0:cruise.altitude)
            : snprintf(packet,sizeof packet,"%d|%s|%d|%d|%s",v3?3:2,token,i,count,text);
        if(n<=0 || n>=int(sizeof packet) ||
            !fsCommBusCall("mfd.efb.v1.data",packet,n+1,FsCommBusBroadcast_SimConnect))
            puts("EFB: response failed");
    };
    auto* r=fsPlannedRouteGetEfbRoute();
    if (!r) { emit(0,1,"UNKNOWN"); return; }
    cruise=r->cruiseAltitude;
    int n=r->numEnrouteLegs;
    bool dep=r->departureAirport.ident[0] || r->departure[0];
    bool app=r->approach.type!=FsApproachProcedureType_None;
    bool arr=r->destinationAirport.ident[0] || r->arrival[0] || app;
    if(n<0 || n>256 || (n && !r->enrouteLegs)) emit(0,1,"LIMIT");
    else if (!n && !dep && !arr) emit(0,1,"EMPTY");
    else {
        int count=n+int(dep)+int(arr), i=0;
        char line[768];
        auto fix=[&](const FsRouteIcao& f,const char* role,const char* name,const char* via,
                     const char* proc,const char* transition,const char* detail) {
            snprintf(line,sizeof line,"FIX,%c,%s,%s,%s,%s,%s,%s,%s,%s,%s",
                f.type ? f.type : '?',Hex(f.ident,8).value,Hex(f.region,2).value,Hex(f.airport,8).value,
                Hex(name).value,Hex(via,8).value,role,Hex(proc,8).value,Hex(transition,8).value,detail);
            emit(i++,count,line);
        };
        char detail[96]="0";
        if (dep) {
            if(r->departureRunway.number!=FsRunwayIdentifierNumber_None || r->departureVisualPattern.pattern)
                snprintf(detail,sizeof detail,"RWY:%d:%d:%d",int(r->departureRunway.number),int(r->departureRunway.designator),r->departureVisualPattern.pattern);
            fix(r->departureAirport,"DEP",nullptr,nullptr,r->departure,r->departureTransition,detail);
        }
        for(int j=0;j<n;++j) {
            const auto& l=r->enrouteLegs[j];
            altitude=l.altitude;
            if (l.type==FsEnrouteLegType_Normal) {
                fix(l.fixIcao,"LEG",l.name,l.via,nullptr,nullptr,"0");
                continue;
            }
            if (l.type==FsEnrouteLegType_LatLon)
                snprintf(line,sizeof line,"LL,%.10f,%.10f,%s,%s",l.lat,l.lon,Hex(l.name).value,Hex(l.via,8).value);
            else if(l.type==FsEnrouteLegType_PointBearingDistance) {
                const auto& f=l.pbdReferenceIcao;
                snprintf(line,sizeof line,"PBD,%c,%s,%s,%s,%.10g,%.10g,%s,%s",f.type?f.type:'?',
                    Hex(f.ident,8).value,Hex(f.region,2).value,Hex(f.airport,8).value,l.bearing,l.distance,
                    Hex(l.name).value,Hex(l.via,8).value);
            } else strcpy(line,"GAP,FIX");
            emit(i++,count,line);
        }
        if (arr) {
            altitude={};
            strcpy(detail,"0");
            if(app || r->approachVisualPattern.pattern || r->approachTransition[0] || r->destinationRunway.number!=FsRunwayIdentifierNumber_None)
                snprintf(detail,sizeof detail,"APP:%d:%d:%d:%s:%s:%d:%d:%d",int(r->approach.type),
                    int(r->approach.runway.number),int(r->approach.runway.designator),Hex(r->approach.suffix,1).value,
                    Hex(r->approachTransition,8).value,int(r->destinationRunway.number),int(r->destinationRunway.designator),r->approachVisualPattern.pattern);
            fix(r->destinationAirport,"ARR",nullptr,nullptr,r->arrival,r->arrivalTransition,detail);
        }
    }
    // Getter owns a complete SDK-allocated array even when our wire limit is exceeded.
    if(r->enrouteLegs && n>=0 && n<=65536)
        for(int j=0;j<n;++j) free(r->enrouteLegs[j].name);
    free(r->enrouteLegs);
    free(r);
}
extern "C" MSFS_CALLBACK void module_init() {
    subscribed=fsCommBusRegister(readEvent,readRoute,nullptr);
    registered=fsPlannedRouteRegisterForBroadcast(changed,nullptr);
    if(!subscribed) puts("EFB: read subscription failed");
    if(!registered) puts("EFB: broadcast unavailable, polling only");
}
extern "C" MSFS_CALLBACK void module_deinit() {
    if(registered && !fsPlannedRouteUnregisterForBroadcast(changed)) puts("EFB: unregister failed");
    if(subscribed) fsCommBusUnregister(readEvent,readRoute);
    registered=subscribed=false;
}
extern "C" MSFS_CALLBACK int mfd_efb_protocol_2() { return 2; }

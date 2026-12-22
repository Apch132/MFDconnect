// Compile against the installed 2024 SDK. No SDK code or binary is shipped.
#include <windows.h>
#include <SimConnect.h>
#include <cstddef>
#include <cstdio>
#include <type_traits>
using A = SIMCONNECT_DATA_FACILITY_AIRPORT;
using N = SIMCONNECT_DATA_FACILITY_NDB;
using V = SIMCONNECT_DATA_FACILITY_VOR;
using D = SIMCONNECT_RECV_FACILITY_DATA;
using L = SIMCONNECT_RECV_FACILITIES_LIST;
static_assert(sizeof(void*) == 8 && sizeof(DWORD)==4 && sizeof(SIMCONNECT_RECV)==12);
static_assert(offsetof(A,Ident)==0 && sizeof(A::Ident)==9 && offsetof(A,Region)==9 && sizeof(A::Region)==3);
static_assert(sizeof(A)==36 && offsetof(A,Latitude)==12 && offsetof(A,Longitude)==20 && offsetof(A,Altitude)==28);
static_assert(offsetof(N,fFrequency)==40 && sizeof(N::fFrequency)==4 && offsetof(V,Flags)==44);
static_assert(offsetof(L,dwRequestID)==12 && offsetof(L,dwArraySize)==16 &&
    offsetof(L,dwEntryNumber)==20 && offsetof(L,dwOutOf)==24);
static_assert(offsetof(SIMCONNECT_RECV_VOR_LIST,rgData)==28 && offsetof(SIMCONNECT_RECV_NDB_LIST,rgData)==28);
static_assert(offsetof(D,UserRequestId)==12 && offsetof(D,Type)==24 && offsetof(D,IsListItem)==28);
static_assert(sizeof(SIMCONNECT_RECV_FACILITY_DATA_END)==16);
// Airport list/detail ABI. The documented RECV enum also shows the experimental PICK slot;
// verify the actual installed retail header before trusting the native airport decoder.
static_assert(SIMCONNECT_RECV_ID_AIRPORT_LIST==18 && SIMCONNECT_RECV_ID_FACILITY_DATA==28 &&
    SIMCONNECT_RECV_ID_FACILITY_DATA_END==29 && SIMCONNECT_RECV_ID_FACILITY_MINIMAL_LIST==30);
static_assert(SIMCONNECT_FACILITY_LIST_TYPE_AIRPORT==0 && offsetof(SIMCONNECT_RECV_AIRPORT_LIST,rgData)==28);
static_assert(std::is_same_v<decltype(D::IsListItem),DWORD> && offsetof(D,UniqueRequestId)==16 &&
    offsetof(D,ParentUniqueRequestId)==20 && offsetof(D,ItemIndex)==32 && offsetof(D,ListSize)==36 &&
    offsetof(D,Data)==40 && offsetof(SIMCONNECT_RECV_FACILITY_DATA_END,RequestId)==12 &&
    offsetof(SIMCONNECT_RECV_FACILITY_MINIMAL_LIST,dwRequestID)==12);
static_assert(SIMCONNECT_FACILITY_DATA_AIRPORT==0 && SIMCONNECT_FACILITY_DATA_RUNWAY==1 &&
    SIMCONNECT_FACILITY_DATA_FREQUENCY==3 && SIMCONNECT_FACILITY_DATA_PAVEMENT==23 &&
    SIMCONNECT_FACILITY_DATA_APPROACH_LIGHTS==24 && SIMCONNECT_FACILITY_DATA_VASI==25);
static_assert(SIMCONNECT_FACILITY_LIST_TYPE_VOR==3 && SIMCONNECT_FACILITY_LIST_TYPE_NDB==2);
using Req=SIMCONNECT_DATA_REQUEST_ID;
using Def=SIMCONNECT_DATA_DEFINITION_ID;
static_assert(std::is_same_v<decltype(&SimConnect_RequestFacilitiesList_EX1),
    HRESULT (WINAPI*)(HANDLE,SIMCONNECT_FACILITY_LIST_TYPE,Req)>);
static_assert(std::is_same_v<decltype(&SimConnect_AddToFacilityDefinition),
    HRESULT (WINAPI*)(HANDLE,Def,const char*)>);
static_assert(std::is_same_v<decltype(&SimConnect_RequestFacilityData_EX1),
    HRESULT (WINAPI*)(HANDLE,Def,Req,const char*,const char*,char)>);
static_assert(std::is_same_v<decltype(&SimConnect_RequestFacilityData),
    HRESULT (WINAPI*)(HANDLE,Def,Req,const char*,const char*)>);
int main() {
    printf("%u %u %u %u %u %u %zu %zu %zu\n",
        (unsigned)SIMCONNECT_RECV_ID_VOR_LIST,(unsigned)SIMCONNECT_RECV_ID_NDB_LIST,
        (unsigned)SIMCONNECT_RECV_ID_FACILITY_DATA,(unsigned)SIMCONNECT_RECV_ID_FACILITY_DATA_END,
        (unsigned)SIMCONNECT_FACILITY_DATA_VOR,(unsigned)SIMCONNECT_FACILITY_DATA_NDB,
        sizeof(V),sizeof(N),offsetof(D,Data));
}

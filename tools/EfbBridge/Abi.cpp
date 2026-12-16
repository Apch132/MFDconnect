// Build host only. Compile against the installed x64 SDK, never ship the executable.
#include <Windows.h>
#include <SimConnect.h>
#include <cstdio>
#include <cstddef>
using Bus = SIMCONNECT_RECV_COMM_BUS;
using Facility = SIMCONNECT_RECV_FACILITY_DATA;
static_assert(sizeof(void*)==8 && sizeof(SIMCONNECT_RECV)==12);
static_assert(SIMCONNECT_COMM_BUS_BROADCAST_TO_WASM==2);
static_assert(SIMCONNECT_RECV_ID_EVENT==4 && SIMCONNECT_RECV_ID_EVENT_FILENAME==6);
static_assert(offsetof(Facility, UserRequestId)==12);
static_assert(offsetof(SIMCONNECT_RECV_EVENT,uEventID)==16);
static_assert(offsetof(SIMCONNECT_RECV_EXCEPTION,dwSendID)==16);
static_assert(sizeof(decltype(SimConnect_CallCommBusEvent(nullptr,"",SIMCONNECT_COMM_BUS_BROADCAST_TO_WASM,33,"")))==4);
static_assert(sizeof(decltype(SimConnect_RequestFacilityData_EX1(nullptr,1,1,"","",'W')))==4);
int main() {
    printf(R"({"Bus":%d,"EventId":%zu,"Index":%zu,"Total":%zu,"Data":%zu,"Facility":%d,"End":%d,"Payload":%zu,"Conflict":%d})",
        int(SIMCONNECT_RECV_ID_COMM_BUS),offsetof(Bus,uEventID),offsetof(Bus,dwEntryNumber),
        offsetof(Bus,dwOutOf),offsetof(Bus,rgData),int(SIMCONNECT_RECV_ID_FACILITY_DATA),
        int(SIMCONNECT_RECV_ID_FACILITY_DATA_END),offsetof(Facility,Data),int(SIMCONNECT_RECV_ID_FACILITY_MINIMAL_LIST));
}

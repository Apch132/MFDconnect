#include <Windows.h>
#include <SimConnect.h>
#include <cstddef>
#include <cstdio>
static_assert(sizeof(void*)==8 && sizeof(SIMCONNECT_RECV)==12);
using Bus=SIMCONNECT_RECV_COMM_BUS;
int main() {
    printf("%d %zu %zu %zu %zu %d",int(SIMCONNECT_RECV_ID_COMM_BUS),offsetof(Bus,uEventID),
        offsetof(Bus,dwEntryNumber),offsetof(Bus,dwOutOf),offsetof(Bus,rgData),
        int(SIMCONNECT_COMM_BUS_BROADCAST_TO_JS));
}

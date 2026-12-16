using MFDConnect.UI.Views.Launcher;
using Request = MFDConnect.UI.Views.Launcher.SessionInterlock.Action;

internal static class SwitchChecks
{
    internal static void Run()
    {
        int count = 0;
        void Require(bool ok, string step)
        {
            if (!ok) throw new InvalidOperationException(step);
            count++;
        }

        var gate = new SessionInterlock();
        Require(!gate.Open && gate.Toggle(true, false) == Request.None, "Covered switch");
        Require(gate.Cover(false) == Request.None && gate.Open, "Open without starting");
        Require(gate.Toggle(false, false) == Request.None, "Unconfigured start");
        Require(gate.Toggle(true, false) == Request.Start && gate.IsOn(false), "Launch");
        Require(gate.Finished(Request.Start, true) == Request.None && gate.IsOn(true), "Running");
        Require(gate.Toggle(false, true) == Request.Stop && !gate.IsOn(true), "Lever off");
        Require(gate.Finished(Request.Stop, false) == Request.None && gate.Open, "Keep raised");
        Require(gate.Cover(false) == Request.None && !gate.Open, "Close idle");
        Require(gate.Synchronize(true) == Request.None && gate.Open, "Already running");
        Require(gate.Cover(true) == Request.Stop && !gate.Open && !gate.IsOn(true), "Stop by closing");
        Require(gate.Synchronize(true) == Request.None && !gate.Open, "Late running snapshot");
        Require(gate.Toggle(true, false) == Request.None, "No restart during stop");
        Require(gate.Finished(Request.Stop, true) == Request.None && gate.Open && gate.IsOn(true), "Retry after failed stop");
        Require(gate.Cover(true) == Request.Stop, "Stop again");
        gate.Finished(Request.Stop, false);

        foreach (bool early in new[] { false, true })
        {
            gate.Cover(false);
            gate.Toggle(true, false);
            Require(gate.Cover(early) == (early ? Request.Stop : Request.None), "Close during startup");
            Require(!gate.Open && gate.StopRequested && !gate.IsOn(true), "Off intent retained");
            Require(gate.Synchronize(true) == (early ? Request.None : Request.Stop), "Stop at first opportunity");
            Require(gate.Finished(Request.Start, true) == Request.None && !gate.Open, "No duplicate stop");
            Require(gate.Finished(Request.Stop, false) == Request.None && !gate.StopRequested, "Stopped");
        }
        gate.Cover(false);
        gate.Toggle(true, false);
        gate.Cover(false);
        Require(gate.Finished(Request.Start, false) == Request.None && !gate.StopRequested && !gate.Open, "Failed start");
        gate.Cover(false);
        gate.Toggle(true, false);
        gate.Toggle(false, false);
        Require(gate.Finished(Request.Start, true) == Request.Stop, "Lever off before startup returns");
        gate.Cover(true);
        Require(!gate.Open && gate.Stopping, "Close during stop");
        gate.Cover(true);
        Require(gate.Toggle(true, false) == Request.None, "Reopen while stopping");
        Require(gate.Finished(Request.Stop, false) == Request.None && gate.Open && !gate.IsOn(false), "Reopened and off");
        var direct = new SessionInterlock();
        Require(direct.StartDirect(false, false) == Request.None, "Classic unavailable");
        Require(direct.StartDirect(true, false) == Request.Start && direct.Open, "Classic start");
        Require(direct.StartDirect(true, false) == Request.None, "Classic no duplicate start");
        Require(direct.StopDirect(false) == Request.None && direct.StopRequested, "Classic stop during start");
        Require(direct.Synchronize(true) == Request.Stop, "Classic queued stop");
        Require(direct.Finished(Request.Start, true) == Request.None, "Classic no duplicate stop");
        Require(direct.Finished(Request.Stop, false) == Request.None && !direct.IsOn(false), "Classic stopped");
        Require(direct.StartDirect(true, false) == Request.Start, "Classic restart");
        direct.Finished(Request.Start, true);
        Require(direct.StopDirect(true) == Request.Stop, "Classic stop running");
        Require(direct.Finished(Request.Stop, true) == Request.None && direct.Open, "Classic retry stop");
        Require(direct.StopDirect(true) == Request.Stop, "Classic retry");
        Console.WriteLine($"{count} switch checks passed.");
    }
}

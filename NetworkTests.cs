using System;
using System.Net.NetworkInformation;

namespace HardwarePanel
{
    internal static class NetworkTests
    {
        static void Check(bool valid, string name)
        {
            if (!valid) throw new InvalidOperationException("Network test failed: " + name);
        }
        static NetworkMeter.Counters Nic(string id, long rx, long tx)
        {
            return new NetworkMeter.Counters { Id = id, Wifi = id == "wifi",
                Description = id + " hardware", Rx = rx, Tx = tx };
        }
        static void NoRate(NetFrame f, string test)
        {
            Check(f.Gap && f.Down == null && f.Up == null, test);
        }

        internal static void Run()
        {
            Check(NetworkMeter.Eligible(NetworkInterfaceType.Wireless80211, "Intel(R) Wi-Fi 6 AX201"), "Wi-Fi");
            Check(NetworkMeter.Eligible(NetworkInterfaceType.Ethernet, "Realtek PCIe GbE"), "Ethernet");
            Check(!NetworkMeter.Eligible(NetworkInterfaceType.Ethernet, "WAN Miniport (IP)") &&
                  !NetworkMeter.Eligible(NetworkInterfaceType.Loopback, "Local") &&
                  !NetworkMeter.Eligible(NetworkInterfaceType.Tunnel, "Remote") &&
                  !NetworkMeter.Eligible(NetworkInterfaceType.Ethernet, "Hyper-V Virtual Ethernet Adapter") &&
                  !NetworkMeter.Eligible(NetworkInterfaceType.Ethernet, "TAP-Windows Adapter V9"), "filter");
            var meter = new NetworkMeter();
            var clock = new DateTime(2026, 1, 1, 12, 30, 0);
            var f = meter.Update(1000, clock, Nic("wifi", 5000000000L, 2000));
            NoRate(f, "initial");
            Check(f.Connected && f.Link == "Wi-Fi" && f.Downloaded == 0 && f.Uploaded == 0, "base");
            f = meter.Update(2250, clock.AddHours(-1), Nic("wifi", 5000001250L, 2500));
            Check(!f.Gap && f.Down == 1000 && f.Up == 400 && f.Downloaded == 1250 && f.Uploaded == 500,
                  "64-bit counters, exact elapsed time, wall clock ignored");
            f = meter.Update(3250, clock, Nic("wifi", 5000001250L, 2500));
            Check(f.Down == 0 && f.Up == 0 && !f.Gap, "idle");
            f = meter.Update(4250, clock, Nic("wifi", 10, 20));
            NoRate(f, "counter reset");
            Check(f.Downloaded == 1250 && f.Uploaded == 500, "skip reset");
            f = meter.Update(5250, clock, Nic("wifi", 110, 120), Nic("lan", 700, 900));
            NoRate(f, "additional adapter");
            f = meter.Update(6250, clock, Nic("lan", 900, 950), Nic("wifi", 210, 150), Nic("lan", 900, 950));
            Check(f.Link == "多网卡" && f.Down == 300 && f.Up == 80 &&
                  f.Downloaded == 1650 && f.Uploaded == 680, "aggregate, reorder and deduplicate");
            f = meter.Update(7250, clock, Nic("lan", 1000, 1050));
            NoRate(f, "adapter removed");
            Check(f.Link == "以太网" && f.Downloaded == 1750 && f.Uploaded == 780, "surviving link");
            NoRate(meter.Update(8250, clock, Nic("lan2", 99999, 80000)), "adapter replacement");
            f = meter.Update(9250, clock);
            NoRate(f, "offline");
            Check(!f.Connected && f.Link == "未连接", "offline label");
            f = meter.Update(10250, clock, null);
            Check(!f.Connected && f.Link == "不可用", "access error");
            NoRate(meter.Update(11250, clock, Nic("wifi", 20000, 40000)), "reconnect");
            NoRate(meter.Update(71250, clock, Nic("wifi", 20200, 40300)), "resume");
            f = meter.Update(72250, clock, Nic("wifi", 20215, 40325));
            Check(f.Down == 15 && f.Up == 25 && f.Downloaded == 1965 && f.Uploaded == 1105, "post resume");
            NoRate(meter.Update(72250, clock, Nic("wifi", 20215, 40325)), "same tick");
            NoRate(meter.Update(73250, clock, Nic("wifi", -1, 1000)), "invalid counters");
            var large = new NetworkMeter();
            large.Update(0, clock, Nic("wifi", 0, 0), Nic("lan", 0, 0));
            f = large.Update(1000, clock, Nic("wifi", long.MaxValue, 100), Nic("lan", 50, 200));
            Check(f.Downloaded == long.MaxValue && f.Uploaded == 300 && f.Down > 0, "overflow protection");
        }
    }
}

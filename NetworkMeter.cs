using System;
using System.Collections.Generic;
using System.Net.NetworkInformation;

namespace HardwarePanel
{
    // Speeds are bytes per second. A null rate means there is no comparable interval.
    internal sealed class NetFrame
    {
        internal long Millis, Downloaded, Uploaded;
        internal DateTime Time;
        internal double? Down, Up;
        internal string Link, Description;
        internal bool Connected, Gap;
    }

    // A single background thread owns the meter. No network requests or packet captures.
    internal sealed class NetworkMeter
    {
        internal sealed class Counters
        {
            internal string Id, Description;
            internal bool Wifi;
            internal long Rx, Tx;
        }

        static readonly string[] Exclude = {
            "virtual", "hyper-v", "vmware", "loopback", "wi-fi direct", "vpn",
            "tap-windows", "tap adapter", "wintun", "wireguard", "tailscale",
            "zerotier", "hamachi", "npcap", "docker", "tunnel", "虚拟", "回环"
        };
        internal static bool Eligible(NetworkInterfaceType type, string description)
        {
            if (type != NetworkInterfaceType.Wireless80211 &&
                type != NetworkInterfaceType.Ethernet &&
                type != NetworkInterfaceType.GigabitEthernet &&
                type != NetworkInterfaceType.FastEthernetT &&
                type != NetworkInterfaceType.FastEthernetFx) return false;
            foreach (string word in Exclude)
                if ((description ?? "").IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0)
                    return false;
            return true;
        }

        Dictionary<string, Counters> previous = new Dictionary<string, Counters>();
        long lastMillis, received, sent;

        internal NetFrame Read()
        {
            var list = new List<Counters>();
            bool failed = false;
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    try
                    {
                        if (nic.OperationalStatus != OperationalStatus.Up ||
                            !Eligible(nic.NetworkInterfaceType, nic.Description)) continue;
                        var stats = nic.GetIPStatistics();
                        list.Add(new Counters {
                            Id = nic.Id, Description = nic.Description,
                            Wifi = nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211,
                            Rx = stats.BytesReceived, Tx = stats.BytesSent
                        });
                    }
                    catch (Exception) { failed = true; } // Adapter may have disappeared mid-read.
                }
            }
            catch (Exception) { failed = true; }

            return Update((long)Native.GetTickCount64(), DateTime.Now,
                          failed && list.Count == 0 ? null : list.ToArray());
        }

        static long Add(long value, long delta)
        {
            return delta > long.MaxValue - value ? long.MaxValue : value + delta;
        }

        // A null array means unavailable counters. An empty array means no active adapter.
        internal NetFrame Update(long millis, DateTime wallClock, params Counters[] adapters)
        {
            var next = new Dictionary<string, Counters>();
            var descriptions = new List<string>();
            string link = adapters == null ? "不可用" : "未连接";
            long elapsed = millis - lastMillis;
            bool gap = elapsed < 100 || elapsed > 5000;
            long rx = 0, tx = 0;
            if (adapters != null)
            {
                foreach (var c in adapters)
                {
                    if (c == null || string.IsNullOrEmpty(c.Id) || next.ContainsKey(c.Id)) continue;
                    if (c.Rx < 0 || c.Tx < 0) { if (next.Count == 0) link = "不可用"; continue; }
                    next.Add(c.Id, c);
                    string medium = c.Wifi ? "Wi-Fi" : "以太网";
                    link = next.Count == 1 ? medium : "多网卡";
                    descriptions.Add(string.IsNullOrWhiteSpace(c.Description) ? medium : c.Description);
                    Counters old;
                    if (!previous.TryGetValue(c.Id, out old) || old.Wifi != c.Wifi ||
                        c.Rx < old.Rx || c.Tx < old.Tx)
                    {
                        gap = true;
                        continue;
                    }
                    rx = Add(rx, c.Rx - old.Rx);
                    tx = Add(tx, c.Tx - old.Tx);
                }
            }
            gap |= next.Count == 0 || previous.Count != next.Count;
            // Keep valid counter differences across a long wait, but never show them as live speed.
            received = Add(received, rx);
            sent = Add(sent, tx);
            previous = next;
            lastMillis = millis;
            var frame = new NetFrame {
                Millis = millis, Time = wallClock, Link = link,
                Connected = next.Count != 0, Gap = gap,
                Description = descriptions.Count > 0 ? string.Join("\n", descriptions) :
                    link == "不可用" ? "当前无法读取网卡计数器" : "没有活动的无线或有线网卡",
                Downloaded = received, Uploaded = sent
            };
            if (!gap)
            {
                frame.Down = rx * 1000.0 / elapsed;
                frame.Up = tx * 1000.0 / elapsed;
            }
            return frame;
        }
    }
}

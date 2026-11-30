using System;
using System.Collections.Generic;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Qingyun.Net
{
    /// <summary>Lists this machine's IPv4 addresses so the host can tell the guest what to type. No UnityEngine usage.</summary>
    public static class LocalAddress
    {
        public static List<string> GetIPv4List()
        {
            List<string> priv = new List<string>();
            List<string> other = new List<string>();
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < nics.Length; i++)
                {
                    NetworkInterface ni = nics[i];
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    UnicastIPAddressInformationCollection ua = ni.GetIPProperties().UnicastAddresses;
                    foreach (UnicastIPAddressInformation info in ua)
                    {
                        if (info.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        string s = info.Address.ToString();
                        if (s.StartsWith("169.254.") || s.StartsWith("127.")) continue;
                        if (IsPrivate(s)) priv.Add(s); else other.Add(s);
                    }
                }
            }
            catch (Exception)
            {
                // some platforms throw on NetworkInterface enumeration; return what we have
            }
            priv.AddRange(other);
            if (priv.Count == 0) priv.Add("127.0.0.1");
            return priv;
        }

        public static bool IsPrivate(string ip)
        {
            if (ip.StartsWith("192.168.") || ip.StartsWith("10.")) return true;
            if (ip.StartsWith("172."))
            {
                string[] p = ip.Split('.');
                int b;
                if (p.Length > 1 && int.TryParse(p[1], out b) && b >= 16 && b <= 31) return true;
            }
            return false;
        }
    }
}

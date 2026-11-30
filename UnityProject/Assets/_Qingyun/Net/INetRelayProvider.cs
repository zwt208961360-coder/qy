using System;
using Unity.Netcode.Transports.UTP;

namespace Qingyun.Net
{
    /// <summary>
    /// Optional Unity Relay hook. The implementation lives in Qingyun.Net.UGS (compiled only when the
    /// scripting define QY_UGS is set and the UGS packages are installed) and registers itself into
    /// NetSession.RelayProvider at startup. Without it NetSession only supports direct IP:port.
    /// </summary>
    public interface INetRelayProvider
    {
        /// <summary>Allocate a relay for the host, configure the transport, return a join code (or an error message).</summary>
        void PrepareHost(UnityTransport transport, int maxClients, Action<string, string> onDone /* joinCode, error */);

        /// <summary>Configure the transport to join a relay by join code. onDone(error) with null error on success.</summary>
        void PrepareClient(UnityTransport transport, string joinCode, Action<string> onDone);
    }
}

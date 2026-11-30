#if QY_UGS
// Optional Unity Relay support. Compiled only when the scripting define QY_UGS is set
// (Project Settings > Player > Scripting Define Symbols) AND the packages
// com.unity.services.core / com.unity.services.authentication / com.unity.services.relay are installed
// and the project is linked to a Unity Cloud project (Edit > Project Settings > Services).
// See Docs/NET_UNITY.md. API names here follow Relay SDK 1.1 / Unity Transport 2.x and are UNVERIFIED.
using System;
using System.Threading.Tasks;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace Qingyun.Net.UGS
{
    public sealed class RelayProvider : INetRelayProvider
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            NetSession.RelayProvider = new RelayProvider();
        }

        private static async Task EnsureSignedIn()
        {
            if (UnityServices.State == ServicesInitializationState.Uninitialized)
                await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        public async void PrepareHost(UnityTransport transport, int maxClients, Action<string, string> onDone)
        {
            try
            {
                await EnsureSignedIn();
                Allocation allocation = await RelayService.Instance.CreateAllocationAsync(maxClients);
                string joinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
                RelayServerData data = AllocationUtils.ToRelayServerData(allocation, "dtls");
                transport.SetRelayServerData(data);
                onDone(joinCode, null);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                onDone(null, "Relay 创建失败: " + e.Message);
            }
        }

        public async void PrepareClient(UnityTransport transport, string joinCode, Action<string> onDone)
        {
            try
            {
                await EnsureSignedIn();
                JoinAllocation allocation = await RelayService.Instance.JoinAllocationAsync(joinCode);
                RelayServerData data = AllocationUtils.ToRelayServerData(allocation, "dtls");
                transport.SetRelayServerData(data);
                onDone(null);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                onDone("Relay 加入失败: " + e.Message);
            }
        }
    }
}
#endif

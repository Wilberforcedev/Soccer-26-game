using System;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace FC2026
{
    public sealed class NetworkSessionManager : MonoBehaviour
    {
        [SerializeField] private string defaultAddress = "127.0.0.1";
        [SerializeField] private ushort defaultPort = 7777;
        private NetworkManager subscribedManager;
        public string LastStatus { get; private set; } = "Offline";
        public event Action<string> StatusChanged;

        private void Awake()
        {
            // StartClient checks the singleton again later. If it appears only after
            // Awake, a connection can start without the callbacks that update the status.
            subscribedManager = NetworkManager.Singleton;
            if (subscribedManager == null)
                return;
            subscribedManager.OnServerStarted += HandleServerStarted;
            subscribedManager.OnClientConnectedCallback += HandleClientConnected;
            subscribedManager.OnClientDisconnectCallback += HandleClientDisconnected;
        }

        private void OnDestroy()
        {
            if (subscribedManager == null)
                return;
            subscribedManager.OnServerStarted -= HandleServerStarted;
            subscribedManager.OnClientConnectedCallback -= HandleClientConnected;
            subscribedManager.OnClientDisconnectCallback -= HandleClientDisconnected;
        }

        public void StartHost(ushort port = 0)
        {
            var manager = NetworkManager.Singleton;
            if (manager == null)
            {
                SetStatus("NetworkManager missing");
                return;
            }
            ConfigureTransport(manager, "0.0.0.0", port);
            SetStatus(manager.StartHost() ? "Hosting" : "Host failed");
        }

        public void StartClient(string address = "", ushort port = 0)
        {
            var manager = NetworkManager.Singleton;
            if (manager == null)
            {
                SetStatus("NetworkManager missing");
                return;
            }
            ConfigureTransport(manager, address, port);
            SetStatus(manager.StartClient() ? "Connecting" : "Client failed");
        }

        public void StopSession()
        {
            NetworkManager.Singleton?.Shutdown();
            SetStatus("Offline");
        }

        private void ConfigureTransport(NetworkManager manager, string address, ushort port)
        {
            var transport = manager.GetComponent<UnityTransport>();
            if (transport == null)
                return;
            if (string.IsNullOrWhiteSpace(address))
                address = defaultAddress;
            if (port == 0)
                port = defaultPort;
            transport.SetConnectionData(address, port, "0.0.0.0");
        }

        private void HandleServerStarted() => SetStatus("Hosting");
        private void HandleClientConnected(ulong clientId) { if (NetworkManager.Singleton != null && clientId == NetworkManager.Singleton.LocalClientId) SetStatus("Connected"); }
        private void HandleClientDisconnected(ulong clientId) => SetStatus("Disconnected");
        private void SetStatus(string status)
        {
            LastStatus = status;
            StatusChanged?.Invoke(status);
        }
    }
}

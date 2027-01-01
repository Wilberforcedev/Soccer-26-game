using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace FC2026
{
    public sealed class UnityServicesOnlineSession : MonoBehaviour
    {
        public const string RelayJoinCodeKey = "relayJoinCode";
        public Lobby CurrentLobby { get; private set; }
        public string RelayJoinCode { get; private set; } = string.Empty;
        public bool IsReady { get; private set; }
        public string Status { get; private set; } = "Offline";
        public event Action<string> StatusChanged;
        public event Action<Lobby> LobbyChanged;

        private const float HeartbeatIntervalSeconds = 15f;
        private const float LobbyPollIntervalSeconds = 5f;
        private float heartbeatTimer;
        private float lobbyPollTimer;

        private async void Start() => await InitializeAsync();

        public async Task InitializeAsync()
        {
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized)
                    await UnityServices.InitializeAsync();
                if (!AuthenticationService.Instance.IsSignedIn)
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                SetStatus("Online services ready");
            }
            catch (Exception exception) { SetStatus($"Services error: {exception.Message}"); }
        }

        public async Task<bool> CreateLobbyAndHostAsync(string lobbyName, int maxPlayers = 2)
        {
            await EnsureInitializedAsync();
            var lobbyCreated = false;
            var hostStartAttempted = false;
            try
            {
                // Lobby capacity includes the host. Relay only needs slots for the other players.
                var allocation = await RelayService.Instance.CreateAllocationAsync(maxPlayers - 1);
                RelayJoinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
                ConfigureHostRelay(allocation);
                CurrentLobby = await LobbyService.Instance.CreateLobbyAsync(
                    string.IsNullOrWhiteSpace(lobbyName) ? "FC 2026 Match" : lobbyName,
                    maxPlayers,
                    new CreateLobbyOptions
                    {
                        IsPrivate = false,
                        Data = new Dictionary<string, DataObject>
                        {
                            { RelayJoinCodeKey, new DataObject(DataObject.VisibilityOptions.Member, RelayJoinCode) }
                        }
                    });
                lobbyCreated = true;
                hostStartAttempted = true;
                if (!NetworkManager.Singleton.StartHost())
                {
                    NetworkManager.Singleton?.Shutdown();
                    await CleanupLobbyAsync(true);
                    SetStatus("Host failed");
                    return false;
                }
                // This status displays the Relay code. JoinLobbyAndClientAsync expects the
                // lobby code first, so copying this value into the invite field can fail.
                SetStatus($"Hosting {CurrentLobby.Name} • Code {RelayJoinCode}");
                LobbyChanged?.Invoke(CurrentLobby);
                return true;
            }
            catch (Exception exception)
            {
                if (hostStartAttempted)
                    NetworkManager.Singleton?.Shutdown();
                if (lobbyCreated)
                    await CleanupLobbyAsync(true);
                SetStatus($"Create lobby failed: {exception.Message}");
                return false;
            }
        }

        public async Task<bool> JoinLobbyAndClientAsync(string lobbyCode)
        {
            await EnsureInitializedAsync();
            var lobbyJoined = false;
            var clientStartAttempted = false;
            try
            {
                // The invite identifies a lobby. Only after joining can this client read
                // the member-only Relay code used to connect the transport.
                CurrentLobby = await LobbyService.Instance.JoinLobbyByCodeAsync(lobbyCode.Trim().ToUpperInvariant());
                lobbyJoined = true;
                if (!CurrentLobby.Data.TryGetValue(RelayJoinCodeKey, out var relayData))
                {
                    await CleanupLobbyAsync(false);
                    SetStatus("Lobby has no Relay code");
                    return false;
                }
                RelayJoinCode = relayData.Value;
                var joinAllocation = await RelayService.Instance.JoinAllocationAsync(RelayJoinCode);
                ConfigureClientRelay(joinAllocation);
                clientStartAttempted = true;
                if (!NetworkManager.Singleton.StartClient())
                {
                    NetworkManager.Singleton?.Shutdown();
                    await CleanupLobbyAsync(false);
                    SetStatus("Client failed");
                    return false;
                }
                SetStatus($"Joining {CurrentLobby.Name}");
                LobbyChanged?.Invoke(CurrentLobby);
                return true;
            }
            catch (Exception exception)
            {
                if (clientStartAttempted)
                    NetworkManager.Singleton?.Shutdown();
                if (lobbyJoined)
                    await CleanupLobbyAsync(false);
                SetStatus($"Join lobby failed: {exception.Message}");
                return false;
            }
        }

        public async Task RefreshLobbyAsync()
        {
            if (CurrentLobby == null || string.IsNullOrEmpty(CurrentLobby.Id))
                return;
            try
            {
                CurrentLobby = await LobbyService.Instance.GetLobbyAsync(CurrentLobby.Id);
                LobbyChanged?.Invoke(CurrentLobby);
            }
            catch (LobbyServiceException exception) { SetStatus($"Lobby refresh failed: {exception.Message}"); }
        }

        public async Task SetReadyAsync(bool ready)
        {
            if (CurrentLobby == null || string.IsNullOrEmpty(AuthenticationService.Instance.PlayerId))
                return;
            try
            {
                var options = new UpdatePlayerOptions
                {
                    Data = new Dictionary<string, PlayerDataObject>
                    {
                        ["ready"] = new PlayerDataObject(PlayerDataObject.VisibilityOptions.Member, ready ? "1" : "0")
                    }
                };
                var playerId = AuthenticationService.Instance.PlayerId;
                CurrentLobby = await LobbyService.Instance.UpdatePlayerAsync(CurrentLobby.Id, playerId, options);
                IsReady = ready;
                LobbyChanged?.Invoke(CurrentLobby);
            }
            catch (LobbyServiceException exception) { SetStatus($"Ready update failed: {exception.Message}"); }
        }

        public async Task LeaveAsync()
        {
            try
            {
                if (CurrentLobby != null && AuthenticationService.Instance.IsSignedIn)
                    await LobbyService.Instance.RemovePlayerAsync(CurrentLobby.Id, AuthenticationService.Instance.PlayerId);
            }
            catch (LobbyServiceException exception) { Debug.LogWarning(exception.Message); }
            NetworkManager.Singleton?.Shutdown();
            CurrentLobby = null;
            RelayJoinCode = string.Empty;
            SetStatus("Offline");
        }

        private async Task CleanupLobbyAsync(bool deleteLobby)
        {
            var lobby = CurrentLobby;
            if (lobby == null)
                return;

            try
            {
                // Only a failed host owns the newly created lobby. A failed client should
                // release its own slot and leave the other members connected.
                if (deleteLobby)
                    await LobbyService.Instance.DeleteLobbyAsync(lobby.Id);
                else if (AuthenticationService.Instance.IsSignedIn)
                    await LobbyService.Instance.RemovePlayerAsync(lobby.Id, AuthenticationService.Instance.PlayerId);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Lobby cleanup failed: {exception.Message}");
            }

            CurrentLobby = null;
            RelayJoinCode = string.Empty;
        }

        private async Task EnsureInitializedAsync()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized || !AuthenticationService.Instance.IsSignedIn)
                await InitializeAsync();
        }

        private void Update()
        {
            if (CurrentLobby == null || !AuthenticationService.Instance.IsSignedIn)
                return;
            // These timers use scaled game time. If heartbeat and polling both stop
            // while a menu is open, check whether the HUD paused Time.timeScale.
            heartbeatTimer += Time.deltaTime;
            lobbyPollTimer += Time.deltaTime;
            if (NetworkManager.Singleton.IsHost && heartbeatTimer >= HeartbeatIntervalSeconds)
            {
                heartbeatTimer = 0f;
                _ = LobbyService.Instance.SendHeartbeatPingAsync(CurrentLobby.Id);
            }
            if (lobbyPollTimer >= LobbyPollIntervalSeconds)
            {
                lobbyPollTimer = 0f;
                _ = RefreshLobbyAsync();
            }
        }

        private static void ConfigureHostRelay(Allocation allocation)
        {
            var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
            transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, "dtls"));
        }

        private static void ConfigureClientRelay(JoinAllocation allocation)
        {
            var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
            transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, "dtls"));
        }

        private void SetStatus(string status)
        {
            Status = status;
            StatusChanged?.Invoke(status);
        }
    }
}

# Networking Architecture & Decision Record — PRJ3

## 1. Verified Engine & Package Versions

Quoted directly from project metadata:

- **Unity Editor** (`ProjectSettings/ProjectVersion.txt`): `6000.6.7f1` (`6000.6.7f1 (b22767f04f04)`)
- **Direct Dependencies** (`Packages/manifest.json`):
  - `com.unity.netcode.gameobjects`: `2.14.0`
  - `com.unity.services.multiplayer`: `2.5.0`
  - `com.unity.multiplayer.playmode`: `3.0.0`
  - `com.unity.services.authentication`: `3.9.1`
  - `com.unity.inputsystem`: `1.20.1`
  - `com.unity.render-pipelines.universal`: `17.6.0`
  - `com.unity.ugui`: `2.6.0`
- **Resolved Transitive Networking Packages** (`Packages/packages-lock.json`):
  - `com.unity.transport`: `6.6.0` (`source: builtin`, `depth: 1`)
  - `com.unity.services.core`: `1.19.1` (`source: registry`, `depth: 1`)
  - `com.unity.services.qos`: `1.5.1` (`source: registry`, `depth: 1`)
  - `com.unity.services.wire`: `1.6.0` (`source: registry`, `depth: 1`)
  - `com.unity.collections`: `6.6.0` (`source: builtin`, `depth: 1`)
  - `com.unity.burst`: `2.0.0` (`source: builtin`, `depth: 2`)

---

## 2. Architecture Decisions

### Chosen Stack
- **Netcode:** Unity Netcode for GameObjects (`com.unity.netcode.gameobjects@2.14.0`)
- **Topology:** Listen Server (one player acts as Host = Server + Local Client; up to 2 remote clients connect to the host)
- **Authority Model:**
  - **Gameplay & Vehicles (Scooters):** Strictly **Server-Authoritative**. The host server owns scooter occupancy (`DriverClientId`), validates mount/dismount RPCs, runs the kinematic scooter driving simulation in `FixedUpdate`, and replicates scooter transforms and control telemetry. Clients apply local visual prediction only for their own hands/handlebars/throttle/brake while driving.
  - **Player Walking:** Owner-authoritative transform sync on the player root when on foot (zero-lag first-person walking on mobile), locked to the scooter's `SeatPoint` when riding, with server-authoritative `SlotIndex` and `MountedScooterNetId`.
- **Connectivity (Dual Mode):**
  1. **Online Sessions + Relay (Primary for mobile/internet):** Unity Multiplayer Services (`com.unity.services.multiplayer@2.5.0`) via `MultiplayerService.Instance.CreateSessionAsync(options)` configured with `WithRelayNetwork()`, and `MultiplayerService.Instance.JoinSessionByCodeAsync(code)`. The built-in `GameObjectsNetcodeNetworkHandler` automatically configures `UnityTransport.SetRelayServerData(...)` and manages `NetworkManager.StartHost()` / `StartClient()` / `Shutdown()`.
  2. **Local Direct `UnityTransport` (LAN / MPPM Fallback):** Direct IP/port connection via `UnityTransport.SetConnectionData("0.0.0.0", port)` + `NetworkManager.StartHost()` and `UnityTransport.SetConnectionData(address, port)` + `NetworkManager.StartClient()` so 2–3 players can test locally on LAN or in Unity Multiplayer Play Mode (`com.unity.multiplayer.playmode@3.0.0`) without requiring cloud services.

### Rationale (Why)
- **Trusted 3-player co-op on Android, iOS, and PC:** Listen Server with Unity Relay handles mobile carrier NATs and Wi-Fi firewalls cleanly without exposing player IP addresses or requiring port forwarding.
- **GameObject workflow alignment:** Matches URP 3D, uGUI mobile HUD, `CharacterController`, and procedural scooter/hand rigs without introducing Entities/DOTS complexity.
- **Low mobile CPU and battery overhead:** Kinematic server-authoritative vehicle motion, minimal networked object count, and 30 Hz tick rate keep CPU and radio wakeups lightweight on mobile devices.
- **Zero dedicated server cost:** No fleet hosting or matchmaker server maintenance is needed for a 3-player friend co-op room.

---

## 3. Networking Budgets

| Budget | Target | Enforcement / Notes |
| --- | --- | --- |
| **Max Players** | **3 players** | `CoopSessionManager.MaxPlayers = 3`; enforced in both `SessionOptions.MaxPlayers` and `NetworkManager.ConnectionApprovalCallback` (rejects incoming connections when `ConnectedClientsIds.Count >= 3`). |
| **Relevant Networked Objects** | **~10 objects** | 3 Player `NetworkObject`s + 3 Scooter `NetworkObject`s + 1–4 scene/session manager objects. No networked physics debris or per-wheel `NetworkObject`s. |
| **Tick / Send Rate** | **30 Hz** | `NetworkConfig.TickRate = 30` (NGO 2.14.0 default). Client-to-server scooter input RPCs are throttled to ~30 Hz (or on change). |
| **Bandwidth per Client** | **< 10 KB/s** | Expected steady-state ~2–4 KB/s per client (3 players + 3 scooters with delta-compressed transforms and small primitive `NetworkVariable`s). |

---

## 4. Replication Table

### Player (`PRJ3.Player.NetworkPlayerController`)

| State / Signal | Mechanism | Authority / Writer | Readers | Delivery / Rate | Purpose |
| --- | --- | --- | --- | --- | --- |
| `SlotIndex` | `NetworkVariable<int>` | Server | Everyone | On change (spawn) | Deterministic slot `0`, `1`, or `2` from `CoopSessionManager.GetAssignedSlot(OwnerClientId)`; sets jacket accent color and spawn pose. |
| World Transform | `NetworkTransform` (owner-authoritative on foot) | Owner (relayed by Server) | Everyone | Unreliable delta, 30 Hz | Smooth first-person walking for local owner with interpolated third-person presence for teammates; snapped to `SeatPoint` while riding. |
| `MountedScooterNetId` | `NetworkVariable<ulong>` | Server | Everyone | On change | `0` when on foot; `NetworkObjectId` of the mounted `NetworkScooter` when riding (validated server-side against `scooter.IsDrivenBy(sender)`). |

### Scooter (`PRJ3.Scooter.NetworkScooter`)

| State / Signal | Mechanism | Authority / Writer | Readers | Delivery / Rate | Purpose |
| --- | --- | --- | --- | --- | --- |
| `DriverClientId` | `NetworkVariable<ulong>` | Server | Everyone | On change | `ulong.MaxValue` (`NoDriverId`) when unoccupied; driver's `ClientId` when mounted. |
| World Transform | `NetworkTransform` (server-authoritative) | Server | Everyone | Unreliable delta, 30 Hz | Authoritative scooter position and yaw/orientation simulated in server `FixedUpdate`. |
| `CurrentSpeedKmh` | `NetworkVariable<float>` | Server | Everyone | On change / tick | Wheel spin animation and driver HUD speedometer. |
| `CurrentSteer` | `NetworkVariable<float>` | Server | Everyone | On change / tick | Remote handlebar angle and body lean visuals. |
| `CurrentThrottle` | `NetworkVariable<float>` | Server | Everyone | On change / tick | Remote right-hand throttle grip twist visuals. |
| `CurrentBrake` | `NetworkVariable<float>` | Server | Everyone | On change / tick | Remote brake lever squeeze visuals. |
| `RequestMountServerRpc` | `[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]` | Any Client -> Server | Server | Reliable, event-driven | Requests ownership of an unoccupied scooter; server grants if `DriverClientId == NoDriverId`. |
| `RequestDismountServerRpc` | `[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]` | Driver Client -> Server | Server | Reliable, event-driven | Releases scooter if sender matches `DriverClientId`. |
| `SubmitDriveInputServerRpc` | `[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]` | Driver Client -> Server | Server | ~30 Hz / on change | Sends `(throttle, brake, steer)` inputs; server ignores callers other than `DriverClientId`. |

---

## 5. Session & Connection Lifecycle

1. **Startup Authentication:**
   - `PlayerAuthentication` (auto-referenced assembly `Assets/PlayerAuthentication/PlayerAuthentication.asmdef`) initializes Unity Gaming Services and signs in anonymously at `BeforeSceneLoad`.
   - `CoopSessionManager.HostOnlineAsync()` and `JoinOnlineByCodeAsync(string)` await `PlayerAuthentication.SignedIn` before calling `MultiplayerService.Instance`.
2. **Pre-Start NetworkManager Wiring:**
   - In `Awake` / `OnEnable` (and verified before every start), `CoopSessionManager` sets `NetworkConfig.ConnectionApproval = true` and assigns `NetworkManager.ConnectionApprovalCallback`.
   - This **must** happen before `CreateSessionAsync(...)`, because `WithRelayNetwork()` uses `GameObjectsNetcodeNetworkHandler` to configure `UnityTransport` and invoke `NetworkManager.StartHost()` internally. `CoopSessionManager` never calls `StartHost()` manually in the online Relay flow.
3. **Connection Approval & Deterministic Slot Assignment:**
   - Host (`ServerClientId`) and incoming clients pass through `CoopSessionManager.HandleConnectionApproval`.
   - Incoming non-host connections are rejected (`Approved = false`) if `ConnectedClientsIds.Count >= MaxPlayers` or all 3 slots (`0`, `1`, `2`) are occupied.
   - Approved players are assigned the lowest free deterministic slot (`0`, `1`, or `2`), stored by `clientId`, and spawned with `CreatePlayerObject = true` at the pose returned by `CoopSpawnPoints.GetSpawnPose(slotIndex, out position, out rotation)` (defaults: `(-4, 0.1, -6)`, `(0, 0.1, -6)`, `(4, 0.1, -6)` facing `+Z`).
   - `NetworkPlayerController.OnNetworkSpawn()` reads `CoopSessionManager.Instance.GetAssignedSlot(OwnerClientId)` on the server to populate `SlotIndex`.
4. **Disconnect Handling & Auto-Release:**
   - On `NetworkManager.OnClientDisconnectCallback(clientId)`, `CoopSessionManager` frees the client's slot so a subsequent player can reuse it deterministically.
   - `NetworkScooter` listens to `OnClientDisconnectCallback` on the server and automatically resets `DriverClientId` to `NoDriverId` if the disconnected client was driving, causing the scooter to coast to a stop and become immediately mountable by remaining players.
5. **Late-Join Synchronization:**
   - All persistent player and scooter state (`SlotIndex`, `MountedScooterNetId`, `DriverClientId`, speed/steer/throttle/brake `NetworkVariable`s, and `NetworkTransform` states) is automatically replicated by NGO to late-joining clients upon spawn without custom catch-up RPCs.
6. **Clean Teardown (`LeaveSessionAsync`):**
   - Leaves the active `ISession` via `ISession.LeaveAsync()` (which triggers `GameObjectsNetcodeNetworkHandler.StopAsync()` -> `NetworkManager.Shutdown()`).
   - If running in Local Direct mode (no `ISession`), calls `NetworkManager.Shutdown()` directly and waits briefly for shutdown completion.
   - Clears assigned slots, `CurrentJoinCode`, and notifies UI listeners via `StateChanged`.


---

## 7. Verification Evidence (scene-verifier, 2026-12-03, Unity 6000.6.7f1, NGO 2.14.0, MPPM 3.0.0)

### 7.1 Scene / prefab build
- `PRJ3.Editor.TestArenaSceneBuilder.BuildAndSaveScene()` (menu `PRJ3/Build Test Arena Scene`) executed in the live Editor via `unity command script eval`; produced `Assets/Prefabs/NetworkPlayer.prefab`, `Assets/Prefabs/MinimalistScooter.prefab`, `Assets/Prefabs/DefaultNetworkPrefabs.asset` (`NetworkPrefabsList`) and `Assets/Scenes/SampleScene.unity` (added to Build Settings).
- `NetworkManager` wiring: `NetworkConfig.PlayerPrefab`, `NetworkTransport = UnityTransport`, `TickRate = 30`, `ConnectionApproval = true`, `Prefabs.NetworkPrefabsLists += DefaultNetworkPrefabs` (property verified in `NetworkConfig.cs` / `NetworkPrefabs.cs` of NGO 2.14.0).
- Compile: 0 errors (only pre-existing CS0618/CS0114 warnings). Console status after every run: `consoleErrors: 0`.

### 7.2 Defects found and fixed during verification
1. **Duplicate in-scene `GlobalObjectIdHash`** - `StartHost()` threw `Scooter_SageMint tried to registered with ScenePlacedObjects which already contains the same GlobalObjectIdHash` and in-scene scooters showed `referenced script ... is missing`. Cause: `ScooterRigRefs` lived in `ScooterVisualBuilder.cs` (script GUID could not be resolved when serialized to prefab) and scene instances were hashed before the scene had a build index. Fix: moved `ScooterRigRefs` to its own file `Assets/Scripts/Scooter/ScooterRigRefs.cs`; the scene builder now saves, re-opens the scene and invokes `NetworkObject.OnValidate()` so every scene-placed scooter gets a unique hash.
2. **`GameInputBridge.Instance` null on 2nd Play session** - static `_isQuitting` survived Play Mode exit (domain reload disabled), causing `NullReferenceException` in scripted input. Fix: `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` reset + `_isQuitting = false` in `Awake`.
3. Visual tweaks: first-person eye anchor moved to (0,1.42,-0.26) pitch 21.5 deg; arm lengths 0.40/0.38 so both hands + forearms are fully framed on the grips; handlebar tubes shortened so they no longer poke through the cowl; speedometer pill moved to the right column above the interact button; plaza darkened (`0.68,0.65,0.59`) and sun intensity 1.08 to stop over-exposed white ground; road layers offset in Y to remove z-fighting.

### 7.3 Single-process Play Mode (Host)
- `CoopSessionManager.Instance.StartLocalHost()` -> `Status=Local Host`, `IsListening=True`, `Clients=1`, local player spawned at slot-0 spawn `(-4, 0.04, -6)`, 3/3 scene scooters `IsSpawned`, fallback camera replaced by `FirstPersonCamera`.
- Teleported next to `Scooter_SageMint`, `TryToggleMount()` -> `IsRiding=True`, `DriverClientId=0`; scripted throttle 0.85 + steer 0.22 for ~1.3 s -> `CurrentSpeedKmh = 45.9` (>15 km/h), `Throttle=0.85`, `Steer=0.22`; then brake 0.9 + steer -0.38 -> `Throttle=0.00, Brake=0.90, Steer=-0.38` and speed collapsing to ~-1.4 km/h.
- Screenshots (read back and checked: no pink shaders, scooters recognizable, both hands + forearms on the grips): `shot_onfoot.png`, `shot_riding_hands.png`, `shot_riding_brake.png`.

### 7.4 MPPM cross-process (Main Editor = Host, `Player 2` clone = Client)
Commands: `editor.playmode create_scenario --name Coop2Player` -> `set_active_scenario` -> `add_player --type clone` -> `start_scenario --run-in-background true`; clone (`vpId mppm1e7d0ddf`, `projectPath C:\PRJ3\Library\VP\mppm1e7d0ddf`) reached `playMode: playing` in < 30 s. Host: `script eval StartLocalHost()`; clone: `script eval StartLocalClient("127.0.0.1", 7777)`.

| Check (timestamp 17:07:51Z) | Host (Main Editor) | Client (Player 2) |
| --- | --- | --- |
| Role / LocalClientId | Host / 0 | Client / 1 |
| Connected clients | `ConnectedClientsIds.Count == 2` | connected (own `LocalClientId = 1`) |
| Player objects visible | 2 | 2 |
| `SlotIndex` of local player | 0 | 1 |
| Scooter `DriverClientId` after host mounts Sage scooter | 0 | 0 |
| `CurrentSpeedKmh` while driving | 45.9 | 45.9 |
| `CurrentThrottle` | 0.85 | 0.85 |

Replicated `NetworkVariable`s (`DriverClientId`, `CurrentSpeedKmh`, `CurrentThrottle`) match across both processes. Note: the two `SagePos` samples differ (7.49,18.11 vs 11.66,23.14) only because the two `script eval` calls ran ~1 s apart while the scooter was moving at ~46 km/h; they were not sampled in the same frame, so this run does NOT claim sub-metre position parity.
Host console: 0 errors after the run; Play Mode / scenario stopped cleanly (`playMode: stopped`).

### 7.5 Gaps (not faked)
- Client-initiated mount/drive, disconnect-release, and third-process (Player 3) joins were not exercised.
- `netcode.gameobjects *` CLI commands are not exposed by this Editor build (`No command named 'netcode.gameobjects'`), so no automated NGO audit was run; replicated state was read via `script eval`.
- The MPPM clone's own console reported URP `Cannot create required material because shader is null` / `Blitter.Initialize` errors (~2000) from the clone's Editor GUI render pipeline during start-up (clone has a read-only asset DB mirror). The game logic (connect/spawn/replication) was unaffected; this is a clone-Editor rendering issue, not in project scripts, and the main Editor console stays at 0 errors.
- Android is the active build target; MPPM clones ran on the Editor, not on device. Real-device/Relay path is untested here.

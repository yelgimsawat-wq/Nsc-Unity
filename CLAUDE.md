# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## AI Workflow (read first)

Start every session from [README.md](README.md) (read order, Quest Board). AI rules shared by every agent:

@AGENTS.md

## Project Overview

**Nsc-Unity** is a Unity 6 multiplayer robot combat game using Unity Netcode for GameObjects. Players connect via Unity Gaming Services Multiplayer, select robot parts in a lobby, then battle with Enemy AI. The project uses DOTween for UI animations and follows a networked architecture with Server-authoritative gameplay.

**Unity Version:** 6000.3.6f1 (Unity 6)  
**Render Pipeline:** Universal Render Pipeline (URP)

## Core Architecture

### Network Stack
- **Unity Netcode for GameObjects** (v2.12.0) - All multiplayer logic
- **Unity Services Multiplayer** (v2.2.1) - Relay/Lobby backend
- Flow: Anonymous sign-in → Create/Join Session by code → NetworkManager Start Host/Client → Synchronized scene loading

### Key Networking Patterns
1. **NetworkVariable<T>** for state sync (Server writes, Clients read)
   - Example: `EnemyController.cs` uses `NetworkVariable<EnemyState>` and `NetworkVariable<float>` for animation parameters
   - All Clients subscribe via `.OnValueChanged` callbacks to update local state

2. **Server-Authoritative AI**
   - Enemy decision loops run only on Server (`if (!IsServer) return`)
   - State changes write to NetworkVariables → broadcast to all Clients
   - Example: `EnemyController.ServerDecisionLoop()` coroutine

3. **ClientRpc / ServerRpc**
   - `[ClientRpc]` methods execute on all Clients (e.g., `TriggerRagdollClientRpc`)
   - Server validates actions before broadcasting

### Code Structure

Grouped by feature, not by file type: `Assets/_Game/{Robot,Monster,Ranger,World,UI,GameCore}/`, each with its own `Scripts/`, `Prefabs/`, `Art/`, `VFX/`, `Audio/`, `Resources/`, `Editor/` (only those it needs). Script paths below are inside that feature's `Scripts/`. Where to find or tune things (Thai, for non-coders) and the old → new path table: [Context/Code-Map.md](Context/Code-Map.md).
Put every file of a feature in that feature's folder; things used by several features go to `GameCore/`. No folders named after people.

`Robot/` - the live robot (prefab `Robot/Prefabs/IKRobotRig.prefab`), namespaces `Nsc.BoneLimb` + `Nsc.Robots`
- `Core/` - `RobotIKControl` (partial, main file ~3,100 lines; weapon part in `Weapon/`), `IKRagdoll`, `IKWeight`, `IKInput`, `Robot` (team, limb lookup, knock-down)
- `Limb/` - `IKLimb`, `JointLimit`, `LimbNetState`, `IKDetach`, `LimbAttachment` (detach/re-attach), `LimbHealth` (`IDamageable`), `RobotLimb`, `LimbSlot`
- `Arm/` `IKCombat` (guard + charged punch) · `Leg/` `FootstepEffect`, `KickedProp` · `Weapon/` `SlashState`, `SwingEffect` · `Combat/` `HitEffect`, `RobotBodyDamageRelay`, `LimbHitRelay`

`Monster/` (`NscGame.Enemy`) - live boss prefab `Monster/Prefabs/PandaKaiju.prefab`
- `AI/EnemyController` (state machine: Idle → Walk → Roll → Attack → Dead), `Attack/` (`EnemyCombat`, `KaijuSpecials`, `EnemyUltimate`), `Health/` (`EnemyHealth`, `EnemyRagdoll`), `Movement/`, `Effect/` (`KaijuImpact`, motion lines)

`Ranger/` (`Nsc.Ranger`; the drivers, formerly "Pilot") - `RangerRagdoll`, `RangerSuitColor`, `LobbyRanger` (networked lobby avatar, `Nsc.Lobby`)

`World/` - `Arena/`, `Weather/` (`Sandstorm`), `Building/`, `Checkpoint/` (`RespawnManager`, zones), `Portal/`, `Lobby/`

`UI/` - `Menu/` (`OnlineNetworkUI`, `InMatchMenu`, `LoadingScreen`), `Lobby/` (`LobbyManager` = part-selection UI over `LimbSelection`), `HUD/` (`RobotArenaHud`, `MatchResultPanel`), `Shop/`, `Settings/`

`GameCore/` - shared systems
- `Match/` (`Nsc.Match`) - `MatchSession` (phase, result, Spark ultimate), `LimbSelection` (who controls which limb, reconnect seats), `LimbControlBinder`, `ModeRules` → `BossModeRules` / `ParkourModeRules` / `PvpModeRules`, `GameplayGate`
- `Network/` - `SessionService` (UGS sign-in, host/join/leave, reconnect; lives for the whole app), `VoiceChat` · `Lobby/LobbyDirector`
- `Damage/` (`Nsc.Combat`) - `Team`, `DamageInfo`, `IDamageable`, `DamageRouter` (the only way damage is applied: server-only, match gate, team hostility)
- `Cutscene/` - `AssemblyCutscene` plays the values in `AssemblyCutsceneData` · `Camera/` (`PlayerCam`, `OrbitCamera`, `CameraShake`) · `Audio/` · `Input/`
- `Common/SharedSettings<T>` - base for one-per-game tuning assets named after the class, in the owner's `Resources/` (`FootstepEffect`, `HitEffect`, `SwingEffect`, `CameraShake`, `AssemblyCutsceneData`)

`Assets/ตำนานบ้านดอย/` - retired but kept: the old physics robot (`Limbs/`, `TorsoBalance`, items; prefab `RobotContainer`), test scenes, unused scripts. Still compiled: `Robot`, `RobotLimb`, `PlayerCam`, `LimbControlBinder`, `LimbSelection` reference it. Don't add features there.

Editor tools live in each feature's `Editor/`; shared tools and EditMode tests in `GameCore/Editor/` (`Tests/`).

**Dependencies:**
- **DOTween** (via `Assets/Plugins/Demigiant/`) - All UI animations use DOTween
- **TextMesh Pro** - All UI text
- **Unity NavMesh** - Enemy AI pathfinding
- **Cinemachine** (v3.1.6) - Camera system
- **Animation Rigging** (v1.4.1) - Character IK

## UI Animation Standards

All UI uses **DOTween** with consistent patterns (established in `OnlineNetworkUI.cs`):

```csharp
// Pop-up pattern
Sequence sequence = DOTween.Sequence().SetUpdate(true);
sequence.Join(canvasGroup.DOFade(1f, duration).SetEase(Ease.OutCubic));
sequence.Join(transform.DOScale(Vector3.one, duration).SetEase(Ease.OutCubic));
```

Key practices:
- Always use `.SetUpdate(true)` for UI (unscaled time)
- Track tweens in dictionaries for cleanup: `Dictionary<GameObject, Tween> runningUiTweens`
- Kill tweens in `OnDestroy()` to prevent leaks
- Store original scales: `Dictionary<Transform, Vector3> originalUiScales`
- Button click feedback: `DOPunchScale` with ~1.06x scale
- Fade duration: 0.22s, Scale from: 0.96, Ease: OutCubic

## Enemy AI Architecture

`EnemyController.cs` implements a **coroutine-based decision loop** on Server:

**State Priority (checked every frame):**
1. **Attack** - If within `stopDistance` (1.5m), choose attack type randomly
2. **Roll** - If within `rollTriggerDistance` (8m), continuous dash toward player
3. **Walk** - If within `walkThreshold` (12m), NavMesh walk
4. **Idle** - Beyond detection range

**Animation Blend Tree Setup:**
- Layer 0: Speed blend (Idle @ 0.0, Walk @ 0.5) via `netSpeed` NetworkVariable
- Layer 1: Roll 2D directional blend via `netRollDir` NetworkVariable (Vector2)
- Layer 2: Attack triggers (LightPunch, BarragePunch, Kick)

**Network Sync Flow:**
```
Server: DecisionLoop → Set netState/netSpeed/netRollDir → NetworkVariable broadcast
Client: OnValueChanged callbacks → Update Animator parameters
```

## Settings System

`SettingsManager.cs` is a **Singleton** with:
- **Tabbed UI:** Graphics, Audio, Gameplay (one sub-panel active at a time)
- **Instant Save:** All changes auto-save to PlayerPrefs via `.onValueChanged`
- **DOTween Pop-up:** Fade + Scale animation matching `OnlineNetworkUI.cs` style
- **Real-time Stats:** FPS counter (color-coded) and Ping display when toggle enabled

Access from anywhere: `SettingsManager.Instance.OpenSettings()`

## Development Commands

### Opening the Project
```bash
# Unity Hub method (recommended)
# Open Unity Hub → Add → Select this folder
# Unity 6000.3.6f1 required

# Direct Unity launch
/path/to/Unity.exe -projectPath "C:\path\to\Nsc-Unity"
```

### Building
Unity Editor: File → Build Settings → Select target platform → Build

### Testing Multiplayer Locally
1. Build a standalone executable
2. Run the build (acts as Client)
3. Play in Editor (acts as Host)
4. Or use ParrelSync to clone the project and run 2 Editor instances

### Debugging Network Issues
- Check Console for `[Server]` / `[Client]` logs from `EnemyController.cs`, `OnlineNetworkUI.cs`
- Unity Netcode has a built-in Network Profiler: Window → Multiplayer → Netcode Profiler
- Enable "Show Network Stats" toggle in Settings for in-game FPS/Ping overlay

## Coding Conventions

### Namespace Usage
Gameplay core uses `Nsc.Robots`, `Nsc.BoneLimb`, `Nsc.Combat`, `Nsc.Match`, `Nsc.Ranger`, `Nsc.GameCore`; Enemy AI uses `NscGame.Enemy`, items `NscUnity.Items`, PVP UI `NscGame.Pvp`. Scripts in `UI/` and most of `GameCore/` Audio, Input, Network are global (except `PvpTeamSelectUI` in `NscGame.Pvp`).

### Network Script Pattern
```csharp
public class MyScript : NetworkBehaviour
{
    private NetworkVariable<T> netVar = new NetworkVariable<T>(
        defaultValue, 
        NetworkVariableReadPermission.Everyone, 
        NetworkVariableWritePermission.Server
    );

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        netVar.OnValueChanged += OnVarChanged;
        
        if (IsServer)
        {
            // Server-only setup
        }
    }

    public override void OnNetworkDespawn()
    {
        netVar.OnValueChanged -= OnVarChanged;
        base.OnNetworkDespawn();
    }

    private void OnVarChanged(T oldVal, T newVal)
    {
        // Runs on all Clients when Server writes to netVar
    }
}
```

### DOTween UI Pattern
```csharp
// In class scope
private Dictionary<GameObject, Tween> runningUiTweens = new Dictionary<GameObject, Tween>();

// Before animating
private void KillUiTween(GameObject target)
{
    if (runningUiTweens.TryGetValue(target, out Tween tween) && tween != null && tween.IsActive())
        tween.Kill(false);
    runningUiTweens.Remove(target);
}

// In OnDestroy
private void OnDestroy()
{
    foreach (Tween tween in runningUiTweens.Values)
        if (tween != null && tween.IsActive()) tween.Kill(false);
    runningUiTweens.Clear();
}
```

### Event Listener Cleanup
Always unbind in `OnDestroy()`:
```csharp
private void Start()
{
    button.onClick.AddListener(OnButtonClicked);
}

private void OnDestroy()
{
    if (button != null) button.onClick.RemoveListener(OnButtonClicked);
}
```

## Scene Structure

Game scenes are in `Assets/_Game/Scenes/` (build list: `ProjectSettings/EditorBuildSettings.asset`):
- **Menu** - main menu with `OnlineNetworkUI` · **Lobby** - hangar, pick limb and mission
- **RobotArena** (boss) and **RobotArenaPVP** - gameplay scenes
- `Scenes/Test/` - RangerTest, ShopPreview (not in the build)
- Scene names are used in code: `GameScenes.Menu`, `LobbyDirector`, `LoadingScreen`

## Assets Organization

- `Assets/_Game/` - Everything the game uses, by feature (see Code Structure) + `Scenes/`
- `Assets/ตำนานบ้านดอย/` - Retired robot, test scenes and unused scripts (see Code Structure)
- `Assets/AssetPacks/` - Asset Store packs, rarely edited: `Map/` (environment, sky, toon shaders), `VFX/` (Cartoon FX, PixPlays, smoke), `Hierarchy Designer/` (editor tool)
- `Assets/Plugins/Demigiant/` - DOTween library; `Assets/TextMesh Pro/` - TMP
- `Assets/Settings/` - URP assets, default volume profile, input actions, build profiles; `Assets/Resources/` - DOTween settings; `Assets/DefaultNetworkPrefabs.asset` stays at the root (Netcode default path)

## Common Pitfalls

1. **NetworkVariable changes not syncing:** Ensure you're writing on Server (`if (!IsServer) return`)
2. **UI not animating:** Check DOTween is imported and `.SetUpdate(true)` is used
3. **Memory leaks:** Always kill tweens and unbind events in `OnDestroy()`
4. **Animation not playing:** Check Animator parameter names match string constants in code (e.g., `"Speed"`, `"IsRolling"`)
5. **Player count stuck:** Use `NetworkVariable<int>` with callbacks, not local state
6. **Settings not saving:** Ensure `PlayerPrefs.Save()` is called after `PlayerPrefs.Set*()`
7. **Damage not applying:** go through `DamageRouter.TryApply` — it rejects hits on clients, before `MatchSession` is Playing, and between same-team robots. Use Tools ▸ NSC ▸ PVP ▸ Diagnose while playing

## MCP Integration

`.mcp.json` is **committed and shared by the whole team**, so it must never contain
machine-specific values (absolute paths, ports, tokens):

- **filesystem** - Project files. Path uses `${CLAUDE_PROJECT_DIR:-.}` so it resolves on any machine
- **github** - Repository integration. Each dev sets their own `GITHUB_TOKEN` env var
- **memory** - Context persistence across sessions

`.claude/settings.json` allowlists these servers for the project.

### Unity MCP is NOT in `.mcp.json` — do not add it

MCP For Unity registers itself **per-machine at `local` scope** via the Claude CLI, never in the
shared file. Before every (re)configure its configurator runs
`claude mcp remove --scope local|user|project UnityMCP`
(`McpClientConfiguratorBase.cs` → `RemoveFromAllScopes`), so any `unityMCP` entry hand-added to
`.mcp.json` gets **silently deleted** the next time anyone opens the MCP For Unity window. That
deletion then rides along in the next commit and breaks everyone else's connection.

Each dev registers it once on their own machine:

```bash
claude mcp add --scope local --transport http UnityMCP http://127.0.0.1:8080/mcp
```

Or in Unity: **Window > MCP For Unity > Local Setup Window** → Configure. Note the button toggles —
when it reads "Unregister" it will remove the config, not add it.

Ports live outside the repo and differ per machine: the HTTP endpoint defaults to `127.0.0.1:8080`
(`HttpEndpointUtility.cs`), and the Unity bridge port defaults to `6400` but auto-increments if that
port is taken (`PortManager.cs`). Never commit either value.

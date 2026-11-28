using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Nsc.Match;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Events;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// <summary>
/// OnlineNetworkUI.cs — หน้าจอเมนูหลัก (แผงเชื่อมต่อ ห้องรอ เลือกแมพ แผงต่อกลับ)
/// การล็อกอิน สร้าง/เข้า/ออกห้อง และการต่อกลับอยู่ที่ SessionService (อยู่ตลอดอายุแอป)
/// ตัวนี้แค่แสดงผลและส่งคำขอ — จำนวนผู้เล่นในห้องยัง sync ผ่าน NetworkVariable ของตัวนี้
///
/// Flow:
///   1. connectPanel — Host clicks "Create Room" or Client enters code and clicks "Join"
///   2. waitingPanel — Everyone waits in Lobby, player count updates real-time
///   3. Host clicks "Start" → LoadScene for all Clients simultaneously
/// </summary>
public class OnlineNetworkUI : NetworkBehaviour
{
    [Header("--- Connect Panel (Step 1) ---")]
    [SerializeField] private GameObject connectPanel;
    [SerializeField] private GameObject mainMenuGroup;
    [SerializeField] private GameObject modeSelectGroup;
    [SerializeField] private GameObject onlineSelectGroup;
    [SerializeField] private GameObject joinCodeGroup;
    [SerializeField] private Button playButton;
    [SerializeField] private Button onlineButton;
    [SerializeField] private Button offlineButton;
    [SerializeField] private Button exitButton;
    [SerializeField] private Button settingsButton;    // Opens Settings panel
    [SerializeField] private Button backButton;
    [SerializeField] private Button hostButton;        // Reused as Online -> Host
    [SerializeField] private Button joinButton;        // Reused as Online -> Join (open code input)
    [SerializeField] private Button joinConfirmButton; // Confirms Join by code
    [SerializeField] private TMP_InputField codeInputField;
    [SerializeField] private TextMeshProUGUI statusLabel;

    [Header("--- Waiting Panel (Step 2: Lobby) ---")]
    [SerializeField] private GameObject waitingPanel;
    [SerializeField] private TextMeshProUGUI codeDisplay;
    [SerializeField] private TextMeshProUGUI playerCountLabel;  // "Players: 2/4"
    [SerializeField] private Button startButton;                // Host only
    [SerializeField] private TextMeshProUGUI waitingLabel;      // "Waiting for Host..." (Visible to Client)
    [SerializeField] private Button copyCodeButton;
    [SerializeField] private Button leaveRoomButton;

    [Header("--- Map Selection (Host after Start) ---")]
    [SerializeField] private GameObject mapSelectPanel;
    [SerializeField] private Button bossMapButton;
    [SerializeField] private Button parkourMapButton;
    [SerializeField] private Button cancelMapSelectButton;
    [SerializeField] private string bossSceneName = "91626425186";
    [SerializeField] private string parkourSceneName = "MAP";
    [Tooltip("ปุ่มแมพ Arena (หุ่น IK สู้ไคจู) — ว่าง = ไม่มีตัวเลือกนี้")]
    [SerializeField] private Button arenaMapButton;
    [SerializeField] private string arenaSceneName = "RobotArena";
    [Tooltip("เปิด = เมนูมีแค่โหมด Arena (ปุ่มชื่อ PVP): กด Host สร้างห้อง 4 คนเลยไม่ถามขนาดห้อง, หน้าเลือกแมพซ่อน BOSS/PARKOUR")]
    [SerializeField] private bool arenaOnly = false;

    [Header("--- Room Size Select (หลังกด Host) ---")]
    [Tooltip("แผงเลือกขนาดห้อง — เปิดขึ้นตอนกด Host ก่อนสร้างห้องจริง\n" +
             "ปล่อยว่าง = ข้ามขั้นนี้ สร้างห้องขนาดปกติเลย (พฤติกรรมเดิม)")]
    [SerializeField] private GameObject roomSizePanel;

    [Tooltip("ปุ่ม \"4 คน\" — ห้องโหมดปกติ (Boss/Parkour)")]
    [SerializeField] private Button room4Button;

    [Tooltip("ปุ่ม \"8 คน\" — ห้อง PVP กด Start แล้วเข้าฉาก PVP ตรงๆ ไม่ต้องเลือกแมพ")]
    [SerializeField] private Button room8Button;

    [SerializeField] private Button cancelRoomSizeButton;

    [Header("--- PVP Mode ---")]
    [Tooltip("ชื่อฉาก PVP (ต้องเปิดใน Build Settings)")]
    [SerializeField] private string pvpSceneName = "PVP";

    [Tooltip("ความจุห้อง PVP — 2 ทีม × 4 ชิ้นส่วน = 8")]
    [Min(2)] [SerializeField] private int maxPlayersPvp = 8;

    [Header("--- Reconnect ---")]
    [Tooltip("แผงที่ขึ้นตอนหลุดแล้วกำลังพยายามต่อกลับ — ปล่อยว่างได้ ระบบยังต่อกลับให้อยู่ แค่ไม่มี UI บอก")]
    [SerializeField] private GameObject reconnectPanel;
    [SerializeField] private TextMeshProUGUI reconnectStatusLabel;
    [SerializeField] private Button cancelReconnectButton;

    [Header("--- References ---")]
    [SerializeField] private Camera lobbyCam;

    [Header("--- Settings ---")]
    [Tooltip("ความจุห้องโหมดปกติ (Boss/Parkour) — โหมด PVP ใช้ maxPlayersPvp แทน")]
    [SerializeField] private int maxPlayers = 4;
    [Tooltip("Set to 1 for solo testing. Increase this only when testing multiplayer requirements.")]
    [Min(1)] [SerializeField] private int minimumPlayersToStart = 1;

    [Header("--- UI Animation ---")]
    [SerializeField] private float uiFadeDuration = 0.22f;
    [SerializeField] private float uiScaleFrom = 0.96f;
    [SerializeField] private Ease uiEase = Ease.OutCubic;

    [Header("--- Button Hover ---")]
    [SerializeField] private Color buttonHoverColor = new Color(0.2f, 0.85f, 0.3f, 1f);
    [SerializeField] private Color buttonPressedColor = new Color(0.1f, 0.65f, 0.2f, 1f);
    [SerializeField] private float buttonHoverFadeDuration = 0.12f;

    [Header("--- Menu Feel ---")]
    [SerializeField] private Transform menuLookTarget;
    [SerializeField] private bool menuFeelEnabled = true;
    [SerializeField] private float menuTiltMaxYaw = 7f;
    [SerializeField] private float menuTiltMaxPitch = 3f;
    [SerializeField] private float menuTiltMaxRoll = 1.5f;
    [SerializeField] private float menuTiltFollowSpeed = 7f;
    [SerializeField] private float menuIdleScaleAmount = 0.012f;
    [SerializeField] private float menuIdleSpeed = 1.6f;
    [SerializeField] private float buttonClickScale = 1.06f;
    [SerializeField] private float buttonClickDuration = 0.12f;

    // NetworkVariable: Server writes, everyone reads — Fixes count not updating on Client side
    private NetworkVariable<int> playerCount = new NetworkVariable<int>(
        0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    // ความจุ + โหมดของห้องต้อง sync ให้ Client ด้วย ไม่งั้น Client จะโชว์ "Players: 2/4"
    // ในห้อง PVP ที่จริงๆ จุ 8 (Client อ่านค่าจากฟิลด์ของตัวเองซึ่งเป็นค่าโหมดปกติ)
    private NetworkVariable<int> roomCapacity = new NetworkVariable<int>(
        0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private NetworkVariable<bool> roomIsPvp = new NetworkVariable<bool>(
        false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    // จำไว้ตอนกดสร้างห้อง แล้วค่อยเขียนลง NetworkVariable ตอน spawn
    // (เขียนก่อน spawn ไม่ได้ — Netcode จะ throw)
    private int pendingRoomCapacity;
    private bool pendingRoomIsPvp;

    /// <summary>ความจุห้องที่ใช้โชว์ UI — ก่อน spawn ยังไม่มีค่า ให้ fallback เป็นค่าโหมดปกติ</summary>
    private int RoomCapacity => roomCapacity.Value > 0 ? roomCapacity.Value : maxPlayers;

    private bool servicesReady;
    // true ระหว่าง Host()/Join() กำลังทำงาน — กันกดซ้ำแล้วสอง attempt ทับกัน
    private bool isConnecting;
    private string currentRoomCode = string.Empty;
    private readonly Dictionary<GameObject, Tween> runningUiTweens = new Dictionary<GameObject, Tween>();
    private readonly Dictionary<Transform, Vector3> originalUiScales = new Dictionary<Transform, Vector3>();
    private readonly Dictionary<Transform, Tween> buttonClickTweens = new Dictionary<Transform, Tween>();
    private readonly Dictionary<Button, UnityAction> buttonClickFeedbackListeners = new Dictionary<Button, UnityAction>();
    private Quaternion menuTargetBaseRotation;
    private Vector3 menuTargetBaseScale;
    private bool menuTargetPoseCaptured;

    private enum ConnectState
    {
        MainMenu,
        ModeSelect,
        OnlineSelect,
        JoinCodeInput
    }

    private ConnectState currentConnectState = ConnectState.MainMenu;

    // ================================================================
    //  UNITY LIFECYCLE
    // ================================================================

    async void Start()
    {
        // ✅ ตรวจสอบว่า SettingsManager ยังอยู่ไหม ถ้าหายให้สร้างใหม่
        EnsureSettingsManagerExists();

        // Keep lobbyCam always on top — depth 100 beats any Player camera (default depth = -1)
        if (lobbyCam != null) lobbyCam.depth = 100;

        SetVisibleInstant(waitingPanel, false);
        SetVisibleInstant(mapSelectPanel, false);
        SetVisibleInstant(roomSizePanel, false);
        SetVisibleInstant(reconnectPanel, false);
        SetVisibleInstant(connectPanel, true);
        CaptureMenuFeelBasePose();

        BindConnectPanelButtons();
        BindWaitingPanelButtons();
        ApplyButtonHoverColors();

        Service.ReconnectStateChanged -= OnReconnectStateChanged;
        Service.ReconnectStateChanged += OnReconnectStateChanged;
        Service.ConnectionLost -= OnConnectionLost;
        Service.ConnectionLost += OnConnectionLost;
        SetConnectState(ConnectState.MainMenu);
        SetStatus("Connecting...");
        SetButtons(false);

        try
        {
            await Service.EnsureSignedInAsync();
            servicesReady = true;
            SetStatus("Ready - Press Play");
            SetButtons(true);
        }
        catch (Exception e)
        {
            SetStatus("Failed to connect to Services: " + e.Message);
            Debug.LogError(e);
        }
    }

    private void Update()
    {
        UpdateMenuFeel();
    }

    /// <summary>service ถูกสร้างตอนเกมเริ่ม (RuntimeInitializeOnLoadMethod) จึงมีอยู่เสมอเมื่อเมนูโหลด</summary>
    private static SessionService Service => SessionService.Instance;

    public override void OnDestroy()
    {
        if (Service != null)
        {
            Service.ReconnectStateChanged -= OnReconnectStateChanged;
            Service.ConnectionLost -= OnConnectionLost;
        }

        UnbindConnectPanelButtons();
        UnbindWaitingPanelButtons();
        ClearButtonClickFeedback();
        KillAllButtonClickTweens();
        KillAllUiTweens();
        originalUiScales.Clear();

        base.OnDestroy();
    }

    // ================================================================
    //  NETWORK SPAWN — subscribe events + NetworkVariable
    // ================================================================

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        // All Clients listen to NetworkVariable to update UI
        playerCount.OnValueChanged += OnPlayerCountChanged;
        roomCapacity.OnValueChanged += OnRoomCapacityChanged;

        if (IsServer)
        {
            // Server subscribes to callbacks to count players
            NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;

            // Initial count (Host is counted as 1)
            playerCount.Value = NetworkManager.Singleton.ConnectedClientsIds.Count;

            ApplyPendingRoomInfo();
        }

        // Update UI immediately with current value
        UpdatePlayerCountUI(playerCount.Value);
        RefreshStartButtonState();

        // Setup UI based on Role (Host/Client)
        SetupWaitingPanelRoles();
    }

    public override void OnNetworkDespawn()
    {
        playerCount.OnValueChanged -= OnPlayerCountChanged;
        roomCapacity.OnValueChanged -= OnRoomCapacityChanged;

        if (IsServer && NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
        }

        base.OnNetworkDespawn();
    }

    // ================================================================
    //  SERVER CALLBACKS — Update NetworkVariable<int>
    // ================================================================

    private void OnClientConnected(ulong clientId)
    {
        if (!IsServer) return;
        playerCount.Value = NetworkManager.Singleton.ConnectedClientsIds.Count;
        RefreshStartButtonState();
        Debug.Log($"[Server] Client {clientId} joined. Players: {playerCount.Value}/{maxPlayers}");
    }

    private void OnClientDisconnected(ulong clientId)
    {
        if (!IsServer) return;

        // Count directly, excluding the disconnecting client — whether NGO has removed it
        // from ConnectedClientsIds at callback time varies by version, so never assume -1.
        int count = 0;
        foreach (ulong id in NetworkManager.Singleton.ConnectedClientsIds)
        {
            if (id != clientId) count++;
        }
        playerCount.Value = count;
        RefreshStartButtonState();
        Debug.Log($"[Server] Client {clientId} disconnected. Players: {playerCount.Value}/{maxPlayers}");
    }

    // ================================================================
    //  NetworkVariable CALLBACK — Runs on all Clients when value changes
    // ================================================================

    private void OnPlayerCountChanged(int oldValue, int newValue)
    {
        UpdatePlayerCountUI(newValue);
        RefreshStartButtonState();
    }

    // ความจุมาถึง Client ทีหลัง playerCount ได้ — ต้องวาดป้ายใหม่ตอนมันมา
    // ไม่งั้น Client ค้างที่ "Players: 2/4" ทั้งที่ห้อง PVP จุ 8
    private void OnRoomCapacityChanged(int oldValue, int newValue)
    {
        UpdatePlayerCountUI(playerCount.Value);
    }

    private void UpdatePlayerCountUI(int count)
    {
        if (playerCountLabel != null)
            playerCountLabel.text = $"Players: {count}/{RoomCapacity}";
    }

    /// <summary>[SERVER] เขียนโหมด/ความจุห้องลง NetworkVariable — เรียกได้หลัง spawn เท่านั้น</summary>
    private void ApplyPendingRoomInfo()
    {
        if (!IsServer || !IsSpawned || pendingRoomCapacity <= 0) return;

        roomCapacity.Value = pendingRoomCapacity;
        roomIsPvp.Value = pendingRoomIsPvp;
    }

    // ================================================================
    //  Create Room (HOST)
    // ================================================================

    /// <summary>
    /// กด Host → เปิดแผงเลือกขนาดห้องก่อน ยังไม่สร้างห้องจริง
    /// (ความจุถูกล็อกตอน CreateSessionAsync เปลี่ยนทีหลังไม่ได้ จึงต้องถามก่อน)
    /// </summary>
    private void OnHostClicked()
    {
        if (isConnecting) return;

        // ยังไม่ได้ต่อแผงใน Inspector / มีแค่โหมด Arena → สร้างห้องขนาดปกติเลย
        if (arenaOnly || roomSizePanel == null || (room4Button == null && room8Button == null))
        {
            _ = Host(false);
            return;
        }

        if (room4Button != null) room4Button.interactable = true;
        if (room8Button != null) room8Button.interactable = true;
        if (cancelRoomSizeButton != null) cancelRoomSizeButton.interactable = true;

        SetVisibleAnimated(roomSizePanel, true);
        SetStatus("Select room size: 4 players (Co-op) or 8 players (PVP)");
    }

    private void OnRoomSizeChosen(bool pvp)
    {
        if (isConnecting) return;

        SetVisibleAnimated(roomSizePanel, false);
        _ = Host(pvp);
    }

    private void OnCancelRoomSizeClicked()
    {
        if (isConnecting) return;

        SetVisibleAnimated(roomSizePanel, false);
        SetStatus("Room creation cancelled.");
    }

    /// <param name="pvp">true = ห้อง PVP (จุ 8 คน, กด Start แล้วเข้าฉาก PVP ตรงๆ)</param>
    async Task Host(bool pvp)
    {
        if (isConnecting) return;

        isConnecting = true;
        SetButtons(false);
        SetStatus(pvp ? "Creating PVP room..." : "Creating room...");

        // ความจุถูกล็อกตอน CreateSessionAsync เปลี่ยนทีหลังไม่ได้
        // จึงต้องรู้โหมดตั้งแต่ตอนนี้ — เป็นเหตุผลที่แยกปุ่มสร้างห้อง PVP ออกมา
        int capacity = pvp ? Mathf.Max(2, maxPlayersPvp) : Mathf.Max(1, maxPlayers);
        pendingRoomCapacity = capacity;
        pendingRoomIsPvp = pvp;

        try
        {
            string code = await Service.HostAsync(capacity);
            currentRoomCode = code;

            ApplyPendingRoomInfo(); // เผื่อ spawn เสร็จไปแล้วระหว่างรอ await

            // มีฉาก Lobby → เข้าล็อบบี้เลย (Client ที่ join ทีหลังถูก Netcode sync เข้าฉากเดียวกันเอง)
            if (Application.CanStreamedLevelBeLoaded(Nsc.Lobby.LobbyDirector.SceneName))
            {
                Nsc.Lobby.LobbyDirector.IsPvpRoom = pvp;
                if (lobbyCam != null) lobbyCam.gameObject.SetActive(false);
                NetworkManager.Singleton.SceneManager.LoadScene(Nsc.Lobby.LobbyDirector.SceneName, LoadSceneMode.Single);
                return;
            }

            ShowWaitingPanel(code);
            SetStatus($"{(pvp ? "PVP room" : "Room")} created successfully! Code: " + code);
        }
        catch (Exception e)
        {
            currentRoomCode = string.Empty;
            SetStatus("Failed to create room: " + e.Message);
            SetButtons(true);
            Debug.LogError(e);
        }
        finally
        {
            isConnecting = false;
        }
    }

    // ================================================================
    //  Join Room (CLIENT)
    // ================================================================

    async Task Join()
    {
        string code = codeInputField != null ? codeInputField.text.Trim().ToUpperInvariant() : "";

        if (string.IsNullOrEmpty(code))
        {
            SetStatus("Please enter a Code");
            return;
        }

        if (isConnecting) return;

        isConnecting = true;
        SetButtons(false);
        SetStatus("Joining...");

        try
        {
            await Service.JoinAsync(code);
            currentRoomCode = code;

            ShowWaitingPanel(code);
            SetStatus("Joined successfully! Waiting for Host to start...");
        }
        catch (Exception e)
        {
            currentRoomCode = string.Empty;
            SetStatus("Failed to join: " + e.Message);
            SetButtons(true);
            Debug.LogError(e);
        }
        finally
        {
            isConnecting = false;
        }
    }

    // ================================================================
    //  WAITING PANEL
    // ================================================================

    private void ShowWaitingPanel(string roomCode)
    {
        ShowConnectPanelAsBackdrop();
        HideConnectFlowControlsForWaiting();
        SetVisibleAnimated(waitingPanel, true);
        currentRoomCode = roomCode;

        if (codeDisplay != null)
        {
            codeDisplay.text = "Room Code: " + roomCode;
            codeDisplay.gameObject.SetActive(true);
        }

        if (copyCodeButton != null) copyCodeButton.interactable = true;
        if (leaveRoomButton != null) leaveRoomButton.interactable = true;
        if (backButton != null) backButton.gameObject.SetActive(false);

        RefreshStartButtonState();
    }

    /// <summary>
    /// Set up UI based on Role after Network Spawn
    /// Host sees Start button / Client sees "Waiting for Host..."
    /// </summary>
    private void SetupWaitingPanelRoles()
    {
        SetVisibleInstant(mapSelectPanel, false);

        if (startButton != null)
        {
            startButton.gameObject.SetActive(IsServer); // Client will not see this button

            if (IsServer)
            {
                startButton.onClick.RemoveAllListeners();
                startButton.onClick.AddListener(OnStartButtonClicked);
                ApplyButtonHoverColor(startButton);
            }
        }

        if (waitingLabel != null)
            waitingLabel.gameObject.SetActive(!IsServer); // Client sees / Host does not see

        if (copyCodeButton != null)
            copyCodeButton.gameObject.SetActive(true);

        if (leaveRoomButton != null)
            leaveRoomButton.gameObject.SetActive(true);

        RefreshStartButtonState();
    }

    // ================================================================
    //  Start Game — Host only
    // ================================================================

    private void OnStartButtonClicked()
    {
        if (!IsServer) return;
        if (!CanStartGame())
        {
            int connectedPlayers = NetworkManager.Singleton != null
                ? NetworkManager.Singleton.ConnectedClientsIds.Count
                : 0;
            SetStatus($"Cannot start yet. Need at least {minimumPlayersToStart} player(s). Current: {connectedPlayers}.");
            return;
        }

        // ห้อง PVP เลือกโหมดไปตั้งแต่ตอนสร้างห้องแล้ว → ไม่ต้องถามแมพซ้ำ เข้าเลย
        if (roomIsPvp.Value)
        {
            if (startButton != null) startButton.interactable = false;
            StartSelectedMap(pvpSceneName, "PVP");
            return;
        }

        if (mapSelectPanel == null || bossMapButton == null || parkourMapButton == null)
        {
            SetStatus("Map Select UI is not assigned. Please assign the panel and both map buttons.");
            return;
        }

        if (startButton != null) startButton.interactable = false;
        // Host/Join temporarily disables every menu button while connecting.
        // Re-enable the map choices explicitly when this panel is opened.
        bool onlyArena = arenaOnly && arenaMapButton != null;
        bossMapButton.gameObject.SetActive(!onlyArena);
        parkourMapButton.gameObject.SetActive(!onlyArena);
        bossMapButton.interactable = true;
        parkourMapButton.interactable = true;
        if (arenaMapButton != null) arenaMapButton.interactable = true;
        if (cancelMapSelectButton != null) cancelMapSelectButton.interactable = true;
        SetVisibleAnimated(mapSelectPanel, true);
        SetStatus(onlyArena ? "Select Mode: PVP"
                : arenaMapButton != null ? "Select Map: Boss, Parkour or PVP" : "Select Map: Boss or Parkour");
    }

    private void OnBossMapClicked()
    {
        StartSelectedMap(bossSceneName, "Boss");
    }

    private void OnParkourMapClicked()
    {
        StartSelectedMap(parkourSceneName, "Parkour");
    }

    private void OnArenaMapClicked()
    {
        StartSelectedMap(arenaSceneName, "PVP");
    }

    private void OnCancelMapSelectClicked()
    {
        if (!IsServer) return;
        SetVisibleAnimated(mapSelectPanel, false);
        RefreshStartButtonState();
        SetStatus("Map selection cancelled.");
    }

    private void StartSelectedMap(string sceneName, string mapDisplayName)
    {
        if (!IsServer || NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening) return;

        if (string.IsNullOrWhiteSpace(sceneName) || !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            SetStatus($"Cannot load {mapDisplayName}: Scene '{sceneName}' is not enabled in Build Settings.");
            RefreshStartButtonState();
            return;
        }

        SetVisibleAnimated(mapSelectPanel, false);
        if (bossMapButton != null) bossMapButton.interactable = false;
        if (parkourMapButton != null) parkourMapButton.interactable = false;
        if (arenaMapButton != null) arenaMapButton.interactable = false;
        if (cancelMapSelectButton != null) cancelMapSelectButton.interactable = false;

        if (lobbyCam != null) lobbyCam.gameObject.SetActive(false);

        // Load Scene for all Clients simultaneously via Netcode SceneManager
        NetworkManager.Singleton.SceneManager.LoadScene(sceneName, LoadSceneMode.Single);

        Debug.Log($"[Server] Loading {mapDisplayName} Scene: {sceneName}");
    }

    // ================================================================
    //  Helpers
    // ================================================================

    void SetStatus(string msg)
    {
        if (statusLabel != null) statusLabel.text = msg;
        Debug.Log("[Network] " + msg);
    }

    void SetButtons(bool on)
    {
        if (playButton != null) playButton.interactable = on;
        if (onlineButton != null) onlineButton.interactable = on;
        if (offlineButton != null) offlineButton.interactable = on;
        if (exitButton != null) exitButton.interactable = on;
        if (settingsButton != null) settingsButton.interactable = on;
        if (backButton != null) backButton.interactable = on;
        if (hostButton != null) hostButton.interactable = on;
        if (room4Button != null) room4Button.interactable = on;
        if (room8Button != null) room8Button.interactable = on;
        if (cancelRoomSizeButton != null) cancelRoomSizeButton.interactable = on;
        if (joinButton != null) joinButton.interactable = on;
        if (joinConfirmButton != null) joinConfirmButton.interactable = on;
        if (codeInputField != null) codeInputField.interactable = on;
        if (copyCodeButton != null) copyCodeButton.interactable = on;
        if (leaveRoomButton != null) leaveRoomButton.interactable = on;
        if (bossMapButton != null) bossMapButton.interactable = on;
        if (parkourMapButton != null) parkourMapButton.interactable = on;
        if (arenaMapButton != null) arenaMapButton.interactable = on;
        if (cancelMapSelectButton != null) cancelMapSelectButton.interactable = on;
    }

    private void ApplyButtonHoverColors()
    {
        ApplyButtonHoverColor(playButton);
        ApplyButtonHoverColor(onlineButton);
        ApplyButtonHoverColor(offlineButton);
        ApplyButtonHoverColor(exitButton);
        ApplyButtonHoverColor(settingsButton);
        ApplyButtonHoverColor(backButton);
        ApplyButtonHoverColor(hostButton);
        ApplyButtonHoverColor(room4Button);
        ApplyButtonHoverColor(room8Button);
        ApplyButtonHoverColor(cancelRoomSizeButton);
        ApplyButtonHoverColor(joinButton);
        ApplyButtonHoverColor(joinConfirmButton);
        ApplyButtonHoverColor(startButton);
        ApplyButtonHoverColor(copyCodeButton);
        ApplyButtonHoverColor(leaveRoomButton);
        ApplyButtonHoverColor(bossMapButton);
        ApplyButtonHoverColor(parkourMapButton);
        ApplyButtonHoverColor(arenaMapButton);
        ApplyButtonHoverColor(cancelMapSelectButton);
    }

    private void ApplyButtonHoverColor(Button button)
    {
        if (button == null) return;

        button.transition = Selectable.Transition.ColorTint;

        ColorBlock colors = button.colors;
        colors.highlightedColor = buttonHoverColor;
        colors.selectedColor = buttonHoverColor;
        colors.pressedColor = buttonPressedColor;
        colors.fadeDuration = Mathf.Max(0f, buttonHoverFadeDuration);
        button.colors = colors;

        RegisterButtonClickFeedback(button);
    }

    private void RegisterButtonClickFeedback(Button button)
    {
        if (button == null) return;

        if (buttonClickFeedbackListeners.TryGetValue(button, out UnityAction existingAction))
            button.onClick.RemoveListener(existingAction);

        UnityAction clickFeedback = () => PlayButtonClickFeedback(button);
        buttonClickFeedbackListeners[button] = clickFeedback;
        button.onClick.AddListener(clickFeedback);
    }

    private void ClearButtonClickFeedback()
    {
        foreach (KeyValuePair<Button, UnityAction> listener in buttonClickFeedbackListeners)
        {
            if (listener.Key != null && listener.Value != null)
                listener.Key.onClick.RemoveListener(listener.Value);
        }

        buttonClickFeedbackListeners.Clear();
    }

    private void PlayButtonClickFeedback(Button button)
    {
        if (button == null || button.transform == null || !button.gameObject.activeInHierarchy) return;

        float punchAmount = Mathf.Max(1f, buttonClickScale) - 1f;
        float duration = Mathf.Max(0f, buttonClickDuration);
        if (punchAmount <= 0f || duration <= 0f) return;

        Transform buttonTransform = button.transform;

        if (buttonClickTweens.TryGetValue(buttonTransform, out Tween runningTween) && runningTween != null && runningTween.IsActive())
            runningTween.Kill(false);

        Vector3 baseScale = GetOriginalScale(buttonTransform);
        buttonTransform.localScale = baseScale;

        Tween clickTween = buttonTransform
            .DOPunchScale(baseScale * punchAmount, duration, 1, 0.5f)
            .SetUpdate(true)
            .OnComplete(() =>
            {
                if (buttonTransform != null)
                    buttonTransform.localScale = baseScale;

                buttonClickTweens.Remove(buttonTransform);
            });

        buttonClickTweens[buttonTransform] = clickTween;
    }

    private void KillAllButtonClickTweens()
    {
        foreach (KeyValuePair<Transform, Tween> clickTween in buttonClickTweens)
        {
            if (clickTween.Value != null && clickTween.Value.IsActive())
                clickTween.Value.Kill(false);

            if (clickTween.Key != null)
                clickTween.Key.localScale = GetOriginalScale(clickTween.Key);
        }

        buttonClickTweens.Clear();
    }

    private void CaptureMenuFeelBasePose()
    {
        if (menuLookTarget == null || menuTargetPoseCaptured) return;

        menuTargetBaseRotation = menuLookTarget.localRotation;
        menuTargetBaseScale = menuLookTarget.localScale;
        menuTargetPoseCaptured = true;
    }

    private void UpdateMenuFeel()
    {
        if (menuLookTarget == null) return;

        CaptureMenuFeelBasePose();
        if (!menuTargetPoseCaptured) return;

        float followSpeed = Mathf.Max(0.01f, menuTiltFollowSpeed);
        float followT = 1f - Mathf.Exp(-followSpeed * Time.unscaledDeltaTime);
        Quaternion targetRotation = menuTargetBaseRotation;
        Vector3 targetScale = menuTargetBaseScale;

        if (ShouldReactToMenuMouse())
        {
            Vector3 mousePosition = Input.mousePosition;
            float screenWidth = Mathf.Max(1f, Screen.width);
            float screenHeight = Mathf.Max(1f, Screen.height);
            float normalizedX = Mathf.Clamp(((mousePosition.x / screenWidth) - 0.5f) * 2f, -1f, 1f);
            float normalizedY = Mathf.Clamp(((mousePosition.y / screenHeight) - 0.5f) * 2f, -1f, 1f);

            Quaternion mouseTilt = Quaternion.Euler(
                -normalizedY * menuTiltMaxPitch,
                normalizedX * menuTiltMaxYaw,
                -normalizedX * menuTiltMaxRoll);

            float idleScale = 1f + Mathf.Sin(Time.unscaledTime * menuIdleSpeed) * menuIdleScaleAmount;
            targetRotation = menuTargetBaseRotation * mouseTilt;
            targetScale = menuTargetBaseScale * idleScale;
        }

        menuLookTarget.localRotation = Quaternion.Slerp(menuLookTarget.localRotation, targetRotation, followT);
        menuLookTarget.localScale = Vector3.Lerp(menuLookTarget.localScale, targetScale, followT);
    }

    private bool ShouldReactToMenuMouse()
    {
        if (!menuFeelEnabled || connectPanel == null || !connectPanel.activeInHierarchy)
            return false;

        return waitingPanel == null || !waitingPanel.activeInHierarchy;
    }

    private void ShowConnectPanelAsBackdrop()
    {
        if (connectPanel == null) return;

        KillUiTween(connectPanel);

        CanvasGroup canvasGroup = GetOrAddCanvasGroup(connectPanel);
        Transform targetTransform = connectPanel.transform;
        Vector3 baseScale = GetOriginalScale(targetTransform);

        connectPanel.SetActive(true);
        canvasGroup.alpha = 1f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
        targetTransform.localScale = baseScale;
    }

    private void HideConnectFlowControlsForWaiting()
    {
        SetVisibleAnimated(mainMenuGroup, false);
        SetVisibleAnimated(modeSelectGroup, false);
        SetVisibleAnimated(onlineSelectGroup, false);
        SetVisibleAnimated(joinCodeGroup, false);

        if (joinConfirmButton != null)
            joinConfirmButton.gameObject.SetActive(false);

        if (codeInputField != null)
            codeInputField.gameObject.SetActive(false);

        if (hostButton != null)
            hostButton.gameObject.SetActive(false);

        SetVisibleInstant(roomSizePanel, false);

        if (joinButton != null)
            joinButton.gameObject.SetActive(false);

        if (backButton != null)
            backButton.gameObject.SetActive(false);
    }

    private void SetVisibleInstant(GameObject target, bool visible)
    {
        if (target == null) return;

        KillUiTween(target);

        CanvasGroup canvasGroup = GetOrAddCanvasGroup(target);
        Transform targetTransform = target.transform;
        Vector3 baseScale = GetOriginalScale(targetTransform);

        target.SetActive(visible);
        canvasGroup.alpha = visible ? 1f : 0f;
        canvasGroup.interactable = visible;
        canvasGroup.blocksRaycasts = visible;
        targetTransform.localScale = baseScale;
    }

    private void SetVisibleAnimated(GameObject target, bool visible)
    {
        if (target == null) return;

        KillUiTween(target);

        if (!isActiveAndEnabled || uiFadeDuration <= 0f || (!visible && !target.activeSelf))
        {
            SetVisibleInstant(target, visible);
            return;
        }

        CanvasGroup canvasGroup = GetOrAddCanvasGroup(target);
        Transform targetTransform = target.transform;
        Vector3 baseScale = GetOriginalScale(targetTransform);
        float scaleFrom = Mathf.Max(0.01f, uiScaleFrom);
        Vector3 hiddenScale = baseScale * scaleFrom;

        if (visible && !target.activeSelf)
        {
            target.SetActive(true);
            canvasGroup.alpha = 0f;
            targetTransform.localScale = hiddenScale;
        }

        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        float endAlpha = visible ? 1f : 0f;
        Vector3 endScale = visible ? baseScale : hiddenScale;
        float duration = Mathf.Max(0.01f, uiFadeDuration);

        Sequence sequence = DOTween.Sequence().SetUpdate(true);
        sequence.Join(canvasGroup.DOFade(endAlpha, duration).SetEase(uiEase));
        sequence.Join(targetTransform.DOScale(endScale, duration).SetEase(uiEase));
        sequence.OnComplete(() =>
        {
            if (target == null)
            {
                runningUiTweens.Remove(target);
                return;
            }

            canvasGroup.alpha = endAlpha;
            targetTransform.localScale = baseScale;
            canvasGroup.interactable = visible;
            canvasGroup.blocksRaycasts = visible;

            if (!visible)
                target.SetActive(false);

            runningUiTweens.Remove(target);
        });

        runningUiTweens[target] = sequence;
    }

    private CanvasGroup GetOrAddCanvasGroup(GameObject target)
    {
        if (!target.TryGetComponent(out CanvasGroup canvasGroup))
            canvasGroup = target.AddComponent<CanvasGroup>();

        return canvasGroup;
    }

    private Vector3 GetOriginalScale(Transform targetTransform)
    {
        if (!originalUiScales.TryGetValue(targetTransform, out Vector3 baseScale))
        {
            baseScale = targetTransform.localScale;
            originalUiScales[targetTransform] = baseScale;
        }

        return baseScale;
    }

    private void KillUiTween(GameObject target)
    {
        if (runningUiTweens.TryGetValue(target, out Tween runningTween) && runningTween != null && runningTween.IsActive())
            runningTween.Kill(false);

        runningUiTweens.Remove(target);
    }

    private void KillAllUiTweens()
    {
        foreach (Tween runningTween in runningUiTweens.Values)
        {
            if (runningTween != null && runningTween.IsActive())
                runningTween.Kill(false);
        }

        runningUiTweens.Clear();
    }

    private void BindConnectPanelButtons()
    {
        if (playButton != null)
        {
            playButton.onClick.RemoveListener(OnPlayClicked);
            playButton.onClick.AddListener(OnPlayClicked);
        }

        if (onlineButton != null)
        {
            onlineButton.onClick.RemoveListener(OnOnlineModeClicked);
            onlineButton.onClick.AddListener(OnOnlineModeClicked);
        }

        if (offlineButton != null)
        {
            offlineButton.onClick.RemoveListener(OnOfflineModeClicked);
            offlineButton.onClick.AddListener(OnOfflineModeClicked);
        }

        if (exitButton != null)
        {
            exitButton.onClick.RemoveListener(OnExitOrBackClicked);
            exitButton.onClick.AddListener(OnExitOrBackClicked);
        }

        if (settingsButton != null)
        {
            settingsButton.onClick.RemoveListener(OnSettingsClicked);
            settingsButton.onClick.AddListener(OnSettingsClicked);
        }

        if (backButton != null)
        {
            backButton.onClick.RemoveListener(OnExitOrBackClicked);
            backButton.onClick.AddListener(OnExitOrBackClicked);
        }

        if (hostButton != null)
        {
            hostButton.onClick.RemoveAllListeners();
            hostButton.onClick.AddListener(OnHostClicked);
        }

        if (room4Button != null)
        {
            room4Button.onClick.RemoveAllListeners();
            room4Button.onClick.AddListener(() => OnRoomSizeChosen(false));
        }

        if (room8Button != null)
        {
            room8Button.onClick.RemoveAllListeners();
            room8Button.onClick.AddListener(() => OnRoomSizeChosen(true));
        }

        if (cancelRoomSizeButton != null)
        {
            cancelRoomSizeButton.onClick.RemoveAllListeners();
            cancelRoomSizeButton.onClick.AddListener(OnCancelRoomSizeClicked);
        }

        if (joinButton != null)
        {
            joinButton.onClick.RemoveAllListeners();
            joinButton.onClick.AddListener(OnJoinFlowClicked);
        }

        if (joinConfirmButton != null)
        {
            joinConfirmButton.onClick.RemoveAllListeners();
            joinConfirmButton.onClick.AddListener(() => _ = Join());
        }
    }

    private void BindWaitingPanelButtons()
    {
        if (copyCodeButton != null)
        {
            copyCodeButton.onClick.RemoveListener(OnCopyCodeClicked);
            copyCodeButton.onClick.AddListener(OnCopyCodeClicked);
        }

        if (leaveRoomButton != null)
        {
            leaveRoomButton.onClick.RemoveListener(OnLeaveRoomClicked);
            leaveRoomButton.onClick.AddListener(OnLeaveRoomClicked);
        }

        if (bossMapButton != null)
        {
            bossMapButton.onClick.RemoveListener(OnBossMapClicked);
            bossMapButton.onClick.AddListener(OnBossMapClicked);
        }

        if (parkourMapButton != null)
        {
            parkourMapButton.onClick.RemoveListener(OnParkourMapClicked);
            parkourMapButton.onClick.AddListener(OnParkourMapClicked);
        }

        if (arenaMapButton != null)
        {
            arenaMapButton.onClick.RemoveListener(OnArenaMapClicked);
            arenaMapButton.onClick.AddListener(OnArenaMapClicked);
        }

        if (cancelMapSelectButton != null)
        {
            cancelMapSelectButton.onClick.RemoveListener(OnCancelMapSelectClicked);
            cancelMapSelectButton.onClick.AddListener(OnCancelMapSelectClicked);
        }

        if (cancelReconnectButton != null)
        {
            cancelReconnectButton.onClick.RemoveListener(OnCancelReconnectClicked);
            cancelReconnectButton.onClick.AddListener(OnCancelReconnectClicked);
        }
    }

    private void UnbindConnectPanelButtons()
    {
        if (playButton != null) playButton.onClick.RemoveListener(OnPlayClicked);
        if (onlineButton != null) onlineButton.onClick.RemoveListener(OnOnlineModeClicked);
        if (offlineButton != null) offlineButton.onClick.RemoveListener(OnOfflineModeClicked);
        if (exitButton != null) exitButton.onClick.RemoveListener(OnExitOrBackClicked);
        if (settingsButton != null) settingsButton.onClick.RemoveListener(OnSettingsClicked);
        if (backButton != null) backButton.onClick.RemoveListener(OnExitOrBackClicked);
        if (hostButton != null) hostButton.onClick.RemoveAllListeners();
        if (joinButton != null) joinButton.onClick.RemoveAllListeners();
        if (joinConfirmButton != null) joinConfirmButton.onClick.RemoveAllListeners();
    }

    private void UnbindWaitingPanelButtons()
    {
        if (copyCodeButton != null) copyCodeButton.onClick.RemoveListener(OnCopyCodeClicked);
        if (leaveRoomButton != null) leaveRoomButton.onClick.RemoveListener(OnLeaveRoomClicked);
        if (bossMapButton != null) bossMapButton.onClick.RemoveListener(OnBossMapClicked);
        if (parkourMapButton != null) parkourMapButton.onClick.RemoveListener(OnParkourMapClicked);
        if (arenaMapButton != null) arenaMapButton.onClick.RemoveListener(OnArenaMapClicked);
        if (cancelMapSelectButton != null) cancelMapSelectButton.onClick.RemoveListener(OnCancelMapSelectClicked);
        if (cancelReconnectButton != null) cancelReconnectButton.onClick.RemoveListener(OnCancelReconnectClicked);
    }

    private void OnPlayClicked()
    {
        if (!servicesReady)
        {
            SetStatus("Still connecting to Services...");
            return;
        }

        SetConnectState(ConnectState.ModeSelect);
    }

    private void OnOnlineModeClicked()
    {
        if (!servicesReady)
        {
            SetStatus("Services are not ready yet.");
            return;
        }

        SetConnectState(ConnectState.OnlineSelect);
    }

    private void OnOfflineModeClicked()
    {
        SetStatus("Offline mode is not available yet.");
    }

    private void OnSettingsClicked()
    {
        if (SettingsManager.Instance != null)
        {
            SettingsManager.Instance.OpenSettings();
        }
        else
        {
            SetStatus("Settings Manager not found!");
            Debug.LogWarning("[OnlineNetworkUI] SettingsManager.Instance is null. Make sure SettingsManager is in the scene.");
        }
    }

    private void OnJoinFlowClicked()
    {
        SetConnectState(ConnectState.JoinCodeInput);
    }

    private void OnExitOrBackClicked()
    {
        switch (currentConnectState)
        {
            case ConnectState.JoinCodeInput:
                SetConnectState(ConnectState.OnlineSelect);
                break;
            case ConnectState.OnlineSelect:
                SetConnectState(ConnectState.ModeSelect);
                break;
            case ConnectState.ModeSelect:
                SetConnectState(ConnectState.MainMenu);
                break;
            default:
                SetStatus("Exiting game...");
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
                break;
        }
    }

    private void SetConnectState(ConnectState state)
    {
        currentConnectState = state;

        bool showMain = state == ConnectState.MainMenu;
        bool showMode = state == ConnectState.ModeSelect;
        bool showOnline = state == ConnectState.OnlineSelect;
        bool showJoinCode = state == ConnectState.JoinCodeInput;

        SetVisibleAnimated(mainMenuGroup, showMain);
        SetVisibleAnimated(modeSelectGroup, showMode);
        SetVisibleAnimated(onlineSelectGroup, showOnline);
        SetVisibleAnimated(joinCodeGroup, showJoinCode);

        if (joinConfirmButton != null)
            joinConfirmButton.gameObject.SetActive(showJoinCode);

        if (codeInputField != null)
            codeInputField.gameObject.SetActive(showJoinCode);

        // Fallback for old one-screen layout: keep host/join buttons synced with online step
        if (hostButton != null) hostButton.gameObject.SetActive(showOnline);
        if (!showOnline) SetVisibleInstant(roomSizePanel, false);
        if (joinButton != null) joinButton.gameObject.SetActive(showOnline);

        if (backButton != null) backButton.gameObject.SetActive(!showMain);

        string statusMessage = state switch
        {
            ConnectState.MainMenu => servicesReady ? "Ready - Press Play" : "Connecting...",
            ConnectState.ModeSelect => "Select Mode",
            ConnectState.OnlineSelect => "Online: choose Host or Join",
            ConnectState.JoinCodeInput => "Enter Room Code to Join",
            _ => "Ready"
        };

        SetStatus(statusMessage);
    }

    private void OnCopyCodeClicked()
    {
        if (string.IsNullOrWhiteSpace(currentRoomCode))
        {
            SetStatus("No room code available.");
            return;
        }

        GUIUtility.systemCopyBuffer = currentRoomCode;
        SetStatus("Copied room code: " + currentRoomCode);
    }

    private async void OnLeaveRoomClicked()
    {
        // Host ออก = ห้องปิด Client ทุกเครื่องเด้งกลับเมนูเองผ่าน SessionService.ConnectionLost
        await Service.LeaveAsync(returnToMenu: false);
        ReturnToMainMenu("Returned to Connect Panel.");
    }

    /// <summary>
    /// หลุดจากห้องโดยไม่ได้ตั้งใจและจะไม่ต่อกลับ (Client ที่หลุดจะลองต่อกลับก่อน — ดู OnReconnectStateChanged)
    /// </summary>
    private void OnConnectionLost(bool wasHost)
    {
        if (this == null) return;
        ReturnToMainMenu(wasHost ? "Room closed." : "Disconnected: Host closed the room.");
    }

    // ================================================================
    //  RECONNECT — แสดงผลอย่างเดียว ลอจิกอยู่ที่ ReturnToMenuOnHostLost
    // ================================================================

    public bool IsReconnecting => Service != null && Service.IsReconnecting;

    private void OnReconnectStateChanged(bool reconnecting, int attempt, int total, string message)
    {
        if (reconnecting)
        {
            SetVisibleAnimated(waitingPanel, false);
            SetVisibleInstant(mapSelectPanel, false);
        }

        if (reconnectPanel != null) SetVisibleAnimated(reconnectPanel, reconnecting);
        if (cancelReconnectButton != null) cancelReconnectButton.interactable = reconnecting;

        if (reconnectStatusLabel != null) reconnectStatusLabel.text = message;
        else SetStatus(message);

        if (reconnecting) return;

        bool connected = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;

        if (connected && !string.IsNullOrWhiteSpace(currentRoomCode))
        {
            // ต่อกลับสำเร็จตอนยังอยู่หน้า lobby → กลับไปโชว์แผงรอห้องตามเดิม
            ShowWaitingPanel(currentRoomCode);
            return;
        }

        // ⚠️ ต่อกลับไม่สำเร็จ "ตอนอยู่ฉากเมนูอยู่แล้ว" — service โหลดฉากเมนูซ้ำไม่ได้
        // ถ้าไม่จัดการตรงนี้ UI จะค้างที่แผง reconnect
        currentRoomCode = string.Empty;
        ReturnToMainMenu(message);
    }

    private void OnCancelReconnectClicked()
    {
        Service.CancelReconnect();
        if (reconnectStatusLabel != null) reconnectStatusLabel.text = "Cancelling...";
    }

    /// <summary>
    /// รีเซ็ต UI กลับหน้าเมนูหลัก (ใช้ทั้งตอนกด Leave เองและตอนโดน Host ปิดห้อง)
    /// </summary>
    private void ReturnToMainMenu(string statusMessage)
    {
        currentRoomCode = string.Empty;

        if (codeInputField != null)
            codeInputField.text = string.Empty;

        SetVisibleAnimated(waitingPanel, false);
        SetVisibleInstant(mapSelectPanel, false);
        SetVisibleAnimated(connectPanel, true);

        SetConnectState(ConnectState.MainMenu);
        SetButtons(servicesReady);
        SetStatus(statusMessage);
    }

    private bool CanStartGame()
    {
        if (!IsServer || NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
            return false;

        int requiredPlayers = Mathf.Clamp(minimumPlayersToStart, 1, Mathf.Max(1, RoomCapacity));
        return NetworkManager.Singleton.ConnectedClientsIds.Count >= requiredPlayers;
    }

    private void RefreshStartButtonState()
    {
        if (startButton == null) return;
        startButton.interactable = CanStartGame();
    }

    // ================================================================
    //  SETTINGS MANAGER AUTO-CREATE
    // ================================================================

    /// <summary>
    /// ตรวจสอบว่ามี SettingsManager ในฉากไหม
    /// หมายเหตุ: ห้ามสร้างด้วย AddComponent เพราะ SettingsManager พึ่งพา UI references
    /// ที่ต้องลากใน Inspector — ตัวที่สร้างสด ๆ จะ references เป็น null ทั้งหมดและใช้งานไม่ได้
    /// ต้องวาง Prefab ของ SettingsManager ไว้ในฉากแทน
    /// </summary>
    private void EnsureSettingsManagerExists()
    {
        if (SettingsManager.Instance == null)
        {
            Debug.LogWarning("[OnlineNetworkUI] SettingsManager.Instance is null! " +
                "Place the SettingsManager prefab in this scene — an auto-created instance would have no UI references.");
        }
    }
}

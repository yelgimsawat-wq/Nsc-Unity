using System;
using System.Collections.Generic;
using Nsc.Robots;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Nsc.Lobby
{
    /// <summary>
    /// คุมฉาก Lobby (สถานที่รับภารกิจ): Server เกิดเรนเจอร์ให้ทุกคน, กล้องหลังตัวละคร,
    /// กลางห้อง = โฮโลแกรมลูกโลก (Host กด E เริ่มภารกิจ), ขวาสุด = จอเลือกชิ้นส่วน (ทุกคนกด E เลือกแขน/ขา)
    /// </summary>
    public class LobbyDirector : NetworkBehaviour
    {
        public const string SceneName = "Lobby";

        /// <summary>Host ตั้งก่อนโหลดล็อบบี้ — ห้อง PVP เลือกโหมดไปแล้วตอนสร้างห้อง</summary>
        public static bool IsPvpRoom;
        public static Camera Cam { get; private set; }
        /// <summary>อยู่ในฉาก Lobby — LobbyManager สลับไปอ่านข้อมูลจากเรนเจอร์แทน LimbSelection</summary>
        public static bool InLobby { get; private set; }

        [SerializeField] private NetworkObject rangerPrefab;
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField] private Transform missionGlobe;
        [SerializeField] private Transform partTerminal;
        [Tooltip("จุดเปลี่ยนสีชุด (หน้าห้องน้ำ)")]
        [SerializeField] private Transform colorStation;
        [Tooltip("โมเดลเรนเจอร์สำหรับตัวอย่างในหน้าเลือกสี (Ranger_NoAnim.fbx)")]
        [SerializeField] private GameObject colorPreviewModel;
        [Tooltip("จุดร้านขายท่า (หน้าเคาน์เตอร์)")]
        [SerializeField] private Transform shopCounter;
        [SerializeField] private GameObject shopPrefab;
        [SerializeField] private Camera lobbyCamera;
        [SerializeField] private float cameraDistance = 7.5f;
        [SerializeField] private float cameraPivotHeight = 1.6f;
        [SerializeField] private float mouseSensitivity = 3f;
        [SerializeField] private float interactRadius = 3.8f;
        [Tooltip("ระยะกด E ที่แผงควบคุมกลางห้อง — แผงกว้าง ~7 ม. ต้องไกลกว่าจุดอื่น")]
        [SerializeField] private float missionRadius = 5.6f;
        /// <summary>ภารกิจหนึ่งรายการที่ลูกโลกกลางห้อง — เพิ่มแมพใหม่ = เพิ่มรายการใน Inspector (ฉากต้องอยู่ใน Build Settings)</summary>
        [Serializable]
        public class Mission
        {
            public string title;
            [TextArea] public string description;
            public string scene;
            [Tooltip("ภารกิจของห้อง PVP (ห้อง co-op จะไม่เห็น และกลับกัน)")]
            public bool pvp;
            [Tooltip("ภาพตัวอย่างแมพ (ว่างได้)")]
            public Sprite preview;
        }

        [SerializeField] private Mission[] missions =
        {
            new Mission { title = "KAIJU ARENA", scene = "RobotArena",
                description = "Four rangers, one giant robot. Take down the Panda Kaiju in the colosseum." },
            new Mission { title = "ROBOT PVP", scene = "RobotArenaPVP", pvp = true,
                description = "Two robots, two teams. Last robot standing wins." },
        };

        /// <summary>ภารกิจที่ Host เลือกไว้ (index ใน Missions) ทุกเครื่องเห็น</summary>
        public readonly NetworkVariable<int> SelectedMission = new NetworkVariable<int>(-1);
        private readonly NetworkVariable<bool> netPvp = new NetworkVariable<bool>();
        public IReadOnlyList<Mission> Missions => missions;

        /// <summary>เลือกได้ไหม: ตรงโหมดห้อง และฉากอยู่ใน Build Settings</summary>
        public bool MissionAvailable(int i) =>
            i >= 0 && i < missions.Length && missions[i].pvp == netPvp.Value
            && !string.IsNullOrEmpty(missions[i].scene) && Application.CanStreamedLevelBeLoaded(missions[i].scene);

        /// <summary>ภารกิจที่ห้องโหมดนี้เห็น (co-op / PVP)</summary>
        public bool MissionShown(int i) => missions[i].pvp == netPvp.Value;

        public void HostSelectMission(int i)
        {
            if (IsServer && MissionAvailable(i)) SelectedMission.Value = i;
        }

        /// <summary>Host กดออกภารกิจ — false + เหตุผล ถ้ายังไปไม่ได้</summary>
        public bool CanLaunch(out string reason)
        {
            LobbyRanger missing = LobbyChoices.FirstWithoutLimb();
            if (missing != null) { reason = missing == LobbyRanger.Local ? "PICK YOUR PART AT THE SCREEN FIRST" : $"P{missing.Seat.Value + 1} HASN'T PICKED A PART"; return false; }
            if (!MissionAvailable(SelectedMission.Value)) { reason = "SELECT A MISSION"; return false; }
            reason = "ALL RANGERS READY";
            return true;
        }

        public void HostLaunch()
        {
            if (IsServer && !starting && CanLaunch(out _)) StartMission(missions[SelectedMission.Value].scene);
        }
        [SerializeField] private float zoomSpeed = 5f;


        private TextMeshProUGUI prompt;
        private bool starting;
        private float yaw, pitch = 15f;
        private float zoom;            // 0 = กล้องหลังตัว, 1 = จ้องจอทีวี
        private bool rangerHidden;

        private void Awake()
        {
            Cam = lobbyCamera;
            InLobby = true;
            RectTransform canvas = RoomCodeBadge.CreateCanvas("LobbyUI", 10, transform);

            prompt = RoomCodeBadge.Make<TextMeshProUGUI>("Prompt", canvas);
            RoomCodeBadge.Place(prompt.transform, new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(900f, 80f));
            prompt.fontSize = 40f;
            prompt.alignment = TextAlignmentOptions.Center;
            if (RoomCodeBadge.HeadFont) prompt.font = RoomCodeBadge.HeadFont;
            prompt.raycastTarget = false;
            prompt.gameObject.SetActive(false);

            var hint = RoomCodeBadge.Make<TextMeshProUGUI>("Hint", canvas);
            RoomCodeBadge.Place(hint.transform, Vector2.zero, new Vector2(24f, 20f), new Vector2(900f, 40f));
            if (RoomCodeBadge.HeadFont) hint.font = RoomCodeBadge.HeadFont;
            hint.fontSize = 22f;
            hint.color = new Color(1f, 1f, 1f, 0.7f);
            hint.text = "WASD MOVE   SHIFT RUN   MOUSE LOOK   E USE   HOLD ALT FOR CURSOR";
            hint.raycastTarget = false;

            colorPicker = new GameObject("ColorPicker").AddComponent<LobbyColorPicker>();
            colorPicker.transform.SetParent(transform, false);
            colorPicker.Init(colorPreviewModel);

            missionPicker = new GameObject("MissionPicker").AddComponent<LobbyMissionPicker>();
            missionPicker.transform.SetParent(transform, false);
            missionPicker.Init(this);
            if (missionGlobe != null) globeLift = missionGlobe.GetComponent<MissionGlobeLift>();
        }

        private LobbyColorPicker colorPicker;
        private LobbyMissionPicker missionPicker;
        private MissionGlobeLift globeLift;
        private bool globeRising;

        // ================================================================ จอทีวีเลือกชิ้นส่วน (ขวาสุด)
        // UI เลือกชิ้นเดิม (LobbyManager) แปะบนจอเป็น World Space โชว์ตลอด กด E = กล้องซูมเข้าจอแล้วคลิกเลือกได้

        private bool PartsOpen;

        // ร้านขายท่า: สร้างตอนกด E ครั้งแรก แล้วเปิด/ปิดตัวเดิม (ปุ่ม QUIT ในร้านปิดตัวเอง)
        private GameObject shop;
        private bool shopFocused;

        private void OpenShop()
        {
            if (shop == null) shop = Instantiate(shopPrefab);
            else shop.SetActive(true);
            shopFocused = true;
            UiFocus.Push(this);
        }

        private void Start()
        {
            LobbyManager manager = LobbyManager.Instance != null
                ? LobbyManager.Instance
                : FindFirstObjectByType<LobbyManager>(FindObjectsInactive.Include);
            if (manager == null)
            {
                Debug.LogWarning("[LobbyDirector] ไม่พบ PartSelectUI ในฉาก Lobby", this);
                return;
            }

            if (!manager.gameObject.activeInHierarchy) manager.gameObject.SetActive(true);
            var canvas = manager.GetComponent<Canvas>();
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = lobbyCamera;                       // ให้คลิกบนจอ World Space ได้
            }
            Transform anchor = partTerminal != null ? partTerminal.Find("ScreenUI") : null;
            if (anchor != null)
            {
                var rt = (RectTransform)manager.transform;
                rt.sizeDelta = new Vector2(1920f, 1080f);
                rt.SetPositionAndRotation(anchor.position, anchor.rotation);
                rt.localScale = anchor.localScale;
            }
            else
            {
                Debug.LogWarning("[LobbyDirector] ไม่พบ ScreenUI ใต้จอทีวี", this);
            }

            SetScreenClickable(false);
        }

        private static void SetScreenClickable(bool on)
        {
            var ray = LobbyManager.Instance != null ? LobbyManager.Instance.GetComponent<GraphicRaycaster>() : null;
            if (ray != null) ray.enabled = on;
        }

        private void SetPartsPanel(bool open)
        {
            if (LobbyManager.Instance == null || PartsOpen == open) return;
            PartsOpen = open;
            SetScreenClickable(open);
            if (open) { LobbyManager.Instance.Refresh(); UiFocus.Push(this); }
            else UiFocus.Pop(this);
        }

        // ================================================================ เครือข่าย

        public override void OnNetworkSpawn()
        {
            if (!IsServer) return;
            netPvp.Value = IsPvpRoom;
            for (int i = 0; i < missions.Length && SelectedMission.Value < 0; i++)
                if (MissionAvailable(i)) SelectedMission.Value = i;
            NetworkManager.OnClientConnectedCallback += SpawnRanger;
            foreach (ulong id in NetworkManager.ConnectedClientsIds) SpawnRanger(id);
        }

        public override void OnNetworkDespawn()
        {
            // เรนเจอร์ของคนที่ออกถูก Netcode ลบให้เอง (DontDestroyWithOwner = false)
            if (NetworkManager != null) NetworkManager.OnClientConnectedCallback -= SpawnRanger;
        }

        private void SpawnRanger(ulong clientId)
        {
            int seat = 0;
            foreach (ulong id in NetworkManager.ConnectedClientsIds)
            {
                if (id == clientId) break;
                seat++;
            }

            Transform at = spawnPoints[seat % spawnPoints.Length];
            NetworkObject ranger = Instantiate(rangerPrefab, at.position, at.rotation);
            var lp = ranger.GetComponent<LobbyRanger>();
            ranger.SpawnWithOwnership(clientId, destroyWithScene: true);
            lp.Seat.Value = seat;
            lp.ColorIndex.Value = LobbyRanger.FirstFreeColor(seat % 4);   // จองสีให้ตั้งแต่เกิด ไม่ซ้ำใคร

            // กลับจากด่าน: คืนชิ้นเดิมให้เลย ไม่ต้องเดินไปเลือกใหม่ทุกรอบ (ยังเปลี่ยนที่จอได้)
            if (LobbyChoices.TryLast(clientId, out LimbSlot last) &&
                !LobbyRanger.All.Exists(p => p != lp && p.Limb.Value == (int)last))
                lp.Limb.Value = (int)last;
        }

        // ================================================================ ต่อเฟรม

        private bool Near(Transform station)
        {
            LobbyRanger me = LobbyRanger.Local;
            if (me == null || station == null) return false;
            Vector3 d = me.Position - station.position;
            d.y = 0f;
            float r = station == missionGlobe ? missionRadius : interactRadius;
            return d.sqrMagnitude < r * r;
        }

        private void Update()
        {
            bool pressE = Input.GetKeyDown(KeyCode.E);

            if (shopFocused)
            {
                if (pressE || Input.GetKeyDown(KeyCode.Escape) || !Near(shopCounter) || starting) shop.SetActive(false);
                prompt.gameObject.SetActive(false);
                return;
            }

            if (PartsOpen)
            {
                if (pressE || Input.GetKeyDown(KeyCode.Escape) || !Near(partTerminal)) SetPartsPanel(false);
                prompt.gameObject.SetActive(true);
                prompt.text = "<color=#4FD8FF>[E]</color> BACK";
                return;
            }

            if (colorPicker.IsOpen)
            {
                if (pressE || Input.GetKeyDown(KeyCode.Escape) || !Near(colorStation)) colorPicker.Close();
                prompt.gameObject.SetActive(false);
                return;
            }
            if (globeRising)
            {
                // กด E แล้วรอลูกโลกลอยขึ้นจากโต๊ะก่อน ค่อยเปิดหน้าภารกิจ (ให้เห็นจังหวะเท่ๆ)
                prompt.gameObject.SetActive(false);
                if (!Near(missionGlobe) || starting)
                {
                    globeRising = false;
                    if (LobbyRanger.Local != null) LobbyRanger.Local.ViewingMissions = false;
                }
                else if (globeLift == null || globeLift.Progress >= 0.95f)
                {
                    globeRising = false;
                    missionPicker.Open();
                }
                return;
            }
            if (missionPicker.IsOpen)
            {
                if (starting || pressE || Input.GetKeyDown(KeyCode.Escape) || !Near(missionGlobe)) missionPicker.Close();
                prompt.gameObject.SetActive(starting);
                return;
            }

            bool atParts = Near(partTerminal), atGlobe = Near(missionGlobe), atColor = Near(colorStation);
            bool atShop = shopPrefab != null && Near(shopCounter);
            prompt.gameObject.SetActive((atParts || atGlobe || atColor || atShop) && !starting);
            if (starting || UiFocus.IsCaptured) return;

            if (atParts)
            {
                prompt.text = "<color=#4FD8FF>[E]</color> USE SCREEN";
                if (pressE) SetPartsPanel(true);
            }
            else if (atShop)
            {
                prompt.text = "<color=#4FD8FF>[E]</color> MOVE SHOP";
                if (pressE) OpenShop();
            }
            else if (atColor)
            {
                prompt.text = "<color=#4FD8FF>[E]</color> CHOOSE COLOR";
                if (pressE && LobbyRanger.Local != null) colorPicker.Open();
            }
            else if (atGlobe)
            {
                // กลางห้อง = หน้าเลือกภารกิจ (Host เลือก+ออกภารกิจ, คนอื่นเปิดดูได้)
                prompt.text = IsServer ? "<color=#4FD8FF>[E]</color> CHOOSE MISSION" : "<color=#4FD8FF>[E]</color> VIEW MISSIONS";
                if (pressE && LobbyRanger.Local != null)
                {
                    LobbyRanger.Local.ViewingMissions = true;
                    globeRising = true;
                }
            }
        }

        private void LateUpdate()
        {
            // คืนโฟกัสตอน LateUpdate: ESC ที่เพิ่งปิดร้านจะไม่ไปเปิดเมนูในเกมในเฟรมเดียวกัน
            if (shopFocused && !shop.activeSelf) { shopFocused = false; UiFocus.Pop(this); }

            LobbyRanger me = LobbyRanger.Local;
            if (me == null || lobbyCamera == null) return;

            // กล้องบุคคลที่สามหลังตัว: เมาส์หมุน, กด Alt ค้าง / เปิดจอเลือกชิ้น = ปล่อยเคอร์เซอร์
            bool freeCursor = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) || UiFocus.IsCaptured;
            Cursor.lockState = freeCursor ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = freeCursor;
            if (!freeCursor)
            {
                yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
                pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * mouseSensitivity, -10f, 60f);
            }

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 pivot = me.Position + Vector3.up * cameraPivotHeight;
            float dist = cameraDistance;
            // กันกล้องทะลุผนัง (ห้องปิด 4 ด้าน)
            if (Physics.SphereCast(pivot, 0.25f, -(rot * Vector3.forward), out RaycastHit hit, cameraDistance,
                    ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(me.transform))
                dist = hit.distance;
            Vector3 camPos = pivot - rot * Vector3.forward * dist;

            // ซูมเข้าจอทีวี: เลื่อนกล้องไปหน้าจอแบบนุ่มๆ แล้วซ่อนตัวเราไม่ให้บังจอ
            zoom = Mathf.MoveTowards(zoom, PartsOpen ? 1f : 0f, zoomSpeed * Time.deltaTime);
            var screen = LobbyManager.Instance != null ? LobbyManager.Instance.transform as RectTransform : null;
            if (screen != null && zoom > 0f)
            {
                float t = Mathf.SmoothStep(0f, 1f, zoom);
                // ระยะที่เห็นเต็มจอพอดี (เผื่อขอบ 5%) ทุกอัตราส่วนหน้าต่าง
                Vector3 s = screen.lossyScale;
                float fit = Mathf.Max(screen.rect.height * s.y, screen.rect.width * s.x / lobbyCamera.aspect);
                float zoomDistance = fit * 1.05f / (2f * Mathf.Tan(lobbyCamera.fieldOfView * 0.5f * Mathf.Deg2Rad));
                camPos = Vector3.Lerp(camPos, screen.position - screen.forward * zoomDistance, t);
                rot = Quaternion.Slerp(rot, Quaternion.LookRotation(screen.forward, Vector3.up), t);
            }
            lobbyCamera.transform.SetPositionAndRotation(camPos, rot);

            bool hide = zoom > 0.5f;
            if (hide != rangerHidden)
            {
                rangerHidden = hide;
                foreach (Renderer r in me.GetComponentsInChildren<Renderer>()) r.enabled = !hide;
            }
        }

        private void StartMission(string scene)
        {
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                prompt.text = $"Scene '{scene}' is not in Build Settings";
                return;
            }

            starting = true;
            prompt.text = "LAUNCHING...";
            LobbyChoices.Save();
            NetworkManager.SceneManager.LoadScene(scene, LoadSceneMode.Single);
        }

        public override void OnDestroy()
        {
            UiFocus.Pop(this);
            InLobby = false;
            if (Cam == lobbyCamera) Cam = null;
            base.OnDestroy();
        }
    }

    /// <summary>
    /// ชิ้นส่วนที่เลือกในล็อบบี้ ส่งต่อข้ามฉากไปให้ LimbSelection จองให้ในฉากเกม (ฝั่ง server เท่านั้น)
    /// </summary>
    public static class LobbyChoices
    {
        private static readonly Dictionary<ulong, LimbSlot> chosen = new Dictionary<ulong, LimbSlot>();
        private static readonly Dictionary<ulong, LimbSlot> last = new Dictionary<ulong, LimbSlot>(); // ชิ้นรอบที่แล้ว (Take ไม่ลบ)
        private static bool autoStart;

        /// <summary>[client] ตัวเองเลือกชิ้นไว้ที่จอในล็อบบี้แล้ว → ฉากเกมไม่ต้องโชว์หน้าเลือกชิ้นเดิม</summary>
        public static bool LocalPicked;

        public static void Save()
        {
            chosen.Clear();
            last.Clear();
            autoStart = false;
            if (IsPvp()) return; // PVP มีหุ่นหลายตัว ต้องเลือกทีมในหน้าเดิม
            foreach (LobbyRanger p in LobbyRanger.All)
                if (LimbSlots.IsValid(p.Limb.Value)) chosen[p.OwnerClientId] = last[p.OwnerClientId] = (LimbSlot)p.Limb.Value;
            autoStart = chosen.Count > 0;
        }

        /// <summary>[server] ชิ้นที่คนนี้เลือกไว้ตอนออกจากล็อบบี้รอบที่แล้ว</summary>
        public static bool TryLast(ulong clientId, out LimbSlot slot) => last.TryGetValue(clientId, out slot);

        /// <summary>[server] ทุกคนได้ชิ้นจากล็อบบี้ครบแล้ว → เริ่มเกมเองได้ (ตอบ true ครั้งเดียว)</summary>
        public static bool ReadyToAutoStart()
        {
            if (!autoStart || chosen.Count > 0) return false;
            autoStart = false;
            return true;
        }

        /// <summary>คนที่ยังไม่เลือกชิ้นส่วน (null = ครบแล้ว)</summary>
        public static LobbyRanger FirstWithoutLimb()
        {
            if (IsPvp()) return null;
            foreach (LobbyRanger p in LobbyRanger.All)
                if (!LimbSlots.IsValid(p.Limb.Value)) return p;
            return null;
        }

        public static bool Take(ulong clientId, out LimbSlot slot)
        {
            if (!chosen.TryGetValue(clientId, out slot)) return false;
            chosen.Remove(clientId);
            return true;
        }

        private static bool IsPvp() => LobbyDirector.IsPvpRoom;
    }
}

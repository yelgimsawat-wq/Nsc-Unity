using System.Collections.Generic;
using Nsc.Ranger;
using Nsc.Robots;
using TMPro;
using Unity.Netcode;
using UnityEngine;

namespace Nsc.Lobby
{
    /// <summary>
    /// เรนเจอร์ในล็อบบี้ออนไลน์ — ร่างเป็น active ragdoll ของ RangerRagdoll ที่จำลองบนทุกเครื่อง
    /// เจ้าของส่งแค่ "ทิศเดิน" + "ตำแหน่งสะโพก" เครื่องอื่นเดินตามทิศเดียวกันแล้วถูกดึงเข้าตำแหน่งจริงเบาๆ
    /// สีตามที่นั่ง P1–P4 ผ่าน RangerSuitColor
    /// </summary>
    [RequireComponent(typeof(RangerRagdoll), typeof(RangerSuitColor))]
    public class LobbyRanger : NetworkBehaviour
    {
        public static LobbyRanger Local { get; private set; }
        public static readonly List<LobbyRanger> All = new List<LobbyRanger>();

        public readonly NetworkVariable<int> Seat = new NetworkVariable<int>();
        /// <summary>ชิ้นส่วนที่เลือกที่จอขวาสุด (LimbSlot) −1 = ยังไม่เลือก — server ตัดสินไม่ให้ซ้ำ</summary>
        public readonly NetworkVariable<int> Limb = new NetworkVariable<int>(-1);
        /// <summary>สีชุดที่เลือกที่จุดเปลี่ยนสีหน้าห้องน้ำ (index ใน Palette) −1 = สีตามที่นั่ง</summary>
        public readonly NetworkVariable<int> ColorIndex = new NetworkVariable<int>(-1);
        /// <summary>สีรอง (ส่วนสีขาว) index ใน Palette — ซ้ำกับคนอื่นได้ ค่าเริ่ม = ขาว</summary>
        public readonly NetworkVariable<int> AccentIndex = new NetworkVariable<int>(WhiteIndex);
        public const int WhiteIndex = 9;
        private readonly NetworkVariable<Vector2> netMove = new NetworkVariable<Vector2>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<Vector3> netHips = new NetworkVariable<Vector3>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<bool> netRun = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<bool> viewingMissions = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        /// <summary>กำลังดูหน้าเลือกภารกิจ — ลูกโลกในโต๊ะกลมลอยขึ้นมาเมื่อมีใครดูอยู่ (MissionGlobeLift)</summary>
        public bool ViewingMissions
        {
            get => viewingMissions.Value;
            set { if (IsSpawned && IsOwner && viewingMissions.Value != value) viewingMissions.Value = value; }
        }

        [SerializeField] private float steerGain = 2f;
        [SerializeField] private float snapDistance = 3f;
        [SerializeField] private float labelHeight = 3.4f;

        // 4 สีแรก = สีตามที่นั่ง P1–P4 ที่เหลือเลือกเพิ่มได้ที่จุดเปลี่ยนสี
        private static readonly Color[] Palette =
        {
            new Color(0.80f, 0.05f, 0.04f), new Color(0.10f, 0.35f, 0.90f),
            new Color(0.15f, 0.65f, 0.25f), new Color(0.95f, 0.70f, 0.05f),
            new Color(0.95f, 0.40f, 0.05f), new Color(0.50f, 0.15f, 0.80f),
            new Color(0.95f, 0.40f, 0.65f), new Color(0.05f, 0.75f, 0.85f),
            new Color(0.15f, 0.15f, 0.18f), new Color(0.92f, 0.92f, 0.95f),
        };

        public static readonly string[] PaletteNames =
            { "RED", "BLUE", "GREEN", "YELLOW", "ORANGE", "PURPLE", "PINK", "CYAN", "BLACK", "WHITE" };
        public static int PaletteCount => Palette.Length;
        public static Color PaletteColor(int index) => Palette[(index % Palette.Length + Palette.Length) % Palette.Length];

        /// <summary>สีที่ถืออยู่ (index ใน Palette) — server จองให้ตอนเกิดและไม่ให้ซ้ำกับใคร</summary>
        public int PaletteIndex => ColorIndex.Value >= 0 ? ColorIndex.Value : Mathf.Abs(Seat.Value) % 4;

        /// <summary>เรนเจอร์ที่จองสีนี้อยู่ (null = ว่าง)</summary>
        public static LobbyRanger ColorOwner(int index)
        {
            foreach (LobbyRanger p in All)
                if (p.PaletteIndex == index) return p;
            return null;
        }

        /// <summary>สีว่างสีแรก เริ่มนับจาก preferred (server ใช้ตอนเกิด)</summary>
        public static int FirstFreeColor(int preferred)
        {
            for (int i = 0; i < Palette.Length; i++)
            {
                int c = (preferred + i) % Palette.Length;
                if (ColorOwner(c) == null) return c;
            }
            return preferred % Palette.Length;
        }

        private RangerRagdoll body;
        private TextMeshPro label;

        /// <summary>ตำแหน่งจริงของเรนเจอร์ (สะโพก) — ราก GameObject อยู่กับที่ตรงจุดเกิด</summary>
        public Vector3 Position => body != null && body.Hips != null ? body.Hips.position : transform.position;

        private void Awake()
        {
            body = GetComponent<RangerRagdoll>();
            body.ReadKeyboard = false;
            label = new GameObject("NameLabel").AddComponent<TextMeshPro>();
            label.transform.SetParent(transform, false);
            label.fontSize = 4f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
        }

        public override void OnNetworkSpawn()
        {
            Seat.OnValueChanged += OnSeatChanged;
            Limb.OnValueChanged += OnSeatChanged;
            ColorIndex.OnValueChanged += OnSeatChanged;
            AccentIndex.OnValueChanged += OnSeatChanged;
            All.Add(this);
            if (IsOwner) { Local = this; LobbyChoices.LocalPicked = false; }
            ApplySeat(Seat.Value);
        }

        public override void OnNetworkDespawn()
        {
            Seat.OnValueChanged -= OnSeatChanged;
            Limb.OnValueChanged -= OnSeatChanged;
            ColorIndex.OnValueChanged -= OnSeatChanged;
            AccentIndex.OnValueChanged -= OnSeatChanged;
            All.Remove(this);
            if (IsOwner) LobbyChoices.LocalPicked = LimbSlots.IsValid(Limb.Value);   // ออกจากล็อบบี้ไปฉากเกม
            if (Local == this) Local = null;
            if (LobbyManager.Instance != null) LobbyManager.Instance.Refresh();
        }

        private void OnSeatChanged(int _, int __)
        {
            ApplySeat(Seat.Value);
            if (LobbyManager.Instance != null) LobbyManager.Instance.Refresh(); // หน้าเลือกชิ้นเดิมวาดใหม่
        }

        private void ApplySeat(int seat)
        {
            label.gameObject.SetActive(!IsOwner);
            Color c = Palette[PaletteIndex % Palette.Length];
            label.text = (IsOwner ? $"P{seat + 1} (YOU)" : $"P{seat + 1}")
                + (LimbSlots.IsValid(Limb.Value) ? $"\n<size=70%>{LimbName(Limb.Value)}</size>" : "");
            label.color = c;
            var suit = GetComponent<RangerSuitColor>();
            suit.suitColor = c;
            suit.accentColor = PaletteColor(AccentIndex.Value);
            suit.Apply();
        }

        public static string LimbName(int slot) => ((LimbSlot)slot) switch
        {
            LimbSlot.LeftArm => "LEFT ARM", LimbSlot.RightArm => "RIGHT ARM",
            LimbSlot.LeftLeg => "LEFT LEG", _ => "RIGHT LEG",
        };

        /// <summary>เลือกชิ้นส่วน — ชิ้นที่คนอื่นถืออยู่ = ไม่ได้, กดซ้ำ = คงไว้ (หน้าเดิมยิงคำขอสองครั้งต่อคลิก: รูป + ปุ่ม)</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void RequestLimbRpc(int slot)
        {
            if (!LimbSlots.IsValid(slot)) return;
            if (Limb.Value == slot) return;
            foreach (LobbyRanger p in All)
                if (p != this && p.Limb.Value == slot) return;
            Limb.Value = slot;
        }

        /// <summary>จองสี (หน้าเลือกสีหน้าห้องน้ำ) — สีที่คนอื่นจองอยู่ = ไม่ได้</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void RequestColorRpc(int index)
        {
            if (index < 0 || index >= Palette.Length) return;
            LobbyRanger owner = ColorOwner(index);
            if (owner != null && owner != this) return;
            ColorIndex.Value = index;
        }

        /// <summary>เลือกสีรอง (ส่วนสีขาว) — ไม่ต้องจอง ซ้ำกับคนอื่นได้</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void RequestAccentRpc(int index)
        {
            if (index >= 0 && index < Palette.Length) AccentIndex.Value = index;
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner) return;

            // WASD เทียบทิศกล้อง (กล้องหลังตัวละคร)
            Vector3 move = UiFocus.IsCaptured ? Vector3.zero
                : new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical"));
            if (LobbyDirector.Cam != null)
                move = Quaternion.Euler(0f, LobbyDirector.Cam.transform.eulerAngles.y, 0f) * move;
            body.MoveInput = move;
            body.Running = !UiFocus.IsCaptured && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));

            var m = new Vector2(body.MoveInput.x, body.MoveInput.z);
            if ((m - netMove.Value).sqrMagnitude > 0.0025f) netMove.Value = m;
            if (netRun.Value != body.Running) netRun.Value = body.Running;
        }

        private void FixedUpdate()
        {
            if (!IsSpawned) return;

            if (IsOwner)
            {
                if ((Position - netHips.Value).sqrMagnitude > 0.0025f) netHips.Value = Position;
                return;
            }

            body.MoveInput = new Vector3(netMove.Value.x, 0f, netMove.Value.y);
            body.Running = netRun.Value;
            Vector3 error = netHips.Value - Position;
            error.y = 0f;
            if (netHips.Value == Vector3.zero) return; // เจ้าของยังไม่ส่งตำแหน่งแรก
            if (error.magnitude > snapDistance) body.Teleport(netHips.Value);
            else body.Steer = error * steerGain;
        }

        private void LateUpdate()
        {
            label.transform.position = Position + Vector3.up * labelHeight;
            if (LobbyDirector.Cam != null) label.transform.rotation = LobbyDirector.Cam.transform.rotation;
        }
    }
}

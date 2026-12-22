using System;
using System.Collections;
using Nsc.Combat;
using Nsc.Robots;
using NscGame.Enemy;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nsc.Match
{
    public struct UltimateQteState : INetworkSerializable, IEquatable<UltimateQteState>
    {
        public bool active;
        public byte team;
        public byte beat;
        public byte hits;
        public double beatStart;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref active);
            serializer.SerializeValue(ref team);
            serializer.SerializeValue(ref beat);
            serializer.SerializeValue(ref hits);
            serializer.SerializeValue(ref beatStart);
        }

        public bool Equals(UltimateQteState other) =>
            active == other.active && team == other.team && beat == other.beat &&
            hits == other.hits && beatStart.Equals(other.beatStart);
    }

    /// <summary>
    /// เจ้าของเฟสของแมตช์ในฉากนี้คนเดียว (เตรียมตัว → เล่น → จบ) และผลลัพธ์
    /// เป็นผู้เขียน GameplayGate คนเดียว — แขนขา ไอเทม HUD อ่าน gate ไม่ต้องรู้จักลอบบี้หรือโหมด
    ///
    /// ใครเริ่มแมตช์: LimbSelection (Host กด Start) / ใครจบ: ModeRules ของโหมดนั้น
    /// ฉากที่ไม่มี LimbSelection (ซีนเทส) เริ่มเล่นทันทีเหมือนพฤติกรรมเดิม
    /// </summary>
    public class MatchSession : NetworkBehaviour
    {
        /// <summary>หนึ่งตัวต่อฉาก (ผู้ประสานงานของฉาก)</summary>
        public static MatchSession Current { get; private set; }

        // ⚠️ result ต้องประกาศ "ก่อน" phase เสมอ — NGO ส่ง delta ตามลำดับ field
        // ผลลัพธ์จะถึง client ก่อนเฟสเปลี่ยน หน้าผลลัพธ์อ่านค่าได้ครบตอน PhaseChanged ยิง
        private readonly NetworkVariable<MatchResult> result = new NetworkVariable<MatchResult>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<MatchPhase> phase = new NetworkVariable<MatchPhase>(
            MatchPhase.Preparing, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<float> sparkBoss = new NetworkVariable<float>(0f);
        private readonly NetworkVariable<float> sparkRed = new NetworkVariable<float>(0f);
        private readonly NetworkVariable<float> sparkBlue = new NetworkVariable<float>(0f);
        private readonly NetworkVariable<int> comboBoss = new NetworkVariable<int>(0);
        private readonly NetworkVariable<int> comboRed = new NetworkVariable<int>(0);
        private readonly NetworkVariable<int> comboBlue = new NetworkVariable<int>(0);
        private readonly NetworkVariable<UltimateQteState> ultimate = new NetworkVariable<UltimateQteState>(default);

        private readonly TeamComboCounter bossCounter = new TeamComboCounter();
        private readonly TeamComboCounter redCounter = new TeamComboCounter();
        private readonly TeamComboCounter blueCounter = new TeamComboCounter();
        public const byte UltimateBeats = 3;
        // QTE แค่กดปุ่ม: กดทันในเวลาของจังหวะ = เข้า ไม่มีโซนจังหวะ (ผู้ใช้ตัดสิน 2026-12-09)
        public const double BeatSeconds = 1.8;

        private float startTime;

        public MatchPhase Phase => phase.Value;
        public MatchResult Result => result.Value;
        public bool IsPlaying => phase.Value == MatchPhase.Playing;
        public UltimateQteState Ultimate => ultimate.Value;
        public float Spark01(Team team) => Meter(team).Value;
        public int Combo(Team team) => ComboValue(team).Value;
        public int BestCombo(Team team) => Counter(team).Best;

        /// <summary>ยิงบนทุกเครื่องเมื่อเฟสเปลี่ยน (รวมตอนเข้าห้องช้าแล้วเฟสไม่ใช่ Preparing)</summary>
        public event Action<MatchPhase> PhaseChanged;

        private void Awake()
        {
            Current = this;
            ApplyGate(MatchPhase.Preparing);
        }

        public override void OnDestroy()
        {
            if (Current == this)
            {
                Current = null;
                GameplayGate.Open(); // ซีนต่อไปอาจไม่มี MatchSession — ห้ามค้างสถานะปิด
            }
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            phase.OnValueChanged += OnPhaseValueChanged;
            ultimate.OnValueChanged += OnUltimateValueChanged;
            ApplyGate(phase.Value);

            // client ที่เข้าห้องช้า — แจ้งเฟสปัจจุบันทันที
            if (phase.Value != MatchPhase.Preparing) PhaseChanged?.Invoke(phase.Value);

            if (IsServer) StartCoroutine(StartIfNobodyPrepares());
        }

        public override void OnNetworkDespawn()
        {
            phase.OnValueChanged -= OnPhaseValueChanged;
            ultimate.OnValueChanged -= OnUltimateValueChanged;
            base.OnNetworkDespawn();
        }

        /// <summary>ซีนที่ไม่มีลอบบี้ = เริ่มเล่นทันที (รอหนึ่งเฟรมให้ LimbSelection ในฉากตื่นก่อน)</summary>
        private IEnumerator StartIfNobodyPrepares()
        {
            yield return null;
            if (LimbSelection.Current == null) ServerBeginPlaying();
        }

        private void OnPhaseValueChanged(MatchPhase previous, MatchPhase current)
        {
            ApplyGate(current);
            PhaseChanged?.Invoke(current);
        }

        private void OnUltimateValueChanged(UltimateQteState previous, UltimateQteState current) => ApplyGate(phase.Value);

        private void ApplyGate(MatchPhase current)
        {
            bool playing = current == MatchPhase.Playing && !ultimate.Value.active;
            GameplayGate.Set(canAct: playing, canDamage: playing);
        }

        private void Update()
        {
            if (!IsServer || !IsPlaying) return;
            double now = NetworkManager.ServerTime.Time;
            if (bossCounter.Expire(now)) comboBoss.Value = 0;
            if (redCounter.Expire(now)) comboRed.Value = 0;
            if (blueCounter.Expire(now)) comboBlue.Value = 0;
            if (ultimate.Value.active && now >= ultimate.Value.beatStart + BeatSeconds)
                AdvanceUltimate(false);
        }

        private TeamComboCounter Counter(Team team) => team == Team.Red ? redCounter : team == Team.Blue ? blueCounter : bossCounter;
        private NetworkVariable<float> Meter(Team team) => team == Team.Red ? sparkRed : team == Team.Blue ? sparkBlue : sparkBoss;
        private NetworkVariable<int> ComboValue(Team team) => team == Team.Red ? comboRed : team == Team.Blue ? comboBlue : comboBoss;

        /// <summary>เซิร์ฟเวอร์นับเฉพาะหมัด/เตะ/อาวุธที่เข้าเป้าหุ่นฝ่ายตรงข้ามหรือบอส</summary>
        public void ServerRegisterComboHit(IDamageable target, DamageInfo info)
        {
            if (!IsServer || !IsPlaying || ultimate.Value.active || target == null || info.amount <= 0f) return;
            if (info.source != DamageSource.Punch && info.source != DamageSource.Kick && info.source != DamageSource.MeleeWeapon) return;
            Team team = info.attackerTeam;
            if (team == Team.None && target.GetTeam() != Team.Enemy) return;
            if (team != Team.None && team != Team.Red && team != Team.Blue) return;
            if (team != Team.None && target.GetTeam() != team.Opposite()) return;

            TeamComboCounter counter = Counter(team);
            float gain = counter.Register(NetworkManager.ServerTime.Time);
            ComboValue(team).Value = counter.Current;
            Meter(team).Value = Mathf.Min(1f, Meter(team).Value + gain);
        }

        private bool TrySenderTeam(ulong sender, out Team team)
        {
            team = Team.None;
            LimbSelection selection = LimbSelection.Current;
            if (selection != null && selection.TryGetAssignment(sender, out Robot robot, out _))
            {
                team = robot.GetTeam();
                return BossModeRules.Current != null ? team == Team.None : team == Team.Red || team == Team.Blue;
            }
            // ฉากทดสอบบอสที่ไม่มีหน้าจองชิ้น: Host เป็นผู้กดอัลติ
            return selection == null && BossModeRules.Current != null && sender == NetworkManager.ServerClientId;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestUltimateRpc(RpcParams rpcParams = default)
        {
            if (!IsServer || !IsPlaying || ultimate.Value.active ||
                !TrySenderTeam(rpcParams.Receive.SenderClientId, out Team team) || Meter(team).Value < 1f) return;
            Meter(team).Value = 0f;
            ComboValue(team).Value = 0;
            Counter(team).ClearCurrent();
            ultimate.Value = new UltimateQteState
            {
                active = true, team = (byte)team, beat = 0, hits = 0,
                beatStart = NetworkManager.ServerTime.Time + 0.35
            };
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void SubmitUltimateBeatRpc(byte beat, RpcParams rpcParams = default)
        {
            UltimateQteState state = ultimate.Value;
            if (!IsServer || !IsPlaying || !state.active || state.beat != beat ||
                !TrySenderTeam(rpcParams.Receive.SenderClientId, out Team team) || (byte)team != state.team) return;
            double elapsed = NetworkManager.ServerTime.Time - state.beatStart;
            if (elapsed < 0 || elapsed > BeatSeconds) return;
            AdvanceUltimate(true);
        }

        private void AdvanceUltimate(bool hit)
        {
            UltimateQteState state = ultimate.Value;
            if (!state.active) return;
            if (hit) state.hits++;
            state.beat++;
            if (state.beat < UltimateBeats)
            {
                state.beatStart = NetworkManager.ServerTime.Time + 0.3;
                ultimate.Value = state;
                return;
            }
            ultimate.Value = default;
            ApplyGate(phase.Value);
            if (IsPlaying) ServerDealUltimate((Team)state.team, 0.4f + 0.6f * state.hits / UltimateBeats);
        }

        private void ServerDealUltimate(Team team, float multiplier)
        {
            if (team == Team.None)
            {
                EnemyHealth boss = BossModeRules.Current != null ? BossModeRules.Current.Boss : null;
                if (boss == null) return;
                float amount = Mathf.Max(240f, boss.GetMaxHp() * 0.24f) * multiplier;
                DamageRouter.TryApply(boss, new DamageInfo(amount, boss.transform.position + Vector3.up * 3f,
                    Vector3.up, DamageSource.PlayerUltimate, Team.None));
                return;
            }
            foreach (Robot robot in Robot.All)
            {
                if (robot.GetTeam() != team.Opposite()) continue;
                foreach (LimbSlot slot in LimbSlots.All)
                {
                    RobotLimb limb = robot.GetLimb(slot);
                    if (limb == null || !limb.IsAttached || limb.Health == null) continue;
                    float amount = limb.Health.MaxHp * 0.65f * multiplier;
                    DamageRouter.TryApply(limb.Health, new DamageInfo(amount, limb.transform.position,
                        Vector3.up, DamageSource.PlayerUltimate, team));
                }
            }
        }

        /// <summary>[SERVER] เริ่มเล่น — เริ่มจับเวลาตอนนี้</summary>
        public void ServerBeginPlaying()
        {
            if (!IsServer || phase.Value != MatchPhase.Preparing) return;

            startTime = Time.time;
            bossCounter.Reset(); redCounter.Reset(); blueCounter.Reset();
            sparkBoss.Value = sparkRed.Value = sparkBlue.Value = 0f;
            comboBoss.Value = comboRed.Value = comboBlue.Value = 0;
            ultimate.Value = default;
            phase.Value = MatchPhase.Playing;
            Debug.Log("[Match] 🔔 เริ่มเล่น");
        }

        /// <summary>[SERVER] จบแมตช์ด้วยผลนี้ — เรียกได้ครั้งเดียว</summary>
        public void ServerEnd(MatchResult matchResult)
        {
            if (!IsServer || phase.Value != MatchPhase.Playing) return;

            matchResult.bossBestCombo = bossCounter.Best;
            matchResult.redBestCombo = redCounter.Best;
            matchResult.blueBestCombo = blueCounter.Best;
            result.Value = matchResult;
            ultimate.Value = default;
            phase.Value = MatchPhase.Ended;
            Debug.Log($"[Match] 🏁 จบแมตช์ — victory={matchResult.victory} team={matchResult.winningTeam} time={matchResult.time:F2}");
        }

        /// <summary>[SERVER] เวลาที่เล่นมาแล้ว (0 ถ้ายังไม่เริ่ม)</summary>
        public float ElapsedTime() => phase.Value == MatchPhase.Preparing ? 0f : Time.time - startTime;

        /// <summary>[SERVER] Host เล่นด่านเดิมใหม่ — โหลดฉากเดิมซ้ำผ่าน NGO ทุกเครื่องตามมา ทุกระบบรีเซ็ตเอง</summary>
        public void ServerRestart()
        {
            NetworkManager network = NetworkManager.Singleton;
            if (network == null || !network.IsListening || !network.IsServer) return;

            Debug.Log($"[Match] 🔄 Host เล่นใหม่: {gameObject.scene.name}");
            network.SceneManager.LoadScene(gameObject.scene.name, LoadSceneMode.Single);
        }

        /// <summary>[SERVER] Host พาทุกคนกลับล็อบบี้ (ห้องยังอยู่) ไปใช้เงินที่ร้านแล้วเลือกด่านต่อ — ไม่มีฉาก Lobby = กลับเมนู</summary>
        public void ServerReturnEveryoneToLobby()
        {
            NetworkManager network = NetworkManager.Singleton;
            if (network == null || !network.IsListening || !network.IsServer) return;
            if (!Application.CanStreamedLevelBeLoaded(Nsc.Lobby.LobbyDirector.SceneName)) { ServerReturnEveryoneToMenu(); return; }
            network.SceneManager.LoadScene(Nsc.Lobby.LobbyDirector.SceneName, LoadSceneMode.Single);
        }

        /// <summary>[SERVER] Host พาทุกคนกลับฉากเมนู (ห้องยังอยู่)</summary>
        public void ServerReturnEveryoneToMenu()
        {
            NetworkManager network = NetworkManager.Singleton;
            if (network == null || !network.IsListening || !network.IsServer) return;

            if (!Application.CanStreamedLevelBeLoaded(GameScenes.Menu))
            {
                Debug.LogError($"[MatchSession] Menu scene '{GameScenes.Menu}' is not in Build Settings!");
                return;
            }

            Debug.Log($"[MatchSession] 🚪 Host exiting to menu: {GameScenes.Menu}");
            network.SceneManager.LoadScene(GameScenes.Menu, LoadSceneMode.Single);
        }
    }
}

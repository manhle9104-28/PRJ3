using System;
using System.Collections.Generic;
using UnityEngine;

namespace PRJ3.Simulator
{
    /// <summary>
    /// Central runtime state machine for the Goldmoon Media DOOH LED Sales & Hanoi Life Simulator
    /// (Role 1 of 3 co-op roles). Tracks the 30-day calendar, in-game clock, daily checklist,
    /// Tower 789 Floor 18 access, Linh companion state, sales pipeline, 6% commissions, and persistence.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class GoldmoonGameState : MonoBehaviour
    {
        public const int TotalDaysInMonth = 30;
        private const string SavePrefsKey = "PRJ3_GoldmoonGameState_v1";
        private const int MaxStoredLeads = 80;
        private const float HungerDrainPerHour = 4.2f;
        private const float ThirstDrainPerHour = 6.0f;
        private const float FatigueRisePerHour = 4.8f;
        private const float StarvationHealthDrainPerHour = 2.5f;
        private const long HospitalEmergencyFeeVnd = 500000L;

        private static GoldmoonGameState _instance;
        private static bool _isQuitting;

        public static GoldmoonGameState Instance
        {
            get
            {
                if (_isQuitting)
                {
                    return null;
                }

                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<GoldmoonGameState>();
                    if (_instance == null)
                    {
                        var go = new GameObject("GoldmoonGameState");
                        _instance = go.AddComponent<GoldmoonGameState>();
                    }
                }

                return _instance;
            }
        }

        [SerializeField] private bool loadSavedProgressOnAwake;

        private readonly SalesPipelineEngine _pipeline = new SalesPipelineEngine();
        private PlayerRoleType _activeRole = PlayerRoleType.GoldmoonLedSales;
        private int _lastBroadcastMinute = -1;
        private bool _lunchToastShownToday;
        private bool _leaveOfficeToastShownToday;
        private bool _latePickupDialogueShownToday;
        private bool _lateNightReminderShownToday;
        private float _nextSurvivalWarningTime;

        public SalesPipelineEngine Pipeline => _pipeline;

        public PlayerRoleType ActiveRole
        {
            get => _activeRole;
            set
            {
                if (_activeRole == value)
                {
                    return;
                }

                _activeRole = value;
                if (_activeRole == PlayerRoleType.GoldmoonLedSales)
                {
                    RaiseToast("Đã chuyển sang Role 1: Sale LED Goldmoon Media (Tầng 18, Cao ốc 789).");
                }
                else
                {
                    int roleNumber = (int)_activeRole + 1;
                    RaiseToast($"Đã chuyển sang Role {roleNumber}: Chế độ Co-op tự do (kịch bản sẽ cập nhật sau).");
                }

                NotifyStateChanged();
            }
        }

        public int CurrentDay { get; private set; } = 1;
        public float TimeOfDayHours { get; private set; } = 7.0f;
        public bool IsTimePaused { get; set; }

        public bool IsRushHour => TimeOfDayHours >= 17.5f && TimeOfDayHours <= 19.0f;
        public bool IsLunchBreak => TimeOfDayHours >= 12.0f && TimeOfDayHours < 13.5f;
        public bool IsWorkHours => TimeOfDayHours >= 9.0f && TimeOfDayHours < 17.5f;
        public bool IsSleepBlockedHour => TimeOfDayHours >= 23.5f || TimeOfDayHours < 6.5f;

        public bool IsLinhRidingWithPlayer { get; private set; }
        public bool IsOnFloor18 { get; private set; }
        public bool HasFloor18Card { get; private set; }
        public bool HasCccd { get; private set; } = true;

        public float Health { get; private set; } = 100f;
        public float Hunger { get; private set; } = 72f;
        public float Thirst { get; private set; } = 75f;
        public float Fatigue { get; private set; } = 15f;
        public int Energy => Mathf.RoundToInt(Mathf.Clamp(100f - Fatigue, 0f, 100f));
        public int LinhAffection { get; private set; } = 75;
        public long TotalCommissionVnd { get; private set; }
        public int TotalCallsMade { get; private set; }
        public int TotalRejections { get; private set; }
        public int TotalProposalsSent { get; private set; }
        public int PhotosAcceptedCount { get; private set; }

        public bool IsMonthEnded { get; private set; }
        public bool IsFired { get; private set; }

        public DailyChecklist Today { get; private set; } = new DailyChecklist();
        public DayStage CurrentStage { get; private set; } = DayStage.MorningWakeUp;
        public List<SalesLead> Leads { get; } = new List<SalesLead>();
        public List<ActiveLedContract> Contracts { get; } = new List<ActiveLedContract>();

        public event Action StateChanged;
        public event Action<string, string> DialogueRequested;
        public event Action<bool> Floor18TransitionRequested;
        public event Action<string> ToastRequested;
        public event Action<FirstPersonActionAnimType> FirstPersonActionAnimRequested;
        public event Action<float> CrashFeedbackRequested;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            _isQuitting = false;
        }

        private void Awake()
        {
            _isQuitting = false;
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;

            if (Today == null)
            {
                Today = new DailyChecklist();
            }

            if (loadSavedProgressOnAwake && PlayerPrefs.HasKey(SavePrefsKey))
            {
                LoadProgress();
            }
            else
            {
                RecomputeStage();
                _lastBroadcastMinute = GetTotalMinutes();
            }

            Floor18TeleportRegistry.EnsureSubscribed();
            if (Application.isPlaying)
            {
                HanoiTimeOfDayLighting.EnsureInstance();
            }
        }

        private void OnApplicationQuit()
        {
            _isQuitting = true;
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void Update()
        {
            if (IsTimePaused || IsMonthEnded)
            {
                return;
            }

            // 1 real second = 1 in-game minute = 1/60 in-game hour.
            float deltaHours = Time.deltaTime / 60f;
            TimeOfDayHours += deltaHours;
            if (TimeOfDayHours >= 23.95f)
            {
                TimeOfDayHours = 23.95f;
                if (!_lateNightReminderShownToday)
                {
                    _lateNightReminderShownToday = true;
                    RaiseToast("Đã gần nửa đêm (23:57)! Hãy về giường ngủ để sang ngày mới.");
                }
            }

            // Realistic time-based survival drain
            Hunger = Mathf.Clamp(Hunger - HungerDrainPerHour * deltaHours, 0f, 100f);
            Thirst = Mathf.Clamp(Thirst - ThirstDrainPerHour * deltaHours, 0f, 100f);
            Fatigue = Mathf.Clamp(Fatigue + FatigueRisePerHour * deltaHours, 0f, 100f);

            if (Hunger <= 5f || Thirst <= 5f)
            {
                Health = Mathf.Clamp(Health - StarvationHealthDrainPerHour * deltaHours, 0f, 100f);

                if (Time.unscaledTime >= _nextSurvivalWarningTime)
                {
                    _nextSurvivalWarningTime = Time.unscaledTime + 20f;
                    if (Hunger <= 5f && Thirst <= 5f)
                    {
                        RaiseToast("Cảnh báo: Đang rất đói & khát! Máu đang giảm — hãy ăn uống ngay!");
                    }
                    else if (Hunger <= 5f)
                    {
                        RaiseToast("Cảnh báo: Bụng đói cồn cào! Máu đang giảm — hãy ăn gì đó ngay!");
                    }
                    else
                    {
                        RaiseToast("Cảnh báo: Khát khô cổ! Máu đang giảm — hãy uống nước ngay!");
                    }
                }

                if (Health <= 0f)
                {
                    TriggerHospitalEmergency(fromCrash: false);
                    return;
                }
            }

            CheckTimeMilestones();

            DayStage previousStage = CurrentStage;
            RecomputeStage();

            int currentMinute = GetTotalMinutes();
            if (currentMinute != _lastBroadcastMinute || previousStage != CurrentStage)
            {
                _lastBroadcastMinute = currentMinute;
                NotifyStateChanged();
            }
        }

        public string GetFormattedTime()
        {
            int totalMinutes = GetTotalMinutes();
            int hours = totalMinutes / 60;
            int minutes = totalMinutes % 60;
            return $"{hours:00}:{minutes:00}";
        }

        public string GetCurrentObjectiveText()
        {
            if (IsMonthEnded)
            {
                return IsFired
                    ? "Hết 30 ngày: Chưa đạt KPI (0/1 hợp đồng) — Bị đuổi việc"
                    : $"Hoàn thành tháng! {Contracts.Count} HĐ • Hoa hồng {SalesPipelineEngine.FormatVndShort(TotalCommissionVnd)}";
            }

            if (_activeRole != PlayerRoleType.GoldmoonLedSales)
            {
                return $"Co-op tự do (Role {(int)_activeRole + 1}) — Đổi về Role 1 để làm Sale LED Goldmoon";
            }

            bool hasLeftHomeForCommute =
                Today.DroppedLinhAtDinhThon ||
                Today.ExchangedCccdForCard18 ||
                Today.CheckedInFingerprint ||
                IsOnFloor18 ||
                HasFloor18Card;

            if (!hasLeftHomeForCommute && TimeOfDayHours < 17.0f)
            {
                if (!Today.AteMorningSausage)
                {
                    return "Ăn xúc xích Linh nấu tại bàn ăn";
                }

                if (!Today.BrushedAndWashed)
                {
                    return "Đánh răng & rửa mặt buổi sáng";
                }
            }

            if (!Today.DroppedLinhAtDinhThon && !Today.ExchangedCccdForCard18 && !IsOnFloor18 && TimeOfDayHours < 17.0f)
            {
                return "Chở Linh bằng xe máy ra Đình Thôn";
            }

            bool isEveningPhase = TimeOfDayHours >= 17.5f || Today.CheckedOutFingerprint;
            if (isEveningPhase)
            {
                if (IsOnFloor18 && Today.CheckedInFingerprint && !Today.CheckedOutFingerprint)
                {
                    return "Chấm công vân tay tan ca tại tầng 18";
                }

                if (IsOnFloor18)
                {
                    return "Đi thang máy từ tầng 18 xuống sảnh tầng 1";
                }

                if (HasFloor18Card)
                {
                    return "Trả thẻ tầng 18 lấy lại CCCD tại Lễ tân 789";
                }

                if (!Today.PickedUpLinh && (Today.DroppedLinhAtDinhThon || TimeOfDayHours >= 17.5f))
                {
                    return IsRushHour
                        ? "Đón Linh tại Đình Thôn (Đang tắc đường giờ cao điểm!)"
                        : "Đón Linh tại Đình Thôn về nhà";
                }

                if (!Today.CookedDinner)
                {
                    return "Về nhà nấu bữa tối cùng Linh";
                }

                if (!Today.Showered)
                {
                    return "Đi tắm rửa thư giãn sau ngày làm việc";
                }

                if (!Today.AteDinner)
                {
                    return "Ăn cơm tối cùng Linh";
                }

                if (!Today.WashedDishes)
                {
                    return "Rửa bát đĩa gọn gàng giúp Linh";
                }

                return "Lên giường đi ngủ để sang ngày mới";
            }

            // Workday phase before 17:30
            if (!Today.CheckedInFingerprint)
            {
                if (!HasFloor18Card)
                {
                    return "Tới Cao ốc 789 (147 Hoàng Quốc Việt) đổi CCCD lấy thẻ tầng 18";
                }

                if (!IsOnFloor18)
                {
                    return "Đi thang máy lên tầng 18 — Văn phòng Goldmoon Media";
                }

                return "Chấm công vân tay đầu giờ tại Goldmoon Media";
            }

            if (IsLunchBreak && !Today.AteLunchOrRested)
            {
                return "Giờ nghỉ trưa (12:00–13:30): Ăn trưa & nghỉ ngơi nạp năng lượng";
            }

            ActiveLedContract pendingPhoto = GetAnyPendingPhotoTask();
            if (pendingPhoto != null)
            {
                LedScreenInfo screen = SalesPipelineEngine.GetLedScreenInfo(pendingPhoto.ScreenId);
                return IsOnFloor18
                    ? $"Xuống tầng 1 đi chụp ảnh nghiệm thu LED {screen.DisplayName}"
                    : $"Ra màn LED {screen.DisplayName} chụp ảnh nghiệm thu gửi Zalo khách";
            }

            SalesLead meetingLead = GetBookableMeetingLeadNow();
            if (meetingLead != null)
            {
                return IsOnFloor18
                    ? $"Xuống tầng 1 ra Quán Cafe gặp {meetingLead.ContactName} chốt HĐ"
                    : $"Gặp {meetingLead.ContactName} ({meetingLead.CompanyName}) tại Quán Cafe ký HĐ LED";
            }

            if (!HasFloor18Card && !IsOnFloor18)
            {
                return "Đổi CCCD lấy thẻ tầng 18 để quay lại văn phòng Goldmoon";
            }

            if (!IsOnFloor18)
            {
                return "Đi thang máy lên tầng 18 mở Laptop Goldmoon làm việc";
            }

            return Contracts.Count < 1
                ? "Mở Laptop Goldmoon tìm khách, gọi cold-call & chốt ≥1 HĐ LED trong tháng"
                : $"Mở Laptop Goldmoon chốt thêm HĐ LED (Đã có {Contracts.Count} HĐ • Com 6%: {SalesPipelineEngine.FormatVndShort(TotalCommissionVnd)})";
        }

        public StationType GetPrimaryObjectiveStation()
        {
            if (IsMonthEnded)
            {
                return StationType.Bed;
            }

            bool hasLeftHomeForCommute =
                Today.DroppedLinhAtDinhThon ||
                Today.ExchangedCccdForCard18 ||
                Today.CheckedInFingerprint ||
                IsOnFloor18 ||
                HasFloor18Card;

            if (!hasLeftHomeForCommute && TimeOfDayHours < 17.0f)
            {
                if (!Today.AteMorningSausage)
                {
                    return StationType.KitchenStove;
                }

                if (!Today.BrushedAndWashed)
                {
                    return StationType.BathroomSink;
                }
            }

            if (!Today.DroppedLinhAtDinhThon && !Today.ExchangedCccdForCard18 && !IsOnFloor18 && TimeOfDayHours < 17.0f)
            {
                return StationType.DinhThonStop;
            }

            bool isEveningPhase = TimeOfDayHours >= 17.5f || Today.CheckedOutFingerprint;
            if (isEveningPhase)
            {
                if (IsOnFloor18 && Today.CheckedInFingerprint && !Today.CheckedOutFingerprint)
                {
                    return StationType.FingerprintScanner;
                }

                if (IsOnFloor18)
                {
                    return StationType.Elevator18ToGround;
                }

                if (HasFloor18Card)
                {
                    return StationType.Tower789Reception;
                }

                if (!Today.PickedUpLinh && (Today.DroppedLinhAtDinhThon || TimeOfDayHours >= 17.5f))
                {
                    return StationType.DinhThonStop;
                }

                if (!Today.CookedDinner)
                {
                    return StationType.KitchenStove;
                }

                if (!Today.Showered)
                {
                    return StationType.BathroomSink;
                }

                if (!Today.AteDinner)
                {
                    return StationType.DiningTable;
                }

                if (!Today.WashedDishes)
                {
                    return StationType.DishSink;
                }

                return StationType.Bed;
            }

            if (!Today.CheckedInFingerprint)
            {
                if (!HasFloor18Card)
                {
                    return StationType.Tower789Reception;
                }

                if (!IsOnFloor18)
                {
                    return StationType.ElevatorGroundTo18;
                }

                return StationType.FingerprintScanner;
            }

            if (IsLunchBreak && !Today.AteLunchOrRested)
            {
                return IsOnFloor18 ? StationType.Elevator18ToGround : StationType.ClientMeetingCafe;
            }

            if (GetAnyPendingPhotoTask() != null)
            {
                return IsOnFloor18 ? StationType.Elevator18ToGround : StationType.LedBillboard;
            }

            if (GetBookableMeetingLeadNow() != null)
            {
                return IsOnFloor18 ? StationType.Elevator18ToGround : StationType.ClientMeetingCafe;
            }

            if (!HasFloor18Card && !IsOnFloor18)
            {
                return StationType.Tower789Reception;
            }

            if (!IsOnFloor18)
            {
                return StationType.ElevatorGroundTo18;
            }

            return StationType.GoldmoonLaptopDesk;
        }

        public void PerformMorningSausage()
        {
            if (IsMonthEnded)
            {
                return;
            }

            if (Today.AteMorningSausage)
            {
                RaiseToast("Bạn đã ăn sáng xúc xích Linh nấu rồi!");
                return;
            }

            Today.AteMorningSausage = true;
            AdvanceTimeMinutes(15);
            AdjustHunger(35f);
            AdjustFatigue(-6f);
            AdjustLinhAffection(2);
            FirstPersonActionAnimRequested?.Invoke(FirstPersonActionAnimType.EatSausage);

            if (Today.IsMorningRoutineComplete && !Today.DroppedLinhAtDinhThon)
            {
                IsLinhRidingWithPlayer = true;
                RaiseDialogue("Linh", "Ăn ngon không anh? Xong hết rồi mình ra lấy xe máy đưa em qua Đình Thôn nhé!");
            }
            else
            {
                RaiseDialogue("Linh", "Anh ăn xúc xích nóng đi rồi vào đánh răng rửa mặt nhé, xong đưa em ra Đình Thôn với!");
            }

            RaiseToast("Đã ăn sáng xúc xích Linh nấu (+35% Đói, -6% Mệt).");
            RecomputeStage();
            NotifyStateChanged();
        }

        public void PerformBrushWash()
        {
            if (IsMonthEnded)
            {
                return;
            }

            if (Today.BrushedAndWashed)
            {
                RaiseToast("Bạn đã đánh răng rửa mặt sáng nay rồi!");
                return;
            }

            Today.BrushedAndWashed = true;
            AdvanceTimeMinutes(10);
            AdjustFatigue(-10f);
            AdjustThirst(8f);
            FirstPersonActionAnimRequested?.Invoke(FirstPersonActionAnimType.BrushAndWash);

            if (Today.IsMorningRoutineComplete && !Today.DroppedLinhAtDinhThon)
            {
                IsLinhRidingWithPlayer = true;
                RaiseDialogue("Linh", "Em chuẩn bị xong rồi anh ơi! Ra lấy xe máy chở em qua Đình Thôn nhé.");
            }
            else
            {
                RaiseDialogue("Linh", "Đánh răng xong ra ăn xúc xích em rán sẵn cho nóng nha anh!");
            }

            RaiseToast("Đã đánh răng & rửa mặt sạch sẽ (-10% Mệt, +8% Khát).");
            RecomputeStage();
            NotifyStateChanged();
        }

        public void PerformDrinkWater()
        {
            if (IsMonthEnded)
            {
                return;
            }

            AdjustThirst(45f);
            AdjustFatigue(-5f);
            AdvanceTimeMinutes(2);
            RaiseToast("Đã uống nước mát giải khát (+45% Khát)");
            RecomputeStage();
            NotifyStateChanged();
        }

        /// <summary>
        /// Applies scooter crash impact damage based on collision speed, triggers HUD crash flash,
        /// and evacuates the player to Bệnh viện 19-8 if Health drops to 0.
        /// </summary>
        public void ApplyScooterCrashDamage(float impactSpeedKmh)
        {
            if (IsMonthEnded)
            {
                return;
            }

            float damage = Mathf.Clamp((impactSpeedKmh - 18f) * 0.85f, 10f, 38f);
            float damageNorm = Mathf.Clamp01(damage / 38f);

            Health = Mathf.Clamp(Health - damage, 0f, 100f);
            Fatigue = Mathf.Clamp(Fatigue + 8f, 0f, 100f);

            CrashFeedbackRequested?.Invoke(damageNorm);
            RaiseToast($"Ngã xe! Mất {Mathf.RoundToInt(damage)} máu (Còn {Mathf.RoundToInt(Health)}% Máu).");

            if (Health <= 0f)
            {
                TriggerHospitalEmergency(fromCrash: true);
                return;
            }

            RecomputeStage();
            NotifyStateChanged();
        }

        public void PerformDropOffLinhAtDinhThon()
        {
            if (IsMonthEnded)
            {
                return;
            }

            if (Today.DroppedLinhAtDinhThon)
            {
                RaiseToast("Bạn đã đưa Linh tới Đình Thôn rồi.");
                return;
            }

            Today.DroppedLinhAtDinhThon = true;
            IsLinhRidingWithPlayer = false;
            AdvanceTimeMinutes(10);

            if (TimeOfDayHours <= 8.5f)
            {
                AdjustLinhAffection(3);
                RaiseDialogue("Linh", "Cảm ơn anh chở em tới đúng giờ nhé! Chiều tan làm 17h30 nhớ qua Đình Thôn đón em nha, đường giờ đó tắc lắm!");
            }
            else
            {
                AdjustLinhAffection(1);
                RaiseDialogue("Linh", "Em vào làm đây, anh chạy thẳng tới Cao ốc 789 Hoàng Quốc Việt kẻo muộn chấm công nhé!");
            }

            RaiseToast("Đã đưa Linh tới Đình Thôn. Tiếp theo: Chạy tới Cao ốc 789 (147 Hoàng Quốc Việt).");
            RecomputeStage();
            NotifyStateChanged();
        }

        public void PerformExchangeCccdAtReception()
        {
            if (IsMonthEnded)
            {
                return;
            }

            if (!HasFloor18Card)
            {
                HasCccd = false;
                HasFloor18Card = true;
                Today.ExchangedCccdForCard18 = true;
                AdvanceTimeMinutes(5);
                RaiseDialogue("Lễ tân 789", "Chào anh, em giữ CCCD nhé. Đây là thẻ thang máy tầng 18 Goldmoon Media, chiều về anh nhớ trả thẻ lấy lại CCCD nha!");
                RaiseToast("Đã đổi CCCD lấy thẻ thang máy tầng 18.");
            }
            else
            {
                HasFloor18Card = false;
                HasCccd = true;
                Today.ReturnedCardForCccd = true;
                AdvanceTimeMinutes(5);
                RaiseDialogue("Lễ tân 789", "Em nhận lại thẻ tầng 18 rồi ạ. Gửi lại CCCD cho anh, chúc anh về nhà bình an!");
                RaiseToast("Đã trả thẻ tầng 18 và nhận lại CCCD.");
            }

            RecomputeStage();
            NotifyStateChanged();
        }

        public void PerformUseElevator(bool goingUpTo18)
        {
            if (IsMonthEnded)
            {
                return;
            }

            Floor18TeleportRegistry.EnsureSubscribed();

            if (goingUpTo18)
            {
                if (!HasFloor18Card)
                {
                    const string noCardWarning = "Bạn cần ra Quầy Lễ Tân bên cạnh đổi CCCD lấy thẻ tầng 18 trước!";
                    RaiseDialogue("Lễ tân 789", noCardWarning);
                    RaiseToast(noCardWarning);
                    return;
                }

                IsOnFloor18 = true;
                AdvanceTimeMinutes(3);
                Floor18TransitionRequested?.Invoke(true);
                Floor18TeleportRegistry.EnsurePlayerOnExpectedFloor(true);
                RaiseToast("Thang máy Cao ốc 789 → Tầng 18 (Goldmoon Media).");
            }
            else
            {
                IsOnFloor18 = false;
                AdvanceTimeMinutes(3);
                Floor18TransitionRequested?.Invoke(false);
                Floor18TeleportRegistry.EnsurePlayerOnExpectedFloor(false);

                if (TimeOfDayHours >= 17.5f && Today.CheckedInFingerprint && !Today.CheckedOutFingerprint)
                {
                    RaiseToast("Đã xuống sảnh tầng 1. Lưu ý: Bạn chưa chấm công vân tay tan ca!");
                }
                else
                {
                    RaiseToast("Thang máy → Sảnh tầng 1 Cao ốc 789.");
                }
            }

            RecomputeStage();
            NotifyStateChanged();
        }

        public void PerformFingerprintScan()
        {
            if (IsMonthEnded)
            {
                return;
            }

            if (!IsOnFloor18)
            {
                RaiseToast("Hãy lên tầng 18 văn phòng Goldmoon Media để chấm công vân tay.");
                return;
            }

            if (!Today.CheckedInFingerprint)
            {
                Today.CheckedInFingerprint = true;
                AdvanceTimeMinutes(2);

                if (TimeOfDayHours <= 9.05f)
                {
                    RaiseDialogue("Quản lý Goldmoon", "Chấm công đúng giờ lắm! Ngồi vào laptop quét khách tiềm năng, gọi cold-call và nhớ KPI ít nhất 1 hợp đồng LED trong tháng nhé!");
                    RaiseToast("Đã chấm công vân tay vào ca ĐÚNG GIỜ!");
                }
                else
                {
                    RaiseDialogue("Quản lý Goldmoon", "Nay hơi muộn chút nhé! Vào bàn bật laptop Goldmoon gọi khách ngay để kịp chỉ tiêu tháng.");
                    RaiseToast("Đã chấm công vân tay vào ca (sau 09:00).");
                }
            }
            else if (!Today.CheckedOutFingerprint)
            {
                if (TimeOfDayHours < 17.0f)
                {
                    RaiseDialogue("Máy chấm công", "Chưa tới giờ tan ca (17:30). Nếu đi gặp khách hoặc chụp nghiệm thu LED, bạn cứ đi thang máy xuống thẳng nhé!");
                    RaiseToast("Chưa tới giờ tan ca 17:30.");
                    return;
                }

                Today.CheckedOutFingerprint = true;
                AdvanceTimeMinutes(2);
                RaiseDialogue("Đồng nghiệp Goldmoon", "Tan ca rồi! Xuống trả thẻ lấy CCCD rồi chạy nhanh qua Đình Thôn đón Linh đi, tầm này kẹt xe kinh khủng!");
                RaiseToast("Đã chấm công vân tay tan ca!");
            }
            else
            {
                RaiseToast("Hôm nay bạn đã chấm công vào và ra đầy đủ rồi.");
                return;
            }

            RecomputeStage();
            NotifyStateChanged();
        }

        public void PerformLunchRest()
        {
            if (IsMonthEnded)
            {
                return;
            }

            if (Today.AteLunchOrRested)
            {
                RaiseToast("Bạn đã ăn trưa & nghỉ ngơi hôm nay rồi.");
                return;
            }

            if (TimeOfDayHours < 11.25f)
            {
                RaiseToast("Chưa tới giờ nghỉ trưa (12:00–13:30). Làm việc thêm một chút nhé!");
                return;
            }

            Today.AteLunchOrRested = true;
            if (TimeOfDayHours < 13.5f)
            {
                TimeOfDayHours = Mathf.Max(TimeOfDayHours + 0.75f, 13.5f);
            }
            else
            {
                AdvanceTimeMinutes(30);
            }

            AdjustHunger(40f);
            AdjustThirst(30f);
            AdjustFatigue(-32f);
            AdjustHealth(10f);
            RaiseDialogue("Đồng nghiệp Goldmoon", "Ăn trưa với chợp mắt 30 phút ở văn phòng tỉnh táo hẳn! Vào ca chiều chiến tiếp chốt deal LED nào!");
            RaiseToast("Đã ăn trưa & nghỉ trưa (+40% Đói, +30% Khát, -32% Mệt, +10% Máu).");
            RecomputeStage();
            NotifyStateChanged();
        }

        public void PerformPickUpLinhAtDinhThon()
        {
            if (IsMonthEnded)
            {
                return;
            }

            if (Today.PickedUpLinh)
            {
                RaiseToast("Bạn đã đón Linh rồi, chở Linh về nhà nấu cơm tối thôi!");
                return;
            }

            if (TimeOfDayHours < 16.5f && !Today.CheckedOutFingerprint)
            {
                RaiseToast("Chưa tới giờ tan làm chiều để đón Linh (từ 17:00 trở đi).");
                return;
            }

            Today.PickedUpLinh = true;
            IsLinhRidingWithPlayer = true;
            AdvanceTimeMinutes(10);

            if (TimeOfDayHours <= 18.25f)
            {
                AdjustLinhAffection(4);
                RaiseDialogue("Linh", "Anh tới nhanh thế! Đường giờ tan tầm đông nghịt luôn, mình chạy cẩn thận về nhà nấu cơm tối nha anh!");
            }
            else if (TimeOfDayHours <= 19.5f)
            {
                AdjustLinhAffection(2);
                RaiseDialogue("Linh", "Đường từ 789 về Đình Thôn tắc cứng hả anh? Thôi lên xe về nhà tắm rửa ăn tối cho đỡ mệt nhé!");
            }
            else
            {
                AdjustLinhAffection(-3);
                RaiseDialogue("Linh", "Hôm nay anh đón em hơi muộn đấy nhé... Đói bụng lắm rồi, về nhà nhanh anh ơi!");
            }

            RaiseToast("Đã đón Linh lên xe! Chạy về nhà chuẩn bị bữa tối.");
            RecomputeStage();
            NotifyStateChanged();
        }

        public void PerformCookDinner()
        {
            if (IsMonthEnded)
            {
                return;
            }

            if (TimeOfDayHours < 16.5f && !Today.PickedUpLinh)
            {
                RaiseToast("Chưa tới buổi tối để nấu cơm chiều.");
                return;
            }

            if (Today.CookedDinner)
            {
                RaiseToast("Bữa tối đã nấu xong nóng hổi rồi!");
                return;
            }

            IsLinhRidingWithPlayer = false;
            Today.CookedDinner = true;
            AdvanceTimeMinutes(35);
            AdjustFatigue(5f);
            AdjustLinhAffection(3);

            RaiseDialogue("Linh", "Thơm quá anh ơi! Canh chua với thịt rang cháy cạnh xong rồi, anh đi tắm đi rồi ra ăn cơm cho mát!");
            RaiseToast("Đã nấu bữa tối cùng Linh (+3 thiện cảm).");
            RecomputeStage();
            NotifyStateChanged();
        }

        public void PerformShower()
        {
            if (IsMonthEnded)
            {
                return;
            }

            if (TimeOfDayHours < 16.5f && !Today.PickedUpLinh && !Today.CookedDinner)
            {
                RaiseToast("Buổi tối đi làm về hãy tắm rửa thư giãn nhé.");
                return;
            }

            if (Today.Showered)
            {
                RaiseToast("Bạn đã tắm rửa sạch sẽ tối nay rồi.");
                return;
            }

            IsLinhRidingWithPlayer = false;
            Today.Showered = true;
            AdvanceTimeMinutes(20);
            AdjustFatigue(-20f);
            AdjustHealth(8f);

            RaiseToast("Tắm nước ấm xong sảng khoái hẳn (-20% Mệt, +8% Máu)!");
            RecomputeStage();
            NotifyStateChanged();
        }

        public void PerformEatDinner()
        {
            if (IsMonthEnded)
            {
                return;
            }

            if (!Today.CookedDinner)
            {
                RaiseToast("Chưa nấu cơm tối! Ra bếp nấu bữa tối cùng Linh trước nhé.");
                return;
            }

            if (Today.AteDinner)
            {
                RaiseToast("Hai người đã ăn cơm tối no nê rồi!");
                return;
            }

            IsLinhRidingWithPlayer = false;
            Today.AteDinner = true;
            AdvanceTimeMinutes(30);
            AdjustHunger(50f);
            AdjustThirst(25f);
            AdjustFatigue(-15f);
            AdjustHealth(15f);
            AdjustLinhAffection(3);

            RaiseDialogue("Linh", "Cơm nhà vẫn ngon nhất anh nhỉ! Hôm nay gọi khách sale LED có nhiều đơn tiềm năng không? Ăn xong rửa bát rồi nghỉ sớm nhé.");
            RaiseToast("Đã ăn cơm tối cùng Linh (+50% Đói, +25% Khát, -15% Mệt, +15% Máu).");
            RecomputeStage();
            NotifyStateChanged();
        }

        public void PerformWashDishes()
        {
            if (IsMonthEnded)
            {
                return;
            }

            if (!Today.AteDinner)
            {
                RaiseToast("Chưa ăn tối nên chưa có bát đĩa để rửa!");
                return;
            }

            if (Today.WashedDishes)
            {
                RaiseToast("Bát đĩa đã rửa sạch bong rồi!");
                return;
            }

            IsLinhRidingWithPlayer = false;
            Today.WashedDishes = true;
            AdvanceTimeMinutes(15);
            AdjustFatigue(3f);
            AdjustLinhAffection(4);

            RaiseDialogue("Linh", "Cảm ơn anh rửa bát giúp em nha! Cả ngày chạy ngoài đường mệt rồi, lên giường nghỉ ngơi chuẩn bị cho ngày mai thôi.");
            RaiseToast("Đã rửa bát gọn gàng (+4 thiện cảm). Có thể lên giường đi ngủ qua ngày mới!");
            RecomputeStage();
            NotifyStateChanged();
        }

        public void PerformSleepNextDay()
        {
            if (IsMonthEnded)
            {
                RaiseToast("Tháng làm việc đã kết thúc! Hãy xem tổng kết hoặc bắt đầu tháng mới.");
                return;
            }

            bool canSleep = TimeOfDayHours >= 19.5f || Today.WashedDishes || Energy <= 15 || Fatigue >= 85f || Today.CheckedOutFingerprint;
            if (!canSleep)
            {
                RaiseToast("Vẫn đang ban ngày! Hãy hoàn thành công việc ở Goldmoon Media rồi tối về ngủ nhé.");
                return;
            }

            if (CurrentDay >= TotalDaysInMonth)
            {
                IsMonthEnded = true;
                IsTimePaused = true;
                IsFired = Contracts.Count < 1;
                CurrentStage = DayStage.MonthEnded;

                if (IsFired)
                {
                    RaiseDialogue(
                        "Giám đốc Goldmoon Media",
                        "Hết 30 ngày nhưng bạn chưa chốt được hợp đồng LED nào (0/1). Rất tiếc công ty buộc phải chấm dứt hợp đồng lao động.");
                    RaiseToast("HẾT THÁNG: BỊ ĐUỔI VIỆC (0/1 hợp đồng LED).");
                }
                else
                {
                    RaiseDialogue(
                        "Giám đốc Goldmoon Media",
                        $"Xuất sắc! Tháng này bạn chốt được {Contracts.Count} hợp đồng LED, tổng hoa hồng 6% là {SalesPipelineEngine.FormatVnd(TotalCommissionVnd)}. Chúc mừng đạt KPI Goldmoon Media!");
                    RaiseToast($"CHÚC MỪNG HOÀN THÀNH KPI! Tổng hoa hồng 6%: {SalesPipelineEngine.FormatVnd(TotalCommissionVnd)}.");
                }

                SaveProgress();
                NotifyStateChanged();
                return;
            }

            bool wasOnFloor18 = IsOnFloor18;
            CurrentDay++;
            TimeOfDayHours = 7.0f;
            Today.ResetForNewDay();
            IsLinhRidingWithPlayer = false;
            IsOnFloor18 = false;
            HasFloor18Card = false;
            HasCccd = true;
            Fatigue = 10f;
            Health = Mathf.Min(100f, Health + 35f);
            Hunger = 70f;
            Thirst = 72f;
            ResetDailyReminderFlags();

            // Roll forward any pending booked meetings from earlier days so the player never loses a warm client.
            for (int i = 0; i < Leads.Count; i++)
            {
                SalesLead lead = Leads[i];
                if (lead != null && lead.Status == LeadStatus.MeetingBooked && lead.MeetingDay < CurrentDay)
                {
                    lead.MeetingDay = CurrentDay;
                }
            }

            if (wasOnFloor18)
            {
                Floor18TransitionRequested?.Invoke(false);
                Floor18TeleportRegistry.EnsurePlayerOnExpectedFloor(false);
            }

            RaiseDialogue("Linh", $"Chào buổi sáng ngày {CurrentDay}/{TotalDaysInMonth} anh ơi! Em rán xúc xích xong rồi, dậy ăn sáng nhé!");
            RaiseToast($"Ngày {CurrentDay}/{TotalDaysInMonth} — 07:00. Ngủ ngon hồi phục thể lực!");
            SaveProgress();
            RecomputeStage();
            _lastBroadcastMinute = GetTotalMinutes();
            NotifyStateChanged();
        }

        public SalesLead[] ResearchIndustryLeads(IndustryType industry, string channel)
        {
            if (IsMonthEnded)
            {
                return Array.Empty<SalesLead>();
            }

            SalesLead[] generated = _pipeline.GenerateLeads(industry, channel, 4);
            for (int i = 0; i < generated.Length; i++)
            {
                Leads.Insert(0, generated[i]);
            }

            TrimStoredLeadsIfNeeded();
            AdvanceTimeMinutes(10);
            AdjustFatigue(3.5f);

            string industryName = SalesPipelineEngine.GetIndustryNameVi(industry);
            RaiseToast($"Quét {channel}: tìm thấy {generated.Length} liên hệ ngành {industryName}!");
            RecomputeStage();
            NotifyStateChanged();
            return generated;
        }

        public bool CallLead(string leadId, out string reply)
        {
            SalesLead lead = FindLeadById(leadId);
            if (lead == null)
            {
                reply = "Không tìm thấy khách hàng trong danh sách.";
                return false;
            }

            if (lead.Status == LeadStatus.CalledRejected || lead.Status == LeadStatus.Lost)
            {
                reply = "Khách này đã từ chối rồi — gọi số tiếp theo nhé!";
                return false;
            }

            if (lead.Status != LeadStatus.Discovered)
            {
                reply = string.IsNullOrEmpty(lead.LastReplyText)
                    ? "Khách đã đồng ý nhận báo giá, sang tab Zalo / Email gửi proposal đi!"
                    : lead.LastReplyText;
                return true;
            }

            bool positive = _pipeline.TryColdCall(lead, CalculateMoodBonus(), out reply);
            TotalCallsMade++;
            if (!positive)
            {
                TotalRejections++;
            }

            AdvanceTimeMinutes(5);
            AdjustFatigue(2.5f);

            if (positive)
            {
                string nextChannel = lead.Status == LeadStatus.WantsZalo ? "Zalo" : "Email";
                RaiseToast($"{lead.ContactName} đồng ý nhận báo giá qua {nextChannel}!");
            }
            else
            {
                RaiseToast($"{lead.ContactName} từ chối — dân sale gọi tiếp số khác nào!");
            }

            RecomputeStage();
            NotifyStateChanged();
            return positive;
        }

        public bool SendProposal(
            string leadId,
            LedScreenId screen,
            ContractDuration duration,
            long proposedTotalVnd,
            out string reply)
        {
            SalesLead lead = FindLeadById(leadId);
            if (lead == null)
            {
                reply = "Không tìm thấy khách hàng để gửi báo giá.";
                return false;
            }

            bool booked = _pipeline.SendProposalAndNegotiate(
                lead,
                screen,
                duration,
                proposedTotalVnd,
                CurrentDay,
                TimeOfDayHours,
                out reply);

            TotalProposalsSent++;
            AdvanceTimeMinutes(15);
            AdjustFatigue(3.5f);

            if (booked)
            {
                RaiseDialogue(lead.ContactName, reply);
                RaiseToast($"Đã chốt lịch hẹn gặp {lead.ContactName} tại Quán Cafe!");
            }
            else
            {
                RaiseToast("Khách đang thương lượng giá — điều chỉnh màn LED / gói / chiết khấu rồi gửi lại!");
            }

            RecomputeStage();
            NotifyStateChanged();
            return booked;
        }

        public SalesLead GetBookableMeetingLeadNow()
        {
            if (IsMonthEnded || IsSleepBlockedHour)
            {
                return null;
            }

            for (int i = 0; i < Leads.Count; i++)
            {
                SalesLead lead = Leads[i];
                if (lead != null && lead.Status == LeadStatus.MeetingBooked && !lead.MeetingPitchDone)
                {
                    return lead;
                }
            }

            return null;
        }

        public bool CompleteClientMeeting(
            string leadId,
            int pitchIndex,
            out string outcome,
            out ActiveLedContract signed)
        {
            signed = null;

            if (IsMonthEnded)
            {
                outcome = "Tháng làm việc đã kết thúc.";
                return false;
            }

            if (IsSleepBlockedHour)
            {
                outcome = "Đang là giờ ngủ (23:30–06:30), không thể gặp khách hàng lúc này!";
                RaiseToast(outcome);
                return false;
            }

            SalesLead lead = string.IsNullOrEmpty(leadId) ? GetBookableMeetingLeadNow() : FindLeadById(leadId);
            if (lead == null)
            {
                outcome = "Hiện chưa có lịch hẹn khách hàng nào sẵn sàng.";
                return false;
            }

            bool closed = _pipeline.ResolveClientMeeting(lead, pitchIndex, CalculateMoodBonus(), out outcome, out signed);
            AdvanceTimeMinutes(45);
            AdjustFatigue(5.0f);

            if (closed && signed != null)
            {
                signed.SignedDay = CurrentDay;
                Contracts.Add(signed);
                TotalCommissionVnd += signed.CommissionVnd;

                RaiseDialogue("Khách hàng", outcome);
                RaiseToast($"KÝ HỢP ĐỒNG THÀNH CÔNG! Hoa hồng 6%: +{SalesPipelineEngine.FormatVnd(signed.CommissionVnd)}");
                SaveProgress();
            }
            else
            {
                RaiseDialogue("Khách hàng", outcome);
                RaiseToast("Khách cần thuyết phục thêm — thử lại góc tư vấn khác!");
            }

            RecomputeStage();
            NotifyStateChanged();
            return closed;
        }

        public ActiveLedContract GetPendingPhotoTaskForScreen(LedScreenId screen)
        {
            for (int i = 0; i < Contracts.Count; i++)
            {
                ActiveLedContract contract = Contracts[i];
                if (contract != null &&
                    contract.ScreenId == screen &&
                    contract.NeedsPhotoAcceptance &&
                    !contract.PhotoAcceptanceDone)
                {
                    return contract;
                }
            }

            return null;
        }

        public ActiveLedContract GetAnyPendingPhotoTask()
        {
            for (int i = 0; i < Contracts.Count; i++)
            {
                ActiveLedContract contract = Contracts[i];
                if (contract != null && contract.NeedsPhotoAcceptance && !contract.PhotoAcceptanceDone)
                {
                    return contract;
                }
            }

            return null;
        }

        public bool CompleteLedPhotoAcceptance(LedScreenId screen, out string message)
        {
            ActiveLedContract contract = GetPendingPhotoTaskForScreen(screen);
            if (contract == null)
            {
                message = "Màn LED này hiện không có hợp đồng nào chờ ảnh nghiệm thu.";
                RaiseToast(message);
                return false;
            }

            contract.PhotoAcceptanceDone = true;
            contract.NeedsPhotoAcceptance = false;
            PhotosAcceptedCount++;
            AdvanceTimeMinutes(20);
            AdjustFatigue(4.0f);

            LedScreenInfo screenInfo = SalesPipelineEngine.GetLedScreenInfo(screen);
            message = $"Đã chụp nghiệm thu màn LED {screenInfo.DisplayName} và gửi Zalo cho {contract.ContactName} ({contract.ClientCompany})!";

            RaiseDialogue("Khách hàng", "Cảm ơn em, anh nhận ảnh nghiệm thu LED trên Zalo rồi! Màn hình rất nét và đúng vị trí cam kết.");
            RaiseToast($"Hoàn tất nghiệm thu LED cho {contract.ClientCompany}!");
            SaveProgress();
            RecomputeStage();
            NotifyStateChanged();
            return true;
        }

        public void SkipToNextImportantTime()
        {
            if (IsMonthEnded)
            {
                return;
            }

            float previousHours = TimeOfDayHours;

            if (TimeOfDayHours < 9.0f)
            {
                TimeOfDayHours = 9.0f;
            }
            else if (TimeOfDayHours < 12.0f)
            {
                TimeOfDayHours = 12.0f;
            }
            else if (TimeOfDayHours < 13.5f)
            {
                TimeOfDayHours = 13.5f;
            }
            else if (TimeOfDayHours < 17.5f)
            {
                TimeOfDayHours = 17.5f;
            }
            else if (TimeOfDayHours < 18.25f)
            {
                TimeOfDayHours = 18.25f;
            }
            else if (TimeOfDayHours < 20.0f)
            {
                TimeOfDayHours = 20.0f;
            }
            else if (TimeOfDayHours < 22.0f)
            {
                TimeOfDayHours = 22.0f;
            }
            else
            {
                RaiseToast("Đã tối muộn rồi! Về giường ngủ để qua ngày mới nhé.");
                return;
            }

            float skippedHours = Mathf.Max(0f, TimeOfDayHours - previousHours);
            if (skippedHours > 0f)
            {
                Hunger = Mathf.Clamp(Hunger - HungerDrainPerHour * skippedHours * 0.6f, 8f, 100f);
                Thirst = Mathf.Clamp(Thirst - ThirstDrainPerHour * skippedHours * 0.6f, 8f, 100f);
                Fatigue = Mathf.Clamp(Fatigue + FatigueRisePerHour * skippedHours * 0.6f, 0f, 92f);
            }

            CheckTimeMilestones();
            RecomputeStage();
            _lastBroadcastMinute = GetTotalMinutes();
            RaiseToast($"Đã tua nhanh thời gian tới {GetFormattedTime()}.");
            NotifyStateChanged();
        }

        public void RestartMonth()
        {
            bool wasOnFloor18 = IsOnFloor18;

            CurrentDay = 1;
            TimeOfDayHours = 7.0f;
            IsTimePaused = false;
            IsLinhRidingWithPlayer = false;
            IsOnFloor18 = false;
            HasFloor18Card = false;
            HasCccd = true;
            Health = 100f;
            Hunger = 72f;
            Thirst = 75f;
            Fatigue = 15f;
            LinhAffection = 75;
            TotalCommissionVnd = 0L;
            TotalCallsMade = 0;
            TotalRejections = 0;
            TotalProposalsSent = 0;
            PhotosAcceptedCount = 0;
            IsMonthEnded = false;
            IsFired = false;

            if (Today == null)
            {
                Today = new DailyChecklist();
            }
            else
            {
                Today.ResetForNewDay();
            }

            Leads.Clear();
            Contracts.Clear();
            ResetDailyReminderFlags();

            PlayerPrefs.DeleteKey(SavePrefsKey);
            PlayerPrefs.Save();

            if (wasOnFloor18)
            {
                Floor18TransitionRequested?.Invoke(false);
                Floor18TeleportRegistry.EnsurePlayerOnExpectedFloor(false);
            }

            RecomputeStage();
            _lastBroadcastMinute = GetTotalMinutes();
            RaiseDialogue("Linh", "Tháng mới bắt đầu rồi anh ơi! Dậy ăn xúc xích em nấu rồi đi làm Sale LED Goldmoon thật bùng nổ nhé!");
            RaiseToast("Đã bắt đầu lại Tháng mới — Ngày 1/30 (07:00).");
            NotifyStateChanged();
        }

        public void SaveProgress()
        {
            try
            {
                var payload = new GoldmoonSaveData
                {
                    ActiveRole = (int)_activeRole,
                    CurrentDay = CurrentDay,
                    TimeOfDayHours = TimeOfDayHours,
                    IsLinhRidingWithPlayer = IsLinhRidingWithPlayer,
                    IsOnFloor18 = IsOnFloor18,
                    HasFloor18Card = HasFloor18Card,
                    HasCccd = HasCccd,
                    Energy = Energy,
                    Health = Health,
                    Hunger = Hunger,
                    Thirst = Thirst,
                    Fatigue = Fatigue,
                    HasSurvivalFields = true,
                    LinhAffection = LinhAffection,
                    TotalCommissionVnd = TotalCommissionVnd,
                    TotalCallsMade = TotalCallsMade,
                    TotalRejections = TotalRejections,
                    TotalProposalsSent = TotalProposalsSent,
                    PhotosAcceptedCount = PhotosAcceptedCount,
                    IsMonthEnded = IsMonthEnded,
                    IsFired = IsFired,
                    Today = Today ?? new DailyChecklist(),
                    Leads = new List<SalesLead>(Leads),
                    Contracts = new List<ActiveLedContract>(Contracts)
                };

                string json = JsonUtility.ToJson(payload);
                PlayerPrefs.SetString(SavePrefsKey, json);
                PlayerPrefs.Save();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GoldmoonGameState] SaveProgress failed: {ex.Message}");
            }
        }

        public void LoadProgress()
        {
            if (!PlayerPrefs.HasKey(SavePrefsKey))
            {
                return;
            }

            try
            {
                string json = PlayerPrefs.GetString(SavePrefsKey, string.Empty);
                if (string.IsNullOrEmpty(json))
                {
                    return;
                }

                GoldmoonSaveData payload = JsonUtility.FromJson<GoldmoonSaveData>(json);
                if (payload == null)
                {
                    return;
                }

                _activeRole = Enum.IsDefined(typeof(PlayerRoleType), payload.ActiveRole)
                    ? (PlayerRoleType)payload.ActiveRole
                    : PlayerRoleType.GoldmoonLedSales;
                CurrentDay = Mathf.Clamp(payload.CurrentDay, 1, TotalDaysInMonth);
                TimeOfDayHours = Mathf.Clamp(payload.TimeOfDayHours, 0f, 23.95f);
                IsLinhRidingWithPlayer = payload.IsLinhRidingWithPlayer;
                IsOnFloor18 = payload.IsOnFloor18;
                HasFloor18Card = payload.HasFloor18Card;
                HasCccd = payload.HasCccd;
                if (payload.HasSurvivalFields)
                {
                    Health = Mathf.Clamp(payload.Health, 1f, 100f);
                    Hunger = Mathf.Clamp(payload.Hunger, 0f, 100f);
                    Thirst = Mathf.Clamp(payload.Thirst, 0f, 100f);
                    Fatigue = Mathf.Clamp(payload.Fatigue, 0f, 100f);
                }
                else
                {
                    Health = 100f;
                    Hunger = 72f;
                    Thirst = 75f;
                    Fatigue = Mathf.Clamp(100f - Mathf.Clamp(payload.Energy, 0, 100), 0f, 100f);
                }
                LinhAffection = Mathf.Clamp(payload.LinhAffection, 0, 100);
                TotalCommissionVnd = Math.Max(0L, payload.TotalCommissionVnd);
                TotalCallsMade = Math.Max(0, payload.TotalCallsMade);
                TotalRejections = Math.Max(0, payload.TotalRejections);
                TotalProposalsSent = Math.Max(0, payload.TotalProposalsSent);
                PhotosAcceptedCount = Math.Max(0, payload.PhotosAcceptedCount);
                IsMonthEnded = payload.IsMonthEnded;
                IsFired = payload.IsFired;
                IsTimePaused = IsMonthEnded;
                Today = payload.Today ?? new DailyChecklist();

                Leads.Clear();
                if (payload.Leads != null)
                {
                    Leads.AddRange(payload.Leads);
                }

                Contracts.Clear();
                if (payload.Contracts != null)
                {
                    Contracts.AddRange(payload.Contracts);
                }

                ResetDailyReminderFlags();
                RecomputeStage();
                _lastBroadcastMinute = GetTotalMinutes();
                NotifyStateChanged();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GoldmoonGameState] LoadProgress failed: {ex.Message}");
            }
        }

        private SalesLead FindLeadById(string leadId)
        {
            if (string.IsNullOrEmpty(leadId))
            {
                return null;
            }

            for (int i = 0; i < Leads.Count; i++)
            {
                if (Leads[i] != null && Leads[i].Id == leadId)
                {
                    return Leads[i];
                }
            }

            return null;
        }

        private void AdvanceTimeMinutes(int minutes)
        {
            if (minutes <= 0)
            {
                return;
            }

            TimeOfDayHours = Mathf.Min(23.95f, TimeOfDayHours + (minutes / 60f));
            CheckTimeMilestones();
            _lastBroadcastMinute = GetTotalMinutes();
        }

        private void AdjustEnergy(int delta)
        {
            AdjustFatigue(-delta);
        }

        private void AdjustHealth(float delta)
        {
            Health = Mathf.Clamp(Health + delta, 0f, 100f);
        }

        private void AdjustHunger(float delta)
        {
            Hunger = Mathf.Clamp(Hunger + delta, 0f, 100f);
        }

        private void AdjustThirst(float delta)
        {
            Thirst = Mathf.Clamp(Thirst + delta, 0f, 100f);
        }

        private void AdjustFatigue(float delta)
        {
            Fatigue = Mathf.Clamp(Fatigue + delta, 0f, 100f);
        }

        private void TriggerHospitalEmergency(bool fromCrash)
        {
            if (TimeOfDayHours < 22.0f)
            {
                TimeOfDayHours = Mathf.Min(22.0f, TimeOfDayHours + 2.0f);
            }

            Health = 65f;
            Fatigue = 35f;
            Thirst = 65f;
            Hunger = 65f;
            TotalCommissionVnd = Math.Max(0L, TotalCommissionVnd - HospitalEmergencyFeeVnd);

            string emergencyMsg = fromCrash
                ? "Bạn bị ngã xe kiệt sức và được đưa vào cấp cứu tại Bệnh viện 19-8 (viện phí 500.000 đ). Hãy chạy xe cẩn thận, ăn uống và nghỉ ngơi đầy đủ nhé!"
                : "Bạn bị ngã xe kiệt sức và được đưa vào cấp cứu tại Bệnh viện 19-8 do suy nhược (viện phí 500.000 đ). Hãy nhớ ăn uống đầy đủ nhé!";

            RaiseDialogue("Bệnh viện 19-8", emergencyMsg);
            RaiseToast("Cấp cứu Bệnh viện 19-8 (+2h, -500.000 đ viện phí, hồi 65% Máu).");

            CheckTimeMilestones();
            RecomputeStage();
            _lastBroadcastMinute = GetTotalMinutes();
            NotifyStateChanged();
        }

        private void AdjustLinhAffection(int delta)
        {
            LinhAffection = Mathf.Clamp(LinhAffection + delta, 0, 100);
        }

        private float CalculateMoodBonus()
        {
            float energyFactor = (Energy - 50f) / 50f;          // -1..+1
            float affectionFactor = (LinhAffection - 50f) / 50f; // -1..+1
            return Mathf.Clamp(energyFactor * 0.035f + affectionFactor * 0.025f, -0.05f, 0.06f);
        }

        private int GetTotalMinutes()
        {
            return Mathf.Clamp(Mathf.FloorToInt(TimeOfDayHours * 60f), 0, 23 * 60 + 59);
        }

        private void ResetDailyReminderFlags()
        {
            _lunchToastShownToday = false;
            _leaveOfficeToastShownToday = false;
            _latePickupDialogueShownToday = false;
            _lateNightReminderShownToday = false;
            _nextSurvivalWarningTime = 0f;
        }

        private void CheckTimeMilestones()
        {
            if (IsMonthEnded)
            {
                return;
            }

            if (!_lunchToastShownToday && TimeOfDayHours >= 12.0f && TimeOfDayHours < 13.5f && !Today.AteLunchOrRested)
            {
                _lunchToastShownToday = true;
                RaiseToast("12:00 — Giờ nghỉ trưa (12:00–13:30)! Ăn trưa & nghỉ ngơi nạp năng lượng.");
            }

            if (!_leaveOfficeToastShownToday && TimeOfDayHours >= 17.5f && (IsOnFloor18 || HasFloor18Card))
            {
                _leaveOfficeToastShownToday = true;
                RaiseToast("17:30 — Tan ca! Chấm công vân tay, trả thẻ lấy CCCD rồi đi đón Linh (giờ cao điểm tắc đường!).");
            }

            if (!_latePickupDialogueShownToday &&
                TimeOfDayHours >= 18.25f &&
                Today.DroppedLinhAtDinhThon &&
                !Today.PickedUpLinh)
            {
                _latePickupDialogueShownToday = true;
                RaiseDialogue("Linh", "Anh ơi em đang đợi ở Đình Thôn nè, đường Hoàng Quốc Việt giờ này tắc lắm hả anh?");
            }
        }

        private void RecomputeStage()
        {
            if (IsMonthEnded)
            {
                CurrentStage = DayStage.MonthEnded;
                return;
            }

            bool hasLeftHomeForCommute =
                Today.DroppedLinhAtDinhThon ||
                Today.ExchangedCccdForCard18 ||
                Today.CheckedInFingerprint ||
                IsOnFloor18 ||
                HasFloor18Card;

            if (!hasLeftHomeForCommute && TimeOfDayHours < 17.0f)
            {
                if (!Today.AteMorningSausage && !Today.BrushedAndWashed)
                {
                    CurrentStage = DayStage.MorningWakeUp;
                    return;
                }

                if (!Today.IsMorningRoutineComplete)
                {
                    CurrentStage = DayStage.MorningRoutine;
                    return;
                }
            }

            if (!Today.DroppedLinhAtDinhThon && !Today.ExchangedCccdForCard18 && !IsOnFloor18 && TimeOfDayHours < 17.0f)
            {
                CurrentStage = DayStage.DriveLinhToDinhThon;
                return;
            }

            bool isEveningPhase = TimeOfDayHours >= 17.5f || Today.CheckedOutFingerprint;
            if (isEveningPhase)
            {
                if (IsOnFloor18 || HasFloor18Card)
                {
                    CurrentStage = DayStage.LeaveOfficeAndReturnCard;
                    return;
                }

                if (!Today.PickedUpLinh && (Today.DroppedLinhAtDinhThon || TimeOfDayHours >= 17.5f))
                {
                    CurrentStage = DayStage.RushHourPickupLinh;
                    return;
                }

                if (!Today.IsEveningRoutineComplete)
                {
                    CurrentStage = DayStage.EveningHomeRoutine;
                    return;
                }

                CurrentStage = DayStage.ReadyToSleep;
                return;
            }

            if (!Today.CheckedInFingerprint)
            {
                if (!Today.ExchangedCccdForCard18 && !HasFloor18Card)
                {
                    CurrentStage = DayStage.CommuteToTower789;
                    return;
                }

                if (!HasFloor18Card)
                {
                    CurrentStage = DayStage.ReceptionExchangeId;
                    return;
                }

                if (!IsOnFloor18)
                {
                    CurrentStage = DayStage.TakeElevatorTo18;
                    return;
                }

                CurrentStage = DayStage.CheckInFingerprint;
                return;
            }

            if (IsLunchBreak)
            {
                CurrentStage = DayStage.LunchBreak;
                return;
            }

            CurrentStage = TimeOfDayHours < 12.0f ? DayStage.WorkMorning : DayStage.WorkAfternoon;
        }

        private void TrimStoredLeadsIfNeeded()
        {
            while (Leads.Count > MaxStoredLeads)
            {
                int removeIdx = -1;
                for (int i = Leads.Count - 1; i >= 0; i--)
                {
                    if (Leads[i].Status == LeadStatus.CalledRejected || Leads[i].Status == LeadStatus.Lost)
                    {
                        removeIdx = i;
                        break;
                    }
                }

                if (removeIdx < 0)
                {
                    break;
                }

                Leads.RemoveAt(removeIdx);
            }
        }

        private void NotifyStateChanged()
        {
            StateChanged?.Invoke();
        }

        private void RaiseDialogue(string speaker, string message)
        {
            DialogueRequested?.Invoke(speaker, message);
        }

        private void RaiseToast(string message)
        {
            ToastRequested?.Invoke(message);
        }
    }
}

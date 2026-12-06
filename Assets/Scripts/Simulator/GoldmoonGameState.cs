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
        public const long StartingCashVnd = 1_000_000L;
        public const int MaxFreeLeaveDaysPerMonth = 3;
        private const long ExtraLeavePenaltyVnd = 100_000L;
        private const string SavePrefsKey = "PRJ3_GoldmoonGameState_v1";
        private const int MaxStoredLeads = 80;
        private const int MaxStoredPhoneMessages = 60;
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

        private bool _hasCompletedOpening;

        public bool IsLinhRidingWithPlayer { get; private set; }
        public bool IsOnFloor18 { get; private set; }
        public bool IsOnHomeFloor4 { get; private set; } = true;
        public bool IsInTower789Basement { get; private set; } = false;
        public bool HasFloor18Card { get; private set; }
        public bool HasCccd { get; private set; } = true;
        public bool IsWearingHelmet { get; private set; } = false;
        public bool IsOnApprovedLeaveToday { get; private set; }
        public string LeaveReasonToday { get; private set; } = string.Empty;
        public int LeaveDaysUsedThisMonth { get; private set; }

        public long CashVnd { get; private set; } = StartingCashVnd;
        public long DebtVnd { get; private set; } = 0L;
        public float SavedScooterFuelPercent { get; set; } = 100f;

        public bool HasCompletedOpening
        {
            get => _hasCompletedOpening;
            set
            {
                if (_hasCompletedOpening == value)
                {
                    return;
                }

                _hasCompletedOpening = value;
                NotifyStateChanged();
            }
        }

        public float Health { get; private set; } = 100f;
        public float Hunger { get; private set; } = 72f;
        public float Thirst { get; private set; } = 75f;
        public float Fatigue { get; private set; } = 15f;
        public float Stamina { get; private set; } = 100f;
        public float MaxStamina => 100f + (Mathf.Clamp(FitnessLevel, 1, 5) - 1) * 15f;
        public float StaminaNormalized => MaxStamina > 0.01f ? Mathf.Clamp01(Stamina / MaxStamina) : 0f;
        public int FitnessLevel { get; private set; } = 1;
        public float FitnessExp { get; private set; } = 0f;
        public float FitnessExpForNextLevel => 100f;
        public int GymWorkoutsThisMonth { get; private set; }
        public bool CanJumpWithStamina => Stamina >= 8f;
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
        public List<PhoneMessageEntry> PhoneMessages { get; } = new List<PhoneMessageEntry>();

        public event Action StateChanged;
        public event Action<string, string> DialogueRequested;
        public event Action<bool> Floor18TransitionRequested;
        public event Action<string> ElevatorTransitionRequested;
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

            SeedInitialPhoneMessagesIfEmpty();

            Floor18TeleportRegistry.EnsureSubscribed();
            if (Application.isPlaying)
            {
                HanoiTimeOfDayLighting.EnsureInstance();
                HanoiWeatherAndDayNight.EnsureInstance();
                HanoiPoliceController.EnsureInstance();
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

            // Realistic time-based survival drain (FitnessLevel reduces passive fatigue accumulation by 7% per level above 1)
            float fitnessFatigueScale = Mathf.Max(0.60f, 1f - (Mathf.Clamp(FitnessLevel, 1, 5) - 1) * 0.07f);
            Hunger = Mathf.Clamp(Hunger - HungerDrainPerHour * deltaHours, 0f, 100f);
            Thirst = Mathf.Clamp(Thirst - ThirstDrainPerHour * deltaHours, 0f, 100f);
            Fatigue = Mathf.Clamp(Fatigue + FatigueRisePerHour * fitnessFatigueScale * deltaHours, 0f, 100f);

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

                if (IsOnHomeFloor4)
                {
                    return "Đi thang máy từ Tầng 4 xuống Tầng 1 lấy xe máy chở Linh";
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
                    return IsInTower789Basement
                        ? "Đi thang máy Hầm B1 lên Sảnh Tầng 1 trả thẻ tầng 18"
                        : "Trả thẻ tầng 18 lấy lại CCCD tại Lễ tân 789";
                }

                if (!Today.PickedUpLinh && (Today.DroppedLinhAtDinhThon || TimeOfDayHours >= 17.5f))
                {
                    return IsRushHour
                        ? "Đón Linh tại Đình Thôn (Đang tắc đường giờ cao điểm!)"
                        : "Đón Linh tại Đình Thôn về nhà";
                }

                if (!IsOnHomeFloor4)
                {
                    return "Về Nhà Phú Đô đi thang máy từ Tầng 1 lên phòng trọ Tầng 4";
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
            if (IsOnApprovedLeaveToday && !Today.CheckedInFingerprint)
            {
                ActiveLedContract leavePendingPhoto = GetAnyPendingPhotoTask();
                if (leavePendingPhoto != null)
                {
                    LedScreenInfo screen = SalesPipelineEngine.GetLedScreenInfo(leavePendingPhoto.ScreenId);
                    return IsOnFloor18
                        ? $"Nghỉ phép: Xuống tầng 1 đi chụp ảnh nghiệm thu LED {screen.DisplayName}"
                        : $"Nghỉ phép: Ra màn LED {screen.DisplayName} chụp ảnh nghiệm thu gửi Zalo khách";
                }

                SalesLead leaveMeetingLead = GetBookableMeetingLeadNow();
                if (leaveMeetingLead != null)
                {
                    int round = Math.Max(1, leaveMeetingLead.MeetingRound);
                    return IsOnFloor18
                        ? $"Nghỉ phép: Xuống tầng 1 ra Quán Cafe gặp {leaveMeetingLead.ContactName} (Buổi {round})"
                        : $"Nghỉ phép: Gặp {leaveMeetingLead.ContactName} ({leaveMeetingLead.CompanyName}) tại Quán Cafe — Buổi {round}";
                }

                if (IsOnFloor18)
                {
                    return "Ngày nghỉ phép: Xuống sảnh tầng 1 nghỉ ngơi hoặc tự do tới 17:30 đón Linh";
                }

                if (HasFloor18Card)
                {
                    return IsInTower789Basement
                        ? "Ngày nghỉ phép: Đi thang máy Hầm B1 lên Sảnh Tầng 1 trả thẻ tầng 18"
                        : "Ngày nghỉ phép: Trả thẻ tầng 18 lấy lại CCCD rồi tự do tới 17:30 đón Linh";
                }

                return IsOnHomeFloor4
                    ? "Ngày nghỉ phép: Nghỉ ngơi tại phòng trọ T4 hoặc tự do tới 17:30 đón Linh tại Đình Thôn"
                    : "Ngày nghỉ phép: Tự do dạo phố hoặc về nhà Ngõ 147 nghỉ ngơi tới 17:30 đón Linh";
            }

            if (!Today.CheckedInFingerprint)
            {
                if (IsInTower789Basement)
                {
                    return "Đi thang máy từ Hầm B1 lên Sảnh Tầng 1 Cao ốc 789";
                }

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
                int round = Math.Max(1, meetingLead.MeetingRound);
                return IsOnFloor18
                    ? $"Xuống tầng 1 ra Quán Cafe gặp {meetingLead.ContactName} (Buổi {round})"
                    : $"Gặp {meetingLead.ContactName} ({meetingLead.CompanyName}) tại Quán Cafe — Buổi {round}";
            }

            if (IsInTower789Basement && !IsOnFloor18)
            {
                return "Đi thang máy từ Hầm B1 lên Sảnh Tầng 1 Cao ốc 789";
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

                if (IsOnHomeFloor4)
                {
                    return StationType.HomeElevator4To1;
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
                    return IsInTower789Basement
                        ? StationType.Tower789BasementElevatorUp
                        : StationType.Tower789Reception;
                }

                if (!Today.PickedUpLinh && (Today.DroppedLinhAtDinhThon || TimeOfDayHours >= 17.5f))
                {
                    return StationType.DinhThonStop;
                }

                if (!IsOnHomeFloor4)
                {
                    return StationType.HomeElevator1To4;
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

            if (IsOnApprovedLeaveToday && !Today.CheckedInFingerprint)
            {
                if (GetAnyPendingPhotoTask() != null)
                {
                    return IsOnFloor18 ? StationType.Elevator18ToGround : StationType.LedBillboard;
                }

                if (GetBookableMeetingLeadNow() != null)
                {
                    return IsOnFloor18 ? StationType.Elevator18ToGround : StationType.ClientMeetingCafe;
                }

                if (IsOnFloor18)
                {
                    return StationType.Elevator18ToGround;
                }

                if (HasFloor18Card)
                {
                    return IsInTower789Basement
                        ? StationType.Tower789BasementElevatorUp
                        : StationType.Tower789Reception;
                }

                return IsOnHomeFloor4 ? StationType.Bed : StationType.HomeElevator1To4;
            }

            if (!Today.CheckedInFingerprint)
            {
                if (IsInTower789Basement)
                {
                    return StationType.Tower789BasementElevatorUp;
                }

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

            if (IsInTower789Basement && !IsOnFloor18)
            {
                return StationType.Tower789BasementElevatorUp;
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
            AdjustStamina(18f);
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
            AdjustStamina(12f);
            AdvanceTimeMinutes(2);
            RaiseToast("Đã uống nước mát giải khát (+45% Khát)");
            RecomputeStage();
            NotifyStateChanged();
        }

        public void ShowToast(string message)
        {
            if (!string.IsNullOrEmpty(message))
            {
                RaiseToast(message);
            }
        }

        public void SetWearingHelmet(bool wearing, bool playAnimation = true)
        {
            if (IsWearingHelmet == wearing)
            {
                return;
            }

            IsWearingHelmet = wearing;
            if (playAnimation)
            {
                FirstPersonActionAnimRequested?.Invoke(
                    IsWearingHelmet ? FirstPersonActionAnimType.PutOnHelmet : FirstPersonActionAnimType.TakeOffHelmet);
            }

            RaiseToast(IsWearingHelmet ? "Đã đội mũ bảo hiểm" : "Đã tháo mũ bảo hiểm");
            NotifyStateChanged();
        }

        public void ToggleHelmet()
        {
            SetWearingHelmet(!IsWearingHelmet, playAnimation: true);
        }

        public bool CanRequestMorningLeave(out string reason)
        {
            if (IsMonthEnded)
            {
                reason = "Tháng làm việc đã kết thúc.";
                return false;
            }

            if (IsOnApprovedLeaveToday)
            {
                reason = "Hôm nay bạn đã được duyệt nghỉ phép rồi.";
                return false;
            }

            if (Today != null && Today.CheckedInFingerprint)
            {
                reason = "Bạn đã chấm công vân tay vào làm hôm nay rồi.";
                return false;
            }

            if (TimeOfDayHours >= 10.5f)
            {
                reason = "Đã quá giờ xin nghỉ buổi sáng (trước 10:30).";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        public bool RequestMorningLeave(string rawReason, out string sentMessage, out string managerReply)
        {
            if (!CanRequestMorningLeave(out string denyReason))
            {
                sentMessage = string.Empty;
                managerReply = denyReason;
                RaiseToast(denyReason);
                return false;
            }

            string cleanedReason = string.IsNullOrWhiteSpace(rawReason)
                ? string.Empty
                : rawReason.Trim().TrimEnd('.', ',');
            if (cleanedReason.StartsWith("vì ", StringComparison.OrdinalIgnoreCase))
            {
                cleanedReason = cleanedReason.Substring(3).Trim();
            }

            if (string.IsNullOrWhiteSpace(cleanedReason))
            {
                cleanedReason = "em có việc cá nhân đột xuất";
            }

            sentMessage = $"Dear công ty, em xin nghỉ vì {cleanedReason}, em cảm ơn ạ.";
            AppendPhoneMessageInternal("Mạnh (Sales)", sentMessage, isCoopPeer: false, isCompanyGroup: true);

            IsOnApprovedLeaveToday = true;
            LeaveReasonToday = cleanedReason;
            LeaveDaysUsedThisMonth++;
            AdvanceTimeMinutes(2);

            bool exceededFreeQuota = LeaveDaysUsedThisMonth > MaxFreeLeaveDaysPerMonth;
            if (exceededFreeQuota)
            {
                ApplyFineOrDebtInternal(ExtraLeavePenaltyVnd, out _, out long addedDebt);
                string debtNote = addedDebt > 0L
                    ? $" (ghi nợ {SalesPipelineEngine.FormatVnd(addedDebt)})"
                    : string.Empty;
                managerReply =
                    $"Ok Mạnh nhé, em nghỉ ngơi đi. Nhớ vẫn giữ KPI >= 1 hợp đồng LED trong tháng nhé! " +
                    $"Lưu ý HR: Em đã dùng {LeaveDaysUsedThisMonth}/{MaxFreeLeaveDaysPerMonth} ngày nghỉ trong tháng nên bị trừ 100,000 đ chuyên cần{debtNote}.";
            }
            else
            {
                managerReply =
                    "Ok Mạnh nhé, em nghỉ ngơi đi. Nhớ vẫn giữ KPI >= 1 hợp đồng LED trong tháng nhé!";
            }

            AppendPhoneMessageInternal("Quản lý Goldmoon", managerReply, isCoopPeer: false, isCompanyGroup: true);

            RaiseDialogue("Quản lý Goldmoon", managerReply);
            RaiseToast(exceededFreeQuota
                ? $"Đã duyệt nghỉ phép hôm nay ({LeaveDaysUsedThisMonth}/{MaxFreeLeaveDaysPerMonth} ngày — trừ 100,000 đ chuyên cần)."
                : $"Quản lý Goldmoon đã duyệt nghỉ phép hôm nay ({LeaveDaysUsedThisMonth}/{MaxFreeLeaveDaysPerMonth} ngày miễn phạt)!");

            SaveProgress();
            RecomputeStage();
            NotifyStateChanged();
            return true;
        }

        public void PerformLeaveDayRest()
        {
            if (IsMonthEnded)
            {
                return;
            }

            if (!IsOnApprovedLeaveToday)
            {
                RaiseToast("Hôm nay không phải ngày nghỉ phép.");
                return;
            }

            if (TimeOfDayHours < 17.25f)
            {
                int minutesToAdvance = Mathf.Min(90, Mathf.Max(15, Mathf.FloorToInt((17.25f - TimeOfDayHours) * 60f)));
                AdvanceTimeMinutes(minutesToAdvance);
            }
            else
            {
                AdvanceTimeMinutes(20);
            }

            AdjustFatigue(-35f);
            AdjustHealth(25f);
            AdjustStamina(MaxStamina * 0.5f);
            RaiseDialogue("Linh", "Nghỉ phép ở nhà chợp mắt chút cho lại sức anh nhé! Chiều 17h30 nhớ qua Đình Thôn đón em nha.");
            RaiseToast("Đã nghỉ ngơi hồi sức tại nhà (-35% Mệt, +25% Máu).");
            RecomputeStage();
            NotifyStateChanged();
        }

        public void AddPhoneMessage(string sender, string body, bool isCoopPeer = false, bool isCompanyGroup = false)
        {
            if (!AppendPhoneMessageInternal(sender, body, isCoopPeer, isCompanyGroup))
            {
                return;
            }

            NotifyStateChanged();
        }

        private bool AppendPhoneMessageInternal(string sender, string body, bool isCoopPeer, bool isCompanyGroup)
        {
            if (string.IsNullOrWhiteSpace(body))
            {
                return false;
            }

            PhoneMessages.Add(new PhoneMessageEntry
            {
                Sender = string.IsNullOrWhiteSpace(sender) ? "Hệ thống" : sender,
                Body = body.Trim(),
                TimeText = GetFormattedTime(),
                IsFromCoopPeer = isCoopPeer,
                IsCompanyGroup = isCompanyGroup
            });

            while (PhoneMessages.Count > MaxStoredPhoneMessages)
            {
                PhoneMessages.RemoveAt(0);
            }

            return true;
        }

        public bool TrySpendCash(long amountVnd, out string error)
        {
            if (amountVnd <= 0L)
            {
                error = string.Empty;
                return true;
            }

            if (CashVnd < amountVnd)
            {
                error = $"Không đủ tiền mặt! Cần {SalesPipelineEngine.FormatVnd(amountVnd)} (hiện có {SalesPipelineEngine.FormatVnd(CashVnd)}).";
                RaiseToast(error);
                return false;
            }

            CashVnd -= amountVnd;
            error = string.Empty;
            NotifyStateChanged();
            return true;
        }

        public void PayFineOrIncurDebt(long fineVnd, out long paidCash, out long addedDebt)
        {
            ApplyFineOrDebtInternal(fineVnd, out paidCash, out addedDebt);
            if (fineVnd > 0L)
            {
                NotifyStateChanged();
            }
        }

        private void ApplyFineOrDebtInternal(long fineVnd, out long paidCash, out long addedDebt)
        {
            paidCash = 0L;
            addedDebt = 0L;

            if (fineVnd <= 0L)
            {
                return;
            }

            paidCash = Math.Min(Math.Max(0L, CashVnd), fineVnd);
            CashVnd = Math.Max(0L, CashVnd - paidCash);
            addedDebt = fineVnd - paidCash;
            if (addedDebt > 0L)
            {
                DebtVnd += addedDebt;
            }
        }

        public bool TryRepayDebt(out string feedback)
        {
            if (DebtVnd <= 0L)
            {
                feedback = "Bạn hiện không có khoản nợ nào!";
                RaiseToast(feedback);
                return false;
            }

            if (CashVnd <= 0L)
            {
                feedback = "Chưa có tiền mặt để trả nợ. Hãy chốt hợp đồng LED để nhận hoa hồng 6%!";
                RaiseToast(feedback);
                return false;
            }

            long repay = Math.Min(CashVnd, DebtVnd);
            CashVnd -= repay;
            DebtVnd -= repay;

            feedback = DebtVnd == 0L
                ? $"Đã thanh toán toàn bộ {SalesPipelineEngine.FormatVnd(repay)} tiền nợ! Không còn dư nợ."
                : $"Đã trả {SalesPipelineEngine.FormatVnd(repay)} tiền nợ (Còn nợ {SalesPipelineEngine.FormatVnd(DebtVnd)}).";

            AddPhoneMessage("Ví tiền", feedback, false);
            RaiseToast(feedback);
            SaveProgress();
            NotifyStateChanged();
            return true;
        }

        public bool PerformBuyShopItem(ShopItemId item, out string feedback)
        {
            if (IsMonthEnded)
            {
                feedback = "Tháng làm việc đã kết thúc.";
                return false;
            }

            long cost;
            float hungerDelta = 0f;
            float thirstDelta = 0f;
            float fatigueDelta = 0f;
            float staminaDelta = 0f;
            string itemName;
            string statSummary;

            switch (item)
            {
                case ShopItemId.WaterBottle:
                    cost = 10_000L;
                    thirstDelta = 50f;
                    staminaDelta = 10f;
                    itemName = "Nước suối lạnh";
                    statSummary = "+50% Khát, +10 Thể lực";
                    break;

                case ShopItemId.IcedMilkCoffee:
                    cost = 25_000L;
                    thirstDelta = 30f;
                    fatigueDelta = -25f;
                    staminaDelta = 18f;
                    itemName = "Cà phê sữa đá";
                    statSummary = "+30% Khát, -25% Mệt, +18 Thể lực";
                    break;

                case ShopItemId.SnacksBanhMi:
                    cost = 20_000L;
                    hungerDelta = 35f;
                    fatigueDelta = -5f;
                    staminaDelta = 16f;
                    itemName = "Bánh mì & Bánh kẹo";
                    statSummary = "+35% Đói, -5% Mệt, +16 Thể lực";
                    break;

                case ShopItemId.EnergyDrink:
                    cost = 15_000L;
                    thirstDelta = 35f;
                    fatigueDelta = -20f;
                    staminaDelta = 32f;
                    itemName = "Nước tăng lực";
                    statSummary = "+35% Khát, -20% Mệt, +32 Thể lực";
                    break;

                default:
                    feedback = "Mặt hàng không hợp lệ.";
                    return false;
            }

            if (!TrySpendCash(cost, out string spendError))
            {
                feedback = spendError;
                return false;
            }

            if (hungerDelta != 0f) AdjustHunger(hungerDelta);
            if (thirstDelta != 0f) AdjustThirst(thirstDelta);
            if (fatigueDelta != 0f) AdjustFatigue(fatigueDelta);
            if (staminaDelta != 0f) AdjustStamina(staminaDelta);
            AdvanceTimeMinutes(3);

            feedback = $"Đã mua {itemName} (-{SalesPipelineEngine.FormatVnd(cost)}) • {statSummary}.";
            RaiseToast(feedback);
            RecomputeStage();
            NotifyStateChanged();
            return true;
        }

        public bool PerformEatPho789(out string feedback)
        {
            if (IsMonthEnded)
            {
                feedback = "Tháng làm việc đã kết thúc.";
                return false;
            }

            const long phoPriceVnd = 45_000L;
            if (!TrySpendCash(phoPriceVnd, out string spendError))
            {
                feedback = spendError;
                return false;
            }

            AdjustHunger(55f);
            AdjustThirst(20f);
            AdjustFatigue(-12f);
            AdjustHealth(10f);
            AdjustStamina(28f);
            AdvanceTimeMinutes(20);

            if (IsLunchBreak && Today != null && !Today.AteLunchOrRested)
            {
                Today.AteLunchOrRested = true;
            }

            FirstPersonActionAnimRequested?.Invoke(FirstPersonActionAnimType.EatPho);
            feedback = "Đã ăn Phở Bò 789 nóng hổi (-45,000 đ • +55% Đói, +20% Khát, -12% Mệt, +10% Máu)!";
            RaiseDialogue("Chủ quán Phở 789", "Phở bò tái chín nước dùng ninh xương nóng hổi đây em! Ăn no lấy sức chốt hợp đồng LED Goldmoon nhé!");
            RaiseToast(feedback);
            RecomputeStage();
            NotifyStateChanged();
            return true;
        }

        public bool PerformRefuelScooter(float targetFuelPercent, long costVnd, out string feedback)
        {
            if (IsMonthEnded)
            {
                feedback = "Tháng làm việc đã kết thúc.";
                return false;
            }

            float clampedTarget = Mathf.Clamp(targetFuelPercent, 0f, 100f);
            if (costVnd > 0L && !TrySpendCash(costVnd, out string spendError))
            {
                feedback = spendError;
                return false;
            }

            SavedScooterFuelPercent = clampedTarget;
            AdvanceTimeMinutes(4);

            feedback = costVnd > 0L
                ? $"Đã đổ xăng tại Cây xăng Lê Quang Đạo lên {Mathf.RoundToInt(clampedTarget)}% (-{SalesPipelineEngine.FormatVnd(costVnd)})."
                : $"Bình xăng xe máy đã đạt {Mathf.RoundToInt(clampedTarget)}%.";
            RaiseToast(feedback);
            RecomputeStage();
            NotifyStateChanged();
            return true;
        }

        public void PerformHomeElevator(bool goingDownTo1)
        {
            if (IsMonthEnded)
            {
                return;
            }

            Floor18TeleportRegistry.EnsureSubscribed();
            IsOnHomeFloor4 = !goingDownTo1;
            IsOnFloor18 = false;
            IsInTower789Basement = false;
            AdvanceTimeMinutes(1);

            string transitionKey = goingDownTo1 ? "Home4To1" : "Home1To4";
            ElevatorTransitionRequested?.Invoke(transitionKey);
            Floor18TeleportRegistry.EnsurePlayerAtElevatorTarget(transitionKey);

            RaiseToast(goingDownTo1
                ? "Thang máy Nhà Phú Đô: Tầng 4 → Sảnh Tầng 1 (ra sân lấy xe máy)."
                : "Thang máy Nhà Phú Đô: Sảnh Tầng 1 → Phòng trọ Tầng 4.");
            RecomputeStage();
            NotifyStateChanged();
        }

        public void PerformTower789BasementElevator(bool goingUpToGround)
        {
            if (IsMonthEnded)
            {
                return;
            }

            Floor18TeleportRegistry.EnsureSubscribed();
            IsInTower789Basement = !goingUpToGround;
            IsOnFloor18 = false;
            IsOnHomeFloor4 = false;
            AdvanceTimeMinutes(1);

            string transitionKey = goingUpToGround ? "Tower789B1ToGround" : "Tower789GroundToB1";
            ElevatorTransitionRequested?.Invoke(transitionKey);
            Floor18TeleportRegistry.EnsurePlayerAtElevatorTarget(transitionKey);

            RaiseToast(goingUpToGround
                ? "Thang máy Cao ốc 789: Hầm gửi xe B1 → Sảnh Lễ tân Tầng 1."
                : "Thang máy Cao ốc 789: Sảnh Tầng 1 → Hầm gửi xe B1.");
            RecomputeStage();
            NotifyStateChanged();
        }

        public void ResolvePoliceViolation(long baseFineVnd, bool negotiatedQuickRule, bool argued, out string outcome)
        {
            long safeBase = Math.Max(0L, baseFineVnd);
            long effectiveFine = negotiatedQuickRule ? safeBase / 2L : safeBase;

            PayFineOrIncurDebt(effectiveFine, out long paidCash, out long addedDebt);

            if (argued)
            {
                AdvanceTimeMinutes(20);
            }
            else
            {
                AdvanceTimeMinutes(5);
            }

            string debtSuffix = addedDebt > 0L
                ? $" Thiếu tiền mặt nên ghi nợ {SalesPipelineEngine.FormatVnd(addedDebt)} (vào Điện thoại [P] → Ví tiền để trả nợ sau)."
                : string.Empty;

            if (negotiatedQuickRule)
            {
                HanoiPoliceController police = HanoiPoliceController.Instance;
                string reminder = police != null && police.CurrentViolationType == PoliceViolationType.NoHelmet
                    ? "Nhớ đội mũ bảo hiểm [H] khi lái xe máy nhé!"
                    : (police != null && police.CurrentViolationType == PoliceViolationType.Both
                        ? "Nhớ đội mũ bảo hiểm [H] và đi đúng làn bên phải nhé!"
                        : "Nhớ đi đúng làn bên phải nhé!");

                outcome =
                    $"CSGT đồng ý giảm 50% theo phương án xử lý nhanh: mức nộp {SalesPipelineEngine.FormatVnd(effectiveFine)} " +
                    $"(trả tiền mặt {SalesPipelineEngine.FormatVnd(paidCash)}).{debtSuffix} {reminder}";
            }
            else if (argued)
            {
                outcome =
                    $"Tranh cãi bất thành! Bạn phải nộp đủ 100% mức phạt {SalesPipelineEngine.FormatVnd(effectiveFine)} " +
                    $"(trả tiền mặt {SalesPipelineEngine.FormatVnd(paidCash)}) và mất thêm 20 phút lập biên bản!{debtSuffix}";
            }
            else
            {
                outcome =
                    $"Bạn đã chấp hành nộp phạt đủ {SalesPipelineEngine.FormatVnd(effectiveFine)} theo quy định " +
                    $"(trả tiền mặt {SalesPipelineEngine.FormatVnd(paidCash)}).{debtSuffix}";
            }

            AddPhoneMessage("CSGT Hà Nội", outcome, false);
            RaiseToast(addedDebt > 0L
                ? $"Xử phạt CSGT: -{SalesPipelineEngine.FormatVnd(paidCash)} tiền mặt, +{SalesPipelineEngine.FormatVnd(addedDebt)} nợ!"
                : $"Đã nộp phạt CSGT -{SalesPipelineEngine.FormatVnd(paidCash)}.");

            SaveProgress();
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

            IsOnHomeFloor4 = false;
            IsInTower789Basement = false;
            Today.DroppedLinhAtDinhThon = true;
            IsLinhRidingWithPlayer = false;
            AdvanceTimeMinutes(10);

            if (IsOnApprovedLeaveToday)
            {
                AdjustLinhAffection(3);
                RaiseDialogue("Linh", "Hôm nay anh xin nghỉ phép mà vẫn đưa em qua Đình Thôn, yêu anh nhất! Về nhà Ngõ 147 nghỉ ngơi hoặc ghé cafe gặp khách, chiều 17h30 đón em nhé!");
                RaiseToast("Đã đưa Linh tới Đình Thôn. Hôm nay bạn đang nghỉ phép — tự do nghỉ ngơi / gặp khách tới 17:30 đón Linh!");
            }
            else if (TimeOfDayHours <= 8.5f)
            {
                AdjustLinhAffection(3);
                RaiseDialogue("Linh", "Cảm ơn anh chở em tới đúng giờ nhé! Chiều tan làm 17h30 nhớ qua Đình Thôn đón em nha, đường giờ đó tắc lắm!");
                RaiseToast("Đã đưa Linh tới Đình Thôn. Tiếp theo: Chạy tới Cao ốc 789 (147 Hoàng Quốc Việt).");
            }
            else
            {
                AdjustLinhAffection(1);
                RaiseDialogue("Linh", "Em vào làm đây, anh chạy thẳng tới Cao ốc 789 Hoàng Quốc Việt kẻo muộn chấm công nhé!");
                RaiseToast("Đã đưa Linh tới Đình Thôn. Tiếp theo: Chạy tới Cao ốc 789 (147 Hoàng Quốc Việt).");
            }

            RecomputeStage();
            NotifyStateChanged();
        }

        public void PerformExchangeCccdAtReception()
        {
            if (IsMonthEnded)
            {
                return;
            }

            IsOnHomeFloor4 = false;
            IsInTower789Basement = false;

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
                IsOnHomeFloor4 = false;
                IsInTower789Basement = false;
                AdvanceTimeMinutes(3);
                Floor18TransitionRequested?.Invoke(true);
                ElevatorTransitionRequested?.Invoke("Tower789GroundTo18");
                Floor18TeleportRegistry.EnsurePlayerOnExpectedFloor(true);
                RaiseToast("Thang máy Cao ốc 789 → Tầng 18 (Goldmoon Media).");
            }
            else
            {
                IsOnFloor18 = false;
                IsInTower789Basement = false;
                AdvanceTimeMinutes(3);
                Floor18TransitionRequested?.Invoke(false);
                ElevatorTransitionRequested?.Invoke("Tower78918ToGround");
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
            AdjustStamina(35f);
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
            IsOnHomeFloor4 = true;
            IsInTower789Basement = false;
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
            IsOnHomeFloor4 = true;
            IsInTower789Basement = false;
            Today.Showered = true;
            AdvanceTimeMinutes(20);
            AdjustFatigue(-20f);
            AdjustHealth(8f);
            AdjustStamina(22f);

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
            IsOnHomeFloor4 = true;
            IsInTower789Basement = false;
            Today.AteDinner = true;
            AdvanceTimeMinutes(30);
            AdjustHunger(50f);
            AdjustThirst(25f);
            AdjustFatigue(-15f);
            AdjustHealth(15f);
            AdjustStamina(25f);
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
            IsOnHomeFloor4 = true;
            IsInTower789Basement = false;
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
            IsOnHomeFloor4 = true;
            IsInTower789Basement = false;
            HasFloor18Card = false;
            HasCccd = true;
            IsOnApprovedLeaveToday = false;
            LeaveReasonToday = string.Empty;
            IsWearingHelmet = false;
            Fatigue = 10f;
            Health = Mathf.Min(100f, Health + 35f);
            Hunger = 70f;
            Thirst = 72f;
            Stamina = MaxStamina;
            ResetDailyReminderFlags();

            // Promote any multi-day follow-up meetings due today & roll forward earlier booked meetings.
            var promotedFollowUps = new List<SalesLead>();
            for (int i = 0; i < Leads.Count; i++)
            {
                SalesLead lead = Leads[i];
                if (lead == null)
                {
                    continue;
                }

                if (lead.Status == LeadStatus.FollowUpScheduled &&
                    lead.FollowUpDueDay > 0 &&
                    CurrentDay >= lead.FollowUpDueDay)
                {
                    lead.Status = LeadStatus.MeetingBooked;
                    lead.MeetingDay = CurrentDay;
                    lead.MeetingPitchDone = false;
                    promotedFollowUps.Add(lead);

                    int round = Math.Max(1, lead.MeetingRound);
                    int maxRounds = Math.Max(round, lead.MaxRoundsRequired > 0 ? lead.MaxRoundsRequired : 2);
                    string focus = string.IsNullOrWhiteSpace(lead.ClientObjectionFocus)
                        ? "ngân sách & hiệu quả màn LED"
                        : lead.ClientObjectionFocus;
                    AppendPhoneMessageInternal(
                        lead.ContactName,
                        $"Chào em Mạnh, hôm nay (Ngày {CurrentDay}) có lịch hẹn gặp lại Buổi {round}/{maxRounds} bên {lead.CompanyName} tại Quán Cafe nhé! Nhớ chuẩn bị kỹ phần '{focus}'.",
                        isCoopPeer: false,
                        isCompanyGroup: false);
                }
                else if (lead.Status == LeadStatus.MeetingBooked && lead.MeetingDay < CurrentDay)
                {
                    lead.MeetingDay = CurrentDay;
                    if (lead.FollowUpDueDay > 0 && lead.FollowUpDueDay < CurrentDay)
                    {
                        lead.FollowUpDueDay = CurrentDay;
                    }
                }
            }

            if (wasOnFloor18)
            {
                Floor18TransitionRequested?.Invoke(false);
                Floor18TeleportRegistry.EnsurePlayerOnExpectedFloor(false);
            }

            if (HanoiWeatherAndDayNight.Instance != null)
            {
                HanoiWeatherAndDayNight.Instance.RollWeatherForDay(CurrentDay);
            }

            string morningMsg = $"Chào buổi sáng ngày {CurrentDay}/{TotalDaysInMonth} anh ơi! Em rán xúc xích xong rồi, dậy ăn sáng nhé!";
            AddPhoneMessage("Linh", morningMsg, false);
            RaiseDialogue("Linh", morningMsg);
            if (promotedFollowUps.Count == 1)
            {
                SalesLead dueLead = promotedFollowUps[0];
                int dueRound = Math.Max(1, dueLead.MeetingRound);
                RaiseToast($"Ngày {CurrentDay}/{TotalDaysInMonth} — Hôm nay có lịch hẹn Buổi {dueRound} với {dueLead.CompanyName} tại Quán Cafe!");
            }
            else if (promotedFollowUps.Count > 1)
            {
                RaiseToast($"Ngày {CurrentDay}/{TotalDaysInMonth} — Hôm nay có {promotedFollowUps.Count} lịch hẹn follow-up khách hàng tại Quán Cafe!");
            }
            else
            {
                RaiseToast($"Ngày {CurrentDay}/{TotalDaysInMonth} — 07:00. Ngủ ngon hồi phục thể lực!");
            }
            SaveProgress();
            RecomputeStage();
            _lastBroadcastMinute = GetTotalMinutes();
            NotifyStateChanged();
        }

        public string GetFitnessRankLabelVi()
        {
            switch (Mathf.Clamp(FitnessLevel, 1, 5))
            {
                case 1: return "Cơ bản";
                case 2: return "Dẻo dai";
                case 3: return "Khỏe khoắn";
                case 4: return "Săn chắc";
                default: return "Lực sĩ Phú Đô";
            }
        }

        public bool TryConsumeStamina(float amount)
        {
            if (amount <= 0f)
            {
                return true;
            }

            if (Stamina < amount)
            {
                return false;
            }

            Stamina = Mathf.Clamp(Stamina - amount, 0f, MaxStamina);
            NotifyStateChanged();
            return true;
        }

        public void DrainStaminaContinuous(float ratePerSec, float dt)
        {
            if (ratePerSec <= 0f || dt <= 0f)
            {
                return;
            }

            // Higher FitnessLevel reduces continuous stamina drain by 7% per level above 1.
            float fitnessScale = Mathf.Max(0.55f, 1f - (Mathf.Clamp(FitnessLevel, 1, 5) - 1) * 0.07f);
            float drain = ratePerSec * fitnessScale * dt;
            Stamina = Mathf.Clamp(Stamina - drain, 0f, MaxStamina);
        }

        public void RegenerateStamina(float dt, bool isIdle)
        {
            if (dt <= 0f || Stamina >= MaxStamina)
            {
                return;
            }

            float baseRate = isIdle ? 15f : 8.5f;
            float fitnessBonus = 1f + (Mathf.Clamp(FitnessLevel, 1, 5) - 1) * 0.12f;
            float conditionMult = 1f;

            if (Hunger >= 60f && Thirst >= 60f && Fatigue <= 45f)
            {
                conditionMult *= 1.15f;
            }

            if (Hunger < 20f)
            {
                conditionMult *= 0.55f;
            }

            if (Thirst < 20f)
            {
                conditionMult *= 0.50f;
            }

            if (Fatigue > 80f)
            {
                conditionMult *= 0.45f;
            }

            float gain = baseRate * fitnessBonus * conditionMult * dt;
            Stamina = Mathf.Clamp(Stamina + gain, 0f, MaxStamina);
        }

        public void AdjustStamina(float delta)
        {
            Stamina = Mathf.Clamp(Stamina + delta, 0f, MaxStamina);
        }

        public bool PerformGymWorkout(StationType gymStation, out string summary)
        {
            if (IsMonthEnded)
            {
                summary = "Tháng làm việc đã kết thúc.";
                RaiseToast(summary);
                return false;
            }

            if (IsSleepBlockedHour)
            {
                summary = "Phòng tập Phú Đô Gym đóng cửa giờ khuya (23:30–06:30) — hãy về nghỉ ngơi!";
                RaiseToast(summary);
                return false;
            }

            if (Stamina < 20f)
            {
                summary = "Thể lực quá thấp (cần ≥20 Thể lực) — nghỉ ngơi chút hoặc ăn uống trước khi tập tiếp!";
                RaiseToast(summary);
                return false;
            }

            if (Hunger < 15f)
            {
                summary = "Đang quá đói (cần ≥15% Đói) — ăn nhẹ trước khi tập Gym tránh tụt đường huyết!";
                RaiseToast(summary);
                return false;
            }

            if (Thirst < 15f)
            {
                summary = "Đang quá khát (cần ≥15% Khát) — uống nước trước khi tập Gym nhé!";
                RaiseToast(summary);
                return false;
            }

            if (Fatigue > 88f)
            {
                summary = "Cơ thể đang quá mệt mỏi (>88% Mệt) — hãy nghỉ ngơi hồi sức trước khi tập Gym!";
                RaiseToast(summary);
                return false;
            }

            FirstPersonActionAnimType animType;
            float expGain;
            float healthGain;
            float staminaCost;
            float hungerCost;
            float thirstCost;
            float fatigueGain;
            int minutes;
            string workoutLabel;

            switch (gymStation)
            {
                case StationType.GymTreadmill:
                    animType = FirstPersonActionAnimType.GymTreadmillRun;
                    expGain = 38f;
                    healthGain = 6f;
                    staminaCost = 30f;
                    hungerCost = 10f;
                    thirstCost = 15f;
                    fatigueGain = 7f;
                    minutes = 25;
                    workoutLabel = "Chạy máy Cardio";
                    break;

                case StationType.GymBenchPress:
                    animType = FirstPersonActionAnimType.GymBenchPress;
                    expGain = 42f;
                    healthGain = 5f;
                    staminaCost = 36f;
                    hungerCost = 11f;
                    thirstCost = 13f;
                    fatigueGain = 8f;
                    minutes = 25;
                    workoutLabel = "Đẩy tạ đòn nằm";
                    break;

                case StationType.GymDumbbellCurl:
                    animType = FirstPersonActionAnimType.GymDumbbellCurl;
                    expGain = 35f;
                    healthGain = 5f;
                    staminaCost = 28f;
                    hungerCost = 8f;
                    thirstCost = 12f;
                    fatigueGain = 6f;
                    minutes = 20;
                    workoutLabel = "Tập tạ đơn tay trước";
                    break;

                case StationType.GymPullUp:
                    animType = FirstPersonActionAnimType.GymPullUp;
                    expGain = 45f;
                    healthGain = 6f;
                    staminaCost = 38f;
                    hungerCost = 11f;
                    thirstCost = 14f;
                    fatigueGain = 8f;
                    minutes = 25;
                    workoutLabel = "Hít xà đơn";
                    break;

                default:
                    summary = "Thiết bị tập Gym không hợp lệ.";
                    return false;
            }

            AdjustStamina(-staminaCost);
            AdjustHealth(healthGain);
            AdjustHunger(-hungerCost);
            AdjustThirst(-thirstCost);
            AdjustFatigue(fatigueGain);
            AdvanceTimeMinutes(minutes);

            GymWorkoutsThisMonth++;
            if (Today != null)
            {
                Today.WorkedOutGym = true;
            }

            FirstPersonActionAnimRequested?.Invoke(animType);

            bool leveledUp = false;
            if (FitnessLevel < 5)
            {
                FitnessExp += expGain;
                while (FitnessExp >= FitnessExpForNextLevel && FitnessLevel < 5)
                {
                    FitnessExp -= FitnessExpForNextLevel;
                    FitnessLevel++;
                    leveledUp = true;
                    Stamina = MaxStamina;
                }

                if (FitnessLevel >= 5)
                {
                    FitnessExp = FitnessExpForNextLevel;
                }
            }

            if (leveledUp)
            {
                string confidenceNote = FitnessLevel >= 3
                    ? " • Phong thái tự tin (+1 điểm thuyết phục gặp khách!)"
                    : string.Empty;
                summary =
                    $"LÊN CẤP THỂ LỰC G{FitnessLevel} ({GetFitnessRankLabelVi()})! {workoutLabel} (+{Mathf.RoundToInt(expGain)} EXP) • Thể lực tối đa {Mathf.RoundToInt(MaxStamina)}, mệt mỏi tăng chậm hơn{confidenceNote}";
                RaiseDialogue(
                    "HLV Phú Đô Gym",
                    $"Tuyệt vời Mạnh ơi! Lên cấp G{FitnessLevel} ({GetFitnessRankLabelVi()}) rồi — Thể lực tối đa đạt {Mathf.RoundToInt(MaxStamina)}, sức bền chạy bộ & làm việc cả ngày tăng rõ rệt!{(FitnessLevel >= 3 ? " Phong thái đĩnh đạc này ra đàm phán hợp đồng LED chắc chắn cộng điểm tự tin!" : string.Empty)}");
                RaiseToast(summary);
            }
            else
            {
                string expLabel = FitnessLevel >= 5
                    ? "MAX G5"
                    : $"{Mathf.RoundToInt(FitnessExp)}/{Mathf.RoundToInt(FitnessExpForNextLevel)} EXP • G{FitnessLevel}";
                summary =
                    $"Hoàn thành {workoutLabel}: +{Mathf.RoundToInt(expGain)} EXP ({expLabel}), +{Mathf.RoundToInt(healthGain)} Máu, -{Mathf.RoundToInt(staminaCost)} Thể lực ({minutes} phút).";
                RaiseToast(summary);
            }

            SaveProgress();
            RecomputeStage();
            NotifyStateChanged();
            return true;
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
                string bookedToast = lead.FollowUpDueDay > CurrentDay
                    ? $"Đã chốt lịch gặp Buổi 1 với {lead.ContactName} vào Ngày {lead.FollowUpDueDay} tại Quán Cafe!"
                    : $"Đã chốt lịch gặp Buổi 1 với {lead.ContactName} tại Quán Cafe!";
                RaiseToast(bookedToast);
            }
            else
            {
                RaiseToast("Khách đang thương lượng giá — điều chỉnh màn LED / gói / chiết khấu rồi gửi lại!");
            }

            RecomputeStage();
            NotifyStateChanged();
            return booked;
        }

        public int GetMeetingPassThreshold(SalesLead lead)
        {
            int round = lead != null && lead.MeetingRound > 0 ? lead.MeetingRound : 1;
            switch (round)
            {
                case 1: return 6;
                case 2: return 7;
                default: return 6;
            }
        }

        public string GetMeetingRoundTitleVi(SalesLead lead)
        {
            int round = lead != null && lead.MeetingRound > 0 ? lead.MeetingRound : 1;
            int maxRounds = lead != null && lead.MaxRoundsRequired > 0
                ? Math.Max(round, lead.MaxRoundsRequired)
                : Math.Max(round, 2);

            switch (round)
            {
                case 1:
                    return $"Buổi 1/{maxRounds} • Khảo sát & Tư vấn";
                case 2:
                    return $"Buổi 2/{maxRounds} • Đàm phán & Rủi ro";
                default:
                    return $"Buổi {round}/{maxRounds} • Chốt BGĐ & Pháp lý";
            }
        }

        public SalesLead GetNextFollowUpLeadWaiting()
        {
            if (IsMonthEnded)
            {
                return null;
            }

            SalesLead earliest = null;
            for (int i = 0; i < Leads.Count; i++)
            {
                SalesLead lead = Leads[i];
                if (lead == null || lead.FollowUpDueDay <= CurrentDay)
                {
                    continue;
                }

                bool isWaitingFollowUp =
                    lead.Status == LeadStatus.FollowUpScheduled ||
                    (lead.Status == LeadStatus.MeetingBooked && !lead.MeetingPitchDone);

                if (isWaitingFollowUp && (earliest == null || lead.FollowUpDueDay < earliest.FollowUpDueDay))
                {
                    earliest = lead;
                }
            }

            return earliest;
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
                if (lead == null)
                {
                    continue;
                }

                if (lead.Status == LeadStatus.FollowUpScheduled &&
                    lead.FollowUpDueDay > 0 &&
                    CurrentDay >= lead.FollowUpDueDay)
                {
                    lead.Status = LeadStatus.MeetingBooked;
                    lead.MeetingDay = CurrentDay;
                    lead.MeetingPitchDone = false;
                }

                if (lead.Status == LeadStatus.MeetingBooked &&
                    !lead.MeetingPitchDone &&
                    (lead.FollowUpDueDay <= 0 || CurrentDay >= lead.FollowUpDueDay))
                {
                    return lead;
                }
            }

            return null;
        }

        public MeetingDialogueTurn[] BuildMeetingScriptForLead(SalesLead lead)
        {
            string leadId = lead != null && !string.IsNullOrWhiteSpace(lead.Id) ? lead.Id : "DEFAULT";
            int round = lead != null && lead.MeetingRound > 0 ? lead.MeetingRound : 1;
            string contact = lead != null && !string.IsNullOrWhiteSpace(lead.ContactName)
                ? lead.ContactName
                : "Khách hàng";
            string company = lead != null && !string.IsNullOrWhiteSpace(lead.CompanyName)
                ? lead.CompanyName
                : "Quý doanh nghiệp";
            IndustryType industry = lead != null ? lead.Industry : IndustryType.RealEstate;
            string industryName = SalesPipelineEngine.GetIndustryNameVi(industry);
            LedScreenId screenId = lead != null ? lead.ProposedScreen : LedScreenId.HoangQuocVietJunction;
            LedScreenInfo screenInfo = SalesPipelineEngine.GetLedScreenInfo(screenId);
            ContractDuration duration = lead != null ? lead.ProposedDuration : ContractDuration.OneMonth;
            string durationLabel = SalesPipelineEngine.GetDurationLabelVi(duration);
            long contractValue = lead != null && lead.ProposedTotalVnd > 0L
                ? lead.ProposedTotalVnd
                : SalesPipelineEngine.CalculateRecommendedTotalVnd(screenId, duration);
            string priceStr = SalesPipelineEngine.FormatVnd(contractValue);
            string objectionFocus = lead != null && !string.IsNullOrWhiteSpace(lead.ClientObjectionFocus)
                ? lead.ClientObjectionFocus
                : "Ngân sách & ROI";

            MeetingDialogueTurn[] turns;
            if (round == 1)
            {
                turns = BuildRound1ConsultationScript(contact, company, industryName, screenInfo, durationLabel, priceStr, objectionFocus);
            }
            else if (round == 2)
            {
                turns = BuildRound2NegotiationScript(company, screenInfo, durationLabel, priceStr, objectionFocus);
            }
            else
            {
                turns = BuildRound3ExecutiveClosingScript(company, industryName, screenInfo, durationLabel, priceStr, objectionFocus);
            }

            // Deterministically permute the 3 option slots per turn using (lead.Id, lead.MeetingRound, turnIndex)
            // so the strongest consultative B2B choice is never predictable by button slot.
            for (int t = 0; t < turns.Length; t++)
            {
                PermuteTurnOptionsDeterministic(turns[t], leadId, round, t);
            }

            return turns;
        }

        private static MeetingDialogueTurn[] BuildRound1ConsultationScript(
            string contact,
            string company,
            string industryName,
            LedScreenInfo screenInfo,
            string durationLabel,
            string priceStr,
            string objectionFocus)
        {
            return new MeetingDialogueTurn[]
            {
                new MeetingDialogueTurn
                {
                    ClientLine =
                        $"Chào em, {contact} bên {company}. Hôm nay anh/chị ghé nghe nhanh về màn {screenInfo.DisplayName}, chứ bên mình cũng chưa chắc triển khai OOH đợt này đâu.",
                    Options = new MeetingChoiceOption[]
                    {
                        new MeetingChoiceOption
                        {
                            Text = $"Em cảm ơn anh/chị đã dành thời gian. Trước khi nói về màn LED, chiến dịch quý này {company} ưu tiên ra mắt sản phẩm hay phủ nhận diện khu vực nào ạ?",
                            PersuasionDelta = 2,
                            ClientReaction = $"Hỏi đúng trọng tâm đấy! Bên mình cần phủ mạnh tệp khách ngành {industryName} quanh trục này."
                        },
                        new MeetingChoiceOption
                        {
                            Text = $"Dạ em mang sẵn hồ sơ năng lực Goldmoon Media và bảng thông số màn {screenInfo.DisplayName}, anh/chị xem qua trước nhé.",
                            PersuasionDelta = 1,
                            ClientReaction = "Ừ để anh/chị liếc qua, nhưng đọc thông số chung chung thì chưa thấy khác biệt mấy so với các bên khác."
                        },
                        new MeetingChoiceOption
                        {
                            Text = $"Màn {screenInfo.DisplayName} đang trống đúng 1 slot cuối tháng, nếu anh/chị giữ chỗ ngay hôm nay em xin sếp giảm thẳng 15% ạ!",
                            PersuasionDelta = -2,
                            ClientReaction = "Khoan đã em, mới gặp buổi đầu tìm hiểu nhu cầu chứ ai lại đi chốt vội vì giảm giá đâu."
                        }
                    }
                },
                new MeetingDialogueTurn
                {
                    ClientLine =
                        $"Thú thật mối quan tâm lớn nhất của {company} lúc này là mục '{objectionFocus}'. Nhiều bạn sale DOOH chào màn Hà Nội nhưng toàn nói rất chung chung.",
                    Options = new MeetingChoiceOption[]
                    {
                        new MeetingChoiceOption
                        {
                            Text = $"Em tách sẵn phân tích lưu lượng giờ cao điểm tại {screenInfo.DisplayName} và bài toán chi phí theo điểm chạm gắn đúng mục '{objectionFocus}' của ngành {industryName} ạ.",
                            PersuasionDelta = 2,
                            ClientReaction = $"Có số liệu bám sát '{objectionFocus}' như vậy nghe chuyên nghiệp hơn hẳn, để anh/chị nghe tiếp."
                        },
                        new MeetingChoiceOption
                        {
                            Text = $"Về '{objectionFocus}' thì anh/chị cứ yên tâm, các thương hiệu lớn trước đây chạy tại Goldmoon đều phản hồi rất tích cực ạ.",
                            PersuasionDelta = 0,
                            ClientReaction = "Bên nào đi chào hàng chẳng nói khách cũ đánh giá tốt, anh/chị cần căn cứ cụ thể hơn."
                        },
                        new MeetingChoiceOption
                        {
                            Text = $"Thực ra '{objectionFocus}' không đáng ngại đâu anh/chị, chạy màn LED lớn chủ yếu làm hình ảnh sang trọng cho thương hiệu là chính.",
                            PersuasionDelta = -2,
                            ClientReaction = "Nói vậy là em chưa hiểu áp lực KPI thực tế của phòng marketing bên anh/chị rồi."
                        }
                    }
                },
                new MeetingDialogueTurn
                {
                    ClientLine =
                        $"Với tệp khách {industryName} của {company}, sao em đề xuất {screenInfo.DisplayName} ({screenInfo.SizeSpec}) thay vì dồn toàn bộ ngân sách sang Facebook/TikTok?",
                    Options = new MeetingChoiceOption[]
                    {
                        new MeetingChoiceOption
                        {
                            Text = $"Digital dễ bị lướt qua và giá thầu tăng mạnh; {screenInfo.DisplayName} lặp lại 120 spots/ngày ngay điểm dừng giao thông giúp tăng uy tín và kéo tìm kiếm cho kênh online.",
                            PersuasionDelta = 2,
                            ClientReaction = "Góc nhìn dùng DOOH bổ trợ độ tin cậy cho digital khá sắc bén, đúng bài toán bên mình đang vướng."
                        },
                        new MeetingChoiceOption
                        {
                            Text = $"Màn {screenInfo.DisplayName} kích thước lớn, hiển thị rực rỡ cả ngày lẫn đêm nên ai đi ngang cũng chú ý ngay logo {company}.",
                            PersuasionDelta = 1,
                            ClientReaction = "Sáng đẹp thì anh/chị thấy rồi, nhưng nhìn thấy rồi có tạo niềm tin mua hàng không mới quan trọng."
                        },
                        new MeetingChoiceOption
                        {
                            Text = "Quảng cáo Facebook/TikTok giờ toàn tương tác ảo, anh/chị cắt hẳn chuyển hết sang chạy màn LED ngoài trời bên em mới hiệu quả.",
                            PersuasionDelta = -2,
                            ClientReaction = $"Digital vẫn đang mang lead chính cho {company}, khuyên cắt sạch là quá thiếu thực tế em ạ."
                        }
                    }
                },
                new MeetingDialogueTurn
                {
                    ClientLine =
                        $"Ngân sách {priceStr} cho gói {durationLabel} không hề nhỏ. Làm sao bên {company} kiểm chứng màn LED phát đủ spot và không bị tắt lỗi giữa chừng?",
                    Options = new MeetingChoiceOption[]
                    {
                        new MeetingChoiceOption
                        {
                            Text = $"Goldmoon xuất log phát sóng hệ thống định kỳ và em trực tiếp qua {screenInfo.DisplayName} chụp ảnh, quay nghiệm thu có mốc giờ gửi Zalo kiểm tra ạ.",
                            PersuasionDelta = 2,
                            ClientReaction = "Có log phát sóng kèm ảnh nghiệm thu thực tế gửi Zalo thì team anh/chị mới dễ báo cáo sếp."
                        },
                        new MeetingChoiceOption
                        {
                            Text = "Đội kỹ thuật bên em trực vận hành hàng ngày, nếu chẳng may có lỗi phát sóng thì bên em chủ động báo và phát bù ạ.",
                            PersuasionDelta = 1,
                            ClientReaction = "Phát bù là tối thiểu rồi, nhưng bên anh/chị cần bằng chứng kiểm chứng minh bạch định kỳ."
                        },
                        new MeetingChoiceOption
                        {
                            Text = $"Anh/chị có thể cử nhân sự thỉnh thoảng chạy ngang {screenInfo.DisplayName} đứng canh xem thực tế cho yên tâm tuyệt đối ạ.",
                            PersuasionDelta = -2,
                            ClientReaction = "Bên anh/chị bỏ vài trăm triệu thuê dịch vụ chứ đâu thừa người ra đường đứng canh màn hình!"
                        }
                    }
                },
                new MeetingDialogueTurn
                {
                    ClientLine =
                        $"Cơ bản anh/chị đã nắm khung đề xuất của Goldmoon. Bên {company} còn phải họp nội bộ với thu mua và sếp, em tính bước tiếp theo thế nào?",
                    Options = new MeetingChoiceOption[]
                    {
                        new MeetingChoiceOption
                        {
                            Text = $"Em gửi bản đề xuất tinh chỉnh bám sát '{objectionFocus}' trong hôm nay, rồi hẹn anh/chị buổi 2 sau vài ngày để cùng rà chi tiết trước khi trình duyệt ạ.",
                            PersuasionDelta = 2,
                            ClientReaction = "Rất tôn trọng quy trình bên anh/chị! Em gửi bản cập nhật sớm để anh/chị họp nội bộ rồi hẹn gặp lại."
                        },
                        new MeetingChoiceOption
                        {
                            Text = "Dạ vâng, anh/chị cứ mang tài liệu về tham khảo kỹ, khi nào bên mình họp xong thì nhắn Zalo báo lại em nhé.",
                            PersuasionDelta = 1,
                            ClientReaction = "Ừ để lúc nào rảnh anh/chị xem lại... (Không có mốc hẹn cụ thể nên khách khá thờ ơ)."
                        },
                        new MeetingChoiceOption
                        {
                            Text = "Anh/chị ký luôn biên bản giữ chỗ hôm nay cho gọn, tuần sau sếp có đổi ý thì mình điều chỉnh lại điều khoản sau cũng được.",
                            PersuasionDelta = -2,
                            ClientReaction = "Không bao giờ có chuyện ký bừa khi chưa qua quy trình duyệt nội bộ đâu em! Rất mất điểm."
                        }
                    }
                }
            };
        }

        private static MeetingDialogueTurn[] BuildRound2NegotiationScript(
            string company,
            LedScreenInfo screenInfo,
            string durationLabel,
            string priceStr,
            string objectionFocus)
        {
            return new MeetingDialogueTurn[]
            {
                new MeetingDialogueTurn
                {
                    ClientLine =
                        $"Chào em buổi 2. Sau khi họp nội bộ, phòng mua hàng vừa lấy thêm báo giá một đơn vị OOH khác gần đó — rẻ hơn Goldmoon gần 18%, em giải thích sao?",
                    Options = new MeetingChoiceOption[]
                    {
                        new MeetingChoiceOption
                        {
                            Text = $"Giá thấp hơn 18% thường chia sẻ quá nhiều nhãn hàng hoặc khuất góc nhìn. Em xin đối chiếu trực tiếp tỷ lệ share-of-voice, số spot và hướng lưu thông tại {screenInfo.DisplayName} theo đơn giá CPM ạ.",
                            PersuasionDelta = 2,
                            ClientReaction = "Bóc tách theo đơn giá tiếp cận và độ thoáng tầm nhìn thế này mới đủ căn cứ giải trình với phòng mua hàng."
                        },
                        new MeetingChoiceOption
                        {
                            Text = "Vị trí của Goldmoon đẹp và nổi bật hơn hẳn đối thủ nên giá phải cao hơn chứ anh/chị, tiền nào của nấy mà ạ.",
                            PersuasionDelta = 0,
                            ClientReaction = "Nói 'tiền nào của nấy' mà không có bảng đối chiếu thì phòng mua hàng gạt ngay từ vòng đầu em ơi."
                        },
                        new MeetingChoiceOption
                        {
                            Text = $"Nếu bên kia rẻ hơn 18% thì em xin sếp cắt hoa hồng giảm luôn 20% bằng mọi giá để {company} ký ngay với em nhé!",
                            PersuasionDelta = -2,
                            ClientReaction = "Giảm sâu đột ngột như vậy khiến anh/chị nghi ngờ báo giá ban đầu của Goldmoon bị kê khống đấy."
                        }
                    }
                },
                new MeetingDialogueTurn
                {
                    ClientLine =
                        $"Kể cả vị trí {screenInfo.DisplayName} tốt hơn, tổng {priceStr} cho gói {durationLabel} vẫn làm căng hạn mức quý này của {company}. Em có phương án cân đối nào không?",
                    Options = new MeetingChoiceOption[]
                    {
                        new MeetingChoiceOption
                        {
                            Text = "Thay vì phá giá niêm yết, em giữ giá chuẩn kèm tặng quyền đổi 2 lần nội dung TVC theo mùa chiến dịch và ưu tiên khung giờ cao điểm để tối ưu ROI ạ.",
                            PersuasionDelta = 2,
                            ClientReaction = "Giữ đúng khung giá nhưng tăng giá trị linh hoạt đổi TVC rất thực tế, team marketing bên mình cần đúng điểm này."
                        },
                        new MeetingChoiceOption
                        {
                            Text = "Vậy anh/chị cân nhắc rút ngắn thời lượng xuống gói ngắn hơn để giảm áp lực tổng ngân sách đợt đầu nhé.",
                            PersuasionDelta = 1,
                            ClientReaction = "Rút ngắn quá thì sợ chưa đủ độ phủ ghi nhớ thương hiệu, để anh/chị cân thêm."
                        },
                        new MeetingChoiceOption
                        {
                            Text = $"Mức {priceStr} là giá sàn công ty rồi, bên em không thể hỗ trợ thêm bất kỳ hạng mục giá trị gia tăng nào đâu anh/chị.",
                            PersuasionDelta = -2,
                            ClientReaction = "Cứng nhắc quá em ạ, làm B2B mà không có phương án đồng hành thì rất khó đi tiếp."
                        }
                    }
                },
                new MeetingDialogueTurn
                {
                    ClientLine =
                        $"Hà Nội hay mưa giông hoặc sự cố điện lưới. Nếu màn {screenInfo.DisplayName} bị gián đoạn giữa chiến dịch cao điểm của {company} thì xử lý thế nào?",
                    Options = new MeetingChoiceOption[]
                    {
                        new MeetingChoiceOption
                        {
                            Text = "Hợp đồng Goldmoon ghi rõ SLA: sự cố kỹ thuật trên 2 giờ sẽ tự động phát bù 120% số spot thiếu vào khung giờ tương đương kèm biên bản đối soát trong ngày ạ.",
                            PersuasionDelta = 2,
                            ClientReaction = "Điều khoản phát bù 120% và đối soát minh bạch ghi thẳng trong hợp đồng thế này bên anh/chị rất yên tâm."
                        },
                        new MeetingChoiceOption
                        {
                            Text = "Màn bên em dùng linh kiện chống nước chuẩn ngoài trời nên rất hiếm khi lỗi, nếu hỏng bên em cộng thêm ngày phát ạ.",
                            PersuasionDelta = 1,
                            ClientReaction = "Hiếm khi lỗi không có nghĩa là không xảy ra — cần cam kết SLA rõ ràng bằng văn bản hơn."
                        },
                        new MeetingChoiceOption
                        {
                            Text = "Trường hợp bất khả kháng do mưa bão hay điện lực thì bên nào cũng phải chấp nhận rủi ro chung thôi anh/chị ạ.",
                            PersuasionDelta = -2,
                            ClientReaction = "Đẩy hết rủi ro gián đoạn về phía khách hàng thì phòng pháp chế bên anh/chị chắc chắn không duyệt."
                        }
                    }
                },
                new MeetingDialogueTurn
                {
                    ClientLine =
                        $"Sếp bên anh/chị hỏi chạy TVC 15 giây không có âm thanh ngoài đường thì làm sao khách nhớ nổi thông điệp của {company}?",
                    Options = new MeetingChoiceOption[]
                    {
                        new MeetingChoiceOption
                        {
                            Text = "Đặc thù DOOH chỉ có 3–5 giây lướt nhìn: Goldmoon hỗ trợ rà soát key visual chữ lớn, độ tương phản cao và gắn từ khóa chiến dịch riêng để đo lượng tìm kiếm tăng thêm ạ.",
                            PersuasionDelta = 2,
                            ClientReaction = "Em nắm rất chắc kỹ thuật tối ưu visual cho DOOH, điểm này trình lên Ban Giám Đốc sẽ rất thuyết phục."
                        },
                        new MeetingChoiceOption
                        {
                            Text = $"Chạy lặp đi lặp lại 120 lần mỗi ngày thì tự khắc người đi đường sẽ quen mắt với tên {company} thôi ạ.",
                            PersuasionDelta = 0,
                            ClientReaction = "Lặp nhiều mà thiết kế rối mắt thì cũng trôi tuột, anh/chị cần giải pháp tối ưu nội dung hơn."
                        },
                        new MeetingChoiceOption
                        {
                            Text = "Anh/chị cứ lấy nguyên video quảng cáo Facebook 60 giây cắt ngắn xuống 15 giây phát lên màn LED là xong, khỏi tốn công làm lại.",
                            PersuasionDelta = -2,
                            ClientReaction = "Video Facebook nhiều chữ nhỏ xíu đưa lên màn LED ngoài trời ai mà đọc nổi em?!"
                        }
                    }
                },
                new MeetingDialogueTurn
                {
                    ClientLine =
                        $"Với nút thắt '{objectionFocus}', anh/chị thấy phương án đã khá sát rồi. Em đề xuất lộ trình chốt tiếp theo thế nào để cả hai bên đỡ mất thời gian?",
                    Options = new MeetingChoiceOption[]
                    {
                        new MeetingChoiceOption
                        {
                            Text = "Em gửi ngay bảng so sánh đối thủ, phụ lục SLA phát bù và dự thảo hợp đồng trước 17h hôm nay; nếu cần giải trình với BGĐ em sẵn sàng có mặt buổi chốt kế tiếp ạ.",
                            PersuasionDelta = 2,
                            ClientReaction = "Chủ động, rõ đầu việc và đúng tiến độ! Anh/chị sẽ đẩy hồ sơ lên duyệt ngay."
                        },
                        new MeetingChoiceOption
                        {
                            Text = "Em trình bày đủ các điểm chính rồi, anh/chị xem nếu ổn thì hôm nay ký sớm giúp em cho kịp chỉ tiêu tháng ạ.",
                            PersuasionDelta = 1,
                            ClientReaction = "Đừng đem chỉ tiêu tháng của em ra thúc anh/chị nhé, bên mình làm theo hiệu quả chiến dịch."
                        },
                        new MeetingChoiceOption
                        {
                            Text = "Anh/chị chốt miệng hôm nay đi rồi em cho lên lịch chạy thử 1 tuần miễn phí không cần hợp đồng trước cho thoải mái.",
                            PersuasionDelta = -2,
                            ClientReaction = "Chạy không hợp đồng lỡ xảy ra tranh chấp pháp lý hay thuế thì ai chịu? Quá thiếu chuyên nghiệp!"
                        }
                    }
                }
            };
        }

        private static MeetingDialogueTurn[] BuildRound3ExecutiveClosingScript(
            string company,
            string industryName,
            LedScreenInfo screenInfo,
            string durationLabel,
            string priceStr,
            string objectionFocus)
        {
            return new MeetingDialogueTurn[]
            {
                new MeetingDialogueTurn
                {
                    ClientLine =
                        $"Chào em buổi chốt cuối. Hồ sơ màn {screenInfo.DisplayName} đã lên tới Ban Giám Đốc {company}, nhưng sếp vẫn còn đắn đo mục '{objectionFocus}' trước khi ký.",
                    Options = new MeetingChoiceOption[]
                    {
                        new MeetingChoiceOption
                        {
                            Text = $"Em chuẩn bị sẵn bản tóm tắt 1 trang cho BGĐ: chi phí bình quân mỗi ngày, KPI hiển thị tối thiểu tại {screenInfo.DisplayName} và điều khoản bảo vệ mục '{objectionFocus}' ạ.",
                            PersuasionDelta = 2,
                            ClientReaction = "Tóm tắt 1 trang đúng ngôn ngữ tài chính cho sếp thế này cực kỳ sắc nét, tháo gỡ được nút thắt lớn nhất!"
                        },
                        new MeetingChoiceOption
                        {
                            Text = "Em có mang lại nguyên bộ slide 40 trang từ buổi 1 để thuyết trình lại từ đầu cho Ban Giám Đốc nắm đầy đủ ạ.",
                            PersuasionDelta = 1,
                            ClientReaction = "Sếp chỉ có 10 phút duyệt ngân sách, đọc lại 40 trang slide từ đầu là sếp đóng hồ sơ luôn đấy."
                        },
                        new MeetingChoiceOption
                        {
                            Text = $"Mình đã làm việc 2 buổi rất kỹ rồi, nếu BGĐ vẫn lăn tăn thì chắc {company} chưa thực sự muốn làm thương hiệu đâu ạ.",
                            PersuasionDelta = -2,
                            ClientReaction = "Nói giọng thách thức khách hàng như vậy là hỏng hết công sức 2 buổi vừa qua rồi em!"
                        }
                    }
                },
                new MeetingDialogueTurn
                {
                    ClientLine =
                        $"Về dòng tiền, kế toán {company} muốn trả sau 100% sau khi kết thúc gói {durationLabel} mới thanh toán hết. Bên Goldmoon xử lý thế nào?",
                    Options = new MeetingChoiceOption[]
                    {
                        new MeetingChoiceOption
                        {
                            Text = "Theo chuẩn B2B an toàn cho cả hai bên: đặt cọc 50% khi ký để khóa slot phát sóng, 50% còn lại thanh toán sau biên bản & ảnh nghiệm thu đợt đầu kèm hóa đơn VAT ạ.",
                            PersuasionDelta = 2,
                            ClientReaction = "Chia 50/50 gắn với nghiệm thu thực tế và hóa đơn VAT rất hợp lý, kế toán bên anh/chị sẽ duyệt được."
                        },
                        new MeetingChoiceOption
                        {
                            Text = "Trả sau 100% hơi khó nhưng để em về hỏi lại kế toán bên em xem có kéo dài công nợ được không nhé.",
                            PersuasionDelta = 1,
                            ClientReaction = "Tới buổi chốt cuối rồi mà em vẫn chưa nắm rõ khung thanh toán công ty cho phép à?"
                        },
                        new MeetingChoiceOption
                        {
                            Text = "Bên em bắt buộc chuyển khoản 100% trước khi lên sóng, không linh hoạt chia đợt đâu anh/chị thông cảm.",
                            PersuasionDelta = -2,
                            ClientReaction = "Hợp đồng mấy trăm triệu mà đòi trả trước 100% không gắn nghiệm thu thì không doanh nghiệp nào ký cả."
                        }
                    }
                },
                new MeetingDialogueTurn
                {
                    ClientLine =
                        $"Còn thủ tục thông báo sản phẩm quảng cáo ngoài trời với Sở Văn hóa và kiểm duyệt nội dung TVC ngành {industryName} thì bên nào phụ trách?",
                    Options = new MeetingChoiceOption[]
                    {
                        new MeetingChoiceOption
                        {
                            Text = $"Goldmoon lo trọn gói hồ sơ thông báo sản phẩm quảng cáo ngoài trời và kiểm duyệt kỹ thuật TVC trong 3 ngày làm việc; {company} chỉ cần gửi GPKD & chứng nhận sản phẩm ạ.",
                            PersuasionDelta = 2,
                            ClientReaction = "Bên em lo trọn gói thủ tục pháp lý DOOH thế này giúp team anh/chị nhẹ gánh đi bao nhiêu!"
                        },
                        new MeetingChoiceOption
                        {
                            Text = "Phần giấy phép thường bên khách hàng tự đi nộp hoặc thuê dịch vụ ngoài làm giúp cho nhanh ạ.",
                            PersuasionDelta = 0,
                            ClientReaction = "Nếu tự đi chạy giấy phép nữa thì thuê đơn vị chuyên nghiệp như Goldmoon làm gì hả em?"
                        },
                        new MeetingChoiceOption
                        {
                            Text = "Chạy màn LED vài tuần chắc không ai kiểm tra đâu, cứ đưa file lên phát trước cho kịp ngày đẹp rồi bổ sung sau ạ.",
                            PersuasionDelta = -2,
                            ClientReaction = $"Phát không phép bị thanh tra phạt và gỡ biển thì ảnh hưởng nghiêm trọng uy tín của {company}!"
                        }
                    }
                },
                new MeetingDialogueTurn
                {
                    ClientLine =
                        "Sau khi ký hợp đồng, em có trực tiếp theo sát chiến dịch hay bàn giao cho bộ phận khác rồi bên anh/chị cần chỉnh sửa lại không biết gọi ai?",
                    Options = new MeetingChoiceOption[]
                    {
                        new MeetingChoiceOption
                        {
                            Text = $"Em làm đầu mối xuyên suốt: lập nhóm Zalo chung gồm kỹ thuật & vận hành, trực tiếp qua {screenInfo.DisplayName} chụp nghiệm thu ngay ngày đầu phát sóng và báo cáo hàng tuần ạ.",
                            PersuasionDelta = 2,
                            ClientReaction = "Cam kết một đầu mối xuyên suốt và đi chụp thực địa ngay ngày đầu thế này rất đáng tin cậy."
                        },
                        new MeetingChoiceOption
                        {
                            Text = "Ký xong thì bên vận hành sẽ tiếp nhận lịch phát sóng, có việc gấp anh/chị cứ nhắn em chuyển lời giúp ạ.",
                            PersuasionDelta = 1,
                            ClientReaction = "Nghe kiểu chuyển qua chuyển lại hơi thiếu yên tâm nếu chiến dịch phát sinh thay đổi gấp."
                        },
                        new MeetingChoiceOption
                        {
                            Text = "Xong hợp đồng là hết phần của sale rồi ạ, từ lúc lên sóng anh/chị liên hệ thẳng tổng đài kỹ thuật nhé.",
                            PersuasionDelta = -2,
                            ClientReaction = "Ký xong phủi tay ngay thế thì làm sao bên anh/chị dám giao hợp đồng dài hạn?"
                        }
                    }
                },
                new MeetingDialogueTurn
                {
                    ClientLine =
                        $"Mọi điều khoản về giá {priceStr}, gói {durationLabel}, pháp lý và nghiệm thu đều đã rõ. Em chốt lại mốc triển khai cuối cùng để anh/chị trình ký hôm nay nhé.",
                    Options = new MeetingChoiceOption[]
                    {
                        new MeetingChoiceOption
                        {
                            Text = $"Mình chốt ký hợp đồng gói {durationLabel} màn {screenInfo.DisplayName} ({priceStr}) hôm nay; ngày mai hoàn tất duyệt file TVC và em ra chụp nghiệm thu gửi Zalo ngay ngày đầu lên sóng ạ!",
                            PersuasionDelta = 2,
                            ClientReaction = "Quá chuẩn chỉnh và thuyết phục qua cả 3 vòng làm việc! Chốt ký hợp đồng với Goldmoon Media ngay hôm nay!"
                        },
                        new MeetingChoiceOption
                        {
                            Text = "Dạ em gửi bản hợp đồng cứng để anh/chị cầm về khi nào sếp tiện thì ký đóng dấu rồi gọi em sang lấy sau nhé.",
                            PersuasionDelta = 1,
                            ClientReaction = "Hôm nay đang đủ thẩm quyền chốt lịch phát luôn mà em để lửng vậy thì dễ trôi sang tháng sau mất."
                        },
                        new MeetingChoiceOption
                        {
                            Text = "Anh/chị ký nhanh giúp em bây giờ kẻo tối nay công ty em tăng giá niêm yết thêm 10% là mất suất ưu đãi đấy!",
                            PersuasionDelta = -2,
                            ClientReaction = "Tới phút chót vẫn dùng chiêu hù tăng giá ép ký — anh/chị thấy thiếu thiện chí quá, thôi tạm dừng lại!"
                        }
                    }
                }
            };
        }

        private static readonly int[][] ThreeOptionPermutations =
        {
            new[] { 0, 1, 2 },
            new[] { 0, 2, 1 },
            new[] { 1, 0, 2 },
            new[] { 1, 2, 0 },
            new[] { 2, 0, 1 },
            new[] { 2, 1, 0 }
        };

        private static void PermuteTurnOptionsDeterministic(MeetingDialogueTurn turn, string leadId, int round, int turnIndex)
        {
            if (turn == null || turn.Options == null || turn.Options.Length != 3)
            {
                return;
            }

            int hash = ComputeDeterministicHash($"{leadId}|R{round}|T{turnIndex}");
            int[] perm = ThreeOptionPermutations[hash % ThreeOptionPermutations.Length];
            MeetingChoiceOption a = turn.Options[0];
            MeetingChoiceOption b = turn.Options[1];
            MeetingChoiceOption c = turn.Options[2];
            MeetingChoiceOption[] original = { a, b, c };
            turn.Options = new[] { original[perm[0]], original[perm[1]], original[perm[2]] };
        }

        private static int ComputeDeterministicHash(string text)
        {
            unchecked
            {
                uint hash = 2166136261u;
                if (!string.IsNullOrEmpty(text))
                {
                    for (int i = 0; i < text.Length; i++)
                    {
                        hash = (hash ^ text[i]) * 16777619u;
                    }
                }

                return (int)(hash & 0x7FFFFFFFu);
            }
        }

        public MeetingOutcomeKind FinalizeChoiceBasedMeetingDetailed(
            string leadId,
            int totalPersuasionScore,
            out string outcome,
            out ActiveLedContract signedContract,
            out int scheduledNextDay,
            out int nextRound)
        {
            signedContract = null;
            scheduledNextDay = 0;
            nextRound = 0;

            if (IsMonthEnded)
            {
                outcome = "Tháng làm việc đã kết thúc.";
                return MeetingOutcomeKind.Rejected;
            }

            if (IsSleepBlockedHour)
            {
                outcome = "Đang là giờ ngủ (23:30–06:30), không thể gặp khách hàng lúc này!";
                RaiseToast(outcome);
                return MeetingOutcomeKind.Rejected;
            }

            SalesLead lead = string.IsNullOrEmpty(leadId) ? GetBookableMeetingLeadNow() : FindLeadById(leadId);
            if (lead == null)
            {
                outcome = "Hiện chưa có lịch hẹn khách hàng nào sẵn sàng.";
                return MeetingOutcomeKind.Rejected;
            }

            if (lead.Status == LeadStatus.ContractSigned)
            {
                outcome = $"Hợp đồng với {lead.CompanyName} đã được ký trước đó rồi.";
                return MeetingOutcomeKind.Rejected;
            }

            if (lead.MeetingRound < 1)
            {
                lead.MeetingRound = 1;
            }

            if (lead.MaxRoundsRequired < 1)
            {
                lead.MaxRoundsRequired = 2;
            }

            int currentRound = lead.MeetingRound;
            int confidenceBonus = FitnessLevel >= 3 ? 1 : 0;
            int effectiveScore = totalPersuasionScore + confidenceBonus;
            int threshold = GetMeetingPassThreshold(lead);

            AdvanceTimeMinutes(55);
            AdjustFatigue(7.0f);
            AdjustStamina(-10f);

            string bonusTag = confidenceBonus > 0 ? " (+1 tự tin Thể lực G3+)" : string.Empty;
            string objection = string.IsNullOrWhiteSpace(lead.ClientObjectionFocus)
                ? "ngân sách & hiệu quả màn LED"
                : lead.ClientObjectionFocus;

            // Clearly poor performance (< threshold - 1) -> client walks away immediately.
            if (effectiveScore < threshold - 1)
            {
                return RejectLeadAtMeeting(
                    lead,
                    currentRound,
                    effectiveScore,
                    threshold,
                    $"Khách hàng {lead.ContactName} ({lead.CompanyName}) thấy phần tư vấn Buổi {currentRound} chưa thuyết phục (điểm {effectiveScore}/{threshold}{bonusTag}) nên từ chối tiếp tục đợt này. Hãy rút kinh nghiệm và tìm khách tiềm năng khác trên Laptop Goldmoon!",
                    out outcome);
            }

            if (currentRound == 1)
            {
                // Rare 1-round instant close ONLY if lead allows 1 round AND player nailed >= 9/10!
                if (lead.MaxRoundsRequired <= 1 && effectiveScore >= 9)
                {
                    signedContract = SignLeadContractInternal(lead, currentRound, effectiveScore, bonusTag, out outcome);
                    return MeetingOutcomeKind.Signed;
                }

                if (effectiveScore >= threshold)
                {
                    int waitDays = CurrentDay >= 27
                        ? 1
                        : (2 + (ComputeDeterministicHash(lead.Id ?? lead.CompanyName) % 2));
                    int dueDay = Math.Min(TotalDaysInMonth, CurrentDay + waitDays);

                    lead.Status = LeadStatus.FollowUpScheduled;
                    lead.MeetingRound = 2;
                    lead.FollowUpDueDay = dueDay;
                    lead.MeetingDay = dueDay;
                    lead.AccumulatedTrustScore += effectiveScore;
                    lead.MeetingPitchDone = false;

                    scheduledNextDay = dueDay;
                    nextRound = 2;

                    LedScreenInfo screenInfo = SalesPipelineEngine.GetLedScreenInfo(lead.ProposedScreen);
                    string sms =
                        $"Chào em Mạnh, buổi 1 trao đổi màn {screenInfo.DisplayName} rất tích cực. Bên {lead.CompanyName} sẽ họp nội bộ về '{objection}' rồi hẹn gặp lại em Buổi 2 tại Quán Cafe vào Ngày {dueDay} nhé!";
                    AddPhoneMessage(lead.ContactName, sms, false);

                    outcome =
                        $"VƯỢT QUA BUỔI 1 (điểm {effectiveScore}/{threshold}{bonusTag})! {lead.ContactName} ({lead.CompanyName}) đánh giá cao buổi tư vấn nhưng cần họp nội bộ về '{objection}'. Khách hẹn gặp lại Buổi 2 vào Ngày {dueDay} tại Quán Cafe (đã gửi tin nhắn vào Điện thoại [P]).";
                    lead.LastReplyText = $"Hẹn Buổi 2 vào Ngày {dueDay} (chờ họp nội bộ)";
                    RaiseDialogue(lead.ContactName, outcome);
                    RaiseToast($"Hẹn gặp lại {lead.CompanyName} — Buổi 2 vào Ngày {dueDay}!");
                    SaveProgress();
                    RecomputeStage();
                    NotifyStateChanged();
                    return MeetingOutcomeKind.FollowUpScheduled;
                }

                // Borderline Round 1 (effectiveScore == threshold - 1): reject if low DOOH fit; else strict 3-round follow-up in 3 days!
                if (lead.DoohFitScore < 0.65f)
                {
                    return RejectLeadAtMeeting(
                        lead,
                        currentRound,
                        effectiveScore,
                        threshold,
                        $"{lead.ContactName} ({lead.CompanyName}) còn nhiều băn khoăn về độ phù hợp màn LED với ngành của bên họ (điểm {effectiveScore}/{threshold}{bonusTag}) nên quyết định dừng trao đổi đợt này.",
                        out outcome);
                }

                lead.MaxRoundsRequired = Math.Max(lead.MaxRoundsRequired, 3);
                int strictWaitDays = CurrentDay >= 27 ? 1 : 3;
                int strictDueDay = Math.Min(TotalDaysInMonth, CurrentDay + strictWaitDays);

                lead.Status = LeadStatus.FollowUpScheduled;
                lead.MeetingRound = 2;
                lead.FollowUpDueDay = strictDueDay;
                lead.MeetingDay = strictDueDay;
                lead.AccumulatedTrustScore += effectiveScore;
                lead.MeetingPitchDone = false;

                scheduledNextDay = strictDueDay;
                nextRound = 2;

                string skepticalSms =
                    $"Chào em, sau buổi 1 bên {lead.CompanyName} vẫn còn phân vân khá nhiều về '{objection}'. Anh/chị cho em thêm 1 cơ hội gặp Buổi 2 vào Ngày {strictDueDay} — chuẩn bị số liệu thật kỹ để còn qua vòng Ban Giám Đốc nhé.";
                AddPhoneMessage(lead.ContactName, skepticalSms, false);

                outcome =
                    $"KHÁCH CÒN DO DỰ (điểm {effectiveScore}/{threshold}{bonusTag})! {lead.ContactName} ({lead.CompanyName}) chưa hoàn toàn yên tâm về '{objection}' nên yêu cầu thẩm định kỹ đủ 3 vòng. Khách hẹn Buổi 2 vào Ngày {strictDueDay} — chuẩn bị thật chắc tay!";
                lead.LastReplyText = $"Còn phân vân — Hẹn Buổi 2/3 vào Ngày {strictDueDay}";
                RaiseDialogue(lead.ContactName, outcome);
                RaiseToast($"Khách còn do dự — hẹn Buổi 2/3 với {lead.CompanyName} vào Ngày {strictDueDay}!");
                SaveProgress();
                RecomputeStage();
                NotifyStateChanged();
                return MeetingOutcomeKind.FollowUpScheduled;
            }

            if (currentRound == 2)
            {
                if (lead.MaxRoundsRequired <= 2 && effectiveScore >= threshold)
                {
                    signedContract = SignLeadContractInternal(lead, currentRound, effectiveScore, bonusTag, out outcome);
                    return MeetingOutcomeKind.Signed;
                }

                if (effectiveScore >= threshold - 1)
                {
                    lead.MaxRoundsRequired = Math.Max(lead.MaxRoundsRequired, 3);
                    int waitDays = CurrentDay >= 28
                        ? 1
                        : (1 + (ComputeDeterministicHash((lead.Id ?? lead.CompanyName) + "|R2") % 2));
                    int dueDay = Math.Min(TotalDaysInMonth, CurrentDay + waitDays);

                    lead.Status = LeadStatus.FollowUpScheduled;
                    lead.MeetingRound = 3;
                    lead.FollowUpDueDay = dueDay;
                    lead.MeetingDay = dueDay;
                    lead.AccumulatedTrustScore += effectiveScore;
                    lead.MeetingPitchDone = false;

                    scheduledNextDay = dueDay;
                    nextRound = 3;

                    string round3Sms =
                        $"Chào em Mạnh, phần đàm phán buổi 2 bên {lead.CompanyName} đã ghi nhận. Hồ sơ đang chuyển lên Ban Giám Đốc & phòng Pháp chế — hẹn em Buổi 3 chốt cuối vào Ngày {dueDay} tại Quán Cafe nhé!";
                    AddPhoneMessage(lead.ContactName, round3Sms, false);

                    outcome =
                        $"TIẾN TỚI VÒNG CHỐT BGĐ (điểm Buổi 2: {effectiveScore}/{threshold}{bonusTag})! {lead.ContactName} ({lead.CompanyName}) cần trình Ban Giám Đốc & Pháp chế rà soát điều khoản cuối cùng. Hẹn gặp lại Buổi 3 vào Ngày {dueDay}!";
                    lead.LastReplyText = $"Trình BGĐ — Hẹn Buổi 3 chốt vào Ngày {dueDay}";
                    RaiseDialogue(lead.ContactName, outcome);
                    RaiseToast($"Tiến tới Buổi 3 chốt BGĐ với {lead.CompanyName} vào Ngày {dueDay}!");
                    SaveProgress();
                    RecomputeStage();
                    NotifyStateChanged();
                    return MeetingOutcomeKind.FollowUpScheduled;
                }

                return RejectLeadAtMeeting(
                    lead,
                    currentRound,
                    effectiveScore,
                    threshold,
                    $"Khách hàng {lead.ContactName} ({lead.CompanyName}) chưa hài lòng sau buổi đàm phán (điểm {effectiveScore}/{threshold}{bonusTag}) nên dừng thương thảo.",
                    out outcome);
            }

            // Round 3+: Final executive / legal closing round.
            if (effectiveScore >= threshold)
            {
                signedContract = SignLeadContractInternal(lead, currentRound, effectiveScore, bonusTag, out outcome);
                return MeetingOutcomeKind.Signed;
            }

            return RejectLeadAtMeeting(
                lead,
                currentRound,
                effectiveScore,
                threshold,
                $"Ban Giám Đốc {lead.CompanyName} chưa duyệt hồ sơ ở Buổi {currentRound} (điểm {effectiveScore}/{threshold}{bonusTag}) nên hợp đồng không được ký đợt này. Rút kinh nghiệm và tiếp tục bám pipeline nhé!",
                out outcome);
        }

        public bool FinalizeChoiceBasedMeeting(
            string leadId,
            int totalPersuasionScore,
            out string outcome,
            out ActiveLedContract signedContract)
        {
            MeetingOutcomeKind outcomeKind = FinalizeChoiceBasedMeetingDetailed(
                leadId,
                totalPersuasionScore,
                out outcome,
                out signedContract,
                out _,
                out _);
            return outcomeKind == MeetingOutcomeKind.Signed;
        }

        private ActiveLedContract SignLeadContractInternal(
            SalesLead lead,
            int closedRound,
            int effectiveScore,
            string bonusTag,
            out string outcome)
        {
            LedScreenInfo screenInfo = SalesPipelineEngine.GetLedScreenInfo(lead.ProposedScreen);
            string durationLabel = SalesPipelineEngine.GetDurationLabelVi(lead.ProposedDuration);
            long contractValue = lead.ProposedTotalVnd > 0L
                ? lead.ProposedTotalVnd
                : SalesPipelineEngine.CalculateRecommendedTotalVnd(lead.ProposedScreen, lead.ProposedDuration);
            long commission = SalesPipelineEngine.CalculateCommissionVnd(contractValue);

            lead.Status = LeadStatus.ContractSigned;
            lead.MeetingPitchDone = true;
            lead.AccumulatedTrustScore += effectiveScore;

            ActiveLedContract signedContract = new ActiveLedContract
            {
                Id = "HD-" + Guid.NewGuid().ToString("N").Substring(0, 6).ToUpperInvariant(),
                ClientCompany = lead.CompanyName,
                ContactName = lead.ContactName,
                ScreenId = lead.ProposedScreen,
                Duration = lead.ProposedDuration,
                ContractValueVnd = contractValue,
                CommissionVnd = commission,
                SignedDay = CurrentDay,
                NeedsPhotoAcceptance = true,
                PhotoAcceptanceDone = false
            };

            Contracts.Add(signedContract);
            TotalCommissionVnd += commission;
            CashVnd += commission;

            string debtHint = DebtVnd > 0L
                ? $" (Bạn đang có nợ {SalesPipelineEngine.FormatVnd(DebtVnd)} — mở Điện thoại [P] → Ví tiền để trả nợ ngay!)"
                : string.Empty;

            outcome =
                $"KÝ HỢP ĐỒNG THÀNH CÔNG (Buổi {closedRound} • {effectiveScore}/10{bonusTag})! {lead.ContactName} ({lead.CompanyName}) đã đặt bút ký gói {durationLabel} màn {screenInfo.DisplayName} trị giá {SalesPipelineEngine.FormatVnd(contractValue)}. Hoa hồng 6%: +{SalesPipelineEngine.FormatVnd(commission)} đã cộng vào tiền mặt! Nhớ ra màn LED chụp ảnh nghiệm thu gửi Zalo khách nhé!{debtHint}";
            lead.LastReplyText = $"Đã ký HĐ {SalesPipelineEngine.FormatVndShort(contractValue)} ({durationLabel})";

            AddPhoneMessage(
                "Kế toán Goldmoon",
                $"Chúc mừng chốt HĐ {lead.CompanyName} sau {closedRound} buổi đàm phán! Đã chuyển hoa hồng 6% (+{SalesPipelineEngine.FormatVnd(commission)}) vào tiền mặt.{debtHint}",
                false);
            RaiseDialogue(lead.ContactName, outcome);
            RaiseToast($"KÝ HỢP ĐỒNG THÀNH CÔNG! Hoa hồng 6%: +{SalesPipelineEngine.FormatVnd(commission)}");
            SaveProgress();
            RecomputeStage();
            NotifyStateChanged();
            return signedContract;
        }

        private MeetingOutcomeKind RejectLeadAtMeeting(
            SalesLead lead,
            int round,
            int effectiveScore,
            int threshold,
            string outcomeText,
            out string outcome)
        {
            outcome = outcomeText;
            lead.Status = LeadStatus.Lost;
            lead.MeetingPitchDone = true;
            lead.LastReplyText = $"Buổi {round} chưa đạt ({effectiveScore}/{threshold}) — Khách từ chối";

            RaiseDialogue(lead.ContactName, outcomeText);
            RaiseToast($"Khách {lead.CompanyName} từ chối hợp đồng ở Buổi {round}!");
            SaveProgress();
            RecomputeStage();
            NotifyStateChanged();
            return MeetingOutcomeKind.Rejected;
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
                CashVnd += signed.CommissionVnd;

                string debtHint = DebtVnd > 0L
                    ? $" Lưu ý: Bạn đang nợ {SalesPipelineEngine.FormatVnd(DebtVnd)} — mở Điện thoại [P] → Ví tiền để trả nợ!"
                    : string.Empty;
                if (!string.IsNullOrEmpty(debtHint))
                {
                    outcome += debtHint;
                }

                AddPhoneMessage(
                    "Kế toán Goldmoon",
                    $"Chúc mừng chốt HĐ {lead.CompanyName}! Hoa hồng 6% (+{SalesPipelineEngine.FormatVnd(signed.CommissionVnd)}) đã cộng vào tiền mặt.{debtHint}",
                    false);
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
                float fitnessFatigueScale = Mathf.Max(0.60f, 1f - (Mathf.Clamp(FitnessLevel, 1, 5) - 1) * 0.07f);
                Hunger = Mathf.Clamp(Hunger - HungerDrainPerHour * skippedHours * 0.6f, 8f, 100f);
                Thirst = Mathf.Clamp(Thirst - ThirstDrainPerHour * skippedHours * 0.6f, 8f, 100f);
                Fatigue = Mathf.Clamp(Fatigue + FatigueRisePerHour * fitnessFatigueScale * skippedHours * 0.6f, 0f, 92f);
                Stamina = Mathf.Clamp(Stamina + skippedHours * 18f, 0f, MaxStamina);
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
            IsOnHomeFloor4 = true;
            IsInTower789Basement = false;
            HasFloor18Card = false;
            HasCccd = true;
            IsWearingHelmet = false;
            IsOnApprovedLeaveToday = false;
            LeaveReasonToday = string.Empty;
            LeaveDaysUsedThisMonth = 0;
            CashVnd = StartingCashVnd;
            DebtVnd = 0L;
            SavedScooterFuelPercent = 100f;
            Health = 100f;
            Hunger = 72f;
            Thirst = 75f;
            Fatigue = 15f;
            FitnessLevel = 1;
            FitnessExp = 0f;
            Stamina = 100f;
            GymWorkoutsThisMonth = 0;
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
            PhoneMessages.Clear();
            SeedInitialPhoneMessagesIfEmpty();
            ResetDailyReminderFlags();

            PlayerPrefs.DeleteKey(SavePrefsKey);
            PlayerPrefs.Save();

            if (wasOnFloor18)
            {
                Floor18TransitionRequested?.Invoke(false);
                Floor18TeleportRegistry.EnsurePlayerOnExpectedFloor(false);
            }

            if (HanoiWeatherAndDayNight.Instance != null)
            {
                HanoiWeatherAndDayNight.Instance.RollWeatherForDay(CurrentDay);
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
                    IsOnHomeFloor4 = IsOnHomeFloor4,
                    IsInTower789Basement = IsInTower789Basement,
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
                    CashVnd = CashVnd,
                    DebtVnd = DebtVnd,
                    ScooterFuelPercent = SavedScooterFuelPercent,
                    HasSeenOpening = _hasCompletedOpening,
                    HasEconomyFields = true,
                    TotalCallsMade = TotalCallsMade,
                    TotalRejections = TotalRejections,
                    TotalProposalsSent = TotalProposalsSent,
                    PhotosAcceptedCount = PhotosAcceptedCount,
                    IsMonthEnded = IsMonthEnded,
                    IsFired = IsFired,
                    IsOnApprovedLeaveToday = IsOnApprovedLeaveToday,
                    LeaveReasonToday = LeaveReasonToday,
                    LeaveDaysUsedThisMonth = LeaveDaysUsedThisMonth,
                    IsWearingHelmet = IsWearingHelmet,
                    Stamina = Stamina,
                    FitnessExp = FitnessExp,
                    FitnessLevel = FitnessLevel,
                    GymWorkoutsThisMonth = GymWorkoutsThisMonth,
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
                if (payload.HasEconomyFields)
                {
                    CashVnd = Math.Max(0L, payload.CashVnd);
                    DebtVnd = Math.Max(0L, payload.DebtVnd);
                    SavedScooterFuelPercent = Mathf.Clamp(payload.ScooterFuelPercent, 0f, 100f);
                    _hasCompletedOpening = payload.HasSeenOpening;
                    IsOnHomeFloor4 = payload.IsOnHomeFloor4;
                    IsInTower789Basement = payload.IsInTower789Basement;
                }
                else
                {
                    CashVnd = StartingCashVnd;
                    DebtVnd = 0L;
                    SavedScooterFuelPercent = 100f;
                    IsOnHomeFloor4 = !IsOnFloor18;
                    IsInTower789Basement = false;
                }
                LinhAffection = Mathf.Clamp(payload.LinhAffection, 0, 100);
                TotalCommissionVnd = Math.Max(0L, payload.TotalCommissionVnd);
                TotalCallsMade = Math.Max(0, payload.TotalCallsMade);
                TotalRejections = Math.Max(0, payload.TotalRejections);
                TotalProposalsSent = Math.Max(0, payload.TotalProposalsSent);
                PhotosAcceptedCount = Math.Max(0, payload.PhotosAcceptedCount);
                IsMonthEnded = payload.IsMonthEnded;
                IsFired = payload.IsFired;
                IsOnApprovedLeaveToday = payload.IsOnApprovedLeaveToday;
                LeaveReasonToday = payload.LeaveReasonToday ?? string.Empty;
                LeaveDaysUsedThisMonth = Math.Max(0, payload.LeaveDaysUsedThisMonth);
                IsWearingHelmet = payload.IsWearingHelmet;
                FitnessLevel = Mathf.Clamp(payload.FitnessLevel <= 0 ? 1 : payload.FitnessLevel, 1, 5);
                FitnessExp = Mathf.Clamp(payload.FitnessExp, 0f, FitnessExpForNextLevel);
                Stamina = Mathf.Clamp(payload.Stamina, 0f, MaxStamina);
                GymWorkoutsThisMonth = Math.Max(0, payload.GymWorkoutsThisMonth);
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

                SeedInitialPhoneMessagesIfEmpty();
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
            Stamina = MaxStamina * 0.65f;
            PayFineOrIncurDebt(HospitalEmergencyFeeVnd, out long paidCash, out long addedDebt);

            string debtNote = addedDebt > 0L
                ? $" (Ghi nợ thêm {SalesPipelineEngine.FormatVnd(addedDebt)})"
                : string.Empty;

            string emergencyMsg = fromCrash
                ? $"Bạn bị ngã xe kiệt sức và được đưa vào cấp cứu tại Bệnh viện 19-8 (viện phí 500.000 đ{debtNote}). Hãy chạy xe cẩn thận, ăn uống và nghỉ ngơi đầy đủ nhé!"
                : $"Bạn bị kiệt sức và được đưa vào cấp cứu tại Bệnh viện 19-8 do suy nhược (viện phí 500.000 đ{debtNote}). Hãy nhớ ăn uống đầy đủ nhé!";

            RaiseDialogue("Bệnh viện 19-8", emergencyMsg);
            RaiseToast($"Cấp cứu Bệnh viện 19-8 (+2h, -{SalesPipelineEngine.FormatVnd(paidCash)} viện phí{debtNote}, hồi 65% Máu).");

            CheckTimeMilestones();
            RecomputeStage();
            _lastBroadcastMinute = GetTotalMinutes();
            NotifyStateChanged();
        }

        private void SeedInitialPhoneMessagesIfEmpty()
        {
            if (PhoneMessages.Count > 0)
            {
                return;
            }

            PhoneMessages.Add(new PhoneMessageEntry
            {
                Sender = "Linh",
                Body = "Anh ơi sáng nay dậy ăn xúc xích em rán, đánh răng rửa mặt rồi đi thang máy Tầng 4 xuống sân lấy xe chở em qua Đình Thôn nhé!",
                TimeText = "07:00",
                IsFromCoopPeer = false,
                IsCompanyGroup = false
            });

            PhoneMessages.Add(new PhoneMessageEntry
            {
                Sender = "Quản lý Goldmoon",
                Body = "Chào mừng tới Goldmoon Media (Tầng 18 Cao ốc 789, 147 Hoàng Quốc Việt)! KPI tháng này tối thiểu 1 HĐ LED (hoa hồng 6%). Nhớ để ý xăng xe và đi đúng làn tránh CSGT nhé!",
                TimeText = "07:02",
                IsFromCoopPeer = false,
                IsCompanyGroup = false
            });

            PhoneMessages.Add(new PhoneMessageEntry
            {
                Sender = "Quản lý Goldmoon",
                Body = "Chào cả team Goldmoon Tầng 18! Chấm công trước 09:00 nhé. Ai xin nghỉ sáng nhắn vào nhóm theo mẫu nha.",
                TimeText = "07:05",
                IsFromCoopPeer = false,
                IsCompanyGroup = true
            });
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
                if (IsOnApprovedLeaveToday)
                {
                    CurrentStage = IsLunchBreak
                        ? DayStage.LunchBreak
                        : (TimeOfDayHours < 12.0f ? DayStage.WorkMorning : DayStage.WorkAfternoon);
                    return;
                }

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

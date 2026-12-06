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
                    return IsOnFloor18
                        ? $"Nghỉ phép: Xuống tầng 1 ra Quán Cafe gặp {leaveMeetingLead.ContactName} chốt HĐ"
                        : $"Nghỉ phép: Gặp {leaveMeetingLead.ContactName} ({leaveMeetingLead.CompanyName}) tại Quán Cafe ký HĐ LED";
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
                return IsOnFloor18
                    ? $"Xuống tầng 1 ra Quán Cafe gặp {meetingLead.ContactName} chốt HĐ"
                    : $"Gặp {meetingLead.ContactName} ({meetingLead.CompanyName}) tại Quán Cafe ký HĐ LED";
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
            string itemName;
            string statSummary;

            switch (item)
            {
                case ShopItemId.WaterBottle:
                    cost = 10_000L;
                    thirstDelta = 50f;
                    itemName = "Nước suối lạnh";
                    statSummary = "+50% Khát";
                    break;

                case ShopItemId.IcedMilkCoffee:
                    cost = 25_000L;
                    thirstDelta = 30f;
                    fatigueDelta = -25f;
                    itemName = "Cà phê sữa đá";
                    statSummary = "+30% Khát, -25% Mệt";
                    break;

                case ShopItemId.SnacksBanhMi:
                    cost = 20_000L;
                    hungerDelta = 35f;
                    fatigueDelta = -5f;
                    itemName = "Bánh mì & Bánh kẹo";
                    statSummary = "+35% Đói, -5% Mệt";
                    break;

                case ShopItemId.EnergyDrink:
                    cost = 15_000L;
                    thirstDelta = 35f;
                    fatigueDelta = -20f;
                    itemName = "Nước tăng lực";
                    statSummary = "+35% Khát, -20% Mệt";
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

            if (HanoiWeatherAndDayNight.Instance != null)
            {
                HanoiWeatherAndDayNight.Instance.RollWeatherForDay(CurrentDay);
            }

            string morningMsg = $"Chào buổi sáng ngày {CurrentDay}/{TotalDaysInMonth} anh ơi! Em rán xúc xích xong rồi, dậy ăn sáng nhé!";
            AddPhoneMessage("Linh", morningMsg, false);
            RaiseDialogue("Linh", morningMsg);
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

        public MeetingDialogueTurn[] BuildMeetingScriptForLead(SalesLead lead)
        {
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

            return new MeetingDialogueTurn[]
            {
                // Turn 1: Mở đầu & giới thiệu Goldmoon Media
                new MeetingDialogueTurn
                {
                    ClientLine =
                        $"Chào em, {contact} đại diện {company}. Anh/chị đọc qua báo giá màn {screenInfo.DisplayName} rồi — bên Goldmoon Media có điểm gì nổi bật hơn các đơn vị DOOH khác?",
                    Options = new MeetingChoiceOption[]
                    {
                        new MeetingChoiceOption
                        {
                            Text = "Bên em ở tầng 18 Cao ốc 789, có nhiều màn LED đẹp tại Hà Nội, giá đang tốt lắm ạ.",
                            PersuasionDelta = 1,
                            ClientReaction = "Ừ, vị trí công ty rõ ràng là ổn, nhưng anh/chị muốn nghe sâu hơn về hiệu quả với tệp khách của bên mình."
                        },
                        new MeetingChoiceOption
                        {
                            Text = $"Goldmoon Media nắm vị trí vàng {screenInfo.DisplayName} ({screenInfo.SizeSpec}) — tiếp cận trực diện đúng tệp khách hàng ngành {industryName} giờ cao điểm.",
                            PersuasionDelta = 2,
                            ClientReaction = $"Nghe thuyết phục đấy! Đúng là tệp khách {industryName} của {company} đi qua trục này cực kỳ đông."
                        },
                        new MeetingChoiceOption
                        {
                            Text = "Màn này hot lắm, anh/chị ký nhanh hôm nay kẻo bên em bán mất slot cho đối thủ đấy!",
                            PersuasionDelta = -1,
                            ClientReaction = "Khoan đã em, bên anh/chị làm việc chuyên nghiệp chứ không thích bị ép ký vội như vậy đâu."
                        }
                    }
                },
                // Turn 2: Xử lý phản bác chi phí / hiệu quả màn LED
                new MeetingDialogueTurn
                {
                    ClientLine =
                        $"Thú thật mức {priceStr} cho gói {durationLabel} cũng không nhỏ. Làm sao bên {company} kiểm chứng được màn LED phát đủ tần suất và hiệu quả thực tế?",
                    Options = new MeetingChoiceOption[]
                    {
                        new MeetingChoiceOption
                        {
                            Text = "Goldmoon cam kết 120 spots/ngày (15s), trực tiếp đi chụp ảnh & quay nghiệm thu tại màn LED gửi Zalo định kỳ kèm báo cáo lưu lượng minh bạch.",
                            PersuasionDelta = 2,
                            ClientReaction = "Tuyệt vời! Có ảnh nghiệm thu thực tế gửi Zalo trực tiếp thì bên anh/chị hoàn toàn yên tâm trình ban giám đốc."
                        },
                        new MeetingChoiceOption
                        {
                            Text = "Các hãng lớn trả gấp đôi vẫn chạy bình thường, mức này rẻ rồi nên anh/chị đừng lo hiệu quả làm gì.",
                            PersuasionDelta = -1,
                            ClientReaction = "Nói thế chưa ổn em ạ. Ngân sách marketing nào cũng cần số liệu và cam kết nghiệm thu rõ ràng."
                        },
                        new MeetingChoiceOption
                        {
                            Text = "Anh/chị yên tâm màn LED lớn rất nổi bật, nếu chạy lâu dài bên em hỗ trợ thêm chiết khấu tốt hơn.",
                            PersuasionDelta = 1,
                            ClientReaction = "Chính sách chiết khấu dài hạn cũng đáng cân nhắc, miễn là nghiệm thu rõ ràng."
                        }
                    }
                },
                // Turn 3: Chốt thời hạn & điều khoản ký
                new MeetingDialogueTurn
                {
                    ClientLine =
                        $"Được rồi, về cơ bản bên {company} đã nắm phương án màn {screenInfo.DisplayName}. Em đề xuất phương án chốt thời hạn {durationLabel} và triển khai thế nào?",
                    Options = new MeetingChoiceOption[]
                    {
                        new MeetingChoiceOption
                        {
                            Text = "Anh/chị chuyển khoản trước 100% ngay tại đây rồi em mới gửi lịch phát sóng và hợp đồng sau nhé.",
                            PersuasionDelta = -1,
                            ClientReaction = "Không có chuyện thanh toán 100% trước khi có hợp đồng và lịch phát sóng đâu em!"
                        },
                        new MeetingChoiceOption
                        {
                            Text = "Em gửi sẵn bản thảo hợp đồng, anh/chị cứ cầm về cân nhắc thêm khi nào rảnh thì báo lại em.",
                            PersuasionDelta = 1,
                            ClientReaction = "Cũng thoải mái đấy, nhưng bên anh/chị đang muốn chốt lịch triển khai sớm nếu điều khoản rõ ràng."
                        },
                        new MeetingChoiceOption
                        {
                            Text = $"Mình ký hợp đồng gói {durationLabel} hôm nay theo tiến độ thanh toán chuẩn, chốt khung giờ vàng và em trực tiếp qua {screenInfo.DisplayName} chụp nghiệm thu ngay ngày đầu phát sóng!",
                            PersuasionDelta = 2,
                            ClientReaction = $"Chốt luôn em! Phong cách tư vấn của Goldmoon Media rất chuyên nghiệp — ký hợp đồng ngay hôm nay!"
                        }
                    }
                }
            };
        }

        public bool FinalizeChoiceBasedMeeting(
            string leadId,
            int totalPersuasionScore,
            out string outcome,
            out ActiveLedContract signedContract)
        {
            signedContract = null;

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

            if (lead.Status == LeadStatus.ContractSigned)
            {
                outcome = $"Hợp đồng với {lead.CompanyName} đã được ký trước đó rồi.";
                return false;
            }

            AdvanceTimeMinutes(45);
            AdjustFatigue(5.0f);

            if (totalPersuasionScore >= 4)
            {
                LedScreenInfo screenInfo = SalesPipelineEngine.GetLedScreenInfo(lead.ProposedScreen);
                string durationLabel = SalesPipelineEngine.GetDurationLabelVi(lead.ProposedDuration);
                long contractValue = lead.ProposedTotalVnd > 0L
                    ? lead.ProposedTotalVnd
                    : SalesPipelineEngine.CalculateRecommendedTotalVnd(lead.ProposedScreen, lead.ProposedDuration);
                long commission = SalesPipelineEngine.CalculateCommissionVnd(contractValue);

                lead.Status = LeadStatus.ContractSigned;
                lead.MeetingPitchDone = true;

                signedContract = new ActiveLedContract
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
                    $"KÝ HỢP ĐỒNG THÀNH CÔNG! {lead.ContactName} ({lead.CompanyName}) hài lòng với buổi tư vấn và ký gói {durationLabel} màn {screenInfo.DisplayName} trị giá {SalesPipelineEngine.FormatVnd(contractValue)}. Hoa hồng 6%: +{SalesPipelineEngine.FormatVnd(commission)} đã cộng vào tiền mặt! Nhớ ra màn LED chụp ảnh nghiệm thu gửi Zalo khách nhé!{debtHint}";
                lead.LastReplyText = $"Đã ký HĐ {SalesPipelineEngine.FormatVndShort(contractValue)} ({durationLabel})";

                AddPhoneMessage(
                    "Kế toán Goldmoon",
                    $"Chúc mừng chốt HĐ {lead.CompanyName}! Đã chuyển hoa hồng 6% (+{SalesPipelineEngine.FormatVnd(commission)}) vào tiền mặt.{debtHint}",
                    false);
                RaiseDialogue(lead.ContactName, outcome);
                RaiseToast($"KÝ HỢP ĐỒNG THÀNH CÔNG! Hoa hồng 6%: +{SalesPipelineEngine.FormatVnd(commission)}");
                SaveProgress();
                RecomputeStage();
                NotifyStateChanged();
                return true;
            }

            // Persuasion score < 4: client rejects!
            lead.Status = LeadStatus.Lost;
            lead.MeetingPitchDone = true;
            signedContract = null;
            outcome =
                $"Khách hàng {lead.ContactName} ({lead.CompanyName}) thấy cách tư vấn chưa thuyết phục nên chưa ký hợp đồng đợt này. Hãy rút kinh nghiệm, mở Laptop Goldmoon tìm khách tiềm năng khác nhé!";
            lead.LastReplyText = "Chưa thuyết phục — Khách từ chối ký hợp đồng";

            RaiseDialogue(lead.ContactName, outcome);
            RaiseToast("Khách hàng chưa chốt hợp đồng đợt này (tư vấn chưa đủ thuyết phục)!");
            SaveProgress();
            RecomputeStage();
            NotifyStateChanged();
            return false;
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

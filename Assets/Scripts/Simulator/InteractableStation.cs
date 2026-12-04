using System;
using System.Collections.Generic;
using PRJ3.Player;
using UnityEngine;

namespace PRJ3.Simulator
{
    /// <summary>
    /// Physical interactive point in the Hanoi Goldmoon Media simulator world.
    /// Registers itself globally, computes context-sensitive Vietnamese action prompts,
    /// dispatches gameplay actions to <see cref="GoldmoonGameState"/>, and raises UI events
    /// for the Goldmoon Laptop OS, Client Meeting pitch modal, and LED acceptance photo mode.
    /// </summary>
    public class InteractableStation : MonoBehaviour
    {
        public static readonly List<InteractableStation> All = new List<InteractableStation>();

        /// <summary>Raised when the player interacts with the Floor 18 Goldmoon laptop desk.</summary>
        public static event Action LaptopOpenRequested;

        /// <summary>Raised when the player interacts with the client meeting cafe for a booked meeting.</summary>
        public static event Action ClientMeetingOpenRequested;

        /// <summary>Raised when the player enters LED acceptance photo mode at a billboard.</summary>
        public static event Action<LedScreenId, Transform> LedPhotoModeRequested;

        [Header("Station Identity")]
        [SerializeField] private StationType stationType = StationType.GoldmoonLaptopDesk;
        [SerializeField] private LedScreenId ledScreenId = LedScreenId.VincomOceanParkOutdoor;
        [SerializeField] private string displayTitle = string.Empty;

        [Header("Interaction Range")]
        [SerializeField] private float interactRadius = 3.2f;
        [SerializeField] private bool allowWhileRiding = false;

        [Header("Optional Anchors")]
        [SerializeField] private Transform interactionPoint;
        [SerializeField] private Transform photoTargetTransform;
        [SerializeField] private Transform elevatorArrivalAnchor;

        public StationType StationType
        {
            get => stationType;
            set
            {
                stationType = value;
                if (IsDefaultRideInteractable(stationType))
                {
                    allowWhileRiding = true;
                }
            }
        }

        public LedScreenId LedScreenId
        {
            get => ledScreenId;
            set => ledScreenId = value;
        }

        public string DisplayTitle
        {
            get => string.IsNullOrEmpty(displayTitle) ? GetDefaultTitle(stationType, ledScreenId) : displayTitle;
            set => displayTitle = value;
        }

        public float InteractRadius
        {
            get => Mathf.Max(interactRadius, GetMinimumInteractRadius(stationType));
            set => interactRadius = Mathf.Max(GetMinimumInteractRadius(stationType), value);
        }

        public bool AllowWhileRiding
        {
            get => allowWhileRiding || IsDefaultRideInteractable(stationType);
            set => allowWhileRiding = value;
        }

        public Vector3 InteractionPosition => interactionPoint != null ? interactionPoint.position : transform.position;

        public Transform PhotoTargetTransform => photoTargetTransform != null ? photoTargetTransform : transform;

        public Transform ElevatorArrivalAnchor
        {
            get => elevatorArrivalAnchor;
            set
            {
                elevatorArrivalAnchor = value;
                RegisterElevatorAnchorIfApplicable();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            All.Clear();
            LaptopOpenRequested = null;
            ClientMeetingOpenRequested = null;
            LedPhotoModeRequested = null;
            Floor18TeleportRegistry.ResetStaticState();
        }

        private void Awake()
        {
            interactRadius = Mathf.Max(interactRadius, GetMinimumInteractRadius(stationType));
            if (IsDefaultRideInteractable(stationType))
            {
                allowWhileRiding = true;
            }

            RegisterElevatorAnchorIfApplicable();
            Floor18TeleportRegistry.EnsureSubscribed();
        }

        private void OnValidate()
        {
            float minRadius = GetMinimumInteractRadius(stationType);
            if (interactRadius < minRadius)
            {
                interactRadius = minRadius;
            }

            if (IsDefaultRideInteractable(stationType))
            {
                allowWhileRiding = true;
            }
        }

        private void OnEnable()
        {
            interactRadius = Mathf.Max(interactRadius, GetMinimumInteractRadius(stationType));
            if (!All.Contains(this))
            {
                All.Add(this);
            }

            RegisterElevatorAnchorIfApplicable();
            Floor18TeleportRegistry.EnsureSubscribed();
        }

        private void OnDisable()
        {
            All.Remove(this);
        }

        /// <summary>
        /// Runtime or Editor helper to configure a station cleanly in one call.
        /// </summary>
        public void Configure(
            StationType type,
            string title = "",
            float radius = 3.2f,
            bool allowRiding = false,
            LedScreenId screenId = LedScreenId.VincomOceanParkOutdoor,
            Transform photoTarget = null,
            Transform arrivalAnchor = null)
        {
            stationType = type;
            displayTitle = title ?? string.Empty;
            interactRadius = Mathf.Max(radius, GetMinimumInteractRadius(type));
            allowWhileRiding = allowRiding || IsDefaultRideInteractable(type);
            ledScreenId = screenId;
            photoTargetTransform = photoTarget;
            elevatorArrivalAnchor = arrivalAnchor;

            RegisterElevatorAnchorIfApplicable();
        }

        /// <summary>
        /// Finds the highest-priority currently actionable station within its interactRadius.
        /// Returns null and an empty prompt when no relevant station is in range.
        /// </summary>
        public static InteractableStation FindNearest(Vector3 worldPos, bool isRiding, out string promptText)
        {
            promptText = string.Empty;
            GoldmoonGameState state = GoldmoonGameState.Instance;

            InteractableStation bestStation = null;
            string bestPrompt = string.Empty;
            int bestPriority = int.MinValue;
            float bestDistSq = float.MaxValue;

            for (int i = All.Count - 1; i >= 0; i--)
            {
                InteractableStation station = All[i];
                if (station == null)
                {
                    All.RemoveAt(i);
                    continue;
                }

                if (!station.isActiveAndEnabled)
                {
                    continue;
                }

                if (isRiding && !station.AllowWhileRiding)
                {
                    continue;
                }

                if (!station.IsWithinRange(worldPos, out float distSq))
                {
                    continue;
                }

                if (!station.TryGetActionPrompt(state, worldPos, out string candidatePrompt, out int priority))
                {
                    continue;
                }

                bool betterPriority = priority > bestPriority;
                bool samePriorityCloser = priority == bestPriority && distSq < bestDistSq;

                if (betterPriority || samePriorityCloser)
                {
                    bestPriority = priority;
                    bestDistSq = distSq;
                    bestStation = station;
                    bestPrompt = candidatePrompt;
                }
            }

            if (bestStation != null)
            {
                promptText = bestPrompt;
            }

            return bestStation;
        }

        /// <summary>
        /// Finds a registered station by type (and optional LED screen filter).
        /// </summary>
        public static InteractableStation FindByType(StationType type, LedScreenId? screenFilter = null)
        {
            for (int i = All.Count - 1; i >= 0; i--)
            {
                InteractableStation station = All[i];
                if (station == null)
                {
                    All.RemoveAt(i);
                    continue;
                }

                if (!station.isActiveAndEnabled || station.stationType != type)
                {
                    continue;
                }

                if (screenFilter.HasValue && station.ledScreenId != screenFilter.Value)
                {
                    continue;
                }

                return station;
            }

            return null;
        }

        /// <summary>
        /// Executes the interaction for this station, dispatching to <see cref="GoldmoonGameState"/>
        /// or firing the corresponding UI event.
        /// </summary>
        public void TriggerInteract()
        {
            Floor18TeleportRegistry.EnsureSubscribed();
            GoldmoonGameState state = GoldmoonGameState.Instance;

            if (state == null)
            {
                DispatchUiOnlyFallback();
                return;
            }

            DailyChecklist today = state.Today;

            switch (stationType)
            {
                case StationType.KitchenStove:
                    if (today != null && !today.AteMorningSausage && state.TimeOfDayHours < 12f)
                    {
                        state.PerformMorningSausage();
                    }
                    else
                    {
                        state.PerformCookDinner();
                    }
                    break;

                case StationType.BathroomSink:
                    if (today != null && !today.BrushedAndWashed && state.TimeOfDayHours < 12f)
                    {
                        state.PerformBrushWash();
                    }
                    else
                    {
                        state.PerformShower();
                    }
                    break;

                case StationType.DiningTable:
                    if (today != null && !today.AteMorningSausage && state.TimeOfDayHours < 11.5f)
                    {
                        state.PerformMorningSausage();
                    }
                    else if (state.IsLunchBreak && (today == null || !today.AteLunchOrRested))
                    {
                        state.PerformLunchRest();
                    }
                    else
                    {
                        state.PerformEatDinner();
                    }
                    break;

                case StationType.DishSink:
                    state.PerformWashDishes();
                    break;

                case StationType.Bed:
                    if (state.IsLunchBreak && (today == null || !today.AteLunchOrRested))
                    {
                        state.PerformLunchRest();
                    }
                    else
                    {
                        state.PerformSleepNextDay();
                    }
                    break;

                case StationType.DinhThonStop:
                    if (today != null && !today.DroppedLinhAtDinhThon)
                    {
                        state.PerformDropOffLinhAtDinhThon();
                    }
                    else
                    {
                        state.PerformPickUpLinhAtDinhThon();
                    }
                    break;

                case StationType.Tower789Reception:
                    state.PerformExchangeCccdAtReception();
                    break;

                case StationType.ElevatorGroundTo18:
                {
                    RegisterElevatorAnchorIfApplicable();
                    Floor18TeleportRegistry.EnsureSubscribed();
                    bool prevOnFloor18 = state.IsOnFloor18;
                    state.PerformUseElevator(true);
                    if (state.HasFloor18Card && (state.IsOnFloor18 || prevOnFloor18 != state.IsOnFloor18))
                    {
                        Floor18TeleportRegistry.EnsurePlayerOnExpectedFloor(true);
                    }
                    break;
                }

                case StationType.Elevator18ToGround:
                {
                    RegisterElevatorAnchorIfApplicable();
                    Floor18TeleportRegistry.EnsureSubscribed();
                    state.PerformUseElevator(false);
                    if (!state.IsOnFloor18)
                    {
                        Floor18TeleportRegistry.EnsurePlayerOnExpectedFloor(false);
                    }
                    break;
                }

                case StationType.FingerprintScanner:
                    state.PerformFingerprintScan();
                    break;

                case StationType.GoldmoonLaptopDesk:
                    LaptopOpenRequested?.Invoke();
                    break;

                case StationType.ClientMeetingCafe:
                    if (state.GetBookableMeetingLeadNow() != null)
                    {
                        ClientMeetingOpenRequested?.Invoke();
                    }
                    else if (state.IsLunchBreak && (today == null || !today.AteLunchOrRested))
                    {
                        state.PerformLunchRest();
                    }
                    else if (state.Thirst < 85f)
                    {
                        state.PerformDrinkWater();
                    }
                    else
                    {
                        ClientMeetingOpenRequested?.Invoke();
                    }
                    break;

                case StationType.LedBillboard:
                    Transform photoTarget = PhotoTargetTransform;
                    LedPhotoCaptureController controller = LedPhotoCaptureController.EnsureInstance();
                    if (controller != null)
                    {
                        controller.EnterPhotoMode(ledScreenId, photoTarget);
                    }
                    LedPhotoModeRequested?.Invoke(ledScreenId, photoTarget);
                    break;

                case StationType.WaterDispenser:
                    state.PerformDrinkWater();
                    break;
            }
        }

        private void DispatchUiOnlyFallback()
        {
            switch (stationType)
            {
                case StationType.GoldmoonLaptopDesk:
                    LaptopOpenRequested?.Invoke();
                    break;
                case StationType.ClientMeetingCafe:
                    ClientMeetingOpenRequested?.Invoke();
                    break;
                case StationType.LedBillboard:
                    Transform photoTarget = PhotoTargetTransform;
                    LedPhotoCaptureController controller = LedPhotoCaptureController.EnsureInstance();
                    if (controller != null)
                    {
                        controller.EnterPhotoMode(ledScreenId, photoTarget);
                    }
                    LedPhotoModeRequested?.Invoke(ledScreenId, photoTarget);
                    break;
            }
        }

        private bool IsWithinRange(Vector3 worldPos, out float distSq)
        {
            Vector3 anchor = InteractionPosition;
            Vector3 delta = anchor - worldPos;
            float maxVertical = stationType == StationType.LedBillboard ? 14f : 4.2f;
            float radius = InteractRadius;

            if (Mathf.Abs(delta.y) > maxVertical)
            {
                distSq = float.MaxValue;
                return false;
            }

            if (stationType == StationType.LedBillboard)
            {
                // Billboards stand tall above streets; check horizontal radius generously.
                float horizSq = delta.x * delta.x + delta.z * delta.z;
                distSq = horizSq;
                return horizSq <= radius * radius;
            }

            distSq = delta.sqrMagnitude;
            return distSq <= radius * radius;
        }

        private bool TryGetActionPrompt(GoldmoonGameState state, Vector3 playerWorldPos, out string prompt, out int priority)
        {
            prompt = string.Empty;
            priority = 0;

            if (state == null)
            {
                prompt = $"{DisplayTitle} [E]";
                priority = 1;
                return true;
            }

            DailyChecklist today = state.Today;
            if (today == null)
            {
                prompt = $"{DisplayTitle} [E]";
                priority = 1;
                return true;
            }

            switch (stationType)
            {
                case StationType.KitchenStove:
                    if (!today.AteMorningSausage && state.TimeOfDayHours < 12f)
                    {
                        prompt = "Ăn xúc xích Linh nấu [E]";
                        priority = 10;
                        return true;
                    }
                    if (!today.CookedDinner &&
                        (today.PickedUpLinh || state.CurrentStage == DayStage.EveningHomeRoutine || state.TimeOfDayHours >= 17.5f))
                    {
                        prompt = "Nấu cơm tối cùng Linh [E]";
                        priority = today.PickedUpLinh ? 10 : 6;
                        return true;
                    }
                    return false;

                case StationType.BathroomSink:
                    if (!today.BrushedAndWashed && state.TimeOfDayHours < 12f)
                    {
                        prompt = "Đánh răng & rửa mặt [E]";
                        priority = 10;
                        return true;
                    }
                    if (!today.Showered &&
                        (today.PickedUpLinh || today.CookedDinner || state.CurrentStage == DayStage.EveningHomeRoutine || state.TimeOfDayHours >= 18f))
                    {
                        prompt = "Tắm rửa buổi tối [E]";
                        priority = today.CookedDinner ? 10 : 7;
                        return true;
                    }
                    return false;

                case StationType.DiningTable:
                    if (!today.AteMorningSausage && state.TimeOfDayHours < 11.5f)
                    {
                        prompt = "Ăn xúc xích Linh nấu [E]";
                        priority = 10;
                        return true;
                    }
                    if (state.IsLunchBreak && !today.AteLunchOrRested)
                    {
                        prompt = "Ăn trưa & nghỉ trưa (12:00–13:30) [E]";
                        priority = 9;
                        return true;
                    }
                    if (!today.AteDinner &&
                        (today.CookedDinner || state.CurrentStage == DayStage.EveningHomeRoutine || state.TimeOfDayHours >= 18.5f))
                    {
                        prompt = "Ăn cơm tối cùng Linh [E]";
                        priority = today.CookedDinner ? 10 : 5;
                        return true;
                    }
                    return false;

                case StationType.DishSink:
                    if (!today.WashedDishes &&
                        (today.AteDinner || state.CurrentStage == DayStage.EveningHomeRoutine || state.TimeOfDayHours >= 19f))
                    {
                        prompt = "Rửa bát dọn bếp [E]";
                        priority = today.AteDinner ? 10 : 5;
                        return true;
                    }
                    return false;

                case StationType.Bed:
                    if (state.IsLunchBreak && !today.AteLunchOrRested)
                    {
                        prompt = "Nghỉ trưa [E]";
                        priority = 7;
                        return true;
                    }
                    if (state.CurrentStage == DayStage.ReadyToSleep ||
                        today.WashedDishes ||
                        (today.AteDinner && today.WashedDishes) ||
                        today.CheckedOutFingerprint ||
                        state.Energy <= 15 ||
                        state.TimeOfDayHours >= 19.5f)
                    {
                        prompt = "Đi ngủ (qua ngày mới) [E]";
                        priority = (state.CurrentStage == DayStage.ReadyToSleep || today.WashedDishes) ? 10 : 6;
                        return true;
                    }
                    return false;

                case StationType.DinhThonStop:
                    if (!today.DroppedLinhAtDinhThon)
                    {
                        prompt = "Đưa Linh xuống Đình Thôn [E]";
                        priority = (today.AteMorningSausage && today.BrushedAndWashed) ? 10 : 7;
                        return true;
                    }
                    if (!today.PickedUpLinh &&
                        (state.CurrentStage == DayStage.RushHourPickupLinh ||
                         today.CheckedOutFingerprint ||
                         today.ReturnedCardForCccd ||
                         state.TimeOfDayHours >= 16.5f))
                    {
                        prompt = "Đón Linh về nhà [E]";
                        priority = 11;
                        return true;
                    }
                    return false;

                case StationType.Tower789Reception:
                    if (!state.HasFloor18Card)
                    {
                        prompt = "Đổi CCCD lấy thẻ tầng 18 [E]";
                        priority = !today.ExchangedCccdForCard18 ? 11 : 8;
                        return true;
                    }
                    if (!today.ReturnedCardForCccd &&
                        (today.CheckedOutFingerprint ||
                         (state.CurrentStage == DayStage.LeaveOfficeAndReturnCard && !today.CheckedInFingerprint) ||
                         (state.TimeOfDayHours >= 17.5f && !today.CheckedInFingerprint)))
                    {
                        prompt = "Trả thẻ tầng 18 lấy lại CCCD [E]";
                        priority = 12;
                        return true;
                    }
                    // Prevent accidental immediate card return right after exchanging CCCD in the morning
                    // before taking the elevator up to Floor 18.
                    if (!today.CheckedInFingerprint && !today.CheckedOutFingerprint && state.TimeOfDayHours < 16.5f)
                    {
                        return false;
                    }
                    prompt = "Trả thẻ tầng 18 tại lễ tân [E]";
                    priority = 3;
                    return true;

                case StationType.ElevatorGroundTo18:
                {
                    bool physicallyOnGround = playerWorldPos.y < 30f;
                    if (!state.IsOnFloor18 || physicallyOnGround)
                    {
                        if (state.HasFloor18Card)
                        {
                            bool returningCardNow = today.CheckedOutFingerprint && !today.ReturnedCardForCccd;
                            prompt = "Thang máy lên tầng 18 [E]";
                            priority = returningCardNow ? 5 : 12;
                        }
                        else
                        {
                            prompt = "Thang máy lên tầng 18 (Cần thẻ tầng 18) [E]";
                            priority = 5;
                        }
                        return true;
                    }
                    return false;
                }

                case StationType.Elevator18ToGround:
                {
                    bool physicallyOnFloor18 = playerWorldPos.y >= 30f;
                    if (state.IsOnFloor18 || physicallyOnFloor18)
                    {
                        prompt = "Thang máy xuống sảnh tầng 1 [E]";
                        priority = (state.CurrentStage == DayStage.LeaveOfficeAndReturnCard || today.CheckedOutFingerprint) ? 12 : 9;
                        return true;
                    }
                    return false;
                }

                case StationType.FingerprintScanner:
                    if (state.IsOnFloor18)
                    {
                        if (!today.CheckedInFingerprint)
                        {
                            prompt = "Chấm công vân tay Goldmoon [E]";
                            priority = 10;
                            return true;
                        }
                        if (!today.CheckedOutFingerprint)
                        {
                            bool readyToCheckout = state.TimeOfDayHours >= 17.0f || state.CurrentStage == DayStage.LeaveOfficeAndReturnCard;
                            prompt = readyToCheckout
                                ? "Chấm công vân tay tan làm [E]"
                                : "Chấm công vân tay Goldmoon [E]";
                            priority = readyToCheckout ? 10 : 4;
                            return true;
                        }
                    }
                    return false;

                case StationType.GoldmoonLaptopDesk:
                    if (state.IsOnFloor18)
                    {
                        prompt = "Mở Laptop Goldmoon [E]";
                        priority = 9;
                        return true;
                    }
                    return false;

                case StationType.ClientMeetingCafe:
                    SalesLead meetingLead = state.GetBookableMeetingLeadNow();
                    if (meetingLead != null)
                    {
                        prompt = $"Gặp khách hàng: {meetingLead.ContactName} [E]";
                        priority = 11;
                        return true;
                    }
                    if (state.IsLunchBreak && !today.AteLunchOrRested)
                    {
                        prompt = "Ăn trưa & nghỉ trưa [E]";
                        priority = 9;
                        return true;
                    }
                    if (state.Thirst < 85f)
                    {
                        prompt = "Uống nước giải khát tại Quán Café (+45% Khát) [E]";
                        priority = state.Thirst < 30f ? 10 : 6;
                        return true;
                    }
                    return false;

                case StationType.LedBillboard:
                    ActiveLedContract pendingTask = state.GetPendingPhotoTaskForScreen(ledScreenId);
                    if (pendingTask != null)
                    {
                        prompt = $"Chụp nghiệm thu màn LED ({GetShortLedName(ledScreenId)}) [E]";
                        priority = 11;
                        return true;
                    }
                    prompt = $"Ngắm & chụp thử màn LED ({GetShortLedName(ledScreenId)}) [E]";
                    priority = 3;
                    return true;

                case StationType.WaterDispenser:
                    prompt = state.Thirst < 95f
                        ? "Uống nước mát (+45% Khát) [E]"
                        : "Uống thêm nước mát [E]";
                    priority = state.Thirst < 30f ? 11 : (state.Thirst < 65f ? 7 : 4);
                    return true;
            }

            return false;
        }

        private void RegisterElevatorAnchorIfApplicable()
        {
            if (stationType != StationType.ElevatorGroundTo18 && stationType != StationType.Elevator18ToGround)
            {
                return;
            }

            Transform anchor = elevatorArrivalAnchor;
            if (anchor == null && transform.parent != null)
            {
                string expectedName = stationType == StationType.ElevatorGroundTo18
                    ? "GroundLobbySpawn"
                    : "Floor18LobbySpawn";
                Transform sibling = transform.parent.Find(expectedName);
                if (sibling != null)
                {
                    anchor = sibling;
                    elevatorArrivalAnchor = sibling;
                }
            }

            if (stationType == StationType.ElevatorGroundTo18)
            {
                if (anchor != null)
                {
                    Floor18TeleportRegistry.GroundLobbySpawn = anchor;
                }
            }
            else if (stationType == StationType.Elevator18ToGround)
            {
                if (anchor != null)
                {
                    Floor18TeleportRegistry.Floor18LobbySpawn = anchor;
                }
            }
        }

        private static float GetMinimumInteractRadius(StationType type)
        {
            switch (type)
            {
                case StationType.ElevatorGroundTo18:
                case StationType.Elevator18ToGround:
                    return 4.2f;
                case StationType.Tower789Reception:
                    return 4.0f;
                case StationType.WaterDispenser:
                    return 3.2f;
                default:
                    return 0.5f;
            }
        }

        private static bool IsDefaultRideInteractable(StationType type)
        {
            return type == StationType.DinhThonStop ||
                   type == StationType.LedBillboard ||
                   type == StationType.ClientMeetingCafe;
        }

        internal static string GetShortLedName(LedScreenId screenId)
        {
            switch (screenId)
            {
                case LedScreenId.VincomOceanParkOutdoor: return "Vincom Ocean Park";
                case LedScreenId.VincomRoyalCityIndoor: return "Vincom Royal City";
                case LedScreenId.VincomSmartCity: return "Vincom Smart City";
                case LedScreenId.HoangQuocVietJunction: return "Ngã tư Hoàng Quốc Việt";
                default: return "Màn LED Goldmoon";
            }
        }

        internal static string GetDefaultTitle(StationType type, LedScreenId screenId)
        {
            switch (type)
            {
                case StationType.Bed: return "Giường ngủ";
                case StationType.KitchenStove: return "Bếp nhà";
                case StationType.BathroomSink: return "Phòng tắm";
                case StationType.DiningTable: return "Bàn ăn";
                case StationType.DishSink: return "Bồn rửa bát";
                case StationType.DinhThonStop: return "Điểm dừng Đình Thôn";
                case StationType.Tower789Reception: return "Lễ tân Tòa nhà 789";
                case StationType.ElevatorGroundTo18: return "Thang máy Tầng 1 → Tầng 18";
                case StationType.Elevator18ToGround: return "Thang máy Tầng 18 → Tầng 1";
                case StationType.FingerprintScanner: return "Máy chấm công vân tay Goldmoon";
                case StationType.GoldmoonLaptopDesk: return "Bàn Laptop Goldmoon Media";
                case StationType.ClientMeetingCafe: return "Quán Cafe Gặp Khách Hàng";
                case StationType.LedBillboard: return $"Màn LED {GetShortLedName(screenId)}";
                case StationType.WaterDispenser: return "Bình nước mát";
                default: return type.ToString();
            }
        }
    }

    /// <summary>
    /// Lightweight static registry &amp; bulletproof teleport handler for Tower 789 Ground Lobby ↔ Floor 18 Goldmoon Media interior.
    /// Automatically listens to <see cref="GoldmoonGameState.Floor18TransitionRequested"/>, self-heals missing anchors
    /// via live station/object lookup + exact Tower 789 coordinate fallbacks, and guarantees local player teleportation.
    /// </summary>
    public static class Floor18TeleportRegistry
    {
        public static readonly Vector3 FallbackGroundLobbyPosition = new Vector3(135.8f, 0.55f, 351.4f);
        public static readonly Quaternion FallbackGroundLobbyRotation = Quaternion.identity;

        public static readonly Vector3 FallbackFloor18LobbyPosition = new Vector3(325.5f, 64.1f, 336.2f);
        public static readonly Quaternion FallbackFloor18LobbyRotation = Quaternion.Euler(0f, 180f, 0f);

        public static Transform GroundLobbySpawn { get; set; }
        public static Transform Floor18LobbySpawn { get; set; }

        private static GoldmoonGameState _subscribedState;

        public static void ResetStaticState()
        {
            if (_subscribedState != null)
            {
                _subscribedState.Floor18TransitionRequested -= HandleFloor18Transition;
                _subscribedState = null;
            }

            GroundLobbySpawn = null;
            Floor18LobbySpawn = null;
        }

        public static void RegisterAnchors(Transform groundLobbySpawn, Transform floor18LobbySpawn)
        {
            if (groundLobbySpawn != null)
            {
                GroundLobbySpawn = groundLobbySpawn;
            }

            if (floor18LobbySpawn != null)
            {
                Floor18LobbySpawn = floor18LobbySpawn;
            }

            EnsureSubscribed();
        }

        public static void EnsureSubscribed()
        {
            GoldmoonGameState current = GoldmoonGameState.Instance;
            if (current == null || current == _subscribedState)
            {
                return;
            }

            if (_subscribedState != null)
            {
                _subscribedState.Floor18TransitionRequested -= HandleFloor18Transition;
            }

            _subscribedState = current;
            _subscribedState.Floor18TransitionRequested += HandleFloor18Transition;
        }

        public static bool TryGetTeleportPose(bool toFloor18, out Vector3 worldPos, out Quaternion worldRot)
        {
            // 1. Registered anchor Transform
            Transform anchor = toFloor18 ? Floor18LobbySpawn : GroundLobbySpawn;
            if (anchor != null)
            {
                worldPos = anchor.position;
                worldRot = anchor.rotation;
                return true;
            }

            // 2. Active/inactive destination elevator station anchor or safe inward lobby offset
            StationType destType = toFloor18 ? StationType.Elevator18ToGround : StationType.ElevatorGroundTo18;
            InteractableStation destStation = InteractableStation.FindByType(destType);
            if (destStation == null)
            {
                InteractableStation[] allStations = UnityEngine.Object.FindObjectsByType<InteractableStation>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None);
                for (int i = 0; i < allStations.Length; i++)
                {
                    if (allStations[i] != null && allStations[i].StationType == destType)
                    {
                        destStation = allStations[i];
                        break;
                    }
                }
            }

            if (destStation != null)
            {
                if (destStation.ElevatorArrivalAnchor != null)
                {
                    if (toFloor18) Floor18LobbySpawn = destStation.ElevatorArrivalAnchor;
                    else GroundLobbySpawn = destStation.ElevatorArrivalAnchor;

                    worldPos = destStation.ElevatorArrivalAnchor.position;
                    worldRot = destStation.ElevatorArrivalAnchor.rotation;
                    return true;
                }

                // Safe inward offset: Floor 18 elevator is on North wall (+Z -> step South -Z);
                // Ground Lobby elevator is on South wall (-Z -> step North +Z).
                Vector3 inwardOffset = toFloor18
                    ? new Vector3(0f, 0.12f, -2.2f)
                    : new Vector3(0f, 0.12f, 2.2f);
                worldPos = destStation.InteractionPosition + inwardOffset;
                worldRot = toFloor18 ? FallbackFloor18LobbyRotation : FallbackGroundLobbyRotation;
                return true;
            }

            // 3. Direct named GameObject lookup in scene
            GameObject namedAnchor = GameObject.Find(toFloor18 ? "Floor18LobbySpawn" : "GroundLobbySpawn");
            if (namedAnchor != null)
            {
                if (toFloor18) Floor18LobbySpawn = namedAnchor.transform;
                else GroundLobbySpawn = namedAnchor.transform;

                worldPos = namedAnchor.transform.position;
                worldRot = namedAnchor.transform.rotation;
                return true;
            }

            // 4. Guaranteed exact Tower 789 coordinates fallback (teleport can NEVER fail due to null anchors!)
            worldPos = toFloor18 ? FallbackFloor18LobbyPosition : FallbackGroundLobbyPosition;
            worldRot = toFloor18 ? FallbackFloor18LobbyRotation : FallbackGroundLobbyRotation;
            return true;
        }

        /// <summary>
        /// Safety net called after elevator state transitions: if the local player is not yet
        /// physically on the expected floor (e.g. due to event ordering or stale anchor refs),
        /// executes teleportation immediately.
        /// </summary>
        public static void EnsurePlayerOnExpectedFloor(bool expectFloor18)
        {
            NetworkPlayerController localPlayer = ResolveLocalPlayer();
            if (localPlayer == null)
            {
                return;
            }

            bool isPhysicallyOnFloor18 = localPlayer.transform.position.y >= 30f;
            if (isPhysicallyOnFloor18 != expectFloor18)
            {
                ExecuteTeleportNow(localPlayer, expectFloor18);
            }
        }

        private static void HandleFloor18Transition(bool toFloor18)
        {
            NetworkPlayerController localPlayer = ResolveLocalPlayer();
            if (localPlayer == null)
            {
                return;
            }

            ExecuteTeleportNow(localPlayer, toFloor18);
        }

        private static void ExecuteTeleportNow(NetworkPlayerController localPlayer, bool toFloor18)
        {
            if (localPlayer == null)
            {
                return;
            }

            if (!TryGetTeleportPose(toFloor18, out Vector3 targetPos, out Quaternion targetRot))
            {
                return;
            }

            if (localPlayer.IsRiding)
            {
                localPlayer.TryToggleMount();
            }

            localPlayer.TeleportPlayer(targetPos, targetRot);

            // Final verification: guarantee transform actually landed on the target floor
            bool landedOnTarget = toFloor18
                ? localPlayer.transform.position.y >= 30f
                : localPlayer.transform.position.y < 30f;
            if (!landedOnTarget)
            {
                CharacterController cc = localPlayer.GetComponent<CharacterController>();
                bool wasEnabled = cc != null && cc.enabled;
                if (cc != null) cc.enabled = false;
                localPlayer.transform.SetPositionAndRotation(targetPos, targetRot);
                Physics.SyncTransforms();
                if (cc != null && wasEnabled) cc.enabled = true;
            }
        }

        private static NetworkPlayerController ResolveLocalPlayer()
        {
            if (NetworkPlayerController.LocalInstance != null)
            {
                return NetworkPlayerController.LocalInstance;
            }

            NetworkPlayerController[] players = UnityEngine.Object.FindObjectsByType<NetworkPlayerController>(
                FindObjectsSortMode.None);
            for (int i = 0; i < players.Length; i++)
            {
                if (players[i] != null && (!players[i].IsSpawned || players[i].IsOwner))
                {
                    return players[i];
                }
            }

            return players.Length > 0 ? players[0] : null;
        }
    }
}

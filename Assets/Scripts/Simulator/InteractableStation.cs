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

        /// <summary>Raised when the player interacts with the Le Quang Dao gas station.</summary>
        public static event Action GasStationOpenRequested;

        /// <summary>Raised when the player interacts with the Tower 789 convenience store.</summary>
        public static event Action ConvenienceStoreOpenRequested;

        /// <summary>Raised when the player interacts with the Tower 789 Pho shop.</summary>
        public static event Action PhoShopOpenRequested;

        public const float BathroomSinkEnforcedRadius = 1.85f;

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
                interactRadius = NormalizeInteractRadius(stationType, interactRadius);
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
            get => NormalizeInteractRadius(stationType, interactRadius);
            set => interactRadius = NormalizeInteractRadius(stationType, value);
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
            GasStationOpenRequested = null;
            ConvenienceStoreOpenRequested = null;
            PhoShopOpenRequested = null;
            Floor18TeleportRegistry.ResetStaticState();
        }

        private void Awake()
        {
            interactRadius = NormalizeInteractRadius(stationType, interactRadius);
            if (IsDefaultRideInteractable(stationType))
            {
                allowWhileRiding = true;
            }

            RegisterElevatorAnchorIfApplicable();
            Floor18TeleportRegistry.EnsureSubscribed();
        }

        private void OnValidate()
        {
            interactRadius = NormalizeInteractRadius(stationType, interactRadius);

            if (IsDefaultRideInteractable(stationType))
            {
                allowWhileRiding = true;
            }
        }

        private void OnEnable()
        {
            interactRadius = NormalizeInteractRadius(stationType, interactRadius);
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
            interactRadius = NormalizeInteractRadius(type, radius);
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
                    else if (state.IsOnApprovedLeaveToday &&
                             state.TimeOfDayHours < 17.5f &&
                             (today == null || !today.WashedDishes))
                    {
                        state.PerformLeaveDayRest();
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
                    else if (state.Thirst < 55f)
                    {
                        state.PerformDrinkWater();
                    }
                    else
                    {
                        SalesLead waitingFollowUp = state.GetNextFollowUpLeadWaiting();
                        if (waitingFollowUp != null)
                        {
                            int nextRound = waitingFollowUp.MeetingRound > 0 ? waitingFollowUp.MeetingRound : 2;
                            state.ShowToast($"Hẹn gặp lại {waitingFollowUp.CompanyName} (Buổi {nextRound}) vào Ngày {waitingFollowUp.FollowUpDueDay}!");
                        }
                        else if (state.Thirst < 85f)
                        {
                            state.PerformDrinkWater();
                        }
                        else
                        {
                            ClientMeetingOpenRequested?.Invoke();
                        }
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

                case StationType.HomeElevator4To1:
                    RegisterElevatorAnchorIfApplicable();
                    Floor18TeleportRegistry.EnsureSubscribed();
                    state.PerformHomeElevator(goingDownTo1: true);
                    break;

                case StationType.HomeElevator1To4:
                    RegisterElevatorAnchorIfApplicable();
                    Floor18TeleportRegistry.EnsureSubscribed();
                    state.PerformHomeElevator(goingDownTo1: false);
                    break;

                case StationType.Tower789BasementElevatorUp:
                    RegisterElevatorAnchorIfApplicable();
                    Floor18TeleportRegistry.EnsureSubscribed();
                    state.PerformTower789BasementElevator(goingUpToGround: true);
                    break;

                case StationType.Tower789GroundToBasement:
                    RegisterElevatorAnchorIfApplicable();
                    Floor18TeleportRegistry.EnsureSubscribed();
                    state.PerformTower789BasementElevator(goingUpToGround: false);
                    break;

                case StationType.GasStation:
                    GasStationOpenRequested?.Invoke();
                    break;

                case StationType.ConvenienceStore789:
                    ConvenienceStoreOpenRequested?.Invoke();
                    break;

                case StationType.PhoShop789:
                    PhoShopOpenRequested?.Invoke();
                    break;

                case StationType.GymTreadmill:
                case StationType.GymBenchPress:
                case StationType.GymDumbbellCurl:
                case StationType.GymPullUp:
                    state.PerformGymWorkout(stationType, out _);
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
                case StationType.GasStation:
                    GasStationOpenRequested?.Invoke();
                    break;
                case StationType.ConvenienceStore789:
                    ConvenienceStoreOpenRequested?.Invoke();
                    break;
                case StationType.PhoShop789:
                    PhoShopOpenRequested?.Invoke();
                    break;
            }
        }

        private bool IsWithinRange(Vector3 worldPos, out float distSq)
        {
            Vector3 anchor = InteractionPosition;
            Vector3 delta = anchor - worldPos;
            float maxVertical = stationType == StationType.LedBillboard
                ? 14f
                : (stationType == StationType.BathroomSink ? 2.4f : 4.2f);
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
                    if (state.IsOnApprovedLeaveToday &&
                        state.TimeOfDayHours < 17.5f &&
                        !today.WashedDishes)
                    {
                        prompt = "Nghỉ ngơi hồi sức (Ngày nghỉ phép) [E]";
                        priority = 8;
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
                        int round = meetingLead.MeetingRound > 0 ? meetingLead.MeetingRound : 1;
                        prompt = $"Gặp khách: {meetingLead.ContactName} (Buổi {round}) [E]";
                        priority = 11;
                        return true;
                    }
                    if (state.IsLunchBreak && !today.AteLunchOrRested)
                    {
                        prompt = "Ăn trưa & nghỉ trưa [E]";
                        priority = 9;
                        return true;
                    }
                    if (state.Thirst < 55f)
                    {
                        prompt = "Uống nước giải khát tại Quán Café (+45% Khát) [E]";
                        priority = state.Thirst < 30f ? 10 : 7;
                        return true;
                    }
                    SalesLead waitingFollowUp = state.GetNextFollowUpLeadWaiting();
                    if (waitingFollowUp != null)
                    {
                        int nextRound = waitingFollowUp.MeetingRound > 0 ? waitingFollowUp.MeetingRound : 2;
                        prompt = $"Hẹn gặp lại {waitingFollowUp.CompanyName} (Buổi {nextRound}) vào Ngày {waitingFollowUp.FollowUpDueDay} [E]";
                        priority = 6;
                        return true;
                    }
                    if (state.Thirst < 85f)
                    {
                        prompt = "Uống nước giải khát tại Quán Café (+45% Khát) [E]";
                        priority = 6;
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

                case StationType.HomeElevator4To1:
                    if (state.IsOnHomeFloor4 || playerWorldPos.y >= 6.0f)
                    {
                        bool readyToLeaveMorning = today.IsMorningRoutineComplete && !today.DroppedLinhAtDinhThon && state.TimeOfDayHours < 17.0f;
                        prompt = "Thang máy xuống Tầng 1 (lấy xe máy) [E]";
                        priority = readyToLeaveMorning ? 12 : 8;
                        return true;
                    }
                    return false;

                case StationType.HomeElevator1To4:
                    if (!state.IsOnHomeFloor4 || playerWorldPos.y < 6.0f)
                    {
                        bool returningEvening = today.PickedUpLinh ||
                                                state.TimeOfDayHours >= 17.5f ||
                                                state.CurrentStage == DayStage.EveningHomeRoutine ||
                                                (state.IsOnApprovedLeaveToday && today.DroppedLinhAtDinhThon);
                        prompt = "Thang máy lên Phòng trọ Tầng 4 [E]";
                        priority = returningEvening ? 12 : 8;
                        return true;
                    }
                    return false;

                case StationType.Tower789BasementElevatorUp:
                    if (state.IsInTower789Basement || playerWorldPos.y < -1.2f)
                    {
                        prompt = "Thang máy Hầm B1 lên Sảnh Tầng 1 (789) [E]";
                        priority = 11;
                        return true;
                    }
                    return false;

                case StationType.Tower789GroundToBasement:
                    if (!state.IsOnFloor18 && playerWorldPos.y >= -1.2f && playerWorldPos.y < 30f)
                    {
                        bool leavingForBike = today.ReturnedCardForCccd || (today.CheckedOutFingerprint && !state.HasFloor18Card);
                        prompt = "Thang máy xuống Hầm gửi xe B1 (789) [E]";
                        priority = leavingForBike ? 10 : 7;
                        return true;
                    }
                    return false;

                case StationType.GasStation:
                    prompt = "Đổ xăng tại Cây xăng Lê Quang Đạo [E]";
                    priority = 10;
                    return true;

                case StationType.ConvenienceStore789:
                    prompt = "Cửa hàng Tạp hóa 789 — Mua nước & đồ ăn [E]";
                    priority = (state.Thirst < 35f || state.Hunger < 35f || state.Fatigue > 70f) ? 10 : 7;
                    return true;

                case StationType.PhoShop789:
                    prompt = "Quán Phở Bò 789 — Ăn Phở nóng (45,000 đ) [E]";
                    priority = (state.Hunger < 40f || state.IsLunchBreak) ? 10 : 7;
                    return true;

                case StationType.GymTreadmill:
                    prompt = "Chạy máy Cardio (+Sức bền) [E]";
                    priority = 9;
                    return true;

                case StationType.GymBenchPress:
                    prompt = "Đẩy tạ đòn nằm (+Thể hình) [E]";
                    priority = 9;
                    return true;

                case StationType.GymDumbbellCurl:
                    prompt = "Tập tạ đơn tay trước (+Thể lực) [E]";
                    priority = 9;
                    return true;

                case StationType.GymPullUp:
                    prompt = "Hít xà đơn (+Sức bền/Lưng) [E]";
                    priority = 9;
                    return true;
            }

            return false;
        }

        private void RegisterElevatorAnchorIfApplicable()
        {
            Transform anchor = elevatorArrivalAnchor;

            switch (stationType)
            {
                case StationType.ElevatorGroundTo18:
                    anchor = ResolveSiblingAnchorIfNull(anchor, "GroundLobbySpawn");
                    if (anchor != null) Floor18TeleportRegistry.GroundLobbySpawn = anchor;
                    break;

                case StationType.Elevator18ToGround:
                    anchor = ResolveSiblingAnchorIfNull(anchor, "Floor18LobbySpawn");
                    if (anchor != null) Floor18TeleportRegistry.Floor18LobbySpawn = anchor;
                    break;

                case StationType.HomeElevator4To1:
                    anchor = ResolveSiblingAnchorIfNull(anchor, "HomeFloor4LobbySpawn");
                    if (anchor != null)
                    {
                        if (anchor.position.y >= 5.0f) Floor18TeleportRegistry.HomeFloor4LobbySpawn = anchor;
                        else Floor18TeleportRegistry.HomeFloor1LobbySpawn = anchor;
                    }
                    break;

                case StationType.HomeElevator1To4:
                    anchor = ResolveSiblingAnchorIfNull(anchor, "HomeFloor1LobbySpawn");
                    if (anchor != null)
                    {
                        if (anchor.position.y < 5.0f) Floor18TeleportRegistry.HomeFloor1LobbySpawn = anchor;
                        else Floor18TeleportRegistry.HomeFloor4LobbySpawn = anchor;
                    }
                    break;

                case StationType.Tower789BasementElevatorUp:
                    anchor = ResolveSiblingAnchorIfNull(anchor, "Tower789BasementSpawn");
                    if (anchor != null)
                    {
                        if (anchor.position.y < -1.5f) Floor18TeleportRegistry.Tower789BasementSpawn = anchor;
                        else Floor18TeleportRegistry.GroundLobbySpawn = anchor;
                    }
                    break;

                case StationType.Tower789GroundToBasement:
                    anchor = ResolveSiblingAnchorIfNull(anchor, "GroundLobbySpawn");
                    if (anchor != null)
                    {
                        if (anchor.position.y < -1.5f) Floor18TeleportRegistry.Tower789BasementSpawn = anchor;
                        else Floor18TeleportRegistry.GroundLobbySpawn = anchor;
                    }
                    break;
            }
        }

        private Transform ResolveSiblingAnchorIfNull(Transform current, string expectedName)
        {
            if (current != null || transform.parent == null)
            {
                return current;
            }

            Transform sibling = transform.parent.Find(expectedName);
            if (sibling != null)
            {
                elevatorArrivalAnchor = sibling;
                return sibling;
            }

            return null;
        }

        private static float NormalizeInteractRadius(StationType type, float radius)
        {
            if (type == StationType.BathroomSink)
            {
                return BathroomSinkEnforcedRadius;
            }

            return Mathf.Max(radius, GetMinimumInteractRadius(type));
        }

        private static float GetMinimumInteractRadius(StationType type)
        {
            switch (type)
            {
                case StationType.BathroomSink:
                    return BathroomSinkEnforcedRadius;
                case StationType.ElevatorGroundTo18:
                case StationType.Elevator18ToGround:
                    return 4.2f;
                case StationType.HomeElevator4To1:
                case StationType.HomeElevator1To4:
                    return 3.2f;
                case StationType.Tower789BasementElevatorUp:
                case StationType.Tower789GroundToBasement:
                    return 3.6f;
                case StationType.Tower789Reception:
                    return 4.0f;
                case StationType.GasStation:
                    return 5.0f;
                case StationType.ConvenienceStore789:
                case StationType.PhoShop789:
                case StationType.WaterDispenser:
                    return 3.2f;
                case StationType.GymTreadmill:
                case StationType.GymBenchPress:
                case StationType.GymDumbbellCurl:
                case StationType.GymPullUp:
                    return 2.4f;
                default:
                    return 0.5f;
            }
        }

        private static bool IsDefaultRideInteractable(StationType type)
        {
            return type == StationType.DinhThonStop ||
                   type == StationType.LedBillboard ||
                   type == StationType.ClientMeetingCafe ||
                   type == StationType.GasStation;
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
                case StationType.HomeElevator4To1: return "Thang máy Nhà Phú Đô (T4 → T1)";
                case StationType.HomeElevator1To4: return "Thang máy Nhà Phú Đô (T1 → T4)";
                case StationType.Tower789BasementElevatorUp: return "Thang máy Hầm B1 → Sảnh 789";
                case StationType.Tower789GroundToBasement: return "Thang máy Sảnh 789 → Hầm B1";
                case StationType.GasStation: return "Cây xăng Lê Quang Đạo";
                case StationType.ConvenienceStore789: return "Cửa hàng Tạp hóa 789";
                case StationType.PhoShop789: return "Quán Phở Bò 789";
                case StationType.GymTreadmill: return "Máy chạy bộ Cardio";
                case StationType.GymBenchPress: return "Giàn đẩy tạ đòn nằm";
                case StationType.GymDumbbellCurl: return "Khu tạ đơn tay trước";
                case StationType.GymPullUp: return "Khung hít xà đơn";
                default: return type.ToString();
            }
        }
    }

    /// <summary>
    /// Static registry &amp; bulletproof multi-elevator teleport handler covering all 3 Hanoi elevator pairs:
    /// 1) Phú Đô Home Floor 4 ↔ Floor 1 Lobby,
    /// 2) Tower 789 Basement B1 ↔ Ground Lobby,
    /// 3) Tower 789 Ground Lobby ↔ Floor 18 Goldmoon Media interior.
    /// Automatically listens to <see cref="GoldmoonGameState.Floor18TransitionRequested"/> and
    /// <see cref="GoldmoonGameState.ElevatorTransitionRequested"/>, self-heals missing anchors via
    /// live station/object lookup + exact West Hanoi coordinate fallbacks, and guarantees local player teleportation.
    /// </summary>
    public static class Floor18TeleportRegistry
    {
        public static readonly Vector3 FallbackHomeFloor4LobbyPosition = new Vector3(-242f, 10.9f, -176.5f);
        public static readonly Quaternion FallbackHomeFloor4LobbyRotation = Quaternion.Euler(0f, 180f, 0f);

        public static readonly Vector3 FallbackHomeFloor1LobbyPosition = new Vector3(-242f, 0.15f, -175.8f);
        public static readonly Quaternion FallbackHomeFloor1LobbyRotation = Quaternion.identity;

        public static readonly Vector3 FallbackTower789BasementPosition = new Vector3(138f, -4.1f, 339f);
        public static readonly Quaternion FallbackTower789BasementRotation = Quaternion.identity;

        public static readonly Vector3 FallbackGroundLobbyPosition = new Vector3(135.8f, 0.55f, 351.4f);
        public static readonly Quaternion FallbackGroundLobbyRotation = Quaternion.identity;

        public static readonly Vector3 FallbackFloor18LobbyPosition = new Vector3(325.5f, 64.1f, 336.2f);
        public static readonly Quaternion FallbackFloor18LobbyRotation = Quaternion.Euler(0f, 180f, 0f);

        public static Transform HomeFloor4LobbySpawn { get; set; }
        public static Transform HomeFloor1LobbySpawn { get; set; }
        public static Transform Tower789BasementSpawn { get; set; }
        public static Transform GroundLobbySpawn { get; set; }
        public static Transform Floor18LobbySpawn { get; set; }

        private static GoldmoonGameState _subscribedState;

        public static void ResetStaticState()
        {
            if (_subscribedState != null)
            {
                _subscribedState.Floor18TransitionRequested -= HandleFloor18Transition;
                _subscribedState.ElevatorTransitionRequested -= HandleElevatorTransition;
                _subscribedState = null;
            }

            HomeFloor4LobbySpawn = null;
            HomeFloor1LobbySpawn = null;
            Tower789BasementSpawn = null;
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

        public static void RegisterHomeAnchors(Transform homeFloor4LobbySpawn, Transform homeFloor1LobbySpawn)
        {
            if (homeFloor4LobbySpawn != null)
            {
                HomeFloor4LobbySpawn = homeFloor4LobbySpawn;
            }

            if (homeFloor1LobbySpawn != null)
            {
                HomeFloor1LobbySpawn = homeFloor1LobbySpawn;
            }

            EnsureSubscribed();
        }

        public static void RegisterTower789BasementAnchors(Transform basementSpawn, Transform groundLobbySpawn = null)
        {
            if (basementSpawn != null)
            {
                Tower789BasementSpawn = basementSpawn;
            }

            if (groundLobbySpawn != null)
            {
                GroundLobbySpawn = groundLobbySpawn;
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
                _subscribedState.ElevatorTransitionRequested -= HandleElevatorTransition;
            }

            _subscribedState = current;
            _subscribedState.Floor18TransitionRequested += HandleFloor18Transition;
            _subscribedState.ElevatorTransitionRequested += HandleElevatorTransition;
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
            InteractableStation destStation = FindStationIncludingInactive(destType);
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

        public static bool TryGetElevatorTeleportPose(string transitionKey, out Vector3 worldPos, out Quaternion worldRot)
        {
            switch (transitionKey)
            {
                case "Tower789GroundTo18":
                    return TryGetTeleportPose(true, out worldPos, out worldRot);

                case "Tower78918ToGround":
                    return TryGetTeleportPose(false, out worldPos, out worldRot);

                case "Home4To1":
                    return ResolvePoseWithHeightGuard(
                        HomeFloor1LobbySpawn,
                        StationType.HomeElevator1To4,
                        StationType.HomeElevator4To1,
                        "HomeFloor1LobbySpawn",
                        minY: -2.0f,
                        maxY: 5.0f,
                        stationOffset: new Vector3(0f, 0.10f, 1.8f),
                        FallbackHomeFloor1LobbyPosition,
                        FallbackHomeFloor1LobbyRotation,
                        t => HomeFloor1LobbySpawn = t,
                        out worldPos,
                        out worldRot);

                case "Home1To4":
                    return ResolvePoseWithHeightGuard(
                        HomeFloor4LobbySpawn,
                        StationType.HomeElevator4To1,
                        StationType.HomeElevator1To4,
                        "HomeFloor4LobbySpawn",
                        minY: 5.0f,
                        maxY: 25.0f,
                        stationOffset: new Vector3(0f, 0.10f, -1.8f),
                        FallbackHomeFloor4LobbyPosition,
                        FallbackHomeFloor4LobbyRotation,
                        t => HomeFloor4LobbySpawn = t,
                        out worldPos,
                        out worldRot);

                case "Tower789GroundToB1":
                    return ResolvePoseWithHeightGuard(
                        Tower789BasementSpawn,
                        StationType.Tower789BasementElevatorUp,
                        StationType.Tower789GroundToBasement,
                        "Tower789BasementSpawn",
                        minY: -12.0f,
                        maxY: -1.5f,
                        stationOffset: new Vector3(0f, 0.10f, 2.0f),
                        FallbackTower789BasementPosition,
                        FallbackTower789BasementRotation,
                        t => Tower789BasementSpawn = t,
                        out worldPos,
                        out worldRot);

                case "Tower789B1ToGround":
                    return ResolvePoseWithHeightGuard(
                        GroundLobbySpawn,
                        StationType.Tower789GroundToBasement,
                        StationType.Tower789BasementElevatorUp,
                        "GroundLobbySpawn",
                        minY: -1.5f,
                        maxY: 25.0f,
                        stationOffset: new Vector3(0f, 0.12f, 2.0f),
                        FallbackGroundLobbyPosition,
                        FallbackGroundLobbyRotation,
                        t => GroundLobbySpawn = t,
                        out worldPos,
                        out worldRot);

                default:
                    worldPos = FallbackGroundLobbyPosition;
                    worldRot = FallbackGroundLobbyRotation;
                    return false;
            }
        }

        /// <summary>
        /// Safety net called after Floor 18 elevator state transitions: if the local player is not yet
        /// physically on the expected floor, executes teleportation immediately.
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

        /// <summary>
        /// Safety net called after any multi-elevator transition key to verify the local player
        /// landed physically at the expected floor elevation.
        /// </summary>
        public static void EnsurePlayerAtElevatorTarget(string transitionKey)
        {
            if (string.IsNullOrEmpty(transitionKey))
            {
                return;
            }

            if (transitionKey == "Tower789GroundTo18")
            {
                EnsurePlayerOnExpectedFloor(true);
                return;
            }

            if (transitionKey == "Tower78918ToGround")
            {
                EnsurePlayerOnExpectedFloor(false);
                return;
            }

            NetworkPlayerController localPlayer = ResolveLocalPlayer();
            if (localPlayer == null)
            {
                return;
            }

            if (!IsPlayerAtExpectedElevation(localPlayer.transform.position, transitionKey))
            {
                ExecuteElevatorKeyTeleportNow(localPlayer, transitionKey);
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

        private static void HandleElevatorTransition(string transitionKey)
        {
            if (string.IsNullOrEmpty(transitionKey))
            {
                return;
            }

            // Floor 18 pair is already handled by HandleFloor18Transition; only run safety check to avoid double teleport.
            if (transitionKey == "Tower789GroundTo18")
            {
                EnsurePlayerOnExpectedFloor(true);
                return;
            }

            if (transitionKey == "Tower78918ToGround")
            {
                EnsurePlayerOnExpectedFloor(false);
                return;
            }

            NetworkPlayerController localPlayer = ResolveLocalPlayer();
            if (localPlayer == null)
            {
                return;
            }

            ExecuteElevatorKeyTeleportNow(localPlayer, transitionKey);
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

            TeleportPlayerGuaranteed(
                localPlayer,
                targetPos,
                targetRot,
                pos => toFloor18 ? pos.y >= 30f : pos.y < 30f);
        }

        private static void ExecuteElevatorKeyTeleportNow(NetworkPlayerController localPlayer, string transitionKey)
        {
            if (localPlayer == null)
            {
                return;
            }

            if (!TryGetElevatorTeleportPose(transitionKey, out Vector3 targetPos, out Quaternion targetRot))
            {
                return;
            }

            TeleportPlayerGuaranteed(
                localPlayer,
                targetPos,
                targetRot,
                pos => IsPlayerAtExpectedElevation(pos, transitionKey));
        }

        private static void TeleportPlayerGuaranteed(
            NetworkPlayerController localPlayer,
            Vector3 targetPos,
            Quaternion targetRot,
            Func<Vector3, bool> verifyLanded)
        {
            if (localPlayer.IsRiding)
            {
                localPlayer.TryToggleMount();
            }

            localPlayer.TeleportPlayer(targetPos, targetRot);

            if (verifyLanded != null && !verifyLanded(localPlayer.transform.position))
            {
                CharacterController cc = localPlayer.GetComponent<CharacterController>();
                bool wasEnabled = cc != null && cc.enabled;
                if (cc != null) cc.enabled = false;
                localPlayer.transform.SetPositionAndRotation(targetPos, targetRot);
                Physics.SyncTransforms();
                if (cc != null && wasEnabled) cc.enabled = true;
            }
        }

        private static bool IsPlayerAtExpectedElevation(Vector3 pos, string transitionKey)
        {
            switch (transitionKey)
            {
                case "Home4To1":
                    return pos.y >= -2.0f && pos.y < 5.0f;
                case "Home1To4":
                    return pos.y >= 5.0f && pos.y < 25.0f;
                case "Tower789GroundToB1":
                    return pos.y < -1.5f;
                case "Tower789B1ToGround":
                    return pos.y >= -1.5f && pos.y < 25.0f;
                case "Tower789GroundTo18":
                    return pos.y >= 30.0f;
                case "Tower78918ToGround":
                    return pos.y < 30.0f;
                default:
                    return true;
            }
        }

        private static bool ResolvePoseWithHeightGuard(
            Transform cachedAnchor,
            StationType destStationType,
            StationType sourceStationType,
            string namedObjectName,
            float minY,
            float maxY,
            Vector3 stationOffset,
            Vector3 fallbackPos,
            Quaternion fallbackRot,
            Action<Transform> cacheSetter,
            out Vector3 worldPos,
            out Quaternion worldRot)
        {
            if (cachedAnchor != null && IsWithinY(cachedAnchor.position.y, minY, maxY))
            {
                worldPos = cachedAnchor.position;
                worldRot = cachedAnchor.rotation;
                return true;
            }

            InteractableStation destStation = FindStationIncludingInactive(destStationType);
            if (destStation != null)
            {
                if (destStation.ElevatorArrivalAnchor != null && IsWithinY(destStation.ElevatorArrivalAnchor.position.y, minY, maxY))
                {
                    cacheSetter?.Invoke(destStation.ElevatorArrivalAnchor);
                    worldPos = destStation.ElevatorArrivalAnchor.position;
                    worldRot = destStation.ElevatorArrivalAnchor.rotation;
                    return true;
                }

                if (IsWithinY(destStation.InteractionPosition.y, minY, maxY))
                {
                    worldPos = destStation.InteractionPosition + stationOffset;
                    worldRot = fallbackRot;
                    return true;
                }
            }

            InteractableStation sourceStation = FindStationIncludingInactive(sourceStationType);
            if (sourceStation != null &&
                sourceStation.ElevatorArrivalAnchor != null &&
                IsWithinY(sourceStation.ElevatorArrivalAnchor.position.y, minY, maxY))
            {
                cacheSetter?.Invoke(sourceStation.ElevatorArrivalAnchor);
                worldPos = sourceStation.ElevatorArrivalAnchor.position;
                worldRot = sourceStation.ElevatorArrivalAnchor.rotation;
                return true;
            }

            if (!string.IsNullOrEmpty(namedObjectName))
            {
                GameObject namedAnchor = GameObject.Find(namedObjectName);
                if (namedAnchor != null && IsWithinY(namedAnchor.transform.position.y, minY, maxY))
                {
                    cacheSetter?.Invoke(namedAnchor.transform);
                    worldPos = namedAnchor.transform.position;
                    worldRot = namedAnchor.transform.rotation;
                    return true;
                }
            }

            worldPos = fallbackPos;
            worldRot = fallbackRot;
            return true;
        }

        private static bool IsWithinY(float y, float minY, float maxY)
        {
            return y >= minY && y <= maxY;
        }

        private static InteractableStation FindStationIncludingInactive(StationType type)
        {
            InteractableStation active = InteractableStation.FindByType(type);
            if (active != null)
            {
                return active;
            }

            InteractableStation[] allStations = UnityEngine.Object.FindObjectsByType<InteractableStation>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            for (int i = 0; i < allStations.Length; i++)
            {
                if (allStations[i] != null && allStations[i].StationType == type)
                {
                    return allStations[i];
                }
            }

            return null;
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

    /// <summary>
    /// Alias facade forwarding to <see cref="Floor18TeleportRegistry"/> for multi-elevator registration &amp; lookups
    /// across Home Floor 4 ↔ Floor 1, Tower 789 Basement B1 ↔ Ground, and Tower 789 Ground ↔ Floor 18.
    /// </summary>
    public static class MultiElevatorRegistry
    {
        public static void EnsureSubscribed() => Floor18TeleportRegistry.EnsureSubscribed();
        public static void ResetStaticState() => Floor18TeleportRegistry.ResetStaticState();
        public static void RegisterHomeAnchors(Transform floor4Spawn, Transform floor1Spawn) =>
            Floor18TeleportRegistry.RegisterHomeAnchors(floor4Spawn, floor1Spawn);
        public static void RegisterTower789BasementAnchors(Transform basementSpawn, Transform groundSpawn = null) =>
            Floor18TeleportRegistry.RegisterTower789BasementAnchors(basementSpawn, groundSpawn);
        public static void RegisterTower789Floor18Anchors(Transform groundSpawn, Transform floor18Spawn) =>
            Floor18TeleportRegistry.RegisterAnchors(groundSpawn, floor18Spawn);
        public static bool TryGetTeleportPose(string transitionKey, out Vector3 worldPos, out Quaternion worldRot) =>
            Floor18TeleportRegistry.TryGetElevatorTeleportPose(transitionKey, out worldPos, out worldRot);
        public static void EnsurePlayerAtTarget(string transitionKey) =>
            Floor18TeleportRegistry.EnsurePlayerAtElevatorTarget(transitionKey);
    }
}

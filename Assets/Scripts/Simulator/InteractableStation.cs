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
            get => interactRadius;
            set => interactRadius = Mathf.Max(0.5f, value);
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
            if (IsDefaultRideInteractable(stationType))
            {
                allowWhileRiding = true;
            }
        }

        private void OnValidate()
        {
            if (interactRadius < 0.5f)
            {
                interactRadius = 0.5f;
            }

            if (IsDefaultRideInteractable(stationType))
            {
                allowWhileRiding = true;
            }
        }

        private void OnEnable()
        {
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
            interactRadius = Mathf.Max(0.5f, radius);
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

                if (!station.TryGetActionPrompt(state, out string candidatePrompt, out int priority))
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
                    state.PerformUseElevator(true);
                    break;

                case StationType.Elevator18ToGround:
                    state.PerformUseElevator(false);
                    break;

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
                return horizSq <= interactRadius * interactRadius;
            }

            distSq = delta.sqrMagnitude;
            return distSq <= interactRadius * interactRadius;
        }

        private bool TryGetActionPrompt(GoldmoonGameState state, out string prompt, out int priority)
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
                        priority = !today.ExchangedCccdForCard18 ? 10 : 7;
                        return true;
                    }
                    if (!today.ReturnedCardForCccd &&
                        (today.CheckedOutFingerprint ||
                         state.CurrentStage == DayStage.LeaveOfficeAndReturnCard ||
                         state.TimeOfDayHours >= 17f))
                    {
                        prompt = "Trả thẻ tầng 18 lấy lại CCCD [E]";
                        priority = 10;
                        return true;
                    }
                    prompt = "Trả thẻ tầng 18 tại lễ tân [E]";
                    priority = 3;
                    return true;

                case StationType.ElevatorGroundTo18:
                    if (!state.IsOnFloor18)
                    {
                        prompt = state.HasFloor18Card
                            ? "Thang máy lên tầng 18 [E]"
                            : "Thang máy lên tầng 18 (Cần thẻ tầng 18) [E]";
                        priority = state.HasFloor18Card ? 10 : 4;
                        return true;
                    }
                    return false;

                case StationType.Elevator18ToGround:
                    if (state.IsOnFloor18)
                    {
                        prompt = "Thang máy xuống sảnh tầng 1 [E]";
                        priority = (state.CurrentStage == DayStage.LeaveOfficeAndReturnCard || today.CheckedOutFingerprint) ? 10 : 8;
                        return true;
                    }
                    return false;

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
            }

            return false;
        }

        private void RegisterElevatorAnchorIfApplicable()
        {
            if (elevatorArrivalAnchor == null)
            {
                return;
            }

            if (stationType == StationType.ElevatorGroundTo18 && Floor18TeleportRegistry.GroundLobbySpawn == null)
            {
                Floor18TeleportRegistry.GroundLobbySpawn = elevatorArrivalAnchor;
            }
            else if (stationType == StationType.Elevator18ToGround && Floor18TeleportRegistry.Floor18LobbySpawn == null)
            {
                Floor18TeleportRegistry.Floor18LobbySpawn = elevatorArrivalAnchor;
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
                default: return type.ToString();
            }
        }
    }

    /// <summary>
    /// Lightweight static registry & teleport handler for Tower 789 Ground Lobby ↔ Floor 18 Goldmoon Media interior.
    /// Automatically listens to <see cref="GoldmoonGameState.Floor18TransitionRequested"/> and teleports the local player.
    /// </summary>
    public static class Floor18TeleportRegistry
    {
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
            GroundLobbySpawn = groundLobbySpawn;
            Floor18LobbySpawn = floor18LobbySpawn;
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
            Transform anchor = toFloor18 ? Floor18LobbySpawn : GroundLobbySpawn;
            if (anchor != null)
            {
                worldPos = anchor.position;
                worldRot = anchor.rotation;
                return true;
            }

            // Fallback: locate the destination elevator station and place player 2.0m in front of its doors.
            StationType destType = toFloor18 ? StationType.Elevator18ToGround : StationType.ElevatorGroundTo18;
            InteractableStation destStation = InteractableStation.FindByType(destType);
            if (destStation != null)
            {
                if (destStation.ElevatorArrivalAnchor != null)
                {
                    worldPos = destStation.ElevatorArrivalAnchor.position;
                    worldRot = destStation.ElevatorArrivalAnchor.rotation;
                    return true;
                }

                Vector3 forward = destStation.transform.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude < 0.001f)
                {
                    forward = Vector3.forward;
                }
                forward.Normalize();

                worldPos = destStation.InteractionPosition + forward * 2.0f;
                worldRot = Quaternion.LookRotation(forward, Vector3.up);
                return true;
            }

            worldPos = Vector3.zero;
            worldRot = Quaternion.identity;
            return false;
        }

        private static void HandleFloor18Transition(bool toFloor18)
        {
            NetworkPlayerController localPlayer = NetworkPlayerController.LocalInstance;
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
        }
    }
}

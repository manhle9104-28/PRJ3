using System;
using System.Collections.Generic;
using UnityEngine;

namespace PRJ3.Simulator
{
    /// <summary>
    /// Co-op player role selection. Role 1 is the full Goldmoon Media DOOH LED Sales simulator;
    /// Roles 2 and 3 remain open co-op free-roam slots for future scripts.
    /// </summary>
    public enum PlayerRoleType
    {
        GoldmoonLedSales = 0,
        CoopRole2TBD = 1,
        CoopRole3TBD = 2
    }

    /// <summary>
    /// Physical interactive stations placed across the Hanoi apartment, Dinh Thon stop,
    /// Tower 789 (147 Hoang Quoc Viet), Floor 18 Goldmoon Media office, cafe, and LED billboards.
    /// </summary>
    public enum StationType
    {
        Bed = 0,
        KitchenStove = 1,
        BathroomSink = 2,
        DiningTable = 3,
        DishSink = 4,
        DinhThonStop = 5,
        Tower789Reception = 6,
        ElevatorGroundTo18 = 7,
        Elevator18ToGround = 8,
        FingerprintScanner = 9,
        GoldmoonLaptopDesk = 10,
        ClientMeetingCafe = 11,
        LedBillboard = 12,
        WaterDispenser = 13,
        HomeElevator4To1 = 14,
        HomeElevator1To4 = 15,
        Tower789BasementElevatorUp = 16,
        Tower789GroundToBasement = 17,
        GasStation = 18,
        ConvenienceStore789 = 19,
        PhoShop789 = 20,
        GymTreadmill = 21,
        GymBenchPress = 22,
        GymDumbbellCurl = 23,
        GymPullUp = 24
    }

    /// <summary>
    /// Procedural first-person action animations triggered by daily routine interactions
    /// and consumed by <c>FirstPersonHandsRig</c> / <c>NetworkPlayerController</c>.
    /// </summary>
    public enum FirstPersonActionAnimType
    {
        None = 0,
        EatSausage = 1,
        BrushAndWash = 2,
        EatPho = 3,
        PutOnHelmet = 4,
        TakeOffHelmet = 5,
        GymTreadmillRun = 6,
        GymBenchPress = 7,
        GymDumbbellCurl = 8,
        GymPullUp = 9
    }

    /// <summary>
    /// Traffic violation categories enforced by West Hanoi CSGT checkpoints.
    /// </summary>
    public enum PoliceViolationType
    {
        WrongWay = 0,
        NoHelmet = 1,
        Both = 2
    }

    /// <summary>
    /// West Hanoi daily weather conditions (predominantly clear/sunny with rare atmospheric rain showers).
    /// </summary>
    public enum WeatherType
    {
        Clear = 0,
        Overcast = 1,
        RareRain = 2
    }

    /// <summary>
    /// Purchasable items sold at the Convenience Store beside Tower 789.
    /// </summary>
    public enum ShopItemId
    {
        WaterBottle = 0,
        IcedMilkCoffee = 1,
        SnacksBanhMi = 2,
        EnergyDrink = 3
    }

    /// <summary>
    /// High-level progression stage within a Goldmoon Media workday and evening life loop.
    /// </summary>
    public enum DayStage
    {
        MorningWakeUp,
        MorningRoutine,
        DriveLinhToDinhThon,
        CommuteToTower789,
        ReceptionExchangeId,
        TakeElevatorTo18,
        CheckInFingerprint,
        WorkMorning,
        LunchBreak,
        WorkAfternoon,
        LeaveOfficeAndReturnCard,
        RushHourPickupLinh,
        EveningHomeRoutine,
        ReadyToSleep,
        MonthEnded
    }

    /// <summary>
    /// Target business industries for DOOH LED prospecting via LinkedIn and Facebook.
    /// </summary>
    public enum IndustryType
    {
        RealEstate,
        Automotive,
        BankingFinance,
        CosmeticsBeauty,
        FoodBeverage,
        ElectronicsTech,
        InteriorDesign,
        LocalStreetFood,
        B2BIndustrial
    }

    /// <summary>
    /// Lifecycle status of a prospective DOOH LED client in the Goldmoon Media sales funnel.
    /// </summary>
    public enum LeadStatus
    {
        Discovered,
        CalledRejected,
        WantsZalo,
        WantsEmail,
        ProposalSent,
        MeetingBooked,
        ContractSigned,
        Lost,
        FollowUpScheduled = 8
    }

    /// <summary>
    /// Resolution outcome of a face-to-face Goldmoon DOOH client meeting round.
    /// </summary>
    public enum MeetingOutcomeKind
    {
        Signed = 0,
        FollowUpScheduled = 1,
        Rejected = 2
    }

    /// <summary>
    /// Advertising contract duration in months.
    /// </summary>
    public enum ContractDuration
    {
        OneMonth = 1,
        TwoMonths = 2,
        SixMonths = 6,
        OneYear = 12,
        TwoYears = 24
    }

    /// <summary>
    /// Goldmoon Media Hanoi DOOH LED inventory locations.
    /// </summary>
    public enum LedScreenId
    {
        VincomOceanParkOutdoor,
        VincomRoyalCityIndoor,
        VincomSmartCity,
        HoangQuocVietJunction
    }

    /// <summary>
    /// Static catalog metadata for a Goldmoon Media LED billboard location.
    /// </summary>
    [Serializable]
    public class LedScreenInfo
    {
        public LedScreenId Id;
        public string DisplayName;
        public string LocationDesc;
        public string SizeSpec;
        public long BaseMonthlyPriceVnd;
        public float DoohImpactScore;
        public Color AccentColor;

        public LedScreenInfo()
        {
        }

        public LedScreenInfo(
            LedScreenId id,
            string displayName,
            string locationDesc,
            string sizeSpec,
            long baseMonthlyPriceVnd,
            float doohImpactScore,
            Color accentColor)
        {
            Id = id;
            DisplayName = displayName;
            LocationDesc = locationDesc;
            SizeSpec = sizeSpec;
            BaseMonthlyPriceVnd = baseMonthlyPriceVnd;
            DoohImpactScore = doohImpactScore;
            AccentColor = accentColor;
        }
    }

    /// <summary>
    /// A prospective advertising client discovered on LinkedIn or Facebook.
    /// </summary>
    [Serializable]
    public class SalesLead
    {
        public string Id;
        public string ContactName;
        public string RoleTitle;
        public string CompanyName;
        public string PhoneNumber;
        public string SourceChannel;
        public IndustryType Industry;
        public float DoohFitScore;
        public LeadStatus Status;
        public string LastReplyText;
        public LedScreenId ProposedScreen;
        public ContractDuration ProposedDuration = ContractDuration.OneMonth;
        public long ProposedTotalVnd;
        public long ClientMaxBudgetVnd;
        public int MeetingDay;
        public float MeetingHour;
        public bool MeetingPitchDone;
        public int MeetingRound = 1;
        public int MaxRoundsRequired = 2;
        public int AccumulatedTrustScore = 0;
        public int FollowUpDueDay = 0;
        public string ClientObjectionFocus = string.Empty;
    }

    /// <summary>
    /// A signed Goldmoon Media LED advertising contract paying 6% sales commission
    /// and requiring on-site photo acceptance sent to the client via Zalo.
    /// </summary>
    [Serializable]
    public class ActiveLedContract
    {
        public string Id;
        public string ClientCompany;
        public string ContactName;
        public LedScreenId ScreenId;
        public ContractDuration Duration;
        public long ContractValueVnd;
        public long CommissionVnd;
        public int SignedDay;
        public bool NeedsPhotoAcceptance;
        public bool PhotoAcceptanceDone;
    }

    /// <summary>
    /// Daily life and office checklist tracked per in-game day (Days 1..30).
    /// </summary>
    [Serializable]
    public class DailyChecklist
    {
        public bool AteMorningSausage;
        public bool BrushedAndWashed;
        public bool DroppedLinhAtDinhThon;
        public bool ExchangedCccdForCard18;
        public bool CheckedInFingerprint;
        public bool AteLunchOrRested;
        public bool CheckedOutFingerprint;
        public bool ReturnedCardForCccd;
        public bool PickedUpLinh;
        public bool CookedDinner;
        public bool Showered;
        public bool AteDinner;
        public bool WashedDishes;
        public bool WorkedOutGym;

        public bool IsMorningRoutineComplete => AteMorningSausage && BrushedAndWashed;
        public bool IsEveningRoutineComplete => CookedDinner && Showered && AteDinner && WashedDishes;

        public void ResetForNewDay()
        {
            AteMorningSausage = false;
            BrushedAndWashed = false;
            DroppedLinhAtDinhThon = false;
            ExchangedCccdForCard18 = false;
            CheckedInFingerprint = false;
            AteLunchOrRested = false;
            CheckedOutFingerprint = false;
            ReturnedCardForCccd = false;
            PickedUpLinh = false;
            CookedDinner = false;
            Showered = false;
            AteDinner = false;
            WashedDishes = false;
            WorkedOutGym = false;
        }
    }

    /// <summary>
    /// Chat message displayed inside the in-game Smartphone (Linh, Goldmoon, and Co-op teammates).
    /// </summary>
    [Serializable]
    public class PhoneMessageEntry
    {
        public string Sender;
        public string Body;
        public string TimeText;
        public bool IsFromCoopPeer;
        public bool IsCompanyGroup;
    }

    /// <summary>
    /// Single player dialogue choice inside a multi-turn Goldmoon DOOH client meeting.
    /// </summary>
    [Serializable]
    public class MeetingChoiceOption
    {
        public string Text;
        public int PersuasionDelta;
        public string ClientReaction;
    }

    /// <summary>
    /// One conversational turn in a multi-turn (5-turn) choice-based client meeting at the café.
    /// </summary>
    [Serializable]
    public class MeetingDialogueTurn
    {
        public string ClientLine;
        public MeetingChoiceOption[] Options;
    }

    /// <summary>
    /// Serializable snapshot payload used by GoldmoonGameState for PlayerPrefs JSON persistence.
    /// </summary>
    [Serializable]
    public class GoldmoonSaveData
    {
        public int ActiveRole;
        public int CurrentDay;
        public float TimeOfDayHours;
        public bool IsLinhRidingWithPlayer;
        public bool IsOnFloor18;
        public bool IsOnHomeFloor4 = true;
        public bool IsInTower789Basement;
        public bool HasFloor18Card;
        public bool HasCccd;
        public int Energy;
        public float Health = 100f;
        public float Hunger = 72f;
        public float Thirst = 75f;
        public float Fatigue = 15f;
        public bool HasSurvivalFields;
        public int LinhAffection;
        public long TotalCommissionVnd;
        public long CashVnd = 1_000_000L;
        public long DebtVnd;
        public float ScooterFuelPercent = 100f;
        public bool HasSeenOpening;
        public bool HasEconomyFields;
        public int TotalCallsMade;
        public int TotalRejections;
        public int TotalProposalsSent;
        public int PhotosAcceptedCount;
        public bool IsMonthEnded;
        public bool IsFired;
        public bool IsOnApprovedLeaveToday;
        public string LeaveReasonToday;
        public int LeaveDaysUsedThisMonth;
        public bool IsWearingHelmet;
        public float Stamina = 100f;
        public float FitnessExp = 0f;
        public int FitnessLevel = 1;
        public int GymWorkoutsThisMonth = 0;
        public DailyChecklist Today = new DailyChecklist();
        public List<SalesLead> Leads = new List<SalesLead>();
        public List<ActiveLedContract> Contracts = new List<ActiveLedContract>();
    }
}

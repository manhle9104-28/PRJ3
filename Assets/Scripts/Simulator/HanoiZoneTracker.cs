using PRJ3.Player;
using UnityEngine;

namespace PRJ3.Simulator
{
    /// <summary>
    /// Discrete West Hanoi corridor & landmark zones matching the real Google Maps commute route
    /// (scaled ~1:8.5, +Z = North, +X = East):
    /// Phú Đô -> Lê Quang Đạo / Sân Mỹ Đình -> Đình Thôn -> Phạm Hùng / Landmark 72 ->
    /// Cầu vượt Mai Dịch -> Phạm Văn Đồng -> Hoàng Quốc Việt / Cao ốc 789 (Tầng 18 Goldmoon Media).
    /// </summary>
    public enum HanoiZoneId
    {
        Floor18Goldmoon,
        PhuDo,
        LeQuangDaoMyDinh,
        DinhThon,
        PhamHungLandmark72,
        PhamHung,
        MyDinhBusStation,
        MaiDichOverpass,
        PhamVanDong,
        PvdHoangQuocVietJunction,
        HoangQuocVietTower789,
        ClientCafe,
        WestHanoiOuter,
        Ngo147PhuDo,
        PhuDoGym
    }

    /// <summary>
    /// Tracks the local player's real-time street/zone across West Hanoi, computes smart route-aware
    /// Vietnamese turn-by-turn guidance toward <see cref="GoldmoonGameState.GetPrimaryObjectiveStation"/>,
    /// and provides safe ASCII compass direction badges for <c>SimulatorHudOverlay</c>.
    /// </summary>
    public class HanoiZoneTracker : MonoBehaviour
    {
        private static HanoiZoneTracker _instance;
        private static bool _isQuitting;

        public static HanoiZoneTracker Instance
        {
            get
            {
                if (_isQuitting)
                {
                    return null;
                }

                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<HanoiZoneTracker>();
                    if (_instance == null && Application.isPlaying)
                    {
                        GameObject go = new GameObject("HanoiZoneTracker");
                        _instance = go.AddComponent<HanoiZoneTracker>();
                    }
                }

                return _instance;
            }
            private set => _instance = value;
        }

        public HanoiZoneId CurrentZoneId { get; private set; } = HanoiZoneId.Ngo147PhuDo;
        public string CurrentZoneName { get; private set; } = "Nhà trọ T4 • Ngõ 147";
        public string NextTurnHint { get; private set; } = string.Empty;
        public string CurrentCompassText { get; private set; } = string.Empty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            _isQuitting = false;
        }

        public static HanoiZoneTracker EnsureInstance()
        {
            return Instance;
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
            RefreshNow();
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
            RefreshNow();
        }

        /// <summary>
        /// Immediately refreshes current zone, next-turn route hint, and compass indicator.
        /// </summary>
        public void RefreshNow()
        {
            GetPlayerPose(out Vector3 playerPos, out Vector3 playerForward);

            CurrentZoneId = ResolveZone(playerPos);
            CurrentZoneName = GetZoneDisplayName(CurrentZoneId, playerPos);

            GoldmoonGameState state = GoldmoonGameState.Instance;
            if (state != null)
            {
                StationType objectiveStation = state.GetPrimaryObjectiveStation();
                NextTurnHint = ComputeNextTurnHint(CurrentZoneId, objectiveStation, state);
            }
            else
            {
                NextTurnHint = "Đi theo trục Phạm Hùng -> Phạm Văn Đồng -> Hoàng Quốc Việt";
            }

            if (TryGetActiveTargetPosition(state, out Vector3 targetPos))
            {
                CurrentCompassText = GetCompassArrowToTarget(playerPos, playerForward, targetPos);
            }
            else
            {
                CurrentCompassText = string.Empty;
            }
        }

        /// <summary>
        /// Resolves a world position in West Hanoi to its human-readable Vietnamese street/zone name.
        /// </summary>
        public static string ResolveZoneName(Vector3 pos)
        {
            HanoiZoneId zone = ResolveZone(pos);
            return GetZoneDisplayName(zone, pos);
        }

        /// <summary>
        /// Resolves a world position in West Hanoi to a discrete <see cref="HanoiZoneId"/>.
        /// </summary>
        public static HanoiZoneId ResolveZone(Vector3 pos)
        {
            // 1. Elevated Goldmoon Media Floor 18 interior (around (330, 64, 334) or Y > 45m)
            if (pos.y > 45f)
            {
                return HanoiZoneId.Floor18Goldmoon;
            }

            float x = pos.x;
            float z = pos.z;

            // 2. Quán Café Gặp Khách (Dương Đình Nghệ / Cầu Giấy): (+40..+95, 0, +55..+110)
            if (x >= 35f && x <= 105f && z >= 48f && z <= 120f)
            {
                return HanoiZoneId.ClientCafe;
            }

            // 3. Ngã tư Phạm Văn Đồng – Hoàng Quốc Việt: (-30..+30, 0, +345..+390)
            if (x >= -30f && x <= 30f && z >= 345f && z <= 395f)
            {
                return HanoiZoneId.PvdHoangQuocVietJunction;
            }

            // 4. Đường Hoàng Quốc Việt -> Cao ốc 789 (147 HQV): (+30..+200, 0, +320..+395)
            if (x > 30f && x <= 220f && z >= 305f && z <= 405f)
            {
                return HanoiZoneId.HoangQuocVietTower789;
            }

            // 5. Đường Phạm Văn Đồng (Vành Đai 3 trên cao): (-26..+26, 0, +275..+345)
            if (x >= -32f && x <= 32f && ((z > 275f && z < 345f) || (z > 395f && z <= 440f)))
            {
                return HanoiZoneId.PhamVanDong;
            }

            // 6. Nút giao Cầu vượt Mai Dịch (Phạm Hùng – Xuân Thủy – Hồ Tùng Mậu): (-35..+35, 0, +215..+275)
            if ((x >= -35f && x <= 35f && z >= 215f && z <= 275f) ||
                (x >= -75f && x <= 75f && z >= 225f && z <= 265f))
            {
                return HanoiZoneId.MaiDichOverpass;
            }

            // 7. Bến xe Mỹ Đình near (-42, 0, +118) on West side of Phạm Hùng
            if (x >= -62f && x < -26f && z >= 88f && z <= 148f)
            {
                return HanoiZoneId.MyDinhBusStation;
            }

            // 8. Đường Phạm Hùng (Vành Đai 3 trên cao): (-26..+26, 0, +20..+215)
            if (x >= -26f && x <= 26f && z > 20f && z < 215f)
            {
                return HanoiZoneId.PhamHung;
            }

            // 9. Ngã tư Phạm Hùng – Mễ Trì & Keangnam Landmark 72: (0..+65, 0, -45..+20) + junction center (0,0,-15)
            if (x >= -26f && x <= 80f && z >= -55f && z <= 20f)
            {
                return HanoiZoneId.PhamHungLandmark72;
            }

            // Southbound Phạm Hùng extension below Mễ Trì
            if (x >= -28f && x <= 28f && z >= -120f && z < -55f)
            {
                return HanoiZoneId.PhamHung;
            }

            // 10. Phố Đình Thôn (Linh's workplace near (-65, 0, -15))
            if (x >= -115f && x < -26f && z >= -65f && z <= 40f)
            {
                return HanoiZoneId.DinhThon;
            }

            // 11. Ngõ 147 Phú Đô (deep winding alley & 4-floor home at (-242, 0, -182))
            if (x <= -178f && z <= -115f)
            {
                return HanoiZoneId.Ngo147PhuDo;
            }

            // 11b. Phú Đô Fitness & Gym near (-127, 0, -116) — checked BEFORE generic Phú Đô zone
            if (pos.y < 8f)
            {
                float dxGym = x - (-127f);
                float dzGym = z - (-116f);
                if (dxGym * dxGym + dzGym * dzGym <= 18f * 18f)
                {
                    return HanoiZoneId.PhuDoGym;
                }
            }

            // 12. Làng Phú Đô — Cổng Làng & Phố Phú Đô (exiting at (-150, 0, -96) onto Lê Quang Đạo)
            if ((x <= -122f && z <= -85f) || (x > -122f && x <= -85f && z >= -210f && z < -112f))
            {
                return HanoiZoneId.PhuDo;
            }

            // 13. Đường Lê Quang Đạo & Sân Mỹ Đình: (-155..-280, 0, -85..+85)
            if (x >= -280f && x < -115f && z > -85f && z <= 85f)
            {
                return HanoiZoneId.LeQuangDaoMyDinh;
            }

            return HanoiZoneId.WestHanoiOuter;
        }

        /// <summary>
        /// Returns a clean, tofu-free Vietnamese + ASCII directional indicator pointing from
        /// <paramref name="playerPos"/> (facing <paramref name="playerForward"/>) toward <paramref name="targetPos"/>.
        /// </summary>
        public string GetCompassArrowToTarget(Vector3 playerPos, Vector3 playerForward, Vector3 targetPos)
        {
            Vector3 toTarget = targetPos - playerPos;
            float dy = toTarget.y;
            toTarget.y = 0f;

            if (toTarget.sqrMagnitude < 4f)
            {
                if (Mathf.Abs(dy) > 10f)
                {
                    return dy > 0f ? "LÊN TẦNG [^]" : "XUỐNG TẦNG [v]";
                }

                return "TẠI ĐÂY [*]";
            }

            Vector3 flatForward = new Vector3(playerForward.x, 0f, playerForward.z);
            if (flatForward.sqrMagnitude < 0.0001f)
            {
                flatForward = Vector3.forward;
            }
            else
            {
                flatForward.Normalize();
            }

            toTarget.Normalize();
            float angle = Vector3.SignedAngle(flatForward, toTarget, Vector3.up);

            if (Mathf.Abs(angle) <= 22.5f)
            {
                return "THẲNG [^]";
            }

            if (angle > 22.5f && angle <= 67.5f)
            {
                return "CHẾCH PHẢI [^>]";
            }

            if (angle > 67.5f && angle <= 135f)
            {
                return "RẼ PHẢI [>]";
            }

            if (angle < -22.5f && angle >= -67.5f)
            {
                return "CHẾCH TRÁI [<^]";
            }

            if (angle < -67.5f && angle >= -135f)
            {
                return "RẼ TRÁI [<]";
            }

            return "QUAY LẠI [v]";
        }

        private static string GetZoneDisplayName(HanoiZoneId zone, Vector3 pos)
        {
            switch (zone)
            {
                case HanoiZoneId.Floor18Goldmoon:
                    return "Tầng 18 • Goldmoon Media";
                case HanoiZoneId.Ngo147PhuDo:
                    return pos.y >= 8.5f ? "Nhà trọ T4 • Ngõ 147" : "Ngõ 147 Phú Đô";
                case HanoiZoneId.PhuDoGym:
                    return "Phú Đô Fitness & Gym";
                case HanoiZoneId.PhuDo:
                    return "Làng Phú Đô — Cổng Làng";
                case HanoiZoneId.LeQuangDaoMyDinh:
                    return "Đường Lê Quang Đạo • Sân Mỹ Đình";
                case HanoiZoneId.DinhThon:
                    return "Phố Đình Thôn";
                case HanoiZoneId.PhamHungLandmark72:
                    return "Ngã tư Phạm Hùng • Landmark 72";
                case HanoiZoneId.PhamHung:
                    return "Đường Phạm Hùng (Vành Đai 3)";
                case HanoiZoneId.MyDinhBusStation:
                    return "Bến xe Mỹ Đình • Đường Phạm Hùng";
                case HanoiZoneId.MaiDichOverpass:
                    return "Cầu vượt Mai Dịch";
                case HanoiZoneId.PhamVanDong:
                    return "Đường Phạm Văn Đồng";
                case HanoiZoneId.PvdHoangQuocVietJunction:
                    return "Ngã tư PVĐ — Hoàng Quốc Việt";
                case HanoiZoneId.HoangQuocVietTower789:
                    return "Đường Hoàng Quốc Việt • Cao ốc 789";
                case HanoiZoneId.ClientCafe:
                    return "Quán Café Gặp Khách";
                default:
                    return ResolveOuterDistrictFallback(pos);
            }
        }

        private static string ResolveOuterDistrictFallback(Vector3 pos)
        {
            if (pos.x <= -178f && pos.z <= -115f)
            {
                return pos.y >= 8.5f ? "Nhà trọ T4 • Ngõ 147" : "Ngõ 147 Phú Đô";
            }

            if (pos.x <= -122f && pos.z <= -85f)
            {
                return "Làng Phú Đô — Cổng Làng";
            }

            if (pos.x < -90f && pos.z < -85f)
            {
                return "Làng Phú Đô — Cổng Làng";
            }

            if (pos.x < -110f)
            {
                return "Khu vực Mỹ Đình (Nam Từ Liêm)";
            }

            if (pos.z >= 290f)
            {
                return "Khu vực Hoàng Quốc Việt • Cầu Giấy";
            }

            if (pos.z >= 180f)
            {
                return "Khu vực Mai Dịch • Cầu Giấy";
            }

            if (pos.x > 26f && pos.z >= 20f)
            {
                return "Khu vực Dương Đình Nghệ • Cầu Giấy";
            }

            return "Khu vực Tây Hà Nội (Mễ Trì • Mỹ Đình)";
        }

        private static string ComputeNextTurnHint(HanoiZoneId currentZone, StationType objectiveStation, GoldmoonGameState state)
        {
            if (state.IsMonthEnded)
            {
                return "Tháng làm việc đã kết thúc - xem tổng kết KPI";
            }

            bool targetIsFloor18 = IsFloor18Station(objectiveStation);

            // Handle Floor 18 interior routing first
            if (currentZone == HanoiZoneId.Floor18Goldmoon || state.IsOnFloor18)
            {
                if (objectiveStation == StationType.FingerprintScanner)
                {
                    return "Tới máy chấm công vân tay tại sảnh văn phòng Goldmoon";
                }

                if (objectiveStation == StationType.GoldmoonLaptopDesk)
                {
                    return "Ngồi vào bàn Laptop Goldmoon quét khách & chốt HĐ LED";
                }

                if (objectiveStation == StationType.Elevator18ToGround || !targetIsFloor18)
                {
                    return "Đi thang máy tầng 18 xuống sảnh Cao ốc 789";
                }
            }

            // If target is on Floor 18 while player is outdoors/ground, route to Tower 789 first
            if (targetIsFloor18 && !state.IsOnFloor18)
            {
                return BuildHintToTower789(currentZone, state.HasFloor18Card);
            }

            switch (objectiveStation)
            {
                case StationType.DinhThonStop:
                    return BuildHintToDinhThon(currentZone, state.IsRushHour);

                case StationType.Tower789Reception:
                case StationType.ElevatorGroundTo18:
                    return BuildHintToTower789(currentZone, state.HasFloor18Card);

                case StationType.Tower789BasementElevatorUp:
                    return "Đi thang máy từ Hầm B1 lên Sảnh Tầng 1 Cao ốc 789";

                case StationType.HomeElevator4To1:
                    return "Đi thang máy từ Tầng 4 xuống sân Tầng 1 (Ngõ 147 Phú Đô) lấy xe máy";

                case StationType.HomeElevator1To4:
                case StationType.Bed:
                case StationType.KitchenStove:
                case StationType.BathroomSink:
                case StationType.DiningTable:
                case StationType.DishSink:
                    return BuildHintToPhuDoHome(currentZone);

                case StationType.ClientMeetingCafe:
                    return BuildHintToClientCafe(currentZone);

                case StationType.LedBillboard:
                    return BuildHintToLedBillboard(currentZone, state);

                default:
                    return "Theo cột sáng dẫn đường tới mục tiêu tiếp theo";
            }
        }

        private static string BuildHintToDinhThon(HanoiZoneId fromZone, bool isRushHour)
        {
            switch (fromZone)
            {
                case HanoiZoneId.Ngo147PhuDo:
                    return "Đi ra Ngõ 147 → Phố Phú Đô → Cổng Làng → Lê Quang Đạo rồi rẽ phải vào Đình Thôn";

                case HanoiZoneId.PhuDoGym:
                    return "Rời Phú Đô Gym → qua Cổng Làng Phú Đô → Lê Quang Đạo rồi rẽ phải vào Đình Thôn";

                case HanoiZoneId.PhuDo:
                    return "Đi qua Cổng Làng Phú Đô → Lê Quang Đạo (ngang Sân Mỹ Đình) rồi rẽ phải vào Đình Thôn";

                case HanoiZoneId.LeQuangDaoMyDinh:
                    return "Đi thẳng Lê Quang Đạo (ngang Sân Mỹ Đình) -> rẽ phải vào Phố Đình Thôn";

                case HanoiZoneId.DinhThon:
                    return "Đã tới Phố Đình Thôn - chạy tới điểm đón/trả Linh [E]";

                case HanoiZoneId.HoangQuocVietTower789:
                    return isRushHour
                        ? "Ra Hoàng Quốc Việt -> rẽ trái Phạm Văn Đồng -> qua Mai Dịch -> Phạm Hùng (chú ý tắc đường!) -> rẽ phải Đình Thôn"
                        : "Đi Tây trên Hoàng Quốc Việt -> rẽ trái Phạm Văn Đồng -> qua Mai Dịch -> Phạm Hùng -> rẽ phải Đình Thôn";

                case HanoiZoneId.PvdHoangQuocVietJunction:
                    return isRushHour
                        ? "Rẽ trái xuống Phạm Văn Đồng -> qua Mai Dịch -> Phạm Hùng (đang tắc!) -> rẽ phải Đình Thôn"
                        : "Rẽ trái đi Nam xuống Phạm Văn Đồng -> Cầu vượt Mai Dịch -> Phạm Hùng -> rẽ phải Đình Thôn";

                case HanoiZoneId.PhamVanDong:
                    return isRushHour
                        ? "Đi Nam trên Phạm Văn Đồng -> qua Cầu vượt Mai Dịch -> Phạm Hùng (tắc giờ cao điểm!) -> rẽ phải Đình Thôn"
                        : "Đi thẳng Nam trên Phạm Văn Đồng -> Cầu vượt Mai Dịch -> Phạm Hùng -> rẽ phải Đình Thôn";

                case HanoiZoneId.MaiDichOverpass:
                    return isRushHour
                        ? "Qua Cầu vượt Mai Dịch vào Phạm Hùng (tắc nặng 17:30!) -> tới Ngã tư Landmark 72 rẽ phải Đình Thôn"
                        : "Qua Cầu vượt Mai Dịch đi Nam theo Phạm Hùng -> tới Ngã tư Landmark 72 rẽ phải vào Đình Thôn";

                case HanoiZoneId.PhamHung:
                case HanoiZoneId.MyDinhBusStation:
                    return isRushHour
                        ? "Đi Nam dưới Vành Đai 3 Phạm Hùng (luồn qua kẹt xe) -> tới Landmark 72 rẽ phải Đình Thôn"
                        : "Đi thẳng Nam trên Phạm Hùng -> tới Ngã tư Mễ Trì (Landmark 72) rẽ phải vào Đình Thôn";

                case HanoiZoneId.PhamHungLandmark72:
                    return "Từ Ngã tư Landmark 72 rẽ hướng Tây vào ngay Phố Đình Thôn";

                case HanoiZoneId.ClientCafe:
                    return "Ra đường Phạm Hùng đi Nam -> tới Ngã tư Landmark 72 rẽ phải vào Đình Thôn";

                default:
                    return "Hướng về Phố Đình Thôn (phía Tây Ngã tư Phạm Hùng - Landmark 72)";
            }
        }

        private static string BuildHintToTower789(HanoiZoneId fromZone, bool hasFloor18Card)
        {
            switch (fromZone)
            {
                case HanoiZoneId.Ngo147PhuDo:
                    return "Đi ra Ngõ 147 → Phố Phú Đô → Cổng Làng → Lê Quang Đạo → Đình Thôn → Phạm Hùng → Hoàng Quốc Việt";

                case HanoiZoneId.PhuDoGym:
                    return "Rời Phú Đô Gym → Cổng Làng Phú Đô → Lê Quang Đạo → Đình Thôn → Phạm Hùng → Hoàng Quốc Việt";

                case HanoiZoneId.PhuDo:
                    return "Qua Cổng Làng Phú Đô → Lê Quang Đạo → Đình Thôn → Phạm Hùng → Mai Dịch → Hoàng Quốc Việt";

                case HanoiZoneId.LeQuangDaoMyDinh:
                    return "Rẽ phải vào Đình Thôn -> ra Phạm Hùng (Landmark 72) -> rẽ trái lên Mai Dịch -> Hoàng Quốc Việt";

                case HanoiZoneId.DinhThon:
                    return "Ra ngã tư Phạm Hùng (Landmark 72) -> rẽ trái lên Phạm Hùng -> Mai Dịch -> Phạm Văn Đồng -> rẽ phải Hoàng Quốc Việt";

                case HanoiZoneId.PhamHungLandmark72:
                    return "Rẽ trái đi Bắc dọc Phạm Hùng (dưới Vành Đai 3) -> qua Mai Dịch -> Phạm Văn Đồng -> rẽ phải Hoàng Quốc Việt";

                case HanoiZoneId.PhamHung:
                case HanoiZoneId.MyDinhBusStation:
                    return "Đi thẳng Bắc trên Phạm Hùng -> qua Cầu vượt Mai Dịch -> Phạm Văn Đồng -> rẽ phải Hoàng Quốc Việt";

                case HanoiZoneId.MaiDichOverpass:
                    return "Đi thẳng qua Cầu vượt Mai Dịch sang Phạm Văn Đồng -> tới ngã tư rẽ phải vào Hoàng Quốc Việt";

                case HanoiZoneId.PhamVanDong:
                    return "Đi Bắc tới Ngã tư PVĐ - Hoàng Quốc Việt -> rẽ phải vào 147 Hoàng Quốc Việt";

                case HanoiZoneId.PvdHoangQuocVietJunction:
                    return "Rẽ phải (hướng Đông) vào Hoàng Quốc Việt -> Cao ốc 789 nằm bên phải đường";

                case HanoiZoneId.HoangQuocVietTower789:
                    return hasFloor18Card
                        ? "Đã tới Cao ốc 789 - vào sảnh đi thang máy lên tầng 18 Goldmoon"
                        : "Đã tới 147 Hoàng Quốc Việt - vào sảnh lễ tân Cao ốc 789 đổi CCCD";

                case HanoiZoneId.ClientCafe:
                    return "Ra Phạm Hùng rẽ phải đi Bắc -> qua Mai Dịch -> Phạm Văn Đồng -> rẽ phải Hoàng Quốc Việt";

                default:
                    return "Đi trục Phạm Hùng -> Mai Dịch -> Phạm Văn Đồng -> rẽ phải 147 Hoàng Quốc Việt (Cao ốc 789)";
            }
        }

        private static string BuildHintToPhuDoHome(HanoiZoneId fromZone)
        {
            switch (fromZone)
            {
                case HanoiZoneId.Ngo147PhuDo:
                    return "Đã vào Ngõ 147 Phú Đô — về Nhà trọ T4 nghỉ ngơi cùng Linh";

                case HanoiZoneId.PhuDoGym:
                    return "Từ Phú Đô Gym → đi theo Phố Phú Đô → rẽ sâu vào Ngõ 147 về Nhà trọ T4";

                case HanoiZoneId.PhuDo:
                    return "Qua Cổng Làng Phú Đô → đi theo Phố Phú Đô → rẽ sâu vào Ngõ 147 về Nhà trọ T4";

                case HanoiZoneId.LeQuangDaoMyDinh:
                    return "Đi Nam dọc Lê Quang Đạo → rẽ vào Cổng Làng Phú Đô → Phố Phú Đô → Ngõ 147 về nhà";

                case HanoiZoneId.DinhThon:
                    return "Đi Tây hết Phố Đình Thôn → rẽ trái Lê Quang Đạo → Cổng Làng Phú Đô → Ngõ 147 về nhà";

                case HanoiZoneId.PhamHungLandmark72:
                    return "Đi Tây qua Phố Đình Thôn → rẽ trái Lê Quang Đạo → Cổng Làng Phú Đô → Ngõ 147 về nhà";

                case HanoiZoneId.PhamHung:
                case HanoiZoneId.MyDinhBusStation:
                    return "Đi Nam trên Phạm Hùng → Landmark 72 rẽ phải Đình Thôn → Lê Quang Đạo → Ngõ 147 Phú Đô";

                case HanoiZoneId.MaiDichOverpass:
                case HanoiZoneId.PhamVanDong:
                case HanoiZoneId.PvdHoangQuocVietJunction:
                case HanoiZoneId.HoangQuocVietTower789:
                    return "Đi Nam qua Phạm Văn Đồng → Mai Dịch → Phạm Hùng → Đình Thôn → Lê Quang Đạo → Ngõ 147 Phú Đô";

                case HanoiZoneId.ClientCafe:
                    return "Ra Phạm Hùng đi Nam → Landmark 72 rẽ phải Đình Thôn → Lê Quang Đạo → Ngõ 147 Phú Đô";

                default:
                    return "Về hướng Tây Nam qua Đình Thôn → Lê Quang Đạo → Cổng Làng Phú Đô → Ngõ 147";
            }
        }

        private static string BuildHintToClientCafe(HanoiZoneId fromZone)
        {
            switch (fromZone)
            {
                case HanoiZoneId.ClientCafe:
                    return "Đã tới Quán Café (Dương Đình Nghệ) - vào gặp khách chốt HĐ";

                case HanoiZoneId.HoangQuocVietTower789:
                case HanoiZoneId.PvdHoangQuocVietJunction:
                case HanoiZoneId.PhamVanDong:
                case HanoiZoneId.MaiDichOverpass:
                    return "Đi Nam qua Phạm Văn Đồng -> Mai Dịch -> Phạm Hùng -> rẽ trái vào Dương Đình Nghệ (Quán Café)";

                case HanoiZoneId.PhamHung:
                case HanoiZoneId.MyDinhBusStation:
                    return "Rẽ sang phía Đông Phạm Hùng (Dương Đình Nghệ) tới Quán Café gặp khách";

                case HanoiZoneId.PhamHungLandmark72:
                case HanoiZoneId.DinhThon:
                    return "Ra Ngã tư Phạm Hùng (Landmark 72) -> đi Bắc một đoạn rồi rẽ phải vào Quán Café Dương Đình Nghệ";

                case HanoiZoneId.Ngo147PhuDo:
                    return "Đi ra Ngõ 147 → Phố Phú Đô → Cổng Làng → Lê Quang Đạo → Đình Thôn → Phạm Hùng rẽ phải Quán Café";

                case HanoiZoneId.PhuDoGym:
                case HanoiZoneId.PhuDo:
                case HanoiZoneId.LeQuangDaoMyDinh:
                    return "Qua Cổng Làng Phú Đô → Lê Quang Đạo → Đình Thôn → Phạm Hùng đi Bắc → rẽ phải Quán Café Dương Đình Nghệ";

                default:
                    return "Hướng về khu vực Dương Đình Nghệ (phía Đông Đường Phạm Hùng) tới Quán Café";
            }
        }

        private static string BuildHintToLedBillboard(HanoiZoneId fromZone, GoldmoonGameState state)
        {
            WorldWaypointBeacon beacon = WorldWaypointBeacon.Instance;
            InteractableStation targetStation = beacon != null ? beacon.CurrentTargetStation : null;
            if (targetStation == null || targetStation.StationType != StationType.LedBillboard)
            {
                ActiveLedContract pending = state.GetAnyPendingPhotoTask();
                targetStation = pending != null
                    ? InteractableStation.FindByType(StationType.LedBillboard, pending.ScreenId)
                    : InteractableStation.FindByType(StationType.LedBillboard);
            }

            if (targetStation != null)
            {
                Vector3 ledPos = targetStation.InteractionPosition;
                HanoiZoneId ledZone = ResolveZone(ledPos);
                if (ledZone == fromZone)
                {
                    return "Màn LED ngay khu vực này - lại gần bấm [E] chụp ảnh nghiệm thu";
                }

                if (fromZone == HanoiZoneId.Ngo147PhuDo)
                {
                    return "Đi ra Ngõ 147 → Phố Phú Đô → Cổng Làng → Lê Quang Đạo tới màn LED chụp nghiệm thu";
                }

                string targetZoneLabel = GetZoneDisplayName(ledZone, ledPos);
                if (ledZone == HanoiZoneId.HoangQuocVietTower789 || ledZone == HanoiZoneId.PvdHoangQuocVietJunction)
                {
                    return "Chạy lên hướng Hoàng Quốc Việt tới màn LED nghiệm thu gửi Zalo";
                }

                if (ledZone == HanoiZoneId.PhamHungLandmark72 || ledZone == HanoiZoneId.PhamHung || ledZone == HanoiZoneId.MaiDichOverpass)
                {
                    return $"Chạy dọc trục Phạm Hùng tới {targetZoneLabel} chụp màn LED";
                }

                return $"Chạy xe tới {targetZoneLabel} chụp ảnh nghiệm thu màn LED";
            }

            return "Theo cột sáng vàng tới màn LED cần chụp nghiệm thu gửi Zalo";
        }

        private static bool IsFloor18Station(StationType type)
        {
            return type == StationType.Elevator18ToGround ||
                   type == StationType.FingerprintScanner ||
                   type == StationType.GoldmoonLaptopDesk;
        }

        private static bool TryGetActiveTargetPosition(GoldmoonGameState state, out Vector3 targetPos)
        {
            WorldWaypointBeacon beacon = WorldWaypointBeacon.Instance;
            if (beacon != null && beacon.HasActiveTarget && beacon.CurrentTargetStation != null)
            {
                targetPos = beacon.CurrentTargetStation.InteractionPosition;
                return true;
            }

            if (state != null && !state.IsMonthEnded)
            {
                StationType desired = state.GetPrimaryObjectiveStation();
                InteractableStation station = InteractableStation.FindByType(desired);
                if (station != null)
                {
                    targetPos = station.InteractionPosition;
                    return true;
                }
            }

            targetPos = Vector3.zero;
            return false;
        }

        private static void GetPlayerPose(out Vector3 pos, out Vector3 forward)
        {
            NetworkPlayerController player = NetworkPlayerController.LocalInstance;
            if (player != null)
            {
                pos = player.transform.position;
                if (player.FirstPersonCamera != null)
                {
                    forward = player.FirstPersonCamera.transform.forward;
                }
                else if (player.IsRiding && player.ActiveScooter != null)
                {
                    forward = player.ActiveScooter.transform.forward;
                }
                else
                {
                    forward = player.transform.forward;
                }
                return;
            }

            Camera cam = Camera.main;
            if (cam != null)
            {
                pos = cam.transform.position;
                forward = cam.transform.forward;
                return;
            }

            pos = Vector3.zero;
            forward = Vector3.forward;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace PRJ3.Simulator
{
    /// <summary>
    /// Core Goldmoon Media DOOH LED sales simulation engine: LED screen catalog,
    /// industry suitability scoring, Vietnamese lead generation, realistic cold-call odds,
    /// proposal price negotiation, and 6%-commission contract closing.
    /// </summary>
    public class SalesPipelineEngine
    {
        public static readonly LedScreenInfo[] LedScreens = new LedScreenInfo[]
        {
            new LedScreenInfo(
                LedScreenId.VincomOceanParkOutdoor,
                "Vincom Mega Mall Ocean Park",
                "LED Outdoor mặt tiền đại đô thị Ocean Park, Gia Lâm, Hà Nội",
                "LED Outdoor ~300m² • 120 spots/ngày (15s)",
                260_000_000L,
                0.96f,
                new Color(0.16f, 0.72f, 0.98f, 1f)),
            new LedScreenInfo(
                LedScreenId.VincomRoyalCityIndoor,
                "Vincom Mega Mall Royal City",
                "LED Indoor sảnh ngầm trung tâm 72A Nguyễn Trãi, Thanh Xuân, Hà Nội",
                "LED Indoor sảnh ngầm ~85m² • Full HD",
                180_000_000L,
                0.90f,
                new Color(0.98f, 0.72f, 0.22f, 1f)),
            new LedScreenInfo(
                LedScreenId.VincomSmartCity,
                "Vincom Mega Mall Smart City",
                "LED Đại đô thị phía Tây, Tây Mỗ, Nam Từ Liêm, Hà Nội",
                "LED Outdoor cổng chính ~160m² • 120 spots/ngày",
                150_000_000L,
                0.85f,
                new Color(0.24f, 0.86f, 0.56f, 1f)),
            new LedScreenInfo(
                LedScreenId.HoangQuocVietJunction,
                "Ngã tư Hoàng Quốc Việt – Cầu Giấy",
                "LED Mặt tiền trục lớn gần Cao ốc 789, 147 Hoàng Quốc Việt, Hà Nội",
                "LED Outdoor góc ngã tư ~110m² • Lưu lượng giờ cao điểm lớn",
                110_000_000L,
                0.80f,
                new Color(0.95f, 0.36f, 0.28f, 1f))
        };

        private static readonly string[] FamilyNames =
        {
            "Nguyễn", "Trần", "Lê", "Phạm", "Hoàng", "Huỳnh", "Phan",
            "Vũ", "Võ", "Đặng", "Bùi", "Đỗ", "Hồ", "Ngô", "Dương", "Trịnh"
        };

        private static readonly string[] MaleMiddleGivenNames =
        {
            "Minh Tuấn", "Hoàng Nam", "Đức Anh", "Quang Huy", "Thanh Tùng",
            "Quốc Bảo", "Việt Hoàng", "Gia Huy", "Tuấn Kiệt", "Mạnh Hùng",
            "Anh Dũng", "Trung Kiên", "Hữu Phước", "Thành Long"
        };

        private static readonly string[] FemaleMiddleGivenNames =
        {
            "Thu Hương", "Lan Anh", "Ngọc Mai", "Phương Thảo", "Hải Yến",
            "Minh Châu", "Thùy Dương", "Khánh Chi", "Thanh Huyền", "Mai Phương",
            "Bảo Ngọc", "Quỳnh Anh", "Kim Ngân", "Hà My"
        };

        private static readonly string[] LinkedInTitles =
        {
            "Marketing Manager",
            "Brand Director",
            "Trưởng phòng Truyền thông",
            "CMO",
            "Head of Brand & Media",
            "Trade Marketing Manager",
            "Media Planning Lead"
        };

        private static readonly string[] FacebookTitles =
        {
            "Trưởng phòng Marketing",
            "Quản lý Thương hiệu",
            "Giám đốc Kinh doanh",
            "Phụ trách Truyền thông",
            "Chủ thương hiệu",
            "Marketing Lead",
            "Trưởng nhóm Quảng cáo"
        };

        private static readonly string[] PhonePrefixes =
        {
            "090", "091", "093", "094", "096", "097", "098", "086", "088", "038", "039"
        };

        private static readonly Dictionary<IndustryType, string[]> IndustryCompanies =
            new Dictionary<IndustryType, string[]>
            {
                {
                    IndustryType.RealEstate, new[]
                    {
                        "Đất Xanh Miền Bắc", "Masteri Partner Hà Nội", "CenLand Capital",
                        "Taseco Land", "Eurowindow Holding", "HDMon Real Estate",
                        "Sun Property North", "Hải Phát Land"
                    }
                },
                {
                    IndustryType.Automotive, new[]
                    {
                        "VinFast Showroom Cầu Giấy", "Toyota Mỹ Đình", "Hyundai Phạm Văn Đồng",
                        "Mercedes-Benz An Du HN", "Mazda Lê Văn Lương", "Honda Ô tô Tây Hồ",
                        "Ford Thăng Long", "Kia Giải Phóng"
                    }
                },
                {
                    IndustryType.BankingFinance, new[]
                    {
                        "Techcombank Khối Bán Lẻ HN", "VPBank SME Miền Bắc", "MB Bank Digital",
                        "TPBank LiveBank HN", "VIB Trung tâm Thẻ", "ACB Chi nhánh Hà Nội",
                        "BIDV Retail North", "SSI Securities Hà Nội"
                    }
                },
                {
                    IndustryType.CosmeticsBeauty, new[]
                    {
                        "Cocoon Việt Nam Miền Bắc", "Thẩm mỹ viện Thu Cúc", "Menard Việt Nam",
                        "Hasaki Beauty Hà Nội", "L'Oréal Luxe HN", "Guardian Việt Nam",
                        "Ohui Cosmetics North", "Dr. Lacir Beauty"
                    }
                },
                {
                    IndustryType.FoodBeverage, new[]
                    {
                        "Golden Gate Restaurant HN", "Highlands Coffee Miền Bắc", "Phúc Long Heritage HN",
                        "Katinat Hà Nội", "The Coffee House North", "Gogi House & Kichi",
                        "Pizza 4P's Hà Nội", "Lotteria Việt Nam"
                    }
                },
                {
                    IndustryType.ElectronicsTech, new[]
                    {
                        "CellphoneS Miền Bắc", "FPT Shop Hà Nội", "MediaMart Điện Máy",
                        "Samsung Vina North", "Hoàng Hà Mobile", "Điện Máy Pico",
                        "Xiaomi Việt Nam HN", "LG Electronics Miền Bắc"
                    }
                },
                {
                    IndustryType.InteriorDesign, new[]
                    {
                        "Nội thất Nhà Xinh HN", "Gỗ An Cường Miền Bắc", "Baya Home Hà Nội",
                        "JYSK Việt Nam", "Flexfit Nội Thất", "Lixil Inax Việt Nam",
                        "Phố Xinh Interior", "Sơn Dulux Miền Bắc"
                    }
                },
                {
                    IndustryType.LocalStreetFood, new[]
                    {
                        "Phở Bò Gia Truyền Cầu Giấy", "Bún Chả Cô Hoa Đình Thôn",
                        "Trà Chanh Bụi Phố Mỹ Đình", "Cơm Tấm Ngõ 147 HQV",
                        "Bánh Mì Chảo Sinh Viên", "Lẩu Nướng Vỉa Hè Hồ Tùng Mậu"
                    }
                },
                {
                    IndustryType.B2BIndustrial, new[]
                    {
                        "Cơ khí Chính xác Đông Anh", "Bao bì Carton Bắc Ninh",
                        "Vật tư Điện Công nghiệp HN", "Thép Kết cấu Việt Đức",
                        "Hóa chất Công nghiệp Sông Hồng", "Nhựa Kỹ thuật Thăng Long"
                    }
                }
            };

        private static readonly string[] ColdCallRejections =
        {
            "Anh không có nhu cầu em nhé, cảm ơn em.",
            "Bên chị chưa có kế hoạch chạy LED đợt này đâu em.",
            "Em ơi anh đang họp, thôi nhé!",
            "Công ty anh tự chạy digital rồi em, chưa cần màn LED đâu.",
            "Không có nhu cầu đâu em nhé.",
            "Ngân sách quảng cáo quý này bên chị chốt xong hết rồi em ơi.",
            "Bên mình bán hàng theo tệp quen, không chạy biển LED ngoài trời đâu em.",
            "Anh đang bận lắm, lúc khác nhé em.",
            "Mấy hôm nay nhiều bạn sale gọi quá, bên chị tạm thời chưa cần đâu.",
            "Để sang quý sau tính em nhé, giờ bên anh chưa triển khai OOH.",
            "Bên anh cần trình sếp duyệt từ đầu năm cơ.",
            "Đang cắt giảm chi phí OOH quý này em ơi.",
            "Bên chị đang có agency quen lo mảng biển bảng rồi em nhé.",
            "Sếp đang siết chặt chi phí truyền thông lắm em, chưa chạy LED đâu."
        };

        private static readonly string[] ObjectionFocuses =
        {
            "Ngân sách & ROI",
            "Trình Ban Giám Đốc duyệt",
            "So sánh đối thủ giá rẻ hơn",
            "Cam kết lưu lượng & nghiệm thu",
            "Điều khoản công nợ & pháp lý"
        };

        private static readonly string[] PositiveZaloReplies =
        {
            "Ừ em kết bạn Zalo anh gửi báo giá tham khảo nhé.",
            "Nghe mấy màn LED Vincom bên Goldmoon cũng ổn đấy, em nhắn Zalo gửi chị bảng giá nha.",
            "Bên anh đang cần phủ thương hiệu ở Hà Nội, em add Zalo số này gửi profile với báo giá đi."
        };

        private static readonly string[] PositiveEmailReplies =
        {
            "Em gửi mail proposal chi tiết cho bên chị xem trước nhé.",
            "Ok em, gửi deck vị trí màn LED Goldmoon và báo giá gói 6 tháng – 1 năm qua email cho anh.",
            "Bên chị đang lên kế hoạch truyền thông mới, em gửi email báo giá chi tiết để team cân đối nhé."
        };

        private readonly System.Random _rng;
        private int _consecutiveColdCallRejections;

        public SalesPipelineEngine()
        {
            _rng = new System.Random();
        }

        public SalesPipelineEngine(int seed)
        {
            _rng = new System.Random(seed);
        }

        public static LedScreenInfo GetLedScreenInfo(LedScreenId screen)
        {
            for (int i = 0; i < LedScreens.Length; i++)
            {
                if (LedScreens[i].Id == screen)
                {
                    return LedScreens[i];
                }
            }

            return LedScreens[0];
        }

        public static string GetIndustryNameVi(IndustryType industry)
        {
            switch (industry)
            {
                case IndustryType.RealEstate:
                    return "Bất động sản";
                case IndustryType.Automotive:
                    return "Ô tô";
                case IndustryType.BankingFinance:
                    return "Ngân hàng & Tài chính";
                case IndustryType.CosmeticsBeauty:
                    return "Mỹ phẩm & Làm đẹp";
                case IndustryType.FoodBeverage:
                    return "F&B & Chuỗi nhà hàng";
                case IndustryType.ElectronicsTech:
                    return "Công nghệ & Điện máy";
                case IndustryType.InteriorDesign:
                    return "Nội thất";
                case IndustryType.LocalStreetFood:
                    return "Quán ăn nhỏ";
                case IndustryType.B2BIndustrial:
                    return "Công nghiệp B2B";
                default:
                    return "Khác";
            }
        }

        public static float GetIndustryDoohFit(IndustryType industry)
        {
            switch (industry)
            {
                case IndustryType.RealEstate:
                    return 0.94f;
                case IndustryType.Automotive:
                    return 0.90f;
                case IndustryType.BankingFinance:
                    return 0.86f;
                case IndustryType.CosmeticsBeauty:
                    return 0.84f;
                case IndustryType.ElectronicsTech:
                    return 0.82f;
                case IndustryType.FoodBeverage:
                    return 0.78f;
                case IndustryType.InteriorDesign:
                    return 0.72f;
                case IndustryType.B2BIndustrial:
                    return 0.35f;
                case IndustryType.LocalStreetFood:
                    return 0.26f;
                default:
                    return 0.50f;
            }
        }

        public static string GetDurationLabelVi(ContractDuration duration)
        {
            switch (duration)
            {
                case ContractDuration.OneMonth:
                    return "1 tháng";
                case ContractDuration.TwoMonths:
                    return "2 tháng";
                case ContractDuration.SixMonths:
                    return "6 tháng";
                case ContractDuration.OneYear:
                    return "1 năm";
                case ContractDuration.TwoYears:
                    return "2 năm";
                default:
                    return $"{(int)duration} tháng";
            }
        }

        public static double GetBulkDiscountRate(ContractDuration duration)
        {
            switch (duration)
            {
                case ContractDuration.OneMonth:
                    return 0.00d;
                case ContractDuration.TwoMonths:
                    return 0.05d;
                case ContractDuration.SixMonths:
                    return 0.12d;
                case ContractDuration.OneYear:
                    return 0.20d;
                case ContractDuration.TwoYears:
                    return 0.28d;
                default:
                    return 0.00d;
            }
        }

        public static long CalculateRecommendedTotalVnd(LedScreenId screen, ContractDuration duration)
        {
            LedScreenInfo info = GetLedScreenInfo(screen);
            int months = Math.Max(1, (int)duration);
            double discount = GetBulkDiscountRate(duration);
            double total = (double)info.BaseMonthlyPriceVnd * months * (1.0d - discount);
            return (long)Math.Round(total, MidpointRounding.AwayFromZero);
        }

        public static long CalculateCommissionVnd(long contractValueVnd)
        {
            if (contractValueVnd <= 0L)
            {
                return 0L;
            }

            return (long)Math.Round(contractValueVnd * 0.06d, MidpointRounding.AwayFromZero);
        }

        public static string FormatVnd(long vnd)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0:N0} đ", vnd);
        }

        public static string FormatVndShort(long vnd)
        {
            long abs = Math.Abs(vnd);
            string sign = vnd < 0 ? "-" : string.Empty;
            if (abs >= 1_000_000_000L)
            {
                double billions = abs / 1_000_000_000d;
                return string.Format(CultureInfo.InvariantCulture, "{0}{1:0.##} tỷ", sign, billions);
            }

            if (abs >= 1_000_000L)
            {
                double millions = abs / 1_000_000d;
                return string.Format(CultureInfo.InvariantCulture, "{0}{1:0.#} tr", sign, millions);
            }

            return FormatVnd(vnd);
        }

        public SalesLead[] GenerateLeads(IndustryType industry, string sourceChannel, int count)
        {
            int safeCount = Mathf.Clamp(count, 1, 12);
            string normalizedChannel = string.Equals(sourceChannel, "Facebook", StringComparison.OrdinalIgnoreCase)
                ? "Facebook"
                : "LinkedIn";

            string[] companies = IndustryCompanies.TryGetValue(industry, out string[] pool)
                ? pool
                : IndustryCompanies[IndustryType.FoodBeverage];
            string[] titles = normalizedChannel == "LinkedIn" ? LinkedInTitles : FacebookTitles;

            float baseFit = GetIndustryDoohFit(industry);
            var usedCompanies = new HashSet<string>();
            var result = new SalesLead[safeCount];

            for (int i = 0; i < safeCount; i++)
            {
                bool isFemale = _rng.NextDouble() < 0.48d;
                string family = FamilyNames[_rng.Next(FamilyNames.Length)];
                string given = isFemale
                    ? FemaleMiddleGivenNames[_rng.Next(FemaleMiddleGivenNames.Length)]
                    : MaleMiddleGivenNames[_rng.Next(MaleMiddleGivenNames.Length)];
                string salutation = isFemale ? "Chị" : "Anh";

                string company = PickUniqueCompany(companies, usedCompanies);
                string title = titles[_rng.Next(titles.Length)];
                float fitJitter = (float)((_rng.NextDouble() * 0.14d) - 0.07d);
                float fitScore = Mathf.Clamp01(baseFit + fitJitter);

                long clientMaxBudget = GenerateRealisticBudgetVnd(industry, fitScore);
                LedScreenId defaultScreen = SuggestStarterScreen(clientMaxBudget);
                int maxRounds = DetermineMaxRoundsRequired(industry, title, fitScore);
                string objectionFocus = PickClientObjectionFocus(industry);

                result[i] = new SalesLead
                {
                    Id = "LEAD-" + Guid.NewGuid().ToString("N").Substring(0, 8).ToUpperInvariant(),
                    ContactName = $"{salutation} {family} {given}",
                    RoleTitle = title,
                    CompanyName = company,
                    PhoneNumber = GenerateVietnamesePhone(),
                    SourceChannel = normalizedChannel,
                    Industry = industry,
                    DoohFitScore = fitScore,
                    Status = LeadStatus.Discovered,
                    LastReplyText = "Chưa gọi điện",
                    ProposedScreen = defaultScreen,
                    ProposedDuration = ContractDuration.OneMonth,
                    ProposedTotalVnd = CalculateRecommendedTotalVnd(defaultScreen, ContractDuration.OneMonth),
                    ClientMaxBudgetVnd = clientMaxBudget,
                    MeetingDay = 0,
                    MeetingHour = 0f,
                    MeetingPitchDone = false,
                    MeetingRound = 1,
                    MaxRoundsRequired = maxRounds,
                    AccumulatedTrustScore = 0,
                    FollowUpDueDay = 0,
                    ClientObjectionFocus = objectionFocus
                };
            }

            return result;
        }

        public bool TryColdCall(SalesLead lead, float moodBonus, out string replyText)
        {
            if (lead == null)
            {
                replyText = "Không tìm thấy thông tin khách hàng.";
                return false;
            }

            if (lead.Status == LeadStatus.CalledRejected || lead.Status == LeadStatus.Lost)
            {
                replyText = "Khách này đã từ chối rồi — chuyển sang gọi số tiếp theo nhé!";
                return false;
            }

            if (lead.Status != LeadStatus.Discovered)
            {
                replyText = string.IsNullOrEmpty(lead.LastReplyText)
                    ? "Khách này đã quan tâm rồi, vào tab Zalo / Email gửi báo giá đi!"
                    : lead.LastReplyText;
                return true;
            }

            // Realistic cold-call odds: ~12% base, ~6% low-fit to ~19% high-fit (~81%–94% rejections).
            float fitAdjustment = (lead.DoohFitScore - 0.58f) * 0.19f;
            float clampedMood = Mathf.Clamp(moodBonus, -0.03f, 0.03f);
            float successChance = Mathf.Clamp(0.12f + fitAdjustment + clampedMood, 0.06f, 0.19f);

            // Gentle soft pity protection only after 11 consecutive misses on strong DOOH industries (>= 0.72f)
            // so average acceptance stays realistically tough yet never soft-locks.
            if (_consecutiveColdCallRejections >= 11 && lead.DoohFitScore >= 0.72f)
            {
                float pityBoost = (_consecutiveColdCallRejections - 10) * 0.06f;
                successChance = Mathf.Clamp(successChance + pityBoost, 0.06f, 0.42f);
            }

            bool interested = _rng.NextDouble() < successChance;
            if (!interested)
            {
                _consecutiveColdCallRejections++;
                lead.Status = LeadStatus.CalledRejected;
                replyText = ColdCallRejections[_rng.Next(ColdCallRejections.Length)];
                lead.LastReplyText = replyText;
                return false;
            }

            _consecutiveColdCallRejections = 0;

            // LinkedIn contacts lean slightly toward email proposals; Facebook leans toward Zalo.
            double zaloWeight = string.Equals(lead.SourceChannel, "Facebook", StringComparison.OrdinalIgnoreCase)
                ? 0.62d
                : 0.42d;

            if (_rng.NextDouble() < zaloWeight)
            {
                lead.Status = LeadStatus.WantsZalo;
                replyText = PositiveZaloReplies[_rng.Next(PositiveZaloReplies.Length)];
            }
            else
            {
                lead.Status = LeadStatus.WantsEmail;
                replyText = PositiveEmailReplies[_rng.Next(PositiveEmailReplies.Length)];
            }

            lead.LastReplyText = replyText;
            return true;
        }

        public bool SendProposalAndNegotiate(
            SalesLead lead,
            LedScreenId screen,
            ContractDuration duration,
            long proposedTotalVnd,
            int currentDay,
            float currentHour,
            out string clientReply)
        {
            if (lead == null)
            {
                clientReply = "Chưa chọn khách hàng để gửi báo giá.";
                return false;
            }

            if (lead.Status == LeadStatus.ContractSigned)
            {
                clientReply = "Khách hàng này đã ký hợp đồng rồi!";
                return true;
            }

            if (lead.Status == LeadStatus.CalledRejected || lead.Status == LeadStatus.Lost)
            {
                clientReply = "Khách hàng đã từ chối nên không thể gửi proposal.";
                return false;
            }

            bool alreadyRevisedOnce = lead.Status == LeadStatus.ProposalSent;
            if (lead.MaxRoundsRequired < 1)
            {
                lead.MaxRoundsRequired = DetermineMaxRoundsRequired(lead.Industry, lead.RoleTitle, lead.DoohFitScore);
            }
            if (string.IsNullOrWhiteSpace(lead.ClientObjectionFocus))
            {
                lead.ClientObjectionFocus = PickClientObjectionFocus(lead.Industry);
            }

            long safeProposed = Math.Max(10_000_000L, proposedTotalVnd);
            lead.ProposedScreen = screen;
            lead.ProposedDuration = duration;
            lead.ProposedTotalVnd = safeProposed;

            LedScreenInfo screenInfo = GetLedScreenInfo(screen);
            string durationLabel = GetDurationLabelVi(duration);
            long recommendedTotal = CalculateRecommendedTotalVnd(screen, duration);
            long clientBudget = Math.Max(60_000_000L, lead.ClientMaxBudgetVnd);

            double ratioToBudget = (double)safeProposed / clientBudget;
            double ratioToRecommended = (double)safeProposed / Math.Max(1L, recommendedTotal);

            // Case 1: Way above client budget — firm pushback with Vietnamese budget cue.
            if (ratioToBudget > 1.15d)
            {
                lead.Status = LeadStatus.ProposalSent;
                long hintBudget = RoundToNearestTenMillion(clientBudget);
                clientReply =
                    $"Giá {FormatVnd(safeProposed)} cho màn {screenInfo.DisplayName} ({durationLabel}) vượt quá hạn mức ngân sách bên mình (tối đa tầm {FormatVndShort(hintBudget)}). Em đổi sang màn nhỏ hơn, gói ngắn hơn hoặc giảm giá rồi gửi lại nhé!";
                lead.LastReplyText = clientReply;
                return false;
            }

            // Case 2: Marked up above standard pricing (> 1.03x) — tight B2B procurement scrutiny.
            if (ratioToRecommended > 1.03d)
            {
                bool wealthyAccept = ratioToBudget <= 0.65d && lead.DoohFitScore >= 0.88f && _rng.NextDouble() < 0.25d;
                if (!wealthyAccept)
                {
                    lead.Status = LeadStatus.ProposalSent;
                    clientReply =
                        $"Phòng mua hàng bên mình kiểm tra thấy mức {FormatVnd(safeProposed)} đang cao hơn mặt bằng báo giá chuẩn. Em điều chỉnh sát Giá chuẩn hoặc xin chiết khấu -5% đến -15% rồi gửi lại để mình xem xét hẹn gặp buổi đầu nhé!";
                    lead.LastReplyText = clientReply;
                    return false;
                }
            }

            // Case 3: Above client budget (> 1.00x) — push back tightly unless razor-close & high-fit.
            if (ratioToBudget > 1.00d)
            {
                bool tightAccept = ratioToBudget <= 1.03d && lead.DoohFitScore >= 0.85f && _rng.NextDouble() < 0.20d;
                if (!tightAccept)
                {
                    lead.Status = LeadStatus.ProposalSent;
                    clientReply =
                        $"Vị trí {screenInfo.DisplayName} đẹp nhưng tổng {FormatVnd(safeProposed)} vượt trần ngân sách quý này của bên mình. Em giảm thêm 5%–15% hoặc rút ngắn gói rồi gửi lại để mình sắp lịch gặp buổi đầu trao đổi nhé!";
                    lead.LastReplyText = clientReply;
                    return false;
                }
            }

            // Case 4: Even on a reasonable first offer, ~25% of real Vietnamese B2B buyers ask for a package/price tweak.
            if (!alreadyRevisedOnce && _rng.NextDouble() < 0.25d)
            {
                lead.Status = LeadStatus.ProposalSent;
                clientReply =
                    $"Báo giá màn {screenInfo.DisplayName} ({FormatVnd(safeProposed)}) bên mình thấy tạm ổn, nhưng phòng mua hàng còn băn khoăn mục '{lead.ClientObjectionFocus}'. Em cân đối điều chỉnh nhẹ gói hoặc chiết khấu thêm khoảng 5% rồi gửi lại bản cập nhật trước khi hẹn gặp nhé!";
                lead.LastReplyText = clientReply;
                return false;
            }

            // Accepted -> schedule Round 1 discovery/consultation meeting (NOT an instant contract signing!).
            int safeDay = Mathf.Clamp(currentDay, 1, GoldmoonGameState.TotalDaysInMonth);
            if (currentHour < 20.5f || safeDay >= GoldmoonGameState.TotalDaysInMonth)
            {
                lead.MeetingDay = safeDay;
                lead.MeetingHour = Mathf.Clamp(currentHour + 1.25f, 8.5f, 21.5f);
                lead.Status = LeadStatus.MeetingBooked;
            }
            else
            {
                lead.MeetingDay = Math.Min(safeDay + 1, GoldmoonGameState.TotalDaysInMonth);
                lead.MeetingHour = 10.0f;
                lead.Status = LeadStatus.FollowUpScheduled;
            }

            lead.MeetingRound = 1;
            lead.FollowUpDueDay = lead.MeetingDay;
            lead.MeetingPitchDone = false;

            string meetingTimeStr = FormatHour(lead.MeetingHour);
            string roundsNote = lead.MaxRoundsRequired >= 3
                ? "Bên mình cần làm việc kỹ qua nhiều vòng trước khi trình Ban Giám Đốc duyệt."
                : "Mình gặp trao đổi kỹ nhu cầu, đối chiếu hiệu quả rồi mới tính bước chốt tiếp theo nhé.";
            clientReply =
                $"Báo giá sơ bộ màn {screenInfo.DisplayName} gói {durationLabel} ({FormatVnd(safeProposed)}) tạm ổn đấy em. Hẹn em tại Quán Cafe (Ngày {lead.MeetingDay} lúc {meetingTimeStr}, hoặc ra gặp trong ngày ngoài giờ ngủ) để gặp buổi đầu trao đổi nhu cầu & vị trí! {roundsNote}";
            lead.LastReplyText = clientReply;
            return true;
        }

        public bool ResolveClientMeeting(
            SalesLead lead,
            int pitchChoiceIndex,
            float moodBonus,
            out string outcomeText,
            out ActiveLedContract signedContract)
        {
            signedContract = null;

            if (lead == null)
            {
                outcomeText = "Không có khách hàng nào đang chờ gặp.";
                return false;
            }

            if (lead.Status == LeadStatus.ContractSigned)
            {
                outcomeText = $"Hợp đồng với {lead.CompanyName} đã được ký trước đó rồi.";
                return false;
            }

            LedScreenInfo screenInfo = GetLedScreenInfo(lead.ProposedScreen);
            string durationLabel = GetDurationLabelVi(lead.ProposedDuration);
            long contractValue = lead.ProposedTotalVnd > 0L
                ? lead.ProposedTotalVnd
                : CalculateRecommendedTotalVnd(lead.ProposedScreen, lead.ProposedDuration);

            // Pitch choices:
            // 0: Traffic volume & prime Vincom / Tower 789 visibility
            // 1: Long-term package bulk discount (6M - 2Y) & cost efficiency
            // 2: Weekly Goldmoon Media LED photo acceptance & dedicated after-sales service
            float synergyBonus = EvaluatePitchSynergy(lead, screenInfo, pitchChoiceIndex);
            long recommendedTotal = CalculateRecommendedTotalVnd(lead.ProposedScreen, lead.ProposedDuration);
            float priceBonus = contractValue <= recommendedTotal ? 0.06f : -0.04f;
            float closeChance = Mathf.Clamp(0.80f + synergyBonus + priceBonus + moodBonus, 0.55f, 0.99f);

            bool signed = _rng.NextDouble() < closeChance;
            if (!signed)
            {
                outcomeText =
                    $"{lead.ContactName} ({lead.CompanyName}) vẫn còn phân vân một chút về hiệu quả phát sóng. Bạn có thể chọn góc tư vấn thuyết phục hơn hoặc điều chỉnh nhẹ báo giá để chốt lại!";
                lead.LastReplyText = outcomeText;
                return false;
            }

            long commission = CalculateCommissionVnd(contractValue);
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
                SignedDay = lead.MeetingDay > 0 ? lead.MeetingDay : 1,
                NeedsPhotoAcceptance = true,
                PhotoAcceptanceDone = false
            };

            string pitchHighlight = GetPitchHighlightVi(pitchChoiceIndex);
            outcomeText =
                $"Chốt đơn thành công! {lead.ContactName} ({lead.CompanyName}) ấn tượng với {pitchHighlight} và đã ký hợp đồng màn {screenInfo.DisplayName} gói {durationLabel} trị giá {FormatVnd(contractValue)}. Hoa hồng 6%: +{FormatVnd(commission)}! Nhớ ra màn LED chụp ảnh nghiệm thu gửi Zalo khách nhé!";
            lead.LastReplyText = $"Đã ký HĐ {FormatVndShort(contractValue)} ({durationLabel})";
            return true;
        }

        private float EvaluatePitchSynergy(SalesLead lead, LedScreenInfo screenInfo, int pitchChoiceIndex)
        {
            switch (pitchChoiceIndex)
            {
                case 0:
                    if (screenInfo.DoohImpactScore >= 0.85f ||
                        lead.Industry == IndustryType.RealEstate ||
                        lead.Industry == IndustryType.Automotive ||
                        lead.Industry == IndustryType.FoodBeverage)
                    {
                        return 0.16f;
                    }
                    return 0.08f;

                case 1:
                    if ((int)lead.ProposedDuration >= (int)ContractDuration.SixMonths ||
                        lead.ProposedTotalVnd <= lead.ClientMaxBudgetVnd)
                    {
                        return 0.16f;
                    }
                    return 0.07f;

                case 2:
                    if (lead.Industry == IndustryType.CosmeticsBeauty ||
                        lead.Industry == IndustryType.BankingFinance ||
                        lead.Industry == IndustryType.ElectronicsTech ||
                        lead.Industry == IndustryType.InteriorDesign)
                    {
                        return 0.16f;
                    }
                    return 0.11f;

                default:
                    return 0.08f;
            }
        }

        private static string GetPitchHighlightVi(int pitchChoiceIndex)
        {
            switch (pitchChoiceIndex)
            {
                case 0:
                    return "lưu lượng hiển thị đắc địa tại vị trí vàng Vincom / Hoàng Quốc Việt";
                case 1:
                    return "chính sách chiết khấu tối ưu cho gói phát dài hạn của Goldmoon Media";
                case 2:
                    return "cam kết chụp ảnh nghiệm thu màn LED định kỳ gửi Zalo minh bạch";
                default:
                    return "phương án quảng cáo DOOH LED của Goldmoon Media";
            }
        }

        private int DetermineMaxRoundsRequired(IndustryType industry, string roleTitle, float fitScore)
        {
            bool isExecutiveOrOwner = IsExecutiveOrOwnerRole(roleTitle);
            bool isCautiousCorporate =
                industry == IndustryType.RealEstate ||
                industry == IndustryType.BankingFinance ||
                industry == IndustryType.Automotive;

            double roll = _rng.NextDouble();

            // Rare ~15% 1-round fast-track ONLY for strong-fit executives/owners (still requires >= 9/10 to close!).
            if (fitScore >= 0.86f && isExecutiveOrOwner)
            {
                if (roll < 0.15d)
                {
                    return 1;
                }

                return roll < 0.75d ? 2 : 3;
            }

            // Large/cautious corporate/bank/real-estate buyers lean slightly more toward 3-round BGD approval.
            double twoRoundCutoff = isCautiousCorporate ? 0.65d : 0.75d;
            return roll < twoRoundCutoff ? 2 : 3;
        }

        private static bool IsExecutiveOrOwnerRole(string roleTitle)
        {
            if (string.IsNullOrWhiteSpace(roleTitle))
            {
                return false;
            }

            return roleTitle.IndexOf("CMO", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   roleTitle.IndexOf("Director", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   roleTitle.IndexOf("Head", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   roleTitle.IndexOf("Giám đốc", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   roleTitle.IndexOf("Chủ thương hiệu", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private string PickClientObjectionFocus(IndustryType industry)
        {
            // Slight realistic weighting by industry while covering all 5 Vietnamese B2B focuses.
            if ((industry == IndustryType.BankingFinance || industry == IndustryType.RealEstate) && _rng.NextDouble() < 0.45d)
            {
                return _rng.NextDouble() < 0.55d ? ObjectionFocuses[1] : ObjectionFocuses[4];
            }

            return ObjectionFocuses[_rng.Next(ObjectionFocuses.Length)];
        }

        private string PickUniqueCompany(string[] pool, HashSet<string> used)
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                string candidate = pool[_rng.Next(pool.Length)];
                if (used.Add(candidate))
                {
                    return candidate;
                }
            }

            string fallback = pool[_rng.Next(pool.Length)];
            return fallback + " (CN Hà Nội)";
        }

        private string GenerateVietnamesePhone()
        {
            string prefix = PhonePrefixes[_rng.Next(PhonePrefixes.Length)];
            int mid = _rng.Next(100, 1000);
            int tail = _rng.Next(1000, 10000);
            return $"{prefix}{mid / 100} {mid % 100:00}{tail / 1000} {tail % 1000:000}";
        }

        private long GenerateRealisticBudgetVnd(IndustryType industry, float fitScore)
        {
            double minMillions;
            double maxMillions;

            switch (industry)
            {
                case IndustryType.RealEstate:
                case IndustryType.Automotive:
                    minMillions = 500d;
                    maxMillions = 3_600d;
                    break;
                case IndustryType.BankingFinance:
                case IndustryType.ElectronicsTech:
                    minMillions = 360d;
                    maxMillions = 2_400d;
                    break;
                case IndustryType.CosmeticsBeauty:
                case IndustryType.FoodBeverage:
                case IndustryType.InteriorDesign:
                    minMillions = 220d;
                    maxMillions = 1_500d;
                    break;
                case IndustryType.B2BIndustrial:
                    minMillions = 100d;
                    maxMillions = 260d;
                    break;
                case IndustryType.LocalStreetFood:
                default:
                    minMillions = 65d;
                    maxMillions = 155d;
                    break;
            }

            double t = _rng.NextDouble();
            double scaled = minMillions + (maxMillions - minMillions) * (0.25d + 0.75d * t) * (0.80d + 0.25d * fitScore);
            long rawVnd = (long)Math.Round(scaled) * 1_000_000L;
            return RoundToNearestTenMillion(Math.Max(60_000_000L, rawVnd));
        }

        private static LedScreenId SuggestStarterScreen(long clientMaxBudgetVnd)
        {
            if (clientMaxBudgetVnd >= 900_000_000L)
            {
                return LedScreenId.VincomOceanParkOutdoor;
            }

            if (clientMaxBudgetVnd >= 500_000_000L)
            {
                return LedScreenId.VincomRoyalCityIndoor;
            }

            if (clientMaxBudgetVnd >= 260_000_000L)
            {
                return LedScreenId.VincomSmartCity;
            }

            return LedScreenId.HoangQuocVietJunction;
        }

        private static long RoundToNearestTenMillion(long valueVnd)
        {
            return (long)Math.Round(valueVnd / 10_000_000d, MidpointRounding.AwayFromZero) * 10_000_000L;
        }

        private static string FormatHour(float hour)
        {
            int totalMinutes = Mathf.Clamp(Mathf.FloorToInt(hour * 60f), 0, 23 * 60 + 59);
            return $"{totalMinutes / 60:00}:{totalMinutes % 60:00}";
        }
    }
}

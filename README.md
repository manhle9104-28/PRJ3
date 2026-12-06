# Sống Cho Đời Ta (PRJ3)

> **Game mô phỏng cuộc sống & nghề nghiệp tại Tây Hà Nội — Góc nhìn thứ nhất (FPS), Online Co-op tối đa 3 người, hỗ trợ Android / iOS & PC.**

| Thông tin | Chi tiết |
| --- | --- |
| **Tên game** | **Sống Cho Đời Ta** |
| **Repository** | `https://github.com/manhle9104-28/PRJ3` |
| **Engine** | Unity `6000.6.7f1` (`6000.6.7f1 (b22767f04f04)`), URP 3D (`17.6.0`) |
| **Nền tảng** | Android (`IL2CPP`, `ARM64`, `com.manhle.prj3`, Landscape), iOS Build Profile, PC (Test & Editor) |
| **Multiplayer** | Netcode for GameObjects `2.14.0` + Unity Multiplayer Services `2.5.0` (Relay Host/Join by Code + Local Direct LAN/MPPM `3.0.0`) — Tối đa **3 người chơi** |
| **Scene chính** | `Assets/Scenes/SampleScene.unity` (Bản đồ Tây Hà Nội tỷ lệ ~1:8.5) |
| **Tài liệu mạng** | Xem chi tiết kiến trúc mạng tại [`NETWORKING.md`](./NETWORKING.md) |

## Chạy nhanh (Quick Start)

1. Mở project `C:\PRJ3` bằng **Unity `6000.6.7f1`**.
2. Mở scene `Assets/Scenes/SampleScene.unity` (hoặc chạy menu `PRJ3/Build Hanoi Goldmoon Simulator World` nếu cần dựng lại toàn bộ thế giới).
3. Nhấn **Play** để vào màn hình chính **`SỐNG CHO ĐỜI TA`**, chọn **Role 1 — Cuộc đời của Mạnh (Sales)** (hoặc mở bảng **Co-op Online** để tạo/vào phòng 3 người).
4. **Điều khiển nhanh:**
   - **PC:** `WASD` / phím mũi tên di chuyển & lái xe · `Shift` chạy nhanh · `Space` **nhảy (khi đi bộ)** / **phanh (khi lái xe)** · `Chuột phải` (hoặc `Tab`) xoay nhìn · `E` tương tác / lên-xuống xe · `F` dắt xe máy · `H` đội/tháo mũ bảo hiểm · `P` mở Điện thoại · `Esc` đóng cửa sổ.
   - **Mobile (Android/iOS):** Joystick ảo bên trái · Vuốt vùng phải xoay góc nhìn · Các nút cảm ứng **`NHẢY`** / **`CHẠY`** / Ga / Phanh / Tương tác / Dắt xe / Đội mũ `[H]` / Điện thoại được tự động căn theo `SafeAreaFitter`.

---

## 📋 PROMPT TÓM TẮT DỰ ÁN — COPY DÁN CHO AGENT MỚI

> **Cách dùng:** Khi bắt đầu phiên làm việc mới với **bất kỳ AI Coding Agent nào**, chỉ cần bấm nút **Copy** ở góc trên bên phải khung bên dưới và dán thẳng vào chat — Agent mới sẽ nắm đầy đủ toàn bộ bối cảnh dự án, kiến trúc, tọa độ bản đồ, tính năng đã có và quy tắc kỹ thuật mà không cần giải thích lại.

```markdown
# MASTER HANDOFF PROMPT — DỰ ÁN GAME UNITY "SỐNG CHO ĐỜI TA" (PRJ3)

Bạn đang tiếp tục phát triển dự án game Unity 3D có tên **"Sống Cho Đời Ta"** tại workspace `C:\PRJ3` (GitHub: `https://github.com/manhle9104-28/PRJ3`). Dưới đây là toàn bộ bối cảnh thiết kế, cấu hình kỹ thuật, tọa độ bản đồ Tây Hà Nội, vòng lặp gameplay, danh sách file/script hiện có và các quy tắc kỹ thuật bắt buộc. Hãy đọc kỹ trước khi sửa bất kỳ file nào.

---

## 1. Ý TƯỞNG GAME & HỆ THỐNG 3 ROLE CO-OP

- **Tên game chính thức:** **Sống Cho Đời Ta**
- **Thể loại:** Mô phỏng cuộc sống & nghề nghiệp đời thực tại Hà Nội, góc nhìn thứ nhất (**FPS**), **Online Co-op tối đa 3 người**, hỗ trợ **Android / iOS + PC**.
- **3 Role trên Màn hình chính (`SỐNG CHO ĐỜI TA`):**
  1. **Role 1 (ĐANG MỞ — CHƠI ĐƯỢC):** **Cuộc đời của Mạnh (`Sales`)**
     - Nhân viên kinh doanh (Sale) slots quảng cáo màn hình **LED DOOH** cho công ty **Goldmoon Media** tại **Tầng 18, Cao ốc 789 (147 Hoàng Quốc Việt, Hà Nội)**.
     - Người yêu là **Linh** (làm việc ở **Phố Đình Thôn**), ở chung phòng trọ **Tầng 4 tại Làng Phú Đô**.
     - Vốn khởi đầu: **1,000,000 đ**. KPI sống còn: **chốt tối thiểu 1 hợp đồng LED trong 30 ngày** (ăn **hoa hồng 6%**), nếu kết thúc 30 ngày đạt 0 hợp đồng sẽ **bị sa thải**.
  2. **Role 2 (ĐANG KHÓA `[KHÓA]` trên Menu):** **Cuộc đời của Huy (`Coder`)** — chờ người dùng viết kịch bản chi tiết.
  3. **Role 3 (ĐANG KHÓA `[KHÓA]` trên Menu):** **Cuộc đời của Long (`Kế toán`)** — chờ người dùng viết kịch bản chi tiết.

---

## 2. MÔI TRƯỜNG KỸ THUẬT, MOBILE & MULTIPLAYER

- **Unity Version:** `6000.6.7f1` (`6000.6.7f1 (b22767f04f04)`) — trích từ `ProjectSettings/ProjectVersion.txt`.
- **Render Pipeline:** URP 3D (`com.unity.render-pipelines.universal@17.6.0`), hỗ trợ `Assets/Settings/Mobile_RPAsset.asset` & `Assets/Settings/PC_RPAsset.asset`.
- **Cấu hình Mobile (`ProjectSettings/ProjectSettings.asset` & `Assets/Settings/Build Profiles/`):**
  - **Active Platform:** Android (`IL2CPP`, `ARM64`, Application Identifier `com.manhle.prj3`, Company `ManhLe`, Product `PRJ3`, Landscape Left/Right).
  - **Build Profiles:** `Assets/Settings/Build Profiles/Android.asset` và `Assets/Settings/Build Profiles/iOS.asset`.
  - **Mobile Runtime Helpers:** `MobilePlatformBootstrap` (chạy `BeforeSceneLoad`: đặt 60 FPS, `vSyncCount = 0`, `NeverSleep` trên mobile, bật `EnhancedTouchSupport`) và `SafeAreaFitter` (tự căn toàn bộ Canvas tránh tai thỏ / Dynamic Island / bo góc).
- **Input System (QUAN TRỌNG):**
  - Dự án cấu hình **`activeInputHandler: 1` (New Input System ONLY)** (`com.unity.inputsystem@1.20.1`).
  - Dùng `GameInputBridge` + `InputSystemUIInputModule`. **TUYỆT ĐỐI KHÔNG** dùng `UnityEngine.Input` hay `StandaloneInputModule`.
- **UI & Font:**
  - 100% uGUI (`com.unity.ugui@2.6.0`), tạo procedural bằng code, dùng font built-in `Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")` — **KHÔNG** phụ thuộc TextMeshPro Essentials (`TMP_Text`).
- **Multiplayer Co-op (chi tiết tại `NETWORKING.md`):**
  - Packages: `com.unity.netcode.gameobjects@2.14.0`, `com.unity.services.multiplayer@2.5.0`, `com.unity.services.authentication@3.9.1`, `com.unity.transport@6.6.0`, `com.unity.multiplayer.playmode@3.0.0` (MPPM, scenario `Assets/Settings/PlayMode/Coop2Player.asset`).
  - **Kiến trúc Listen Server (2 chế độ):**
    1. **Online Sessions + Unity Relay:** `CoopSessionManager.HostOnlineAsync()` / `JoinOnlineByCodeAsync(code)` (await `PlayerAuthentication.SignedIn`, dùng `WithRelayNetwork()`, không gọi `StartHost()` thủ công ở luồng Relay).
    2. **Local Direct `UnityTransport`:** `StartLocalHost(7777)` / `StartLocalClient("127.0.0.1", 7777)` để test nhanh trên LAN & MPPM.
  - **Ngân sách & Đồng bộ:** Tối đa **3 người** (`CoopSessionManager.MaxPlayers = 3` + `ConnectionApprovalCallback`), phân slot cố định `0 / 1 / 2` qua `CoopSpawnPoints`, **TickRate 30 Hz**, băng thông `< 10 KB/s/client`. Xe máy **Server-Authoritative** (tự động nhả `DriverClientId` khi tài xế disconnect); đi bộ **Owner-Authoritative**.

---

## 3. BẢN ĐỒ TÂY HÀ NỘI (TỶ LỆ ~1:8.5 TỪ GOOGLE MAPS)

- **Hệ trục thế giới (`Assets/Scenes/SampleScene.unity`, mặt đất 840 × 840 m):** **`+Z = Bắc`**, **`+X = Đông`**, `1 Unity unit = 1m`.
- **Trục giao thông chính:** **Ngõ 147 Phú Đô** `(-242, -182)` quanh co → **Phố Phú Đô & Chợ Phú Đô** → **Cổng Làng Phú Đô** `(-150, -96)` → Lê Quang Đạo → Mễ Trì / Đình Thôn (`Z = -15`) → Phạm Hùng (`X = 0`) → Cầu vượt Mai Dịch (`Z = 245`) → Phạm Văn Đồng (`X = 0`) + **Đường Vành Đai 3 trên cao (`Y = 9.5m`)** → Đường Hoàng Quốc Việt (`Z = 365`); đường nhánh Dương Đình Nghệ (`Z = 78`).

| Địa điểm / Công trình | Tọa độ `(X, Y, Z)` | Ghi chú & Tiện ích |
| --- | --- | --- |
| **Nhà trọ 4 tầng — Ngõ 147 Phú Đô** | `(-242, 0, -182)` | Nằm sâu trong ngõ quanh co (từ cửa nhà **chưa nhìn thấy Cổng Làng**): Phòng trọ Mạnh & Linh ở **Tầng 4 (`Y = 10.8m`)**, **thang máy `T4 ↔ T1`** (`(-242, 10.9, -176.5)` ↔ `(-242, 0.15, -175.8)`), **gương phòng tắm phản chiếu thật**, **3 xe máy Honda** đậu trước T1: **Honda Vision (Mạnh)**, **Honda Air Blade (Long)**, **Honda Wave (Huy)** |
| **Ngõ 147 → Phố Phú Đô → Cổng Làng Phú Đô** | Ngõ `(-246,-168)→(-202,-135)` · Cổng `(-150, 0, -96)` | Ngõ 147 hai bên nhà ống san sát, quán trà đá, biển `"NGÕ 147 PHÚ ĐÔ"`, nối **Phố Phú Đô & Chợ Phú Đô** đi qua vòm **Cổng Làng Phú Đô** ra Lê Quang Đạo |
| **Phú Đô Fitness & Gym (Thể lực 24/7)** | `(-127, 0, -116)` | Phòng gym thương mại rộng thoáng (`20×26m`, ~480 m²) mặt phố Phú Đô, bãi gửi xe phía trước, HLV (`GymTrainer`), bình nước lọc & 4 khu tập tương tác: **3 Máy chạy bộ + 2 Xe đạp (`GymTreadmill`)**, **2 Ghế đẩy tạ đòn + Khung Squat (`GymBenchPress`)**, **Kệ tạ đơn 2 tầng + 2 Ghế tập (`GymDumbbellCurl`)**, **Khung xà đơn & Kéo xô + Thảm giãn cơ (`GymPullUp`)** |
| **Sân vận động Quốc gia Mỹ Đình** | `(-215, 0, 15)` | Landmark mái vòm trắng đôi, sân cỏ, khán đài, giàn đèn cao áp |
| **Cây xăng Petrolimex Lê Quang Đạo** | `(-131, 0, -56)` | Đổ 50% xăng (30,000 đ) hoặc đầy bình (tối đa 65,000 đ), tương tác được khi đang ngồi xe |
| **Phố Đình Thôn (Nơi Linh làm)** | `(-65, 0, -2)` | Nằm trên trục Mễ Trì – Đình Thôn (`Z = -15`); điểm đưa đón Linh sáng/chiều |
| **Ngã tư Phạm Hùng – Mễ Trì & Landmark 72** | Ngã tư `(0, 0, -15)` · Tòa `(48, 0, -34)` | Keangnam Landmark 72 (tháp chính 165m + 2 tháp dân cư 108m + khối đế) |
| **Bến xe Mỹ Đình** | `(-42, 0, 118)` | Phía Tây trục Phạm Hùng, dưới cầu cạn Vành Đai 3 |
| **Cầu vượt Mai Dịch & Vành Đai 3 trên cao** | `X = 0, Z = 245` · Cầu cạn `Y = 9.5m` | Nút giao Phạm Hùng – Xuân Thủy – Hồ Tùng Mậu – Phạm Văn Đồng |
| **Đường Hoàng Quốc Việt** | `Z = 365` | Trục Đông – Tây kết nối Phạm Văn Đồng tới Cao ốc 789 |
| **Cao ốc 789 (147 Hoàng Quốc Việt)** | `(135, 0, 332)` | Outer shell `PF_Tower789_Shell.prefab` (26 tầng, sân đỗ trực thăng `H`, LOD0/LOD1) + **Sảnh Lễ Tân T1** (đổi CCCD lấy thẻ T18, thang máy `T1 ↔ T18`) |
| **Hầm gửi xe B1 Cao ốc 789** | `(135, -4.2, 336)` | Ram dốc xuống hầm tại `X = 112, Z = 335.5..354.5`; có thang máy `B1 ↔ Sảnh T1` |
| **Văn phòng Goldmoon Media Tầng 18** | `(330, 64, 332)` | Không gian văn phòng kính toàn cảnh: Máy chấm công vân tay, bàn Laptop Goldmoon OS, cây nước, đồng nghiệp |
| **Quán Phở Bò 789** | `(98, 0, 350)` | Ngay chân Cao ốc 789: Phở Bò Tái Chín **45,000 đ** (+55 Đói, +20 Khát, -12 Mệt, +10 Máu + hoạt ảnh ăn phở 1P) |
| **Cửa hàng Tạp hóa 789** | `(170, 0, 350)` | Ngay chân Cao ốc 789: Nước suối 10k, Nước tăng lực 15k, Bánh mì/kẹo 20k, Cà phê sữa đá 25k |
| **Quán Café gặp khách hàng** | `(62, 0, 78)` | Trục Dương Đình Nghệ; ngồi bàn đối thoại **5 lượt khó / nhiều buổi qua nhiều ngày** (`2–3 buổi`) để chốt hợp đồng LED |
| **4 Cụm màn hình LED DOOH Goldmoon** | 1) HQV `(22.5, 0, 381)` · 2) Smart City `(-125, 0, 42)` · 3) Royal City `(80, 0, 264)` · 4) Ocean Park `(29, 0, 146)` | Giá thuê chuẩn theo tháng: HQV `110 tr` · Smart City `150 tr` · Royal City `180 tr` · Ocean Park 300m² `260 tr`. Dùng để chụp ảnh nghiệm thu hợp đồng |
| **3 Chốt CSGT (Ngược chiều & Không đội mũ)** | 1) Phạm Hùng–Mễ Trì `(0, 0, -15)` · 2) Mai Dịch `(0, 0, 245)` · 3) PVĐ–HQV `(0, 0, 365)` | Phát hiện chạy ngược làn (`500k`), **không đội mũ bảo hiểm (`300k`)**, hoặc cả hai (`750k`) khi `>= 10 km/h` trong bán kính `45m`, phát còi hú & truy đuổi |

---

## 4. VÒNG LẶP GAMEPLAY & TOÀN BỘ TÍNH NĂNG ĐÃ HOÀN THIỆN

### A. Lịch 30 ngày & Chu trình sinh hoạt Role 1 (Mạnh — Sales)
- **Thời gian:** 1 giây thực = 1 phút game. Lịch 30 ngày, mỗi ngày từ `07:00` đến `23:30` (khung giờ ngủ `23:30–06:30`). Giờ làm việc `09:00–17:30`, nghỉ trưa `12:00–13:30`, tắc đường chiều `17:30–19:00`. Lưu tiến độ tự động vào `PlayerPrefs` (`PRJ3_GoldmoonGameState_v1`).
- **Buổi sáng (Phòng trọ Tầng 4 — Ngõ 147 Phú Đô):** Ăn xúc xích Linh nấu (hoạt ảnh 1P `EatSausage`) → Đánh răng rửa mặt sát bồn rửa (`radius = 1.85m`, hoạt ảnh 1P `BrushAndWash` + soi **gương phòng tắm phản chiếu thật**) → **Đội mũ bảo hiểm (`[H]` hoặc nút HUD)** với hoạt ảnh 1P nhấc mũ & gạt kính chắn gió (đồng bộ gương & Co-op) → Đi thang máy T4 → T1 → Chọn 1 trong **3 xe máy Honda** chở Linh qua Ngõ 147 → Phố Phú Đô → Cổng Làng ra **Phố Đình Thôn**.
- **Xin nghỉ phép buổi sáng trên Nhóm Goldmoon (Điện thoại `[P]` → Tin nhắn → `Nhóm Goldmoon`):** Trước khi đi làm có thể chọn chip lý do hoặc nhập lý do gửi đúng mẫu *"Dear công ty, em xin nghỉ vì ..., em cảm ơn ạ."* (tối đa **3 ngày phép miễn phí/tháng**). Sếp tự động duyệt, HUD hiện huy hiệu **`NGHỈ PHÉP`**, miễn chấm công Tầng 18 và có thể nghỉ ngơi tại giường phòng trọ (`PerformLeaveDayRest`).
- **Lên công ty (Cao ốc 789 — 147 Hoàng Quốc Việt):** Ghé **Cây xăng Petrolimex** nếu sắp hết xăng → Chạy xuống **Hầm gửi xe B1** → Đi thang máy B1 → Sảnh T1 → Đổi **CCCD** lấy **thẻ Tầng 18** tại quầy Lễ tân → Thang máy lên **Tầng 18 Goldmoon Media** → **Chấm công vân tay**.
- **Quy trình Sales LED DOOH trên Laptop Goldmoon OS (`GoldmoonLaptopUI` — 4 tab):**
  1. **Nghiên cứu ngành:** Chọn 1 trong 9 ngành hàng (Bất động sản, Ô tô, Ngân hàng, Mỹ phẩm, F&B, Công nghệ, Nội thất, Quán ăn nhỏ, B2B) → tìm danh sách khách hàng tiềm năng qua **LinkedIn / Facebook**.
  2. **Cold Call (độ khó B2B thực tế):** Gọi điện trực tiếp với tỷ lệ đồng ý thấp thực tế (**~12%**, `81%–94%` từ chối như *"Anh không có nhu cầu em nhé"*, *"Bên anh hết ngân sách rồi"*). Khách quan tâm sẽ yêu cầu gửi báo giá qua **Zalo** hoặc **Email**.
  3. **Gửi Proposal:** Chọn 1 trong 4 màn hình LED + thời hạn **1T / 2T / 6T / 1N / 2N** (chiết khấu 0% / 5% / 12% / 20% / 28%) + mức giá (-15% / -5% / Chuẩn / +10%), xem trước hoa hồng **6%**. Khách xét ngân sách chặt & thường yêu cầu hẹn gặp buổi đầu trao đổi nhu cầu.
  4. **Lịch hẹn & Hợp đồng (CRM đa ngày):** Hẹn gặp khách **bất kỳ giờ nào trừ giờ ngủ (`23:30–06:30`)**, theo dõi cả lịch hẹn hôm nay (`MeetingBooked`) lẫn khách hẹn gặp lại ở ngày sau (`FollowUpScheduled`, đếm số ngày còn lại & mối quan tâm của khách).
- **Gặp khách tại Quán Café (`(62, 0, 78)`):** Ngồi vào bàn đối thoại **5 lượt Choice Decision hóc búa** theo từng buổi (`Buổi 1/2`, `Buổi 2/2`, tối đa **2–3 buổi qua nhiều ngày**). Vượt ngưỡng buổi đầu sẽ chuyển trạng thái **`FollowUpScheduled` (`HẸN GẶP LẠI — BUỔI X (NGÀY Y)`)** thay vì ký ngay; chỉ khi thuyết phục đủ các buổi (nhận SMS nhắc hẹn khi sang ngày mới) mới **ký hợp đồng thành công** và nhận **hoa hồng 6%**. Hết 30 ngày có **0 hợp đồng sẽ bị sa thải (`IsFired`)**.
- **Chụp ảnh nghiệm thu màn LED (`LedPhotoCaptureController`):** Tới màn LED đã ký → bật Camera ngắm khung chuẩn → chụp ảnh nghiệm thu gửi khách.
- **CSGT bắt ngược chiều & không đội mũ bảo hiểm (`HanoiPoliceController` + `ShopAndServiceModalsUI`):** Đi ngược làn (`500k`), **không đội mũ bảo hiểm (`300k`)**, hoặc vi phạm cả hai (`750k`) quanh 3 chốt → còi hú 2 âm procedural + mô tô CSGT đèn xanh-đỏ truy đuổi (`17.5 m/s`). Có thể **chạy trốn về vùng an toàn** (Cao ốc 789 hoặc Nhà trọ Ngõ 147 Phú Đô). Nếu bị chặn: chọn xin ***"Anh làm luật nhanh giúp em để em đi làm, em đang vội gặp khách ạ..."*** để **giảm 50% phạt** (`300k → 150k`, `500k → 250k`, `750k → 375k`), nộp đủ 100%, hoặc tranh luận (+20 phút). Thiếu tiền mặt tự động **ghi nợ (`DebtVnd`)** và trả nợ sau qua Điện thoại `[P]` → tab Ví tiền.
- **Trưa, Chiều & Tối:** Ăn **Phở Bò 789** (45k, hoạt ảnh `EatPho`), mua đồ **Tạp hóa 789**, trả thẻ T18 nhận lại CCCD → xuống Hầm B1 lấy xe → Đón Linh ở Đình Thôn giữa giờ **tắc đường `17:30–19:00`** → Về Phú Đô nấu cơm, tắm rửa, ăn tối, rửa bát, đi ngủ sang ngày mới.

### B. Hệ thống Sinh tồn, Thể lực & Tập Gym, Nhảy, Xe tay ga, Thế giới sống & UI
- **5 thanh sinh tồn:** **Máu (`Health`)**, **Đói (`Hunger`)**, **Khát (`Thirst`)**, **Mệt mỏi (`Fatigue`)** và thanh thứ 5 **Thể lực (`Stamina`, hiển thị `TL 100 • G1..G5`)** gọn trên HUD. Đói/Khát ≤ 5% làm tụt Máu (hết Máu cấp cứu mất 500,000 đ).
- **Cơ chế Nhảy & Thể lực (`NetworkPlayerController`, `GameInputBridge`, `GameHudBuilder`):** Nhấn **`Space`** (khi đi bộ) hoặc chạm nút **`NHẢY`** (trên mobile, cạnh nút `CHẠY`) để nhảy (tiêu hao `12` Thể lực, hỗ trợ `0.10s` coyote time, cảnh báo khi cạn Thể lực); chạy nhanh & dắt xe cũng tiêu hao Thể lực và tự hồi khi đứng/đi bộ/ngồi nghỉ.
- **Tập Gym tại Phú Đô Fitness & Gym (`(-127, 0, -116)`):** 4 bài tập tương tác có **hoạt ảnh tay + đạo cụ 3D góc nhìn thứ nhất (`FirstPersonHandsRig`)**: **Chạy máy (`GymTreadmillRun`)**, **Đẩy tạ đòn (`GymBenchPress` — thanh Olympic & bánh tạ đỏ/đen)**, **Cuốn tạ đơn (`GymDumbbellCurl` — cặp tạ lục giác)**, **Hít xà đơn (`GymPullUp`)**. Tập luyện tích lũy `FitnessExp` tăng **Cấp Thể lực `G1 → G5` (`FitnessLevel`)**, mở rộng `MaxStamina`, tăng tốc chạy & giảm tiêu hao Mệt mỏi.
- **3 Mẫu xe máy Honda & Tay 1P + Mũ bảo hiểm (`NetworkScooter`, `ScooterVisualBuilder`, `FirstPersonHandsRig`):**
  - 3 dòng xe phân biệt rõ kiểu dáng, biển số & thông số vận hành (`BikeModelType`): **Honda Vision (Mạnh)** trắng ngọc (`29-E2 789.01`), **Honda Air Blade (Long)** đen nhám/đỏ thể thao đèn đôi & kính chắn gió (`29-E2 789.02`, tốc độ cao nhất), **Honda Wave (Huy)** đỏ/yếm trắng bánh 17" baga inox & hộp xích (`29-E2 789.03`, siêu tiết kiệm xăng `1.65%/100m`).
  - **Đội/tháo mũ bảo hiểm (`[H]` / nút HUD):** Hoạt ảnh 1P `PutOnHelmet` / `TakeOffHelmet` có đạo cụ mũ nửa đầu + kính chắn gió, viền kính visor mỏng không cản tầm nhìn trên HUD, đồng bộ hiển thị qua gương phòng tắm & Co-op (`IsWearingHelmetNet`).
  - 2 tay + cẳng tay 1P giải IK 2 xương có đồng hồ đeo tay, nắm ghi-đông, vặn ga, bóp phanh.
  - **Đồng hồ LCD số World-Space** ngay trên đầu xe (km/h, ODO, % xăng).
  - **Xăng & Dắt xe (`[F]`):** Hao xăng theo từng dòng xe (`1.65%–2.6%/100m`), hết xăng phải xuống dắt xe (`[F]`) tới cây xăng.
  - **Ngã xe:** Va chạm `>= 24.5 km/h` hoặc trượt cua gắt `>= 52.2 km/h` gây đổ xe nghiêng 74°, hoạt ảnh lăn 1P và trừ máu.
- **Giao thông Hà Nội (`RushHourTrafficController` + `TrafficVehicleMeshBuilder`):** 5 mẫu xe 3D procedural (Sedan, SUV, Xe buýt Transerco, Xe máy NPC, Shipper Grab/ShopeeFood/Xanh SM) có collider va chạm, bánh quay, đèn phanh đỏ — **20 xe giờ thường / 42 xe giờ tắc đường**, chạy cả trục dưới đất lẫn **Vành Đai 3 trên cao**.
- **Mini-map Tây Hà Nội (`HanoiMiniMapUI`):** Bản đồ vector 2D uGUI không dùng thêm Camera, hiển thị đường, mốc (gồm pin xanh lá **`Gym`** tại `(-127, -116)`), Linh, đồng đội Co-op, chốt CSGT, mục tiêu bám viền, 3 mức zoom `+/-`.
- **Ngày/Đêm & Mưa hiếm gặp (`HanoiTimeOfDayLighting` + `HanoiWeatherAndDayNight`):** Chu kỳ bầu trời thực (Bình minh → Trưa → Hoàng hôn → Đêm đầy sao + đèn đường & đèn pha); ~86% nắng/râm, ~14% **mưa rào Hà Nội** (hạt mưa gắn camera ~180 giọt tự ẩn trong nhà + âm thanh mưa procedural).
- **Điện thoại cá nhân (`PhoneOverlayUI`, phím `[P]`):** 4 app — *Tin nhắn* (gồm 2 tab con **`Linh & Co-op`** live qua NGO `CustomMessagingManager` và **`Nhóm Goldmoon`** có khung xin nghỉ sáng theo mẫu công ty), *Danh bạ & Gọi điện* (Linh, Đồng đội Slot 2/3, Sếp Goldmoon), *Ví tiền & Trả nợ*, *Tiện ích / Camera LED*.
- **Model nhân vật Stylized tỷ lệ người thật (`StylizedCharacterBuilder`):** Nhân vật 3D procedural chuẩn tỷ lệ người Việt thực tế (**`1.72m` nam / `1.60m` nữ**, mesh cache `CharMeshV2_*`, cổ/vai/đầu cân đối, lòng bàn chân chạm `Y = 0.000m`) với 9 preset (`ManhSales`, `LinhGirlfriend`, `Receptionist789`, `CafeClient`, `PoliceCsgt`, `PhoVendor`, `Shopkeeper`, `GoldmoonColleague`, **`GymTrainer`**), hỗ trợ tư thế ngồi (`SetSeatedPose`) & thở nhẹ (`SetIdleBreathing`), tối ưu 60 FPS mobile.
- **Menu 3 Role & HUD tinh gọn (`ShopAndServiceModalsUI`, `SimulatorHudOverlay`, `GameHudBuilder`):** Màn hình mở đầu **`SỐNG CHO ĐỜI TA`** với 3 thẻ Role (Mạnh mở, Huy & Long khóa) + ngăn kéo Co-op Online; HUD gọn ít chữ, tự thu gọn bảng Co-op khi vào chơi.

---

## 5. CẤU TRÚC THƯ MỤC & DANH SÁCH SCRIPT QUAN TRỌNG

### Editor & World Builders
- `Assets/Scripts/Editor/HanoiGoldmoonWorldBuilder.cs` — Menu `PRJ3/Build Hanoi Goldmoon Simulator World`: dựng toàn bộ bản đồ Tây Hà Nội, 3 cặp thang máy, nhà Phú Đô 4F, **Phú Đô Fitness & Gym (`(-127, 0, -116)`)** với đủ máy tập & HLV, Hầm B1 & Sảnh T1 & Tầng 18 789, Phở/Tạp hóa 789, Petrolimex, 4 màn LED, prefabs & `SampleScene.unity`.
- `Assets/Scripts/Editor/HanoiLandmarksBuilder.cs` — Dựng Mỹ Đình Stadium, Keangnam Landmark 72, Vành Đai 3 trên cao, Cầu vượt Mai Dịch, biển chỉ đường xanh Hà Nội & phố phường (persist material/mesh/texture vào `Assets/Materials/HanoiLandmarks/`).
- `Assets/Scripts/Editor/TestArenaSceneBuilder.cs` — Menu `PRJ3/Build Test Arena Scene` (scene test tối giản ban đầu).
- `Assets/Buildings/Tower789/Editor/Tower789ShellBuilder.cs` — Menu `Tools/PRJ3/Build Tower 789 Outer Shell`: tạo `Assets/Buildings/Tower789/Prefabs/PF_Tower789_Shell.prefab`, `SM_Tower789_Shell_LOD0/LOD1.asset`, materials & textures.

### Core Gameplay & Simulator (`Assets/Scripts/Simulator/`)
- `SimModels.cs` — Toàn bộ enum (`PlayerRoleType`, `StationType` 25 loại gồm `GymTreadmill`/`GymBenchPress`/`GymDumbbellCurl`/`GymPullUp`, `FirstPersonActionAnimType` gồm `PutOnHelmet`/`TakeOffHelmet` & 4 bài tập Gym, `MeetingOutcomeKind`, `LeadStatus.FollowUpScheduled`, `PoliceViolationType`, `WeatherType`, `ShopItemId`, `DayStage`, `IndustryType`, `ContractDuration`, `LedScreenId`) và model lưu/giao tiếp (`GoldmoonSaveData` có Stamina/Fitness, `SalesLead` đa buổi/đa ngày, `MeetingDialogueTurn`, `PhoneMessageEntry`...).
- `GoldmoonGameState.cs` — State machine trung tâm: lịch 30 ngày, đồng hồ, sinh tồn **5 thanh** (gồm **Thể lực `Stamina` & Cấp Gym `FitnessLevel` 1..5**), `PerformGymWorkout`, trạng thái mũ bảo hiểm (`IsWearingHelmet`), xin nghỉ sáng (`RequestMorningLeave`, `IsOnApprovedLeaveToday`), kinh tế (`CashVnd`, `DebtVnd`), đối thoại gặp khách **5 lượt / đa buổi (`FinalizeChoiceBasedMeetingDetailed`)**, hoa hồng 6%, luật sa thải, lưu/tải tiến độ.
- `SalesPipelineEngine.cs` — Danh mục 4 màn LED, sinh lead 9 ngành (LinkedIn/FB) kèm số buổi yêu cầu `1–3` & `ClientObjectionFocus`, xác suất Cold Call B2B thực tế (~12% đồng ý / 81–94% từ chối), chiết khấu gói 1T–2N, tính hoa hồng 6%.
- `InteractableStation.cs` — Trạm tương tác vật lý toàn bản đồ (25 `StationType` gồm 4 máy tập Phú Đô Gym), ép bán kính bồn rửa `1.85m`, chứa `Floor18TeleportRegistry` & `MultiElevatorRegistry` cho cả 3 cặp thang máy.
- `HanoiPoliceController.cs` — 3 chốt CSGT, kiểm tra đi ngược chiều & không đội mũ bảo hiểm, còi hú procedural, xe tuần tra truy đuổi, vùng an toàn 789/Phú Đô, kích hoạt modal đàm phán.
- `HanoiZoneTracker.cs` — Theo dõi tuyến phố/khu vực Tây Hà Nội thời gian thực (gồm `PhuDoGym` — *Phú Đô Fitness & Gym*), gợi ý rẽ & la bàn mục tiêu.
- `WorldWaypointBeacon.cs` — Cột sáng & kim cương chỉ đường mục tiêu hiện tại.
- `LinhCompanionController.cs` — NPC Linh di chuyển theo 4 neo ngày (bếp, bàn ăn, cửa nhà, Đình Thôn) và ngồi sau xe tay ga.
- `StylizedCharacterBuilder.cs` — Bộ dựng nhân vật 3D stylized tỷ lệ người thật (`1.72m` nam / `1.60m` nữ, `CharMeshV2_*`, 9 preset gồm `GymTrainer`, `StylizedCharacterRig`, `SetSeatedPose`, `SetIdleBreathing`) dùng chung cho Mạnh, Linh, HLV Gym, CSGT và các NPC.
- `BathroomMirrorController.cs` — Gương phản chiếu thật phòng tắm T4 (RenderTexture 256×256 @ ~24 FPS, tự bật khi ở gần `< 5.5m`).
- `LedPhotoCaptureController.cs` — Chế độ Camera chụp ảnh nghiệm thu màn LED + animator chạy nội dung 4 màn LED.
- `RushHourTrafficController.cs` & `TrafficVehicleMeshBuilder.cs` — Giao thông đa làn Tây Hà Nội (20 xe ngày / 42 xe tắc đường, 5 loại xe 3D procedural).
- `HanoiTimeOfDayLighting.cs` & `HanoiWeatherAndDayNight.cs` — Chu kỳ ngày/đêm bầu trời + đèn đêm & thời tiết mưa hiếm gặp.

### Player, Scooter, Input, Networking & Mobile
- `Assets/Scripts/Player/NetworkPlayerController.cs` — Điều khiển FPS đi bộ/chạy/**nhảy (`Space`/`NHẢY`, `TryTriggerJump`, tiêu hao & hồi Thể lực)**, gắn xe (nhãn rõ từng mẫu xe Honda), dắt xe, đội/tháo mũ `[H]` (`TryToggleHelmet`, `IsWearingHelmetNet`), ngồi Café, khóa di chuyển & rung camera mượt khi tập Gym, hoạt ảnh 1P, lăn ngã xe, teleport thang máy, đồng bộ mạng & model 3P/gương chuẩn cao `1.72m` (tầm mắt `1.60m`).
- `Assets/Scripts/Player/FirstPersonHandsRig.cs` — 2 tay + cẳng tay 1P IK 2 xương, đồng hồ đeo tay, 5 ngón tay, đạo cụ ăn xúc xích / đánh răng / ăn phở / mũ bảo hiểm nửa đầu có kính chắn gió & **4 hoạt ảnh tập Gym 1P** (tạ đòn Olympic, cặp tạ đơn lục giác, thanh xà đơn, chạy máy).
- `Assets/Scripts/Scooter/NetworkScooter.cs`, `ScooterRigRefs.cs`, `ScooterVisualBuilder.cs` — 3 mẫu xe Honda (`BikeModelType`: `HondaVision`, `HondaAirBlade`, `HondaWave`), server-authoritative, đồng hồ LCD số (`ScooterDigitalDashboard`), xăng, dắt xe, đèn pha, vật lý ngã xe.
- `Assets/Scripts/Input/GameInputBridge.cs` — Cầu nối New Input System duy nhất (PC + cảm ứng Mobile + `QueueVirtualJump`/`ConsumeJumpPressed` + scripted test override).
- `Assets/Scripts/Networking/CoopSessionManager.cs` & `CoopSpawnPoints.cs` — Quản lý phòng Co-op 3 người (Relay + Local Direct), `ConnectionApproval`, slot 0/1/2.
- `Assets/Scripts/Mobile/MobilePlatformBootstrap.cs` & `SafeAreaFitter.cs` — Khởi tạo 60 FPS mobile & bo vùng an toàn UI.
- `Assets/PlayerAuthentication/`, `Assets/PlayerSave/`, `Assets/LiveOps/` — Assembly hỗ trợ UGS Authentication / Cloud Save / Remote Config.

### UI (`Assets/Scripts/UI/`)
- `GameHudBuilder.cs` — Canvas nền (sortingOrder 10): Touch Look Zone, Joystick ảo, nút **`NHẢY`** & **`CHẠY`** khi đi bộ, nút lái xe/tương tác, bảng Co-op có thể thu gọn.
- `SimulatorHudOverlay.cs` — Thanh trạng thái trên cùng, **5 thanh sinh tồn** (gồm Thể lực `TL • G1..G5`), thẻ mục tiêu + đồng hồ + tên đường, hộp thoại gặp khách **5 lượt đa buổi** (hỗ trợ banner `HẸN GẶP LẠI` sang ngày mới), màn hình tổng kết tháng.
- `GoldmoonLaptopUI.cs` — Giao diện Laptop Goldmoon OS Tầng 18 (4 tab Sales pipeline + trạng thái `FollowUpScheduled` đa ngày).
- `ShopAndServiceModalsUI.cs` — 5 modal (sortingOrder 32): Màn hình mở đầu 3 Role **`SỐNG CHO ĐỜI TA`** (+ ngăn kéo Co-op), Cây xăng Petrolimex, Tạp hóa 789, Quán Phở Bò 789, Đối thoại CSGT.
- `PhoneOverlayUI.cs` — Điện thoại cá nhân `[P]` (sortingOrder 35): Tin nhắn (Linh + Co-op NGO + Nhóm Goldmoon), Danh bạ/Gọi điện, Ví tiền/Trả nợ, Tiện ích/Camera LED.
- `HanoiMiniMapUI.cs` — Mini-map vector 2D Tây Hà Nội không tốn thêm Camera (gồm pin **`Gym`** tại Phú Đô).

### Assets & Prefabs chính
- `Assets/Scenes/SampleScene.unity` · `Assets/Prefabs/NetworkPlayer.prefab` · `Assets/Prefabs/MinimalistScooter.prefab` · `Assets/Prefabs/DefaultNetworkPrefabs.asset`
- `Assets/Buildings/Tower789/Prefabs/PF_Tower789_Shell.prefab`
- `Assets/Materials/HanoiWorld/`, `Assets/Materials/HanoiLandmarks/`, `Assets/Materials/Scooter/`, `Assets/Materials/Arena/`, `Assets/Materials/Characters/`
- `NETWORKING.md` (Kiến trúc & bằng chứng kiểm thử mạng)

---

## 6. QUY TẮC KỸ THUẬT BẮT BUỘC CHO AGENT MỚI

1. **New Input System ONLY:** Cấm tuyệt đối `UnityEngine.Input` và `StandaloneInputModule`. Mọi input mới phải đi qua `UnityEngine.InputSystem` / `GameInputBridge` / `InputSystemUIInputModule`.
2. **URP Lit & Persisted Assets:** Chỉ dùng shader `Universal Render Pipeline/Lit` (tránh shader Standard gây lỗi hồng). Mọi material/mesh/texture tạo trong Edit Mode (bởi World/Landmark/Tower/Character builders) **phải persist thành file `.mat` / `.asset` / `.png` trên ổ đĩa** trước khi lưu scene.
3. **UI Font & Safe Area:** Dùng `Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")` và bọc mọi Canvas trong `SafeAreaFitter`. Không dùng `TMP_Text`. Giữ UI tối giản, ít chữ, rõ ràng trên cả PC 16:9 và màn hình mobile có tai thỏ.
4. **Bảo toàn Co-op & 3 cụm thang máy:** Không làm hỏng NGO `2.14.0` (`CoopSessionManager`, `DefaultNetworkPrefabs.asset`, `NetworkObject.OnValidate()` cho xe đặt sẵn trên scene tránh trùng `GlobalObjectIdHash`) và giữ nguyên hoạt động của 3 cặp thang máy (`Home4↔1`, `789 B1↔T1`, `789 T1↔T18`) trong `MultiElevatorRegistry` / `Floor18TeleportRegistry`.
5. **Unity CLI & Kiểm thử bắt buộc:** Khi Unity Editor đang mở, dùng Unity CLI (`unity command ...`, ví dụ `editor.playmode`, `script eval`) để rebuild scene (`HanoiGoldmoonWorldBuilder.BuildAndSaveWorld()`), chạy Play Mode test và kiểm tra trạng thái. Sau mọi thay đổi code/scene, **luôn kiểm tra biên dịch sạch, test Play Mode và xác nhận 0 lỗi Console (`consoleErrors: 0`)**.
6. **Tối ưu Mobile 60 FPS:** Không thêm Camera render liên tục (trừ gương `BathroomMirrorController` đã throttle 24 FPS và tự tắt khi xa > 5.5m); không gắn collider thừa lên tay 1P hay chi tiết trang trí; dùng lại shared URP Lit materials.

---

## 7. HƯỚNG PHÁT TRIỂN TIẾP THEO (NEXT STEPS)

1. **Mở khóa & xây kịch bản Role 2 — Cuộc đời của Huy (`Coder`):** Thiết kế vòng lặp ngày, công việc lập trình/sprint/bug/deploy, địa điểm làm việc, kinh tế & hoạt ảnh riêng theo kịch bản người dùng cung cấp.
2. **Mở khóa & xây kịch bản Role 3 — Cuộc đời của Long (`Kế toán`):** Thiết kế vòng lặp sổ sách, chứng từ/thuế, cân đối dòng tiền & tương tác nghề nghiệp riêng theo kịch bản người dùng cung cấp.
3. **Nâng cấp Co-op phối hợp sâu qua Điện thoại `[P]`:** Mở rộng nhắn tin/gọi điện/voice chat và nhiệm vụ liên kết giữa 3 vai (Sales Mạnh chốt HĐ ↔ Kế toán Long quyết toán hoa hồng ↔ Coder Huy hỗ trợ kỹ thuật/nội dung số) cùng đồng bộ tiến trình chung.
4. **Kiểm thử & tối ưu Build Mobile thực tế:** Build & test file **APK/AAB (Android)** và **IPA (iOS)** trên thiết bị thật, test đầy đủ 3 người kết nối qua **Unity Relay** ngoài thực tế, kiểm tra nhiệt độ/FPS và nén texture ASTC.

---

Hãy xác nhận bạn đã nắm rõ toàn bộ dự án **"Sống Cho Đời Ta"** và sẵn sàng nhận yêu cầu tiếp theo từ tôi!
```

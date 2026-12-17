**GAME DESIGN DOCUMENT (GDD)**
**Tên dự án (Dự kiến): HIJACK HIGHWAY**
**Thể loại:** Arcade / Endless Runner / Physics-casual
**Nền tảng:** Mobile (Màn hình dọc - Portrait)
**Phong cách đồ họa:** Low-poly / Voxel Khối vuông (AI-assisted & Asset Pack)
**Core Inspiration:** *Rodeo Stampede* kết hợp *Clustertruck*
**1. TỔNG QUAN CORE LOOP (VÒNG LẶP GAMEPLAY)**
Vòng lặp cốt lõi của trò chơi cực kỳ đơn giản nhưng gây nghiện:
1. **Chạy & Đu:** Nhân vật chính (Tên trộm) đứng trên nóc một chiếc xe đang lao đi điên cuồng trên xa lộ dọc.
2. **Nhảy & Cướp:** Xe hiện tại đi được một đoạn sẽ bị giảm tốc độ/hỏng (cơ chế ép người chơi phải đổi xe giống như thú nổi điên trong Rodeo). Người chơi nhắm và nhảy parabol sang nóc một chiếc xe khác gần đó.
3. **Thu thập & Kéo dài:** Sống sót càng lâu càng tốt, nhặt tiền trên nóc xe/dưới đường để mở khóa các mẫu xe dị trong shop.
**2. CƠ CHẾ ĐIỀU KHIỂN & GAMEPLAY CHI TIẾT**
**A. Trạng thái 1: Đang ở trên nóc xe (Riding State)**

- **Thao tác:** Nhấn giữ và vuốt ngón tay (Hold & Drag) sang trái/phải để điều khiển chiếc xe lạng lách né các phương tiện ngược chiều hoặc chướng ngại vật trên đường.
- **Cơ chế giới hạn (The Rage Mechanic):** Mỗi chiếc xe có một thanh "Độ bền/Xăng". Lái càng lâu, xe càng chậm lại hoặc bốc khói. Bắt buộc người chơi phải liên tục tìm mục tiêu mới để nhảy sang.

**B. Trạng thái 2: Bật nhảy không trung (Jumping State)**

- **Thao tác:** **Thả tay ra khỏi màn hình** $\rightarrow$ Thời gian chạy chậm lại trong 1 giây (Slow-motion giả lập giống Rodeo Stampede để người chơi dễ ngắm) $\rightarrow$ Một vùng hình nón (Cone Indicator) xuất hiện phía trước hướng di chuyển để quét các xe mục tiêu.
- **Hành động:** Nhân vật bung người nhảy lộn nhào theo đường Parabol hướng về phía trước.
  - **Nếu trúng xe mới:** Tiếp đất trên nóc xe mới, tài xế cũ bị húc văng ra đường (Spawning ra NPC văng đi dạng Ragdoll vật lý). Người chơi chiếm quyền điều khiển xe mới.
  - **Nếu trượt:** Rơi xuống mặt đường $\rightarrow$ Xe phía sau đâm trúng hoặc hết máu $\rightarrow$ **Game Over**.

**3. THIẾT KẾ HỆ THỐNG PHƯƠNG TIỆN (VEHICLE SYSTEM)**
Để tạo điểm nhấn, mỗi loại xe (do Meshy AI sinh ra) sẽ có các chỉ số và kỹ năng độc bản (Khoe tư duy Lập trình hướng đối tượng - OOP):**Loại xeThuộc tính điều khiểnKỹ năng đặc biệt (Khi kích hoạt bằng Double Tap)Xe Sedan/Taxi**Tốc độ trung bình, góc cua mượt.Không có (Xe cơ bản).**Xe Cảnh Sát**Tốc độ rất nhanh, xe khác tự dạt ra.Hú còi báo động $\rightarrow$ Tăng tốc (Boost) trong 3 giây.**Xe Lu / Xe Ủi**Rất chậm, góc cua nặng nề.Húc bay mọi chướng ngại vật nhỏ trên đường mà không mất máu.**Xe Bán Kem (Dị)**Tốc độ trung bình.Xịt kem ra phía sau làm các xe khác bị trơn trượt, giảm tốc độ.
**4. KIẾN TRÚC KỸ THUẬT & TỐI ƯU HÓA (TECHNICAL STACK)**
*Đây là phần quan trọng nhất để bạn "copy-paste" một phần vào CV.*
**A. Quản lý tài nguyên (Asset & Optimization Budget)**

- **Môi trường:** Áp dụng **Object Pooling** cho các đoạn đường (Road Chunks) và chướng ngại vật. Đoạn đường chạy qua phía sau camera sẽ được Reset và Spawner đưa lên phía trước $\rightarrow$ Ram tiêu thụ không đổi cho dù chạy vô tận.
- **Mesh & Polycount:**
  - Tổng Poly count hiển thị trong camera: **< 60,000 tris** (Cực nhẹ).
  - Xe cộ (Meshy AI + Blender Decimate): **~1,000 – 1,500 tris/xe**. Bánh xe được cắt riêng để xoay bằng code.
  - Nhân vật (Standard Low-poly): **~2,000 tris** (Rigged Humanoid).
- **Draw Calls:** Gộp toàn bộ Texture của xe cộ và môi trường vào **1 tấm Texture Atlas duy nhất**. Bật **Static Batching** cho các đạo cụ ven đường $\rightarrow$ Khống chế Draw Calls **< 70**.
- **Ánh sáng:** Tắt Realtime Shadow cho môi trường. Ánh sáng của các tòa nhà, cây cối ven đường được **Bake cứng vào Lightmap**. Chỉ để bóng đổ giả (Blob Shadow) dưới chân xe và nhân vật.

**B. Các Design Pattern dự kiến áp dụng trong Code (C# / Unity)**
1. **State Pattern:** Quản lý các trạng thái của Player (`RidingState`, `JumpingState`, `FallingState`, `DeadState`).
2. **Observer Pattern (Event System):** Xử lý khi xe bị đâm, ăn tiền, hoặc Game Over để cập nhật lên UI mà không bị phụ thuộc code (Low Coupling).
3. **Strategy Pattern / Inheritance:** Class `BaseVehicle` chứa logic di chuyển cơ bản. Các class con như `PoliceCar`, `IceCreamTruck` kế thừa và Override lại hàm `ActivateSkill()` để thực hiện kỹ năng riêng.
**5. KẾ HOẠCH TRIỂN KHAI (MILESTONES)**

- **Tuần 1 (Prototype Core Loop):** Dựng hình hộp (Cube) cơ bản. Code phần di chuyển của xe dọc trục $Z$. Code cơ chế bấm nhả để nhân vật nhảy Parabol (dùng `transform.DOJump` của DOTween) từ khối hộp này sang khối hộp khác.
- **Tuần 2 (Asset Pipeline):** Dùng Meshy AI tạo 3-4 mẫu xe dị. Đưa vào Blender giảm poly, tách bánh xe. Import vào Unity thay thế các khối hộp. Thiết kế hệ thống Spawner sinh xe ngẫu nhiên chạy trên các làn đường.
- **Tuần 3 (Polish & Game Feel):** Thêm hiệu ứng lắc lư cho xe bằng code, thêm hiệu ứng hạt (Particle Effect) khói xe, kính vỡ khi cướp xe. Thêm hệ thống tính điểm (Score) dựa trên quãng đường chạy được.
- **Tuần 4 (UI & Export):** Hoàn thiện Menu chính, màn hình Game Over, tích hợp bảng Shop mở khóa xe bằng tiền nhặt được. Build file `.apk` chạy thử nghiệm trên điện thoại tầm trung để đo FPS.
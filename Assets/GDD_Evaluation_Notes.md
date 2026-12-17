# GHI CHÚ ĐÁNH GIÁ GDD & HƯỚNG TRIỂN KHAI DỰ ÁN "HIJACK HIGHWAY"

> **Ngày tạo:** 23/07/2026  
> **Dự án:** HIJACK HIGHWAY  
> **Tài liệu tham chiếu:** [GDD.md](file:///c:/Users/Giang/UnityLearn/HIJACK%20HIGHWAY/Assets/GDD.md)  
> **Nền tảng Target:** Unity (Mobile - Portrait / Vertical Endless Runner)

---

## 1. ĐÁNH GIÁ CHUNG GDD (EVALUATION SUMMARY)

### 🌟 Ưu điểm (Strengths)
1. **Core Loop Hấp Dẫn & Rõ Ràng**: Kết hợp độc đáo giữa *Rodeo Stampede* (Cơ chế đổi vật cưỡi/nhiên liệu/Rage) và *Clustertruck* (Bối cảnh xa lộ/xe cộ hỗn loạn). Tính giải trí cao, rất thích hợp cho dòng game Arcade Casual trên Mobile màn hình dọc.
2. **Tư Duy Kỹ Thuật Tốt (Portfolio-ready)**:
   - Áp dụng các Design Pattern cơ bản nhưng chuẩn mực trong C#/Unity: **State Pattern** (Player FSM), **Observer Pattern** (C# Events / Action), **Strategy / OOP Inheritance** (`BaseVehicle` và các loại xe đặc thù).
   - Tối ưu hóa chủ động ngay từ khâu thiết kế: **Object Pooling** (Road Chunks & Traffic), **Texture Atlas**, **Draw Call Optimization** (< 70), **Lightmap Baking**.
3. **Phân Phối Milestones Hợp Lý**: Lộ trình 4 tuần phân chia rõ ràng từ Core Loop -> Asset Pipeline -> Game Feel -> UI & Build.

---

## 2. NHỮNG THÁCH THỨC KỸ THUẬT & GIẢI PHÁP (TECHNICAL CHALLENGES & SOLUTIONS)

### ⚠️ 1. Cơ chế Nhảy Parabol sang Xe Đang Di Chuyển (Moving Target Parabolic Jump)
* **Vấn đề**: GDD ghi dùng `transform.DOJump` (DOTween). Tuy nhiên, khi nhắm tới một chiếc xe target đang di chuyển trên xa lộ, nếu chỉ DOJump tới vị trí tĩnh tại thời điểm thả tay, khi Player tiếp đất thì xe target đã chạy đi vị trí khác $\rightarrow$ Trượt / Rơi xuống đường.
* **Giải pháp Kỹ thuật**:
  - **Phương án A (Khuyên dùng)**: Tính toán điểm hạ cánh dự đoán (Predicted Target Position).  
    $$\text{TargetPos} = \text{VehiclePos} + (\text{VehicleVelocity} \times \text{JumpDuration})$$  
    Tween Player hướng tới `TargetPos` hoặc gắn Player làm con (`SetParent`) của mốc tham chiếu relative ngay khi bắt đầu tiếp đất.
  - **Phương án B**: Sử dụng **Bezier Curve / Custom Parabolic Arc Lerp** tính theo `Time.deltaTime` cập nhật vị trí Target liên tục trong quá trình nhảy.

### ⚠️ 2. Xử lý Slow-Motion & Physics Sync
* **Vấn đề**: Khi thả tay (Jumping State), game vào Slow-motion ($Time.timeScale = 0.2f$). Nếu điều chỉnh `Time.timeScale` mà không chỉnh `Time.fixedDeltaTime`, các tính toán vật lý / Raycast / Cone sweep có thể bị giật lag (jitter).
* **Giải pháp Kỹ thuật**:
  - Tạo `TimeManager` quản lý Slow-mo đồng bộ:
    ```csharp
    public void SetSlowMotion(bool isSlow) {
        Time.timeScale = isSlow ? 0.2f : 1.0f;
        Time.fixedDeltaTime = 0.02f * Time.timeScale;
    }
    ```
  - Các Particle/UI cần chạy mượt khi slow-mo nên set `Unscaled Time`.

### ⚠️ 3. Thuật Toán Sinh Traffic (Traffic Spawner & Cone Indicator Sweep)
* **Vấn đề**: Cần đảm bảo luôn có xe ở phía trước trong nón quét (Cone Sweep) để người chơi có mục tiêu nhảy, tránh tình trạng "Soft-lock" (bị nhảy ra khoảng trống rỗng vì không có xe nào sinh ra).
* **Giải pháp Kỹ thuật**:
  - Quản lý Traffic theo làn đường (Lanes: $-2, -1, 0, 1, 2$).
  - Thuật toán Spawner luôn đảm bảo ít nhất 1-2 xe xuất hiện trong bán kính 10m - 20m phía trước xe hiện tại của Player.
  - **Cone Sweep Algorithm**: Sử dụng `Physics.OverlapSphere` hoặc `Physics.BoxCastAll` kết hợp kiểm tra góc giữa `Transform.forward` và hướng tới xe mục tiêu (`Vector3.Angle <= ConeAngle`).

### ⚠️ 4. Chuyển Đổi Camera Mượt Mà (Dynamic Camera Tracking)
* **Vấn đề**: Khi nhảy đổi xe liên tục, Camera dễ bị xóc/giật nếu gán cứng `Follow = Player`.
* **Giải pháp Kỹ thuật**:
  - Sử dụng **Cinemachine Virtual Camera** (Transposer + Framing Transposer).
  - Hoặc viết `CameraController` dùng `Vector3.SmoothDamp` với Damping theo chiều dọc ($Z$) mượt mà.

---

## 3. KIẾN TRÚC MÃ NGUỒN ĐỀ XUẤT (RECOMMENDED PROJECT ARCHITECTURE)

```text
Assets/Scripts/
├── Core/
│   ├── GameConstants.cs
│   ├── GameManager.cs
│   ├── TimeManager.cs
│   └── SoundManager.cs
├── Player/
│   ├── PlayerController.cs
│   ├── PlayerFSM/
│   │   ├── PlayerBaseState.cs
│   │   ├── RidingState.cs
│   │   ├── SlowMoJumpingState.cs
│   │   ├── FallingState.cs
│   │   └── DeadState.cs
│   └── PlayerVisual.cs
├── Vehicles/
│   ├── BaseVehicle.cs
│   ├── VehicleDataSO.cs
│   ├── PoliceCar.cs
│   ├── IceCreamTruck.cs
│   ├── Steamroller.cs
│   └── VehicleRageController.cs
├── Environment/
│   ├── RoadChunk.cs
│   ├── RoadSpawner.cs
│   ├── TrafficSpawner.cs
│   └── ObjectPooler.cs
├── UI/
│   ├── UIManager.cs
│   ├── HUDController.cs
│   └── ShopUI.cs
└── Utilities/
    └── ConeIndicatorVisual.cs
```

---

## 4. CHI TIẾT KẾ HOẠCH TRIỂN KHAI (STEP-BY-STEP IMPLEMENTATION ROADMAP)

### Phase 1: Prototype Core Loop (Khung Cơ Bản)
- [ ] Dựng Scene Test với Plane / Cubes.
- [ ] Cài đặt Unity New Input System: Bind `Pointer / Drag` cho steering, `PointerUp` cho Jump.
- [ ] Code `BaseVehicle` đơn giản: Tự động chạy thẳng theo trục $Z$, có thể lạng lách trái/phải ($X$).
- [ ] Code Player FSM với 2 state cơ bản: `RidingState` & `JumpingState`.
- [ ] Implement Parabolic Jump từ Cube A sang Cube B bằng DOTween / Bezier Curve.

### Phase 2: Traffic Spawner, Pooling & Rage Mechanic
- [ ] Implement `ObjectPooler` cho Road Chunks & Vehicles.
- [ ] Code `RoadSpawner`: Tái sử dụng các đoạn đường chạy đè lên nhau vô tận.
- [ ] Code `TrafficSpawner`: Sinh xe chạy cùng chiều / ngược chiều theo làn.
- [ ] Cấu hình thanh Durability/Fuel (The Rage Mechanic) trên `BaseVehicle` để ép nhảy xe.
- [ ] Code Cone Sweep Detection & LineRenderer Visual cho Cone Indicator.

### Phase 3: OOP Vehicles & Visual Polish
- [ ] Dùng `ScriptableObject` cấu hình thông số từng loại xe (Speed, Durability, Steering, Skill).
- [ ] Code các xe đặc thù kế thừa `BaseVehicle`: `PoliceCar` (Boost), `IceCreamTruck` (Freeze/Slippery trail), `Steamroller` (Plow).
- [ ] Integrate Cinemachine Camera Follow & Screen Shake.
- [ ] Thêm hiệu ứng Slow-motion & Ragdoll NPC khi cướp xe.

### Phase 4: UI, Shop & Optimization
- [ ] Viết UI Manager theo Observer Pattern (Events).
- [ ] Tích hợp Score System (Quãng đường + Coin).
- [ ] Tạo Shop mở khóa xe bằng `ScriptableObject` & `PlayerPrefs`.
- [ ] Gom Texture Atlas, kiểm tra Draw Calls (< 70) & Lightmap Baking.
- [ ] Build & Test Android `.apk`.

---

## 5. NHẬN XÉT VÀ GHI CHÚ BỔ SUNG
* **Game Feel Recommendations**:
  - Thêm **Screen Shake** khi cướp xe thành công hoặc khi đâm chướng ngại vật.
  - Thêm âm thanh hiệu ứng: Tiếng hú còi cảnh sát, tiếng động cơ, tiếng còi xe nhộn nhạo để tăng không khí casual.
  - Có thể cân nhắc thêm cơ chế **Combo Jump** (nhảy liên tiếp nhiều xe không chạm đất quá lâu) để thưởng thêm Score/Coin.

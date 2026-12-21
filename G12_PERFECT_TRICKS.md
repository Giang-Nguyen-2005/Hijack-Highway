# G12 — Perfect Tricks

**Trạng thái** — Ý tưởng cho bản sau, chưa triển khai. Các mốc dưới đây là đề xuất để thử.

## Nhịp chơi

Thưởng cho chuỗi chiếm xe Perfect liên tiếp bằng động tác biểu diễn. Cú đáp Perfect xác nhận mốc, cú nhảy thường tiếp theo mới dùng động tác trên không. Ví dụ, đạt ×3 khi đáp xe A thì nhân vật lộn trước lúc rời xe A. Đứt chuỗi thì xóa động tác đang chờ. Tách bộ đếm này khỏi Perfect Swing của Green Hook.

| Chuỗi | Động tác đề xuất | Thời điểm |
|---|---|---|
| ×1 | Khuỵu gối, chống một tay | Ngay khi đáp Perfect |
| ×2 | Xoay 180° rồi trở về hướng di chuyển | Cú nhảy kế tiếp |
| ×3 | Front Flip | Cú nhảy kế tiếp |
| ×4 | Aerial Twist | Cú nhảy kế tiếp |
| ×5 | Backflip, kết thúc bằng Superhero Landing nếu bắt được xe | Cú nhảy kế tiếp và lúc đáp |
| ×6 trở lên | Luân phiên các trick phù hợp, tránh lặp hai lần liền | Cú nhảy kế tiếp |

## Cách thử bản đầu

- Bắt đầu với ×3. Rà clip RushFlip hiện có và cách PlayerVisualAnimator chuyển trạng thái trước khi làm clip mới.
- Xác nhận chuỗi từ kết quả chiếm xe thành công. Loại trừ hồi sinh, chiếm xe tự động và các pha có animation riêng như Bounce Rush, Green Hook, Wingsuit.
- Chỉ phát khi đủ thời gian. Nếu nhảy ngắn, bỏ qua trick. Nếu người chơi chọn xe sớm, chuyển ngay sang động tác lao xuống. Không ép tăng tốc clip đến mức khó đọc.
- Chỉ tác động lên phần hình ảnh. Giữ nguyên input, quỹ đạo, hitbox, thời điểm bắt xe và tính điểm. Không thêm cut-in cho từng mốc.
- Khi triển khai, kiểm tra nhảy ngắn, bắt xe giữa cú lộn, hụt xe, đứt chuỗi, hồi sinh, chơi lại và đổi skin. Nhân vật phải trở về đúng tư thế, không mang trick sang lượt mới.

## Mở rộng sau

Rà animation có sẵn trước khi đặt Meshy hoặc dựng Blender. Các clip cần đối chiếu gồm FrontFlip, BackFlip, AerialTwist, SuperheroLanding, MoneyToss và SurfBalance.

Có thể tạo nét riêng cho từng nhân vật bằng Money Flex (tung và bắt túi tiền), Air Surf (giữ thăng bằng trên nóc xe), Victory Pose (giơ hai ngón tay) hoặc Cocky Lookback (ngoái nhìn cảnh sát). Chỉ phát khi đang đứng vững và cho phép ngắt ngay khi có thao tác mới.
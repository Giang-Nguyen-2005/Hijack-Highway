# ART10 — Rà giao diện dọc trong Unity

Unity 6000.3.10f1, SampleScene, Play Mode trên Windows. Chạy bản sao tắt audio với hồ sơ riêng, không ghi dữ liệu chơi của người dùng. Không đưa script đo hoặc ảnh QA vào Assets.

## Kết quả

| Khung hình | Phần đã xem | Kết quả sau sửa |
| --- | --- | --- |
| 540 × 1200 (9:20) | Sảnh, các trang con, nhận thưởng | Không còn dải đen trên cảnh thử skin. Dấu nhận thưởng và dòng cộng xu nằm trên lịch. |
| 540 × 960 (9:16) | Giao diện chuẩn và 8 skin | Nút, khung nhân vật và mô tả hiển thị trong vùng bố cục. |
| 720 × 960 (3:4) | Tablet, sảnh và 8 skin | Tên bản đồ không còn đè lên mũ Street Thief ở tư thế đã chụp. |
| 540 × 1260 (9:21) | Giả lập vùng an toàn trên 82 px, dưới 46 px trong bản sao | HUD, menu và các nút cuối ván nằm trong vùng thao tác ở ảnh đã xem. |

Đã chạy 4 lượt Play Mode. Lượt cuối có 76 ảnh chụp, gồm 16 trạng thái chung ở 4 tỷ lệ. Duyệt sảnh, Skins, Maps, Garage, xe khóa, Car, Stunts, quay lại Car, Daily, Medals, Stars, Settings, HUD, Pause, xác nhận thoát và Game Over. Ảnh các skin lấy tại một thời điểm của hoạt ảnh. Màn kết quả dùng điểm và xu giả lập qua luồng kết thúc ván. Đã kích hoạt nhận thưởng ngày và chụp lúc hiệu ứng chạy lẫn sau khi kết thúc.

## Thay đổi

- Sảnh và Maps điều chỉnh tên bản đồ theo tỷ lệ, chừa khoảng cho nhân vật và dấu ghim.
- Skin Shop, Garage, Car, Stunts và Rewards chia chiều cao dư theo nhóm nút, thẻ và ảnh. Không scale méo hình hoặc thay đổi vị trí gốc mà animation sử dụng.
- Settings cập nhật trạng thái khi mở và thu gọn tờ giấy khi không có Replay Tutorial.
- Rewards căn lại điểm xuất phát của xu, đưa con dấu và số xu lên trên các hạt hiệu ứng. Khi nhận quà đăng nhập, tiêu đề tạm nhường chỗ cho dấu và biên nhận, rồi trở lại.

## Giới hạn

Không thấy lỗi biên dịch hoặc cờ tràn/cắt chữ của TextMeshPro ở các nhãn hiện trên khung hình lấy mẫu cuối. Unity Editor có ArgumentOutOfRangeException trong UnityEditor.Search.SearchDatabase ở bản sao. Quá trình Play Mode vẫn hoàn tất. Không dùng kết quả này để kết luận về hiệu năng máy thật, mọi tư thế animation, SDK quảng cáo hay phản hồi chạm vật lý. Chưa xác minh màn tải trước lúc vào sảnh.

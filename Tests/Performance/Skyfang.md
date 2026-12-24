# Kỹ năng cá mập của Skyfang · Đo hiệu năng

24/12/2026 · Unity 6000.3.10f1 · WebGL mức Mobile, 720×1280 · Chrome chạy ẩn · Core i5-12450HX, RTX 3050 Laptop. **Chưa đo trên điện thoại.** Giả lập CPU yếu chỉ để so sánh các đoạn với nhau, không thay được máy thật.

## Kết luận

| Mục | Kết quả | Đánh giá |
|---|---|---|
| Kỹ năng so với lúc chạy thường | CPU 5,9 ms mỗi khung so với 4,7 ms (thêm khoảng 1,2 ms) | ổn trên laptop |
| Khi giả lập CPU chậm 4 lần | chạy thường khoảng 38 FPS, kỹ năng khoảng 30 FPS | cần đo máy thật |
| Lần đầu dùng kỹ năng trong một phiên | trước khi sửa khựng 80 đến 144 ms, bản cuối không còn khung nào quá 45 ms trong lúc chơi | đã sửa |
| Phủ màu trong suốt | thường dưới 0,7 màn hình, đỉnh 1,7 trong chốc lát | ổn |
| Rác bộ nhớ | khoảng 0 đến 0,7 KB mỗi khung | ổn |
| Dung lượng tải bản web (nén gzip) | khoảng 56 MB (đầu ngày là 74 MB), bản 13/12 là 32 MB | đã giảm |

## Từng đoạn

CPU là thời gian luồng chính bận cho mỗi khung hình. Cột "hiệu ứng" là phần của SkyfangFlightFX. Cột 1x gộp 4 lượt (8 lần dùng kỹ năng), cột 4x gộp 3 lượt (6 lần).

| Đoạn | CPU 1x ms | P95 | hiệu ứng ms | CPU 4x ms | FPS 4x | Lệnh vẽ | Đỉnh lưới tối đa |
|---|---:|---:|---:|---:|---:|---:|---:|
| Sảnh | 5,3 | 8,6 | – | 23,8 | 32 | 95 | – |
| Chạy thường | 4,7 | 7,8 | – | 19,6 | 38 | 102 | – |
| Wingsuit thường (Graffiti Kid) | 4,8 | 8,1 | – | 20,3 | 37 | – | – |
| Bật lên | 5,7 | 9,6 | 0,46 | 26,2 | 30 | 136 | 3.366 |
| Bay lượn | 5,4 | 8,3 | 0,29 | 24,4 | 32 | 107 | 2.076 |
| Lao xuống | 5,5 | 8,1 | 0,20 | 24,6 | 32 | 112 | 1.416 |
| Đáp mạnh | 6,1 | 9,4 | 0,66 | 31,7 | 25 | 122 | 3.381 |
| Bật lại | 5,9 | 8,6 | 0,50 | 27,4 | 29 | 120 | 3.366 |
| Cá nhảy lên | 6,0 | 8,4 | 0,60 | 24,3 | 32 | 131 | 4.055 |
| Cưỡi cá | 6,3 | 9,2 | 0,56 | 27,4 | 29 | 122 | 4.269 |
| Quăng | 6,8 | 10,0 | 0,68 | 29,2 | 27 | 139 | 4.417 |

- Bốn lượt chênh nhau: kỹ năng nặng hơn lúc chạy thường từ 0,6 đến 2,0 ms. Wingsuit thường nằm trong mức dao động đó, coi như ngang lúc chạy thường.
- Lượt ghi theo từng hàm: lúc cưỡi cá tăng 1,16 ms, trong đó khoảng 0,7 ms là hiệu ứng nước và cá, khoảng 0,3 ms là âm thanh. Phần vẽ gần như không đổi.
- FPS 1x nằm trong khoảng 50 đến 60 ở mọi đoạn, kể cả khi CPU chỉ bận 5 ms. Đây là nhịp hẹn giờ của WebGL khi đặt mục tiêu 60, giống các lần đo trước, nên hãy so bằng cột CPU.
- Chậm 6 lần (một lượt): chạy thường 21 FPS, kỹ năng 17 FPS. Với máy yếu như vậy cả game đều chậm, không riêng kỹ năng.
- Cửa hàng skin với màn xuất hiện của Skyfang nặng ngang sảnh (5,0 so với 5,5 ms trong cùng lượt đo).

## Cú khựng lần đầu

Ở cả 4 lượt, khung hình đầu tiên của kỹ năng mất 80 đến 123 ms, các lần dùng sau không bị. Hồ sơ hàm cho thấy 85 trên 99 ms là chờ trình duyệt dịch chương trình shader (getProgramParameter). Hai lượt có mở cửa hàng skin trước, nơi dùng cùng shader SkyfangInk, thì không khựng ở chỗ này. Các lượt không dùng kỹ năng và lượt wingsuit thường cũng không. Vì vậy nguyên nhân gần như chắc chắn là SkyfangInk được dịch đúng lúc bắt đầu bay.

**Đã sửa.** SkyfangFlightFX vẽ một tam giác rỗng bằng cả ba vật liệu nước ngay khi sảnh tải xong (hàm Prime), giống cách đã làm với URP Lit trong [FramePacing](FramePacing.md). Bản cũ và bản mới chạy xen kẽ trong cùng điều kiện:

| Khung chậm nhất lúc bắt đầu bay | Lượt 1 | Lượt 2 |
|---|---:|---:|
| Trước | 144 ms | 86 ms |
| Sau | 50 ms | 61 ms |

Sáu lượt khác của bản mới (CPU 1x): hai lượt có một khung 46 và 47 ms, bốn lượt không có khung nào quá 45 ms. SkyfangInk không còn được dịch trong lúc chơi. Phần còn lại là một shader khác không phải của nước (chỉ dùng màu đỉnh, mất 15 đến 17 ms), được dịch ở đúng lúc bật lên. Phần này xử lý ở mục "Ảnh và shader của cả game".

## Dung lượng

Dữ liệu trong bản build tăng từ 29 lên 75 MB kể từ 13/12. Các mục lớn dễ xử lý (cỡ trước khi nén):

- KitsuneShop.fbx 10,2 MB và KitsuneGameplay.fbx 7,8 MB: **đã bật nén animation** (Optimal, sai số 0,05). File dữ liệu của bản build từ 75,2 xuống 67,3 MB, nén gzip từ 60,9 xuống 54,1 MB. Bộ nhớ của các clip từ 49,3 xuống 9,0 MB. So từng khớp ở 20 mẫu mỗi giây: lệch trung bình 0,2 mm trong shop và 0,9 mm lúc chạy, lớn nhất 5,7 mm và 20,7 mm (một đốt ngón tay lúc đáp xe).
- GoldPaperRing, SkyPaperRing, CutinsV3, StreetPrint và VFX/HighwayV1: **đã nén**, xem mục dưới.

Skyfang chiếm khoảng 2,8 MB, tính cả ảnh, mô hình và animation.

## Ảnh và shader của cả game

| Mục | Trước | Sau |
|---|---:|---:|
| Ảnh trong bản build (cỡ khi nạp vào bộ nhớ) | 163,9 MB | 83,7 MB |
| Animation | 9,0 MB | 6,8 MB |
| File dữ liệu, nén gzip | 54,1 MB | 42,8 MB |
| Khung quá 45 ms trong lúc chơi | 1 trên 2 lượt (57 ms) | 0 trên 3 lượt |

- WebGL chỉ nén được ảnh có cạnh chia hết cho 4. 35 lớp cut-in (1024×342) và 2 tờ StreetPrint (1254×1254) được thêm viền 1 đến 2 điểm ảnh, điểm ảnh gốc giữ nguyên. CutInPresenter dùng chiều cao 344 cho khớp.
- 2 ảnh PaperRing chuyển sang 1024×2048 lúc nhập để nén được cùng mipmap. 8 ảnh HighwayV1 trước đây tắt nén. Cả nhóm dùng mức nén chất lượng cao (DXT5 trên WebGL).
- Ảnh normal và metallic của Thief giảm từ 2048 xuống 1024, bằng các skin khác. Ảnh màu giữ 2048.
- PSNR so với ảnh gốc: thấp nhất 32,4 dB (GoldPaperRing), giữa 37,5 dB. Phóng to 3 lần bốn ảnh kiểm tra không thấy khác. Đã so hình sảnh, shop, cut-in Wingsuit và lúc chạy ở hai bản.
- EmberShop, ChickenShop, RogueShop bật nén animation: lệch trung bình 0,3 đến 0,8 mm, lớn nhất 13,7 mm (đốt ngón tay).
- HighwayPropSpawner.PrimeEffects dịch sẵn 17 shader hiệu ứng, mỗi khung một shader, lúc sảnh vừa hiện. Lượt Graffiti Kid không còn shader nào phải dịch trong lúc chơi. Lượt Skyfang còn một shader nhỏ, 9 ms. Đổi lại, lúc mở game có thêm vài khung 47 đến 63 ms.
- Chưa đo trên Android hoặc iOS. Ở đó ảnh dùng ASTC nên con số sẽ khác.

## Lỗi thấy khi đo

Lúc cưỡi cá, bệ nhảy trên đường (HighwayRamp) đâm xuyên qua thân cá. **Đã sửa**: bệ nhảy và rào chắn trên đường cá đi chìm xuống trước khi thân cá tới (HighwayPropSpawner.SinkProps, gọi từ Sweep). Thử bằng cách đặt bệ nhảy và rào chắn kín cả 4 làn trước mũi cá: không khung hình nào có vật còn nhô lên trong thân cá.

## Đo lại

Chỉ dùng bản sao tạm, không mở công cụ này trong dự án chính.

1. `python Tests/Performance/sky_copy.py <thư mục trống ngoài dự án>`
2. Build bản sao bằng Unity với `-buildTarget WebGL -batchmode -nographics -quit -executeMethod SkyBuild.Build`. Kết quả nằm trong thư mục Web. Lần đầu mất khoảng 15 phút.
3. Trong thư mục đó: `node sky_run.cjs sky1 "look=skyfang&uses=2&shop=0"`. Thêm `--slow 4` để giả lập CPU chậm, `--count` để đếm lệnh vẽ, `--shots` để chụp hình, `--prof` để ghi theo hàm rồi đọc bằng sky_prof.py. `--shaders` để liệt kê shader bị dịch trong lúc chơi, `ramp=1` để đặt bệ nhảy và rào chắn trước mũi cá. `look=graffiti` là wingsuit thường, `uses=0&drive=60` là chỉ chạy.

Các lượt được chạy lần lượt trên 4 nhân nhanh của CPU, mỗi lượt một hồ sơ Chrome mới. Giao thông khác nhau giữa các lượt. Đầu vào do máy điều khiển, có tự tiếp xăng và miễn va chạm.

[Số liệu thô](samples-skyfang.txt)

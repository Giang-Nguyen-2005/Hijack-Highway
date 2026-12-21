# Green Hook

## Model

`Assets/Art/Props/Grapple/GrappleHook.fbx` dùng chung một material với vertex color sRGB, không cần normal map. Dùng shader URP đọc COLOR và tint trắng để thấy đúng màu #8CFF4D. URP/Lit mặc định có thể bỏ qua vertex color.

| Node | Kích thước | Tris |
|---|---|---:|
| Grapple_Launcher | dài 0,251 m | 412 |
| Grapple_Hook | dài 0,350 m | 364 |
| Grapple_Marker | cao 1,010 m | 276 |

Hook có gốc ở đuôi, mũi theo +Z. Marker nằm trong mặt XY. Ảnh Models.png phóng riêng từng vật để thấy chi tiết.

Gắn riêng node Launcher dưới HumanBodyBones.RightHand. Trên rig Thief, thử localPosition (0, -0.048, 0) m, localRotation = Quaternion.LookRotation(Vector3.up, Vector3.left). Giữ kích thước thế giới đúng nếu parent có scale. Điểm ra dây local của Launcher là (0, 0.062, 0.143) m. Preview Blender dùng trục tay +Y dọc ngón và +X hướng ra vỏ súng. Offset Unity trên giả định đổi dấu X, cần xác nhận trục tay trên từng avatar.

## Animation

`Assets/Art/Characters/Gameplay/GameplayMotions.fbx` giữ 6 take cũ. Ba take mới bake 60 mẫu/s. Giữ time mode của file gốc, dùng thời lượng take khi import thay vì nhập số mẫu làm số frame Unity.

| Take | Giây | Loop | Mẫu trong preview, đếm từ 0 |
|---|---:|---|---|
| Grapple_Fire | 0,15 | Không | 0, 3, 5, 9 |
| Grapple_Swing | 0,60 | Có | 0, 10, 20, 26 |
| Grapple_Land | 0,25 | Không | 0, 5, 8, 15 |

Claude cần thêm ba take vào danh sách clip import hiện có và bật Loop Time riêng cho Swing. Pose bắn ở mẫu 5. Cuối Fire và đầu Land cùng pose với hai đầu Swing. Land hạ chân ở mẫu 5, nén gối ở mẫu 8 rồi trở về Riding của Thief. Ba clip dài tổng cộng 1 s nếu phát nguyên tốc độ. Căn pha theo tiến độ cung 0,48–0,78 s, tránh chờ phát đủ một giây.

## Tạo lại

Từ thư mục project, chạy Blender 4.4 với từng script theo thứ tự sau. Script clip đọc bộ giải IK trong gameplay_clips.py và cần có GameplayMotions.fbx gốc.

    blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/grapple_model.py
    blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/grapple_clips.py

Bốn PNG nằm cạnh README. Preview trên Thief trong Blender, chưa kiểm tra retarget trong Unity.
